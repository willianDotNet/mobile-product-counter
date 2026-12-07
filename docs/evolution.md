# Evolution Plan — Agile Count Store

## MVP (Implemented)
- Product lookup by SKU or barcode.
- Local count recording with simulated scanner and manual entry.
- Persisted offline queue with sync status indicator.
- Batch sync endpoint idempotent by `clientEventId`.

## Evolution Implemented in This Codebase
- Conflict detection between concurrent counts (`VersionMismatch` and `ConcurrentOperatorCount`).
- Exclusive `supervisor` conflict resolution flow (`AcceptIncoming`, `KeepExisting`, `ManualOverride`).
- OAuth2/JWT authentication integrated with Keycloak (with ready `realm-export.json`) and local Dev mode.
- Audit trail (`AuditEntry`) recording counts, conflicts, and resolutions.

## Recommended Next Steps
1. **Real camera scanner:** integrate `expo-camera` / `expo-barcode-scanner` while keeping `scannerSimulator.ts` as a development fallback.
2. **Local SQLite persistence:** replace `AsyncStorage` with `expo-sqlite` for catalogs above 10,000 SKUs.
3. **Inventory sessions:** group counts by `InventorySessionId` (e.g., "December Monthly Inventory") with closing and CSV/ERP export.
4. **OIDC refresh token on mobile:** integrate `expo-auth-session` with PKCE directly against Keycloak in production.
