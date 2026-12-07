# Technical Trade-offs

| Decision | Alternative Considered | Why We Chose This Approach | Cost / Limitation |
|---|---|---|---|
| **Local queue with `AsyncStorage` + `clientEventId`** | Embedded SQLite (`expo-sqlite`) from MVP | Lower setup friction in Expo and unit tests in Node/Jest without native modules | Complex queries or thousands of local events would require migrating to SQLite |
| **Conflict detection via `Version` + operator window** | *Last-Write-Wins* | In physical inventory, silent overwrites mask real stock divergences | Requires `supervisor` intervention to close open conflicts |
| **Keycloak OIDC + `Dev` mode (`/api/auth/dev-token`)** | Mandatory Keycloak in every environment | Allows running API, mobile app, and xUnit tests locally without spinning up a Keycloak container | `Dev` mode must be disabled in production (`Authentication:Mode=Keycloak`) |
| **PostgreSQL with `InMemory` fallback in EF Core** | PostgreSQL via Docker only | Enables fast tests and local execution with zero external dependencies | `InMemory` does not enforce real SQL constraints (such as unique indexes), which are covered in PostgreSQL |
