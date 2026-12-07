# Architecture — Agile Count Store (`mobile-product-counter`)

## Overview

The system consists of an offline-first mobile app (React Native + Expo + TypeScript) that records SKU count readings in a persisted local queue and batch-syncs them with a central API (.NET 10 + EF Core + PostgreSQL), authenticated via OAuth2/JWT (Keycloak in production/Docker or local Dev issuer).

```mermaid
flowchart LR
    Mobile["Mobile App (React Native / Expo)"] -->|1. Authenticates OAuth2/JWT| Keycloak["Keycloak (OIDC / Roles)"]
    Mobile -->|2. Saves readings offline| Queue["Local Queue (AsyncStorage)"]
    Queue -->|3. POST /api/sync/counts| Api["CounterApi (.NET 10 REST)"]
    Api -->|Validates JWT + Roles| Keycloak
    Api -->|4. Idempotency + Conflicts + Audit| Db[("PostgreSQL / InMemory")]
```

## Idempotent Sync and Conflict Detection Flow

```mermaid
sequenceDiagram
    participant Op1 as Operator 1 (Mobile)
    participant Op2 as Operator 2 (Mobile)
    participant API as CounterApi (.NET 10)
    participant DB as PostgreSQL

    Op1->>API: POST /api/sync/counts (clientEventId=evt-1, sku=ARZ-5KG-01, qty=38, expectedVersion=1)
    API->>DB: Check clientEventId in ProcessedCountEvents
    DB-->>API: Not found
    API->>DB: Update Product (qty=38, version=2) + AuditEntry
    API-->>Op1: 200 OK (Status: Applied, CurrentVersion: 2)

    Note over Op1,API: Retry due to network failure with same clientEventId
    Op1->>API: POST /api/sync/counts (clientEventId=evt-1)
    API->>DB: Check clientEventId in ProcessedCountEvents
    DB-->>API: Already processed
    API-->>Op1: 200 OK (Status: Duplicate, AlreadyProcessed: true)

    Note over Op2,API: Operator 2 was offline with version=1
    Op2->>API: POST /api/sync/counts (clientEventId=evt-2, sku=ARZ-5KG-01, qty=40, expectedVersion=1)
    API->>DB: Detect expectedVersion (1) != Product.Version (2)
    API->>DB: Create CountConflict (Status: Open) + AuditEntry (ConflictDetected)
    API-->>Op2: 200 OK (Status: Conflict, ConflictId)
```

## Authorization Model

- **`operator`**: queries catalog (`/api/products`), submits count batches (`/api/sync/counts`), and views open conflicts (`/api/conflicts`).
- **`supervisor`**: inherits operator permissions and has exclusive access to conflict resolution (`/api/conflicts/{id}/resolve`) and the audit trail (`/api/audit`).
