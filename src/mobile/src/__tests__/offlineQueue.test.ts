import { OfflineQueueService, SyncTransport } from '../services/offlineQueue';
import { findProductByCode, simulateNextScan } from '../services/scannerSimulator';
import { MemoryStorage } from '../services/storage';
import { Product } from '../types/inventory';

describe('OfflineQueueService', () => {
  it('enqueues counts locally and preserves them when network fails', async () => {
    const storage = new MemoryStorage();
    let seq = 0;
    const service = new OfflineQueueService(storage, () => `evt-test-${++seq}`);

    await service.enqueueCount({
      sku: 'arz-5kg-01',
      productName: 'Arroz Branco 5kg',
      countedQuantity: 40,
      expectedVersion: 1,
      deviceId: 'device-a',
      location: 'Corredor A'
    });

    const failingTransport: SyncTransport = {
      async syncCounts() {
        throw new Error('Network request failed');
      }
    };

    const summary = await service.flush(failingTransport);
    expect(summary.offlineOrFailed).toBe(true);
    expect(summary.remainingPending).toBe(1);

    const pending = await service.getPendingEvents();
    expect(pending).toHaveLength(1);
    expect(pending[0].sku).toBe('ARZ-5KG-01');
    expect(pending[0].lastError).toBe('Network request failed');
  });

  it('marks Applied, Duplicate, and Conflict events accurately on flush', async () => {
    const storage = new MemoryStorage();
    let seq = 0;
    const service = new OfflineQueueService(storage, () => `evt-test-${++seq}`);

    await service.enqueueCount({
      sku: 'ARZ-5KG-01',
      productName: 'Arroz Branco 5kg',
      countedQuantity: 41,
      expectedVersion: 1,
      deviceId: 'device-a'
    });

    await service.enqueueCount({
      sku: 'FEJ-1KG-02',
      productName: 'Feijão Carioca 1kg',
      countedQuantity: 58,
      expectedVersion: 1,
      deviceId: 'device-a'
    });

    const transport: SyncTransport = {
      async syncCounts(events) {
        return {
          totalReceived: events.length,
          appliedCount: 1,
          duplicateCount: 0,
          conflictCount: 1,
          rejectedCount: 0,
          results: [
            {
              clientEventId: 'evt-test-1',
              sku: 'ARZ-5KG-01',
              status: 'Applied',
              alreadyProcessed: false,
              appliedQuantity: 41,
              currentVersion: 2,
              conflictId: null,
              message: 'Count applied.'
            },
            {
              clientEventId: 'evt-test-2',
              sku: 'FEJ-1KG-02',
              status: 'Conflict',
              alreadyProcessed: false,
              appliedQuantity: null,
              currentVersion: 2,
              conflictId: 'conflict-123',
              message: 'VersionMismatch'
            }
          ]
        };
      }
    };

    const summary = await service.flush(transport);
    expect(summary.offlineOrFailed).toBe(false);
    expect(summary.synced).toBe(1);
    expect(summary.conflicts).toBe(1);
    expect(summary.remainingPending).toBe(0);

    const queue = await service.getQueue();
    expect(queue.find((e) => e.clientEventId === 'evt-test-1')?.status).toBe('Synced');
    const conflictEvent = queue.find((e) => e.clientEventId === 'evt-test-2');
    expect(conflictEvent?.status).toBe('Conflict');
    expect(conflictEvent?.conflictId).toBe('conflict-123');
  });

  it('rejects negative or non-integer quantities', async () => {
    const service = new OfflineQueueService(new MemoryStorage());
    await expect(
      service.enqueueCount({
        sku: 'ARZ-5KG-01',
        productName: 'Arroz',
        countedQuantity: -3,
        deviceId: 'device-a'
      })
    ).rejects.toThrow('non-negative integer');
  });
});

describe('ScannerSimulator', () => {
  const catalog: Product[] = [
    {
      id: '1',
      sku: 'ARZ-5KG-01',
      barcode: '7891000100103',
      name: 'Arroz Branco 5kg',
      category: 'Mercearia',
      unit: 'pct',
      expectedQuantity: 42,
      currentCountedQuantity: null,
      lastCountedAt: null,
      lastCountedBy: null,
      version: 1
    }
  ];

  it('finds product by barcode or sku case-insensitively', () => {
    expect(findProductByCode(catalog, '7891000100103')?.sku).toBe('ARZ-5KG-01');
    expect(findProductByCode(catalog, 'arz-5kg-01')?.barcode).toBe('7891000100103');
    expect(findProductByCode(catalog, '000000')?.sku).toBeUndefined();
  });

  it('simulates barcode scan cycling through catalog', () => {
    const scan = simulateNextScan(catalog, 0);
    expect(scan.scannedCode).toBe('7891000100103');
    expect(scan.product?.sku).toBe('ARZ-5KG-01');
    expect(scan.nextCursor).toBe(1);
  });
});
