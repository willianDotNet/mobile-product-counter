# ADR 001 — Idempotent Offline-First Synchronization by `clientEventId`

- **Status:** Accepted
- **Date:** 2026-12-07

## Context

In small retail stores, operators perform inventory counts in aisles and stockrooms with intermittent Wi-Fi coverage. If the mobile app sends HTTP requests directly on every scan without a local queue, packet loss causes data loss or duplicate counts when the user retries.

## Decision

1. **Device-persisted local queue:** every reading generates a unique `clientEventId` at capture time (`OfflineQueueService`) and remains in `Pending` status until explicitly confirmed by the server.
2. **Server-side idempotency:** the `POST /api/sync/counts` endpoint persists each processed `clientEventId` in `ProcessedCountEvents` with a unique index. Retries of the same event return `Status: Duplicate` (`AlreadyProcessed: true`) without altering quantities or duplicating audit records.
3. **Explicit optimistic concurrency:** each product maintains a `Version` field. When an event carries an `ExpectedVersion` that diverges from the current version (or when another operator counted the same SKU with a different value in the same active window), the API does not silently overwrite: it creates a `CountConflict` (`Open`) for supervisor decision.

## Consequences

- **Positive:** safe retries after network drops; full traceability of who counted, when, and on which device; zero silent overwrites between operators.
- **Negative:** requires a conflict resolution screen/flow for the `supervisor` role and storage of already-processed events to guarantee idempotency.
