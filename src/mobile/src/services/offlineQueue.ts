import { KeyValueStorage } from './storage';
import { QueuedCountEvent, SyncCountsResponse } from '../types/inventory';

const QUEUE_STORAGE_KEY = 'loja_contagem_agil.offline_queue.v1';

export interface SyncTransport {
  syncCounts(events: Array<{
    clientEventId: string;
    sku: string;
    countedQuantity: number;
    expectedVersion?: number;
    deviceId: string;
    capturedAt: string;
    location?: string;
    notes?: string;
  }>): Promise<SyncCountsResponse>;
}

export interface FlushSummary {
  attempted: number;
  synced: number;
  conflicts: number;
  rejected: number;
  remainingPending: number;
  offlineOrFailed: boolean;
}

export class OfflineQueueService {
  constructor(
    private readonly storage: KeyValueStorage,
    private readonly generateId: () => string = defaultEventId
  ) {}

  async getQueue(): Promise<QueuedCountEvent[]> {
    const raw = await this.storage.getItem(QUEUE_STORAGE_KEY);
    if (!raw) {
      return [];
    }

    try {
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? (parsed as QueuedCountEvent[]) : [];
    } catch {
      return [];
    }
  }

  async getPendingEvents(): Promise<QueuedCountEvent[]> {
    const queue = await this.getQueue();
    return queue.filter((item) => item.status === 'Pending');
  }

  async enqueueCount(input: {
    sku: string;
    productName: string;
    countedQuantity: number;
    expectedVersion?: number;
    deviceId: string;
    location?: string;
    notes?: string;
  }): Promise<QueuedCountEvent> {
    if (!Number.isInteger(input.countedQuantity) || input.countedQuantity < 0) {
      throw new Error('Counted quantity must be a non-negative integer.');
    }

    const queue = await this.getQueue();
    const entry: QueuedCountEvent = {
      clientEventId: this.generateId(),
      sku: input.sku.trim().toUpperCase(),
      productName: input.productName,
      countedQuantity: input.countedQuantity,
      expectedVersion: input.expectedVersion,
      deviceId: input.deviceId,
      capturedAt: new Date().toISOString(),
      location: input.location,
      notes: input.notes,
      status: 'Pending',
      conflictId: null,
      lastError: null
    };

    queue.push(entry);
    await this.saveQueue(queue);
    return entry;
  }

  async flush(transport: SyncTransport): Promise<FlushSummary> {
    const queue = await this.getQueue();
    const pending = queue.filter((item) => item.status === 'Pending');

    if (pending.length === 0) {
      return {
        attempted: 0,
        synced: 0,
        conflicts: 0,
        rejected: 0,
        remainingPending: 0,
        offlineOrFailed: false
      };
    }

    let response: SyncCountsResponse;
    try {
      response = await transport.syncCounts(
        pending.map((item) => ({
          clientEventId: item.clientEventId,
          sku: item.sku,
          countedQuantity: item.countedQuantity,
          expectedVersion: item.expectedVersion,
          deviceId: item.deviceId,
          capturedAt: item.capturedAt,
          location: item.location,
          notes: item.notes
        }))
      );
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Network error';
      const updated = queue.map((item) =>
        item.status === 'Pending' ? { ...item, lastError: message } : item
      );
      await this.saveQueue(updated);

      return {
        attempted: pending.length,
        synced: 0,
        conflicts: 0,
        rejected: 0,
        remainingPending: pending.length,
        offlineOrFailed: true
      };
    }

    const resultById = new Map(response.results.map((r) => [r.clientEventId, r]));
    let synced = 0;
    let conflicts = 0;
    let rejected = 0;

    const updatedQueue = queue.map((item) => {
      if (item.status !== 'Pending') {
        return item;
      }

      const result = resultById.get(item.clientEventId);
      if (!result) {
        return item;
      }

      if (result.status === 'Applied' || result.status === 'Duplicate') {
        synced++;
        return { ...item, status: 'Synced' as const, lastError: null };
      }

      if (result.status === 'Conflict') {
        conflicts++;
        return {
          ...item,
          status: 'Conflict' as const,
          conflictId: result.conflictId,
          lastError: result.message
        };
      }

      rejected++;
      return {
        ...item,
        status: 'Rejected' as const,
        lastError: result.message ?? 'Rejected by server'
      };
    });

    await this.saveQueue(updatedQueue);
    const remainingPending = updatedQueue.filter((item) => item.status === 'Pending').length;

    return {
      attempted: pending.length,
      synced,
      conflicts,
      rejected,
      remainingPending,
      offlineOrFailed: false
    };
  }

  async clearSynced(): Promise<void> {
    const queue = await this.getQueue();
    await this.saveQueue(queue.filter((item) => item.status !== 'Synced'));
  }

  private async saveQueue(queue: QueuedCountEvent[]): Promise<void> {
    await this.storage.setItem(QUEUE_STORAGE_KEY, JSON.stringify(queue));
  }
}

function defaultEventId(): string {
  const rand = Math.random().toString(36).slice(2, 10);
  return `evt-${Date.now()}-${rand}`;
}
