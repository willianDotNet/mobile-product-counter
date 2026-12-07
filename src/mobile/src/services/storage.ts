export interface KeyValueStorage {
  getItem(key: string): Promise<string | null>;
  setItem(key: string, value: string): Promise<void>;
  removeItem(key: string): Promise<void>;
}

export class MemoryStorage implements KeyValueStorage {
  private readonly store = new Map<string, string>();

  async getItem(key: string): Promise<string | null> {
    return this.store.get(key) ?? null;
  }

  async setItem(key: string, value: string): Promise<void> {
    this.store.set(key, value);
  }

  async removeItem(key: string): Promise<void> {
    this.store.delete(key);
  }
}

export function createDefaultStorage(): KeyValueStorage {
  try {
    // Lazy require so Node/Jest tests run without React Native native modules.
    // eslint-disable-next-line @typescript-eslint/no-var-requires
    const asyncStorage = require('@react-native-async-storage/async-storage').default;
    if (asyncStorage && typeof asyncStorage.getItem === 'function') {
      return asyncStorage as KeyValueStorage;
    }
  } catch {
    // Fallback for headless tests or web environments without AsyncStorage.
  }

  return new MemoryStorage();
}
