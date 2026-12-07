# Agile Count Store (`mobile-product-counter`)

Mobile application and backend API for SKU unit counting in small retail stores, focused on **offline-first** operation, **idempotent batch synchronization**, **conflict detection and resolution**, and an **authenticated audit trail**.

## Why This Project and These Technologies?

Mobile devices expose challenges that do not appear in a traditional web CRUD app, such as losing connectivity mid-aisle or in the stockroom, repeated sync retries after *timeouts*, and the need to accurately identify which operator performed each scan.

- **React Native + Expo + TypeScript (`src/mobile/`):** practically demonstrates mobile device connectivity and local state constraints — persisted offline queue (`OfflineQueueService`), visual connection/pending indicator (`SyncStatusBadge`), simulated barcode/SKU scanner (`scannerSimulator.ts`), and conflict resolution screen (`ConflictsScreen`).
- **C# + .NET 10 + REST (`src/CounterApi/`):** centralizes reconciliation rules, idempotency by `clientEventId`, optimistic concurrency control (`Version`), role-based authorization (`operator` and `supervisor`), and audit trail (`AuditEntry`).
- **PostgreSQL (with `InMemory` fallback for dev/tests):** ensures relational persistence with unique indexes on `Sku`, `Barcode`, and `ClientEventId` to prevent duplicates even under concurrent retries.
- **Keycloak + OAuth2/JWT:** authenticates operators and supervisors with roles in the `loja-contagem-agil` realm (`infra/keycloak/realm-export.json`). To make local testing easier without spinning up Keycloak, the API also provides `Authentication:Mode=Dev` with the `POST /api/auth/dev-token` endpoint.
- **Docker (`docker-compose.yml`):** spins up PostgreSQL, Keycloak (with automatic realm import), and `CounterApi` integrated in a single command.

---

## Repository Structure

```text
mobile-product-counter/
├── .env.example
├── .github/workflows/ci.yml
├── docker-compose.yml
├── mobile-product-counter.slnx
├── docs/
│   ├── architecture.md
│   ├── evolution.md
│   ├── trade-offs.md
│   └── adr/001-offline-first-idempotent-sync.md
├── infra/keycloak/realm-export.json
├── samples/sku-catalog.json
├── src/
│   ├── CounterApi/          # .NET 10 API (REST, EF Core, JWT, Idempotency, Audit)
│   └── mobile/              # React Native + Expo + TypeScript app + Jest tests
└── tests/
    └── CounterApi.Tests/    # xUnit integration tests
```

---

## How to Run Locally

### 1. Quick Option — API in Dev Mode (without Docker)

By default (`src/CounterApi/appsettings.json`), the API starts with an `InMemory` database seeded with SKUs from `samples/sku-catalog.json` and `Authentication:Mode = "Dev"`:

```bash
DOTNET_CLI_HOME=/tmp/dotnet_home dotnet run --project src/CounterApi/CounterApi.csproj --urls http://localhost:5070
```

In another terminal, generate a local test JWT token:

```bash
# Operator Token
curl -s -X POST http://localhost:5070/api/auth/dev-token \
  -H "Content-Type: application/json" \
  -d '{"username":"maria.operadora","role":"operator"}'

# Supervisor Token
curl -s -X POST http://localhost:5070/api/auth/dev-token \
  -H "Content-Type: application/json" \
  -d '{"username":"carlos.supervisor","role":"supervisor"}'
```

Query the catalog and send an idempotent count:

```bash
TOKEN="<paste_accessToken_here>"

curl -s http://localhost:5070/api/products \
  -H "Authorization: Bearer $TOKEN"

curl -s -X POST http://localhost:5070/api/sync/counts \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "events": [
      {
        "clientEventId": "evt-local-001",
        "sku": "ARZ-5KG-01",
        "countedQuantity": 39,
        "expectedVersion": 1,
        "deviceId": "handheld-01",
        "location": "Aisle A"
      }
    ]
  }'
```

If you repeat the same `POST /api/sync/counts` with `clientEventId: "evt-local-001"`, the API will respond with `status: "Duplicate"` and `alreadyProcessed: true`, without modifying stock again.

---

### 2. Full Option — Docker (PostgreSQL + Keycloak + CounterApi)

Spin up the entire infrastructure with automatic import of the `loja-contagem-agil` realm:

```bash
docker compose up --build
```

Exposed services:
- **CounterApi:** `http://localhost:5070` (`GET /health`)
- **Keycloak:** `http://localhost:8080` (Admin: `admin` / `admin`)
- **PostgreSQL:** `localhost:5432` (`counter_db`, user `counter` / `counter_pass`)

Pre-imported users in Keycloak (`infra/keycloak/realm-export.json`):
- `maria.operadora` / `operador123` (role: `operator`)
- `joao.operador` / `operador123` (role: `operator`)
- `carlos.supervisor` / `supervisor123` (roles: `supervisor`, `operator`)

Example of obtaining a real JWT from Keycloak:

```bash
curl -s -X POST "http://localhost:8080/realms/loja-contagem-agil/protocol/openid-connect/token" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "client_id=mobile-counter-app" \
  -d "grant_type=password" \
  -d "username=maria.operadora" \
  -d "password=operador123"
```

---

### 3. Mobile App (React Native / Expo)

```bash
cd src/mobile
npm install
EXPO_PUBLIC_API_URL=http://localhost:5070 npm start
```

In the app:
1. Choose **Operator** or **Supervisor** (quick login via `/api/auth/dev-token`).
2. Use **Simulate Scan** (or enter a SKU/barcode) and save counts to the local queue.
3. Click **Simulate Offline** to record new counts without network, then **Go Online** + **Sync Now** to send the batch.
4. In the **Conflicts** tab, a **Supervisor** can resolve divergences between operators (`Keep`, `Accept`, or `Apply Manual`).

---

## Automated Tests

### Backend (.NET 10 / xUnit)

```bash
DOTNET_CLI_HOME=/tmp/dotnet_home dotnet test mobile-product-counter.slnx
```

Covers:
- Idempotency on retries (repeated `clientEventId`).
- Conflict detection via `VersionMismatch` and `ConcurrentOperatorCount`.
- Role-based authorization (`401` without token, `403` for operator attempting to resolve conflicts or read audit, `200` for supervisor).
- Ordered recording in the audit trail (`CountSynced`, `ConflictDetected`, `ConflictResolved`).

### Mobile (Jest + TypeScript)

```bash
cd src/mobile
npm test
npm run typecheck
```

---

## Additional Documentation

- [Architecture and Diagrams](docs/architecture.md)
- [ADR 001 — Idempotent Offline-First Synchronization](docs/adr/001-offline-first-idempotent-sync.md)
- [Technical Trade-offs](docs/trade-offs.md)
- [Evolution Plan](docs/evolution.md)
