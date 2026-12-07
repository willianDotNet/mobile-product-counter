export type UserRole = 'operator' | 'supervisor';

export interface AuthSession {
  username: string;
  role: UserRole;
  accessToken: string;
}

export interface Product {
  id: string;
  sku: string;
  barcode: string;
  name: string;
  category: string;
  unit: string;
  expectedQuantity: number;
  currentCountedQuantity: number | null;
  lastCountedAt: string | null;
  lastCountedBy: string | null;
  version: number;
}

export type LocalQueueItemStatus = 'Pending' | 'Synced' | 'Conflict' | 'Rejected';

export interface QueuedCountEvent {
  clientEventId: string;
  sku: string;
  productName: string;
  countedQuantity: number;
  expectedVersion?: number;
  deviceId: string;
  capturedAt: string;
  location?: string;
  notes?: string;
  status: LocalQueueItemStatus;
  conflictId?: string | null;
  lastError?: string | null;
}

export interface SyncCountItemResult {
  clientEventId: string;
  sku: string;
  status: 'Applied' | 'Duplicate' | 'Conflict' | 'ProductNotFound' | 'Rejected';
  alreadyProcessed: boolean;
  appliedQuantity: number | null;
  currentVersion: number | null;
  conflictId: string | null;
  message: string | null;
}

export interface SyncCountsResponse {
  totalReceived: number;
  appliedCount: number;
  duplicateCount: number;
  conflictCount: number;
  rejectedCount: number;
  results: SyncCountItemResult[];
}

export interface CountConflict {
  id: string;
  sku: string;
  productName: string;
  existingQuantity: number;
  incomingQuantity: number;
  existingOperator: string;
  incomingOperator: string;
  clientEventId: string;
  reason: string;
  status: 'Open' | 'Resolved';
  resolution: 'AcceptIncoming' | 'KeepExisting' | 'ManualOverride' | null;
  resolvedQuantity: number | null;
  resolvedBy: string | null;
  resolutionNote: string | null;
  detectedAt: string;
  resolvedAt: string | null;
}
