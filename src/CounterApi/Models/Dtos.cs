using System.ComponentModel.DataAnnotations;

namespace CounterApi.Models;

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Barcode,
    string Name,
    string Category,
    string Unit,
    int ExpectedQuantity,
    int? CurrentCountedQuantity,
    DateTimeOffset? LastCountedAt,
    string? LastCountedBy,
    int Version);

public sealed record SyncCountItemRequest(
    [property: Required] string ClientEventId,
    [property: Required] string Sku,
    [property: Range(0, 1_000_000)] int CountedQuantity,
    int? ExpectedVersion,
    [property: Required] string DeviceId,
    DateTimeOffset? CapturedAt,
    string? Location,
    string? Notes);

public sealed record SyncCountsRequest(
    [property: Required] IReadOnlyList<SyncCountItemRequest> Events);

public sealed record SyncCountItemResult(
    string ClientEventId,
    string Sku,
    string Status,
    bool AlreadyProcessed,
    int? AppliedQuantity,
    int? CurrentVersion,
    Guid? ConflictId,
    string? Message);

public sealed record SyncCountsResponse(
    int TotalReceived,
    int AppliedCount,
    int DuplicateCount,
    int ConflictCount,
    int RejectedCount,
    IReadOnlyList<SyncCountItemResult> Results);

public sealed record ConflictResponse(
    Guid Id,
    string Sku,
    string ProductName,
    int ExistingQuantity,
    int IncomingQuantity,
    string ExistingOperator,
    string IncomingOperator,
    string ClientEventId,
    string Reason,
    string Status,
    string? Resolution,
    int? ResolvedQuantity,
    string? ResolvedBy,
    string? ResolutionNote,
    DateTimeOffset DetectedAt,
    DateTimeOffset? ResolvedAt);

public sealed record ResolveConflictRequest(
    [property: Required] string Resolution,
    int? OverrideQuantity,
    string? Note);

public sealed record AuditEntryResponse(
    Guid Id,
    DateTimeOffset Timestamp,
    string Action,
    string Sku,
    string OperatorId,
    string OperatorRole,
    string? DeviceId,
    string? ClientEventId,
    int? PreviousQuantity,
    int? NewQuantity,
    string Details);

public sealed record DevTokenRequest(
    [property: Required] string Username,
    [property: Required] string Role);

public sealed record DevTokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresInSeconds,
    string Username,
    string Role);
