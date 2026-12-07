using CounterApi.Data;
using CounterApi.Models;
using Microsoft.EntityFrameworkCore;

namespace CounterApi.Services;

public sealed class CountSyncService(CounterDbContext db) : ICountSyncService
{
    public async Task<IReadOnlyList<ProductResponse>> GetProductsAsync(
        string? search,
        string? barcode,
        CancellationToken cancellationToken = default)
    {
        var query = db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(barcode))
        {
            var normalizedBarcode = barcode.Trim();
            query = query.Where(p => p.Barcode == normalizedBarcode);
        }
        else if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Sku.ToLower().Contains(term) ||
                p.Name.ToLower().Contains(term) ||
                p.Barcode.ToLower().Contains(term) ||
                p.Category.ToLower().Contains(term));
        }

        return await query
            .OrderBy(p => p.Sku)
            .Select(p => ToProductResponse(p))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductResponse?> GetProductBySkuAsync(
        string sku,
        CancellationToken cancellationToken = default)
    {
        var normalizedSku = sku.Trim().ToUpperInvariant();
        var product = await db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Sku.ToUpper() == normalizedSku, cancellationToken);

        return product is null ? null : ToProductResponse(product);
    }

    public async Task<SyncCountsResponse> SyncBatchAsync(
        SyncCountsRequest request,
        string operatorId,
        string operatorRole,
        CancellationToken cancellationToken = default)
    {
        var results = new List<SyncCountItemResult>(request.Events.Count);
        var seenInBatch = new Dictionary<string, SyncCountItemResult>(StringComparer.Ordinal);

        int applied = 0, duplicate = 0, conflict = 0, rejected = 0;

        foreach (var item in request.Events)
        {
            var eventId = item.ClientEventId?.Trim() ?? string.Empty;
            var sku = item.Sku?.Trim().ToUpperInvariant() ?? string.Empty;

            if (string.IsNullOrEmpty(eventId) || string.IsNullOrEmpty(sku))
            {
                rejected++;
                results.Add(new SyncCountItemResult(
                    eventId,
                    sku,
                    "Rejected",
                    false,
                    null,
                    null,
                    null,
                    "ClientEventId and Sku are required."));
                continue;
            }

            // Deduplicate repeated events within the same batch payload.
            if (seenInBatch.TryGetValue(eventId, out var batchPrior))
            {
                duplicate++;
                results.Add(batchPrior with { Status = "Duplicate", AlreadyProcessed = true });
                continue;
            }

            // Idempotency check against persisted events.
            var existingEvent = await db.ProcessedCountEvents
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.ClientEventId == eventId, cancellationToken);

            if (existingEvent is not null)
            {
                duplicate++;
                var dupResult = new SyncCountItemResult(
                    eventId,
                    existingEvent.Sku,
                    "Duplicate",
                    true,
                    existingEvent.ResultStatus == "Applied" ? existingEvent.CountedQuantity : null,
                    existingEvent.ResultingVersion,
                    existingEvent.ConflictId,
                    $"Event '{eventId}' was already processed ({existingEvent.ResultStatus}).");
                seenInBatch[eventId] = dupResult;
                results.Add(dupResult);
                continue;
            }

            var product = await db.Products
                .FirstOrDefaultAsync(p => p.Sku.ToUpper() == sku, cancellationToken);

            if (product is null)
            {
                rejected++;
                var notFoundResult = new SyncCountItemResult(
                    eventId,
                    sku,
                    "ProductNotFound",
                    false,
                    null,
                    null,
                    null,
                    $"SKU '{sku}' does not exist in the catalog.");
                seenInBatch[eventId] = notFoundResult;
                results.Add(notFoundResult);
                continue;
            }

            var capturedAt = item.CapturedAt ?? DateTimeOffset.UtcNow;
            var conflictReason = DetectConflictReason(product, item, operatorId, capturedAt);

            if (conflictReason is not null)
            {
                var countConflict = new CountConflict
                {
                    Sku = product.Sku,
                    ProductName = product.Name,
                    ExistingQuantity = product.CurrentCountedQuantity ?? product.ExpectedQuantity,
                    IncomingQuantity = item.CountedQuantity,
                    ExistingOperator = product.LastCountedBy ?? "system-expected",
                    IncomingOperator = operatorId,
                    ClientEventId = eventId,
                    Reason = conflictReason,
                    Status = ConflictStatuses.Open,
                    DetectedAt = DateTimeOffset.UtcNow
                };
                db.CountConflicts.Add(countConflict);

                db.ProcessedCountEvents.Add(new ProcessedCountEvent
                {
                    ClientEventId = eventId,
                    Sku = product.Sku,
                    DeviceId = item.DeviceId.Trim(),
                    OperatorId = operatorId,
                    CountedQuantity = item.CountedQuantity,
                    ExpectedVersion = item.ExpectedVersion,
                    ResultStatus = "Conflict",
                    ConflictId = countConflict.Id,
                    ResultingVersion = product.Version,
                    CapturedAt = capturedAt,
                    Location = item.Location,
                    Notes = item.Notes
                });

                db.AuditEntries.Add(new AuditEntry
                {
                    Action = "ConflictDetected",
                    Sku = product.Sku,
                    OperatorId = operatorId,
                    OperatorRole = operatorRole,
                    DeviceId = item.DeviceId.Trim(),
                    ClientEventId = eventId,
                    PreviousQuantity = product.CurrentCountedQuantity,
                    NewQuantity = item.CountedQuantity,
                    Details = $"Conflict ({conflictReason}): existing={countConflict.ExistingQuantity} by {countConflict.ExistingOperator}, incoming={item.CountedQuantity} by {operatorId}."
                });

                await db.SaveChangesAsync(cancellationToken);

                conflict++;
                var conflictResult = new SyncCountItemResult(
                    eventId,
                    product.Sku,
                    "Conflict",
                    false,
                    null,
                    product.Version,
                    countConflict.Id,
                    $"Conflict detected ({conflictReason}). Requires supervisor resolution.");
                seenInBatch[eventId] = conflictResult;
                results.Add(conflictResult);
                continue;
            }

            var previousQty = product.CurrentCountedQuantity;
            product.CurrentCountedQuantity = item.CountedQuantity;
            product.LastCountedAt = capturedAt;
            product.LastCountedBy = operatorId;
            product.Version += 1;

            db.ProcessedCountEvents.Add(new ProcessedCountEvent
            {
                ClientEventId = eventId,
                Sku = product.Sku,
                DeviceId = item.DeviceId.Trim(),
                OperatorId = operatorId,
                CountedQuantity = item.CountedQuantity,
                ExpectedVersion = item.ExpectedVersion,
                ResultStatus = "Applied",
                ResultingVersion = product.Version,
                CapturedAt = capturedAt,
                Location = item.Location,
                Notes = item.Notes
            });

            db.AuditEntries.Add(new AuditEntry
            {
                Action = "CountSynced",
                Sku = product.Sku,
                OperatorId = operatorId,
                OperatorRole = operatorRole,
                DeviceId = item.DeviceId.Trim(),
                ClientEventId = eventId,
                PreviousQuantity = previousQty,
                NewQuantity = item.CountedQuantity,
                Details = $"Synced count={item.CountedQuantity} (version {product.Version})" +
                          (string.IsNullOrWhiteSpace(item.Location) ? string.Empty : $" at {item.Location}") + "."
            });

            await db.SaveChangesAsync(cancellationToken);

            applied++;
            var appliedResult = new SyncCountItemResult(
                eventId,
                product.Sku,
                "Applied",
                false,
                item.CountedQuantity,
                product.Version,
                null,
                "Count applied.");
            seenInBatch[eventId] = appliedResult;
            results.Add(appliedResult);
        }

        return new SyncCountsResponse(
            request.Events.Count,
            applied,
            duplicate,
            conflict,
            rejected,
            results);
    }

    public async Task<IReadOnlyList<ConflictResponse>> GetConflictsAsync(
        string? status,
        CancellationToken cancellationToken = default)
    {
        var query = db.CountConflicts.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim();
            query = query.Where(c => c.Status == normalized);
        }

        return await query
            .OrderByDescending(c => c.DetectedAt)
            .Select(c => ToConflictResponse(c))
            .ToListAsync(cancellationToken);
    }

    public async Task<(ConflictResponse? Conflict, string? Error)> ResolveConflictAsync(
        Guid conflictId,
        ResolveConflictRequest request,
        string supervisorId,
        string supervisorRole,
        CancellationToken cancellationToken = default)
    {
        var conflict = await db.CountConflicts
            .FirstOrDefaultAsync(c => c.Id == conflictId, cancellationToken);

        if (conflict is null)
        {
            return (null, "Conflict not found.");
        }

        if (conflict.Status == ConflictStatuses.Resolved)
        {
            return (null, "Conflict is already resolved.");
        }

        var product = await db.Products
            .FirstOrDefaultAsync(p => p.Sku == conflict.Sku, cancellationToken);

        if (product is null)
        {
            return (null, $"Product '{conflict.Sku}' no longer exists.");
        }

        int finalQuantity;
        switch (request.Resolution)
        {
            case ConflictResolutions.AcceptIncoming:
                finalQuantity = conflict.IncomingQuantity;
                break;
            case ConflictResolutions.KeepExisting:
                finalQuantity = conflict.ExistingQuantity;
                break;
            case ConflictResolutions.ManualOverride:
                if (!request.OverrideQuantity.HasValue || request.OverrideQuantity.Value < 0)
                {
                    return (null, "OverrideQuantity (>= 0) is required for ManualOverride.");
                }
                finalQuantity = request.OverrideQuantity.Value;
                break;
            default:
                return (null, $"Unsupported resolution '{request.Resolution}'. Use AcceptIncoming, KeepExisting, or ManualOverride.");
        }

        var previousQty = product.CurrentCountedQuantity;
        product.CurrentCountedQuantity = finalQuantity;
        product.LastCountedAt = DateTimeOffset.UtcNow;
        product.LastCountedBy = supervisorId;
        product.Version += 1;

        conflict.Status = ConflictStatuses.Resolved;
        conflict.Resolution = request.Resolution;
        conflict.ResolvedQuantity = finalQuantity;
        conflict.ResolvedBy = supervisorId;
        conflict.ResolutionNote = request.Note;
        conflict.ResolvedAt = DateTimeOffset.UtcNow;

        db.AuditEntries.Add(new AuditEntry
        {
            Action = "ConflictResolved",
            Sku = product.Sku,
            OperatorId = supervisorId,
            OperatorRole = supervisorRole,
            ClientEventId = conflict.ClientEventId,
            PreviousQuantity = previousQty,
            NewQuantity = finalQuantity,
            Details = $"Resolved conflict {conflict.Id} via {request.Resolution} -> {finalQuantity}." +
                      (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : $" Note: {request.Note}")
        });

        await db.SaveChangesAsync(cancellationToken);

        return (ToConflictResponse(conflict), null);
    }

    public async Task<IReadOnlyList<AuditEntryResponse>> GetAuditEntriesAsync(
        string? sku,
        CancellationToken cancellationToken = default)
    {
        var query = db.AuditEntries.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(sku))
        {
            var normalized = sku.Trim().ToUpperInvariant();
            query = query.Where(a => a.Sku.ToUpper() == normalized);
        }

        return await query
            .OrderByDescending(a => a.Timestamp)
            .Select(a => new AuditEntryResponse(
                a.Id,
                a.Timestamp,
                a.Action,
                a.Sku,
                a.OperatorId,
                a.OperatorRole,
                a.DeviceId,
                a.ClientEventId,
                a.PreviousQuantity,
                a.NewQuantity,
                a.Details))
            .ToListAsync(cancellationToken);
    }

    private static string? DetectConflictReason(
        Product product,
        SyncCountItemRequest item,
        string operatorId,
        DateTimeOffset capturedAt)
    {
        if (item.ExpectedVersion.HasValue && item.ExpectedVersion.Value != product.Version)
        {
            return "VersionMismatch";
        }

        // When no ExpectedVersion is supplied, flag divergent counts from another operator
        // within a 15-minute active counting window so silent overwrites do not happen.
        if (!item.ExpectedVersion.HasValue &&
            product.LastCountedBy is not null &&
            !string.Equals(product.LastCountedBy, operatorId, StringComparison.OrdinalIgnoreCase) &&
            product.CurrentCountedQuantity.HasValue &&
            product.CurrentCountedQuantity.Value != item.CountedQuantity &&
            product.LastCountedAt.HasValue &&
            product.LastCountedAt.Value >= capturedAt.AddMinutes(-15))
        {
            return "ConcurrentOperatorCount";
        }

        return null;
    }

    private static ProductResponse ToProductResponse(Product p) => new(
        p.Id,
        p.Sku,
        p.Barcode,
        p.Name,
        p.Category,
        p.Unit,
        p.ExpectedQuantity,
        p.CurrentCountedQuantity,
        p.LastCountedAt,
        p.LastCountedBy,
        p.Version);

    private static ConflictResponse ToConflictResponse(CountConflict c) => new(
        c.Id,
        c.Sku,
        c.ProductName,
        c.ExistingQuantity,
        c.IncomingQuantity,
        c.ExistingOperator,
        c.IncomingOperator,
        c.ClientEventId,
        c.Reason,
        c.Status,
        c.Resolution,
        c.ResolvedQuantity,
        c.ResolvedBy,
        c.ResolutionNote,
        c.DetectedAt,
        c.ResolvedAt);
}
