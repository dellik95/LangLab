const DB_NAME = 'langlab_offline_v1';
const DB_VERSION = 2;
export const STORE_PACKAGES = 'packages';
export const STORE_ACTIONS = 'pendingActions';
export const STORE_CABINET_CACHE = 'cabinetCache';

const ALL_STORES = [STORE_PACKAGES, STORE_ACTIONS, STORE_CABINET_CACHE];

export class OfflineDatabase {
  private open(): Promise<IDBDatabase | null> {
    if (typeof indexedDB === 'undefined') {
      return Promise.resolve(null);
    }

    return new Promise<IDBDatabase>((resolve, reject) => {
      const req = indexedDB.open(DB_NAME, DB_VERSION);
      req.onupgradeneeded = () => {
        const db = req.result;
        if (!db.objectStoreNames.contains(STORE_PACKAGES)) {
          const pkgStore = db.createObjectStore(STORE_PACKAGES, { keyPath: 'storageKey' });
          pkgStore.createIndex('byUser', 'userId', { unique: false });
        }
        if (!db.objectStoreNames.contains(STORE_ACTIONS)) {
          const actStore = db.createObjectStore(STORE_ACTIONS, { keyPath: 'clientEventId' });
          actStore.createIndex('byUser', 'userId', { unique: false });
        }
        if (!db.objectStoreNames.contains(STORE_CABINET_CACHE)) {
          db.createObjectStore(STORE_CABINET_CACHE, { keyPath: 'key' });
        }
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    }).catch(() => null);
  }

  async read<T>(store: string, query: (store: IDBObjectStore) => IDBRequest<T>): Promise<T | undefined> {
    const db = await this.open();
    if (!db) return undefined;
    try {
      return await new Promise<T>((resolve, reject) => {
        const request = query(db.transaction(store).objectStore(store));
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
      });
    } finally {
      db.close();
    }
  }

  // Recheck ownership after opening the connection. Only a committed transaction is durable.
  async write<T>(
    current: () => boolean,
    change: (packages: IDBObjectStore, actions: IDBObjectStore, cache: IDBObjectStore, finish: (value: T) => void) => void,
  ): Promise<T | null> {
    const db = await this.open();
    if (!db) return null;
    try {
      if (!current()) return null;
      return await new Promise<T | null>((resolve, reject) => {
        const tx = db.transaction(ALL_STORES, 'readwrite');
        let result: T | null = null;
        tx.oncomplete = () => resolve(result);
        tx.onabort = () => reject(tx.error ?? new Error('Offline transaction aborted'));
        try {
          change(tx.objectStore(STORE_PACKAGES), tx.objectStore(STORE_ACTIONS),
            tx.objectStore(STORE_CABINET_CACHE), value => result = value);
        } catch (error) {
          tx.abort();
          reject(error);
        }
      });
    } finally {
      db.close();
    }
  }

  async clear(): Promise<void> {
    await this.write(() => true, (packages, actions, cache) => {
      packages.clear();
      actions.clear();
      cache.clear();
    });
  }
}
