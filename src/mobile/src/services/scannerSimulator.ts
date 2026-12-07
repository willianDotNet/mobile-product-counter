import { Product } from '../types/inventory';

export const SIMULATED_BARCODES = [
  '7891000100103',
  '7891000100202',
  '7891000100301',
  '7891000100400',
  '7891000100509',
  '7891000100608'
] as const;

export function findProductByCode(catalog: Product[], rawCode: string): Product | undefined {
  const normalized = rawCode.trim().toUpperCase();
  if (!normalized) {
    return undefined;
  }

  return catalog.find(
    (item) =>
      item.barcode.toUpperCase() === normalized ||
      item.sku.toUpperCase() === normalized
  );
}

export function simulateNextScan(catalog: Product[], cursor: number): {
  scannedCode: string;
  product: Product | undefined;
  nextCursor: number;
} {
  const pool = catalog.length > 0 ? catalog.map((p) => p.barcode) : [...SIMULATED_BARCODES];
  const index = Math.abs(cursor) % pool.length;
  const scannedCode = pool[index];
  return {
    scannedCode,
    product: findProductByCode(catalog, scannedCode),
    nextCursor: index + 1
  };
}
