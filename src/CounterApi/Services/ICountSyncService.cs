using CounterApi.Models;

namespace CounterApi.Services;

public interface ICountSyncService
{
    Task<IReadOnlyList<ProductResponse>> GetProductsAsync(string? search, string? barcode, CancellationToken cancellationToken = default);
    Task<ProductResponse?> GetProductBySkuAsync(string sku, CancellationToken cancellationToken = default);
    Task<SyncCountsResponse> SyncBatchAsync(
        SyncCountsRequest request,
        string operatorId,
        string operatorRole,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ConflictResponse>> GetConflictsAsync(string? status, CancellationToken cancellationToken = default);
    Task<(ConflictResponse? Conflict, string? Error)> ResolveConflictAsync(
        Guid conflictId,
        ResolveConflictRequest request,
        string supervisorId,
        string supervisorRole,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditEntryResponse>> GetAuditEntriesAsync(string? sku, CancellationToken cancellationToken = default);
}
