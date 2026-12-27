import { Injectable, computed, signal } from '@angular/core';

const TOP_BAR_GET_DELAY_MS = 120;
const STATUS_PILL_GET_DELAY_MS = 450;
const MIN_VISIBLE_MS = 280;

const MUTATION_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

interface OperationLabelRule {
  readonly pattern: string;
  readonly labelKey: string;
}

const OPERATION_LABEL_RULES: readonly OperationLabelRule[] = [
  { pattern: '/models/ollama/pull', labelKey: 'activity.pullingModel' },
  { pattern: '/models/azure/deployments', labelKey: 'activity.creatingDeployment' },
  { pattern: '/runtime/default-model', labelKey: 'activity.switchingModel' },
  { pattern: '/playground/run', labelKey: 'activity.runningPlayground' },
  { pattern: '/evaluate', labelKey: 'activity.evaluatingAgent' },
  { pattern: '/knowledge/reindex', labelKey: 'activity.reindexingKnowledge' },
  { pattern: '/publish', labelKey: 'activity.publishing' },
  { pattern: '/export', labelKey: 'activity.exporting' },
  { pattern: '/import', labelKey: 'activity.importing' },
  { pattern: '/refund', labelKey: 'activity.processingRefund' },
  { pattern: '/speech/synthesize', labelKey: 'activity.generatingAudio' },
];

interface ActiveOperation {
  readonly id: number;
  readonly isMutation: boolean;
  readonly labelKey: string;
}

@Injectable({ providedIn: 'root' })
export class HttpActivityStore {
  private nextId = 0;
  private readonly operations = signal<readonly ActiveOperation[]>([]);
  private readonly barVisible = signal(false);
  private readonly pillVisible = signal(false);

  private barShowTimer: ReturnType<typeof setTimeout> | null = null;
  private pillShowTimer: ReturnType<typeof setTimeout> | null = null;
  private hideTimer: ReturnType<typeof setTimeout> | null = null;
  private shownAt = 0;

  readonly activeCount = computed(() => this.operations().length);
  readonly mutationCount = computed(() => this.operations().filter((op) => op.isMutation).length);
  readonly showTopBar = this.barVisible.asReadonly();
  readonly showStatusPill = this.pillVisible.asReadonly();

  readonly statusLabelKey = computed(() => {
    const active = this.operations();
    if (active.length === 0) return 'activity.working';
    const latestMutation = [...active].reverse().find((op) => op.isMutation);
    return (latestMutation ?? active[active.length - 1]).labelKey;
  });

  trackStart(method: string, url: string, customLabelKey?: string | null): () => void {
    const isMutation = MUTATION_METHODS.has(method.toUpperCase());
    const labelKey = customLabelKey || resolveOperationLabelKey(url, isMutation);
    const id = ++this.nextId;

    this.clearTimer('hide');
    this.operations.update((list) => [...list, { id, isMutation, labelKey }]);

    if (isMutation) {
      this.clearTimer('bar');
      this.clearTimer('pill');
      this.reveal(true);
    } else {
      if (!this.barVisible() && this.barShowTimer === null) {
        this.barShowTimer = setTimeout(() => {
          this.barShowTimer = null;
          if (this.operations().length > 0) {
            this.reveal(false);
          }
        }, TOP_BAR_GET_DELAY_MS);
      }
      if (!this.pillVisible() && this.pillShowTimer === null) {
        this.pillShowTimer = setTimeout(() => {
          this.pillShowTimer = null;
          if (this.operations().length > 0) {
            this.reveal(true);
          }
        }, STATUS_PILL_GET_DELAY_MS);
      }
    }

    let finished = false;
    return () => {
      if (finished) return;
      finished = true;
      this.operations.update((list) => list.filter((op) => op.id !== id));
      if (this.operations().length === 0) {
        this.scheduleHide();
      }
    };
  }

  private reveal(withPill: boolean): void {
    if (!this.barVisible()) {
      this.shownAt = Date.now();
    }
    this.barVisible.set(true);
    if (withPill) {
      this.pillVisible.set(true);
    }
  }

  private scheduleHide(): void {
    this.clearTimer('bar');
    this.clearTimer('pill');

    if (!this.barVisible() && !this.pillVisible()) {
      return;
    }

    const elapsed = Date.now() - this.shownAt;
    const remaining = Math.max(0, MIN_VISIBLE_MS - elapsed);
    if (remaining === 0) {
      this.barVisible.set(false);
      this.pillVisible.set(false);
      return;
    }

    this.hideTimer = setTimeout(() => {
      this.hideTimer = null;
      if (this.operations().length === 0) {
        this.barVisible.set(false);
        this.pillVisible.set(false);
      }
    }, remaining);
  }

  private clearTimer(kind: 'bar' | 'pill' | 'hide'): void {
    if (kind === 'bar' && this.barShowTimer !== null) {
      clearTimeout(this.barShowTimer);
      this.barShowTimer = null;
    } else if (kind === 'pill' && this.pillShowTimer !== null) {
      clearTimeout(this.pillShowTimer);
      this.pillShowTimer = null;
    } else if (kind === 'hide' && this.hideTimer !== null) {
      clearTimeout(this.hideTimer);
      this.hideTimer = null;
    }
  }
}

function resolveOperationLabelKey(url: string, isMutation: boolean): string {
  const normalized = url.toLowerCase();
  for (const rule of OPERATION_LABEL_RULES) {
    if (normalized.includes(rule.pattern)) {
      return rule.labelKey;
    }
  }
  return isMutation ? 'activity.working' : 'activity.loadingData';
}
