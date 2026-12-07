using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CounterApi.Models;

namespace CounterApi.Tests;

public sealed class CountSyncTests
{
    private static HttpClient CreateAuthorizedClient(CounterApiFactory factory, string username, string role)
    {
        var client = factory.CreateClient();
        var token = CounterApiFactory.CreateToken(username, role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task SyncBatch_WhenRetriedWithSameClientEventId_IsIdempotent()
    {
        using var factory = new CounterApiFactory();
        var operatorClient = CreateAuthorizedClient(factory, "maria.operadora", AppRoles.Operator);
        var supervisorClient = CreateAuthorizedClient(factory, "carlos.supervisor", AppRoles.Supervisor);

        var eventId = $"evt-{Guid.NewGuid()}";
        var payload = new SyncCountsRequest([
            new SyncCountItemRequest(
                ClientEventId: eventId,
                Sku: "ARZ-5KG-01",
                CountedQuantity: 38,
                ExpectedVersion: 1,
                DeviceId: "android-loja-01",
                CapturedAt: DateTimeOffset.UtcNow,
                Location: "Corredor A",
                Notes: "Contagem inicial")
        ]);

        var firstResponse = await operatorClient.PostAsJsonAsync("/api/sync/counts", payload);
        firstResponse.EnsureSuccessStatusCode();
        var firstBody = await firstResponse.Content.ReadFromJsonAsync<SyncCountsResponse>();

        Assert.NotNull(firstBody);
        Assert.Equal(1, firstBody.AppliedCount);
        Assert.Equal(0, firstBody.DuplicateCount);
        Assert.Equal("Applied", firstBody.Results[0].Status);
        Assert.False(firstBody.Results[0].AlreadyProcessed);
        Assert.Equal(2, firstBody.Results[0].CurrentVersion);

        // Retry the exact same request (simulating mobile timeout/retry)
        var retryResponse = await operatorClient.PostAsJsonAsync("/api/sync/counts", payload);
        retryResponse.EnsureSuccessStatusCode();
        var retryBody = await retryResponse.Content.ReadFromJsonAsync<SyncCountsResponse>();

        Assert.NotNull(retryBody);
        Assert.Equal(0, retryBody.AppliedCount);
        Assert.Equal(1, retryBody.DuplicateCount);
        Assert.Equal("Duplicate", retryBody.Results[0].Status);
        Assert.True(retryBody.Results[0].AlreadyProcessed);
        Assert.Equal(2, retryBody.Results[0].CurrentVersion);

        // Product version must remain 2 and only one audit entry should exist for this event
        var product = await operatorClient.GetFromJsonAsync<ProductResponse>("/api/products/ARZ-5KG-01");
        Assert.NotNull(product);
        Assert.Equal(38, product.CurrentCountedQuantity);
        Assert.Equal(2, product.Version);

        var audit = await supervisorClient.GetFromJsonAsync<List<AuditEntryResponse>>("/api/audit?sku=ARZ-5KG-01");
        Assert.NotNull(audit);
        Assert.Single(audit);
        Assert.Equal("CountSynced", audit[0].Action);
        Assert.Equal(eventId, audit[0].ClientEventId);
    }

    [Fact]
    public async Task SyncBatch_WhenTwoOperatorsSubmitStaleOrDivergentCounts_DetectsConflict()
    {
        using var factory = new CounterApiFactory();
        var op1Client = CreateAuthorizedClient(factory, "operador.1", AppRoles.Operator);
        var op2Client = CreateAuthorizedClient(factory, "operador.2", AppRoles.Operator);
        var supervisorClient = CreateAuthorizedClient(factory, "supervisor.1", AppRoles.Supervisor);

        // Operator 1 reads catalog at version 1 and syncs count = 55
        var firstSync = await op1Client.PostAsJsonAsync("/api/sync/counts", new SyncCountsRequest([
            new SyncCountItemRequest(
                ClientEventId: $"evt-op1-{Guid.NewGuid()}",
                Sku: "FEJ-1KG-02",
                CountedQuantity: 55,
                ExpectedVersion: 1,
                DeviceId: "device-1",
                CapturedAt: DateTimeOffset.UtcNow,
                Location: "Corredor B",
                Notes: null)
        ]));
        firstSync.EnsureSuccessStatusCode();

        // Operator 2 was offline with version 1 and syncs count = 52
        var secondSync = await op2Client.PostAsJsonAsync("/api/sync/counts", new SyncCountsRequest([
            new SyncCountItemRequest(
                ClientEventId: $"evt-op2-{Guid.NewGuid()}",
                Sku: "FEJ-1KG-02",
                CountedQuantity: 52,
                ExpectedVersion: 1,
                DeviceId: "device-2",
                CapturedAt: DateTimeOffset.UtcNow,
                Location: "Estoque",
                Notes: "Contagem offline")
        ]));
        secondSync.EnsureSuccessStatusCode();
        var secondBody = await secondSync.Content.ReadFromJsonAsync<SyncCountsResponse>();

        Assert.NotNull(secondBody);
        Assert.Equal(1, secondBody.ConflictCount);
        Assert.Equal("Conflict", secondBody.Results[0].Status);
        Assert.NotNull(secondBody.Results[0].ConflictId);

        // Verify open conflict exists
        var conflicts = await op2Client.GetFromJsonAsync<List<ConflictResponse>>("/api/conflicts?status=Open");
        Assert.NotNull(conflicts);
        var conflict = Assert.Single(conflicts);
        Assert.Equal("FEJ-1KG-02", conflict.Sku);
        Assert.Equal(55, conflict.ExistingQuantity);
        Assert.Equal(52, conflict.IncomingQuantity);
        Assert.Equal("operador.1", conflict.ExistingOperator);
        Assert.Equal("operador.2", conflict.IncomingOperator);
        Assert.Equal("VersionMismatch", conflict.Reason);

        // Supervisor resolves conflict with ManualOverride
        var resolveResponse = await supervisorClient.PostAsJsonAsync(
            $"/api/conflicts/{conflict.Id}/resolve",
            new ResolveConflictRequest(ConflictResolutions.ManualOverride, 53, "Recontagem conferida"));
        resolveResponse.EnsureSuccessStatusCode();
        var resolved = await resolveResponse.Content.ReadFromJsonAsync<ConflictResponse>();

        Assert.NotNull(resolved);
        Assert.Equal(ConflictStatuses.Resolved, resolved.Status);
        Assert.Equal(53, resolved.ResolvedQuantity);
        Assert.Equal("supervisor.1", resolved.ResolvedBy);

        var product = await supervisorClient.GetFromJsonAsync<ProductResponse>("/api/products/FEJ-1KG-02");
        Assert.NotNull(product);
        Assert.Equal(53, product.CurrentCountedQuantity);
        Assert.Equal(3, product.Version);
    }

    [Fact]
    public async Task Authorization_EnforcesAuthenticationAndSupervisorOnlyEndpoints()
    {
        using var factory = new CounterApiFactory();
        var anonymousClient = factory.CreateClient();
        var operatorClient = CreateAuthorizedClient(factory, "joao.operador", AppRoles.Operator);
        var supervisorClient = CreateAuthorizedClient(factory, "ana.supervisora", AppRoles.Supervisor);

        // Unauthenticated -> 401
        var unauthProducts = await anonymousClient.GetAsync("/api/products");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthProducts.StatusCode);

        // Operator cannot access audit trail -> 403
        var opAudit = await operatorClient.GetAsync("/api/audit");
        Assert.Equal(HttpStatusCode.Forbidden, opAudit.StatusCode);

        // Operator cannot resolve conflicts -> 403
        var opResolve = await operatorClient.PostAsJsonAsync(
            $"/api/conflicts/{Guid.NewGuid()}/resolve",
            new ResolveConflictRequest(ConflictResolutions.KeepExisting, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, opResolve.StatusCode);

        // Supervisor can access audit trail -> 200
        var supAudit = await supervisorClient.GetAsync("/api/audit");
        Assert.Equal(HttpStatusCode.OK, supAudit.StatusCode);
    }

    [Fact]
    public async Task AuditTrail_RecordsCountSyncConflictAndResolutionInOrder()
    {
        using var factory = new CounterApiFactory();
        var op1 = CreateAuthorizedClient(factory, "op.alfa", AppRoles.Operator);
        var op2 = CreateAuthorizedClient(factory, "op.beta", AppRoles.Operator);
        var sup = CreateAuthorizedClient(factory, "sup.gama", AppRoles.Supervisor);

        // 1. Initial count by op.alfa (no ExpectedVersion, version 1 -> 2)
        await op1.PostAsJsonAsync("/api/sync/counts", new SyncCountsRequest([
            new SyncCountItemRequest($"evt-a-{Guid.NewGuid()}", "CAF-500G-03", 25, null, "dev-a", DateTimeOffset.UtcNow, "Prateleira 2", null)
        ]));

        // 2. Concurrent divergent count by op.beta within 15m window without ExpectedVersion -> ConcurrentOperatorCount conflict
        var conflictSync = await op2.PostAsJsonAsync("/api/sync/counts", new SyncCountsRequest([
            new SyncCountItemRequest($"evt-b-{Guid.NewGuid()}", "CAF-500G-03", 27, null, "dev-b", DateTimeOffset.UtcNow, "Prateleira 2", null)
        ]));
        var conflictResult = await conflictSync.Content.ReadFromJsonAsync<SyncCountsResponse>();
        Assert.NotNull(conflictResult);
        var conflictId = conflictResult.Results[0].ConflictId;
        Assert.NotNull(conflictId);

        // 3. Supervisor accepts incoming
        var resolveResp = await sup.PostAsJsonAsync(
            $"/api/conflicts/{conflictId}/resolve",
            new ResolveConflictRequest(ConflictResolutions.AcceptIncoming, null, "Aceito"));
        resolveResp.EnsureSuccessStatusCode();

        var audit = await sup.GetFromJsonAsync<List<AuditEntryResponse>>("/api/audit?sku=CAF-500G-03");
        Assert.NotNull(audit);
        Assert.Equal(3, audit.Count);
        Assert.Contains(audit, a => a.Action == "CountSynced" && a.OperatorId == "op.alfa" && a.NewQuantity == 25);
        Assert.Contains(audit, a => a.Action == "ConflictDetected" && a.OperatorId == "op.beta" && a.NewQuantity == 27);
        Assert.Contains(audit, a => a.Action == "ConflictResolved" && a.OperatorId == "sup.gama" && a.NewQuantity == 27);
    }
}
