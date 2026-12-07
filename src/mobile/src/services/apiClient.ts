import { AuthSession, CountConflict, Product, SyncCountsResponse, UserRole } from '../types/inventory';
import { SyncTransport } from './offlineQueue';

export class CounterApiClient implements SyncTransport {
  private accessToken: string | null = null;

  constructor(private readonly baseUrl: string) {}

  setAccessToken(token: string | null): void {
    this.accessToken = token;
  }

  async loginDev(username: string, role: UserRole): Promise<AuthSession> {
    const response = await fetch(`${this.baseUrl}/api/auth/dev-token`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, role })
    });

    if (!response.ok) {
      throw new Error(`Dev login failed (${response.status})`);
    }

    const data = (await response.json()) as {
      accessToken: string;
      username: string;
      role: UserRole;
    };

    this.accessToken = data.accessToken;
    return {
      username: data.username,
      role: data.role,
      accessToken: data.accessToken
    };
  }

  async getProducts(search?: string): Promise<Product[]> {
    const query = search ? `?search=${encodeURIComponent(search)}` : '';
    return this.request<Product[]>(`/api/products${query}`);
  }

  async syncCounts(
    events: Array<{
      clientEventId: string;
      sku: string;
      countedQuantity: number;
      expectedVersion?: number;
      deviceId: string;
      capturedAt: string;
      location?: string;
      notes?: string;
    }>
  ): Promise<SyncCountsResponse> {
    return this.request<SyncCountsResponse>('/api/sync/counts', {
      method: 'POST',
      body: JSON.stringify({ events })
    });
  }

  async getConflicts(status: 'Open' | 'Resolved' = 'Open'): Promise<CountConflict[]> {
    return this.request<CountConflict[]>(`/api/conflicts?status=${status}`);
  }

  async resolveConflict(
    conflictId: string,
    resolution: 'AcceptIncoming' | 'KeepExisting' | 'ManualOverride',
    overrideQuantity?: number,
    note?: string
  ): Promise<CountConflict> {
    return this.request<CountConflict>(`/api/conflicts/${conflictId}/resolve`, {
      method: 'POST',
      body: JSON.stringify({ resolution, overrideQuantity, note })
    });
  }

  private async request<T>(path: string, init?: RequestInit): Promise<T> {
    const headers: Record<string, string> = {
      'Content-Type': 'application/json'
    };

    if (this.accessToken) {
      headers.Authorization = `Bearer ${this.accessToken}`;
    }

    const response = await fetch(`${this.baseUrl}${path}`, {
      ...init,
      headers: {
        ...headers,
        ...(init?.headers as Record<string, string> | undefined)
      }
    });

    if (!response.ok) {
      const text = await response.text();
      throw new Error(text || `HTTP ${response.status}`);
    }

    return (await response.json()) as T;
  }
}
