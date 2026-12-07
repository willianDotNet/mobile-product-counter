namespace CounterApi.Models;

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Sku { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = "un";
    public int ExpectedQuantity { get; set; }
    public int? CurrentCountedQuantity { get; set; }
    public DateTimeOffset? LastCountedAt { get; set; }
    public string? LastCountedBy { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class ProcessedCountEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ClientEventId { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string OperatorId { get; set; } = string.Empty;
    public int CountedQuantity { get; set; }
    public int? ExpectedVersion { get; set; }
    public string ResultStatus { get; set; } = string.Empty;
    public Guid? ConflictId { get; set; }
    public int ResultingVersion { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? Location { get; set; }
    public string? Notes { get; set; }
}

public sealed class CountConflict
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Sku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int ExistingQuantity { get; set; }
    public int IncomingQuantity { get; set; }
    public string ExistingOperator { get; set; } = string.Empty;
    public string IncomingOperator { get; set; } = string.Empty;
    public string ClientEventId { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = ConflictStatuses.Open;
    public string? Resolution { get; set; }
    public int? ResolvedQuantity { get; set; }
    public string? ResolvedBy { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTimeOffset DetectedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }
}

public sealed class AuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    public string Action { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string OperatorId { get; set; } = string.Empty;
    public string OperatorRole { get; set; } = string.Empty;
    public string? DeviceId { get; set; }
    public string? ClientEventId { get; set; }
    public int? PreviousQuantity { get; set; }
    public int? NewQuantity { get; set; }
    public string Details { get; set; } = string.Empty;
}

public static class ConflictStatuses
{
    public const string Open = "Open";
    public const string Resolved = "Resolved";
}

public static class ConflictResolutions
{
    public const string AcceptIncoming = "AcceptIncoming";
    public const string KeepExisting = "KeepExisting";
    public const string ManualOverride = "ManualOverride";
}

public static class AppRoles
{
    public const string Operator = "operator";
    public const string Supervisor = "supervisor";
}
