import { inject, Service, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { AuthenticatedUserDto, ENTITLEMENT_KEYS, IDENTITY_ROLES, PLAN_CODES, SessionStore } from '../session/session.store';
import { OfflineDatabase, STORE_CABINET_CACHE } from './offline-database';
import type { OfflineSessionSnapshot } from './offline.models';

const SESSION_SNAPSHOT_KEY = 'offline-session';
const SESSION_TTL_MS = 14 * 24 * 60 * 60 * 1000;

function hasUserOfflineEntitlement(user: AuthenticatedUserDto): boolean {
  const isAdmin = user.roles.some(
    (r) => r.toLowerCase() === IDENTITY_ROLES.administrator.toLowerCase(),
  );
  if (isAdmin) return true;
  if (user.entitlements && Object.prototype.hasOwnProperty.call(user.entitlements, ENTITLEMENT_KEYS.mobileOffline)) {
    return Boolean(user.entitlements[ENTITLEMENT_KEYS.mobileOffline]);
  }
  const normalizedPlan = (user.planCode ?? PLAN_CODES.free).toLowerCase();
  return normalizedPlan === PLAN_CODES.premium || normalizedPlan === PLAN_CODES.team;
}

@Service()
export class OfflineSessionCache {
  private readonly session = inject(SessionStore);
  readonly db = new OfflineDatabase();
  readonly storageFailed = signal(false);
  readonly cleared = new Subject<void>();
  private storageVersion = 0;

  private canStore(userId: string, version: number): boolean {
    return version === this.storageVersion && this.session.user()?.id === userId && this.session.hasOfflineAccess();
  }

  async saveOfflineSessionSnapshot(user: AuthenticatedUserDto): Promise<void> {
    if (!hasUserOfflineEntitlement(user)) {
      await this.clearAllPrivateData();
      return;
    }

    const now = Date.now();
    const snapshot: OfflineSessionSnapshot = {
      user,
      cachedAtUtc: new Date(now).toISOString(),
      expiresAtUtc: new Date(now + SESSION_TTL_MS).toISOString(),
    };
    await this.putCacheRecord(SESSION_SNAPSHOT_KEY, snapshot);
  }

  async readOfflineSessionSnapshot(): Promise<OfflineSessionSnapshot | null> {
    const snapshot = await this.getCacheRecord<OfflineSessionSnapshot>(SESSION_SNAPSHOT_KEY);
    if (!snapshot) return null;

    if (Date.now() > Date.parse(snapshot.expiresAtUtc) || !hasUserOfflineEntitlement(snapshot.user)) {
      await this.clearAllPrivateData();
      return null;
    }

    return snapshot;
  }

  /**
   * Privacy requirement (#55 [X06]): logout or subscription downgrade MUST wipe all private offline packages,
   * queued actions, and cached cabinet/session snapshots from IndexedDB.
   */
  async clearAllPrivateData(): Promise<void> {
    this.storageVersion++;
    this.cleared.next();
    this.storageFailed.set(false);
    await this.db.clear().catch(() => this.storageFailed.set(true));
  }

  async putCacheRecord<T>(key: string, value: T): Promise<void> {
    const version = this.storageVersion;
    const userId = this.session.user()?.id;
    if (!userId) return;
    await this.db.write(() => this.canStore(userId, version), (_packages, _actions, cache) => {
      cache.put({ key, value, updatedAtUtc: new Date().toISOString() });
    }).catch(() => undefined); // A quota error must not break online navigation.
  }

  async getCacheRecord<T>(key: string): Promise<T | null> {
    const record = await this.db.read(STORE_CABINET_CACHE, store => store.get(key)).catch(() => null);
    return record?.value ?? null;
  }
}
