import {
  afterRenderEffect,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { TargetText } from '../target-text/target-text';

export interface WordPairItem {
  readonly id: number;
  readonly target: string;
  readonly translation: string;
}

interface Point {
  readonly x: number;
  readonly y: number;
}

export interface ArrowConnector {
  readonly key: string;
  readonly path: string;
  readonly kind: 'matched' | 'wrong' | 'draft';
}

@Component({
  selector: 'll-word-match-game',
  imports: [TargetText, TranslatePipe, UiBadge, UiButton],
  templateUrl: './ui-word-match-game.html',
  host: {
    class: 'block w-full min-w-0 max-w-full [container-type:inline-size]',
    '(window:pointermove)': 'onWindowPointerMove($event)',
    '(window:pointerup)': 'onWindowPointerUp($event)',
    '(window:pointercancel)': 'onWindowPointerCancel()',
  },
})
export class UiWordMatchGame {
  readonly pairs = input.required<readonly WordPairItem[]>();
  readonly previouslyCompleted = input(false);
  readonly targetLanguage = input<string>('es');
  readonly speakingText = input<string | null>(null);

  readonly completed = output<void>();
  readonly speakRequested = output<string>();

  private readonly destroyRef = inject(DestroyRef);
  private readonly boardRef = viewChild<ElementRef<HTMLDivElement>>('boardEl');

  protected isItemSpeaking(text: string): boolean {
    const active = this.speakingText();
    return Boolean(active && text.replace(/\s+/g, ' ').trim() === active);
  }

  protected readonly roundSeed = signal(1);
  protected readonly selectedLeftId = signal<number | null>(null);
  protected readonly matchedIds = linkedSignal<readonly WordPairItem[], ReadonlySet<number>>({
    source: this.pairs,
    computation: (pairs) => new Set(this.previouslyCompleted() ? pairs.map((pair) => pair.id) : []),
  });
  protected readonly wrongPair = signal<{ left: number; right: number } | null>(null);

  // Drag-to-connect live arrow state
  protected readonly draggingLeftId = signal<number | null>(null);
  protected readonly dragCursor = signal<Point | null>(null);
  protected readonly hoveredRightId = signal<number | null>(null);
  private dragStartClient: Point | null = null;
  private dragActivated = false;

  // Measured port coordinates relative to the board container
  protected readonly boardSize = signal<{ width: number; height: number }>({ width: 0, height: 0 });
  protected readonly leftPorts = signal<Readonly<Record<number, Point>>>({});
  protected readonly rightPorts = signal<Readonly<Record<number, Point>>>({});

  private resizeObserver: ResizeObserver | null = null;

  constructor() {
    afterRenderEffect(() => {
      // Re-measure ports whenever pairs or shuffle seed change
      this.pairs();
      this.roundSeed();
      this.measurePorts();
      this.ensureResizeObserver();
    });

    this.destroyRef.onDestroy(() => {
      this.resizeObserver?.disconnect();
      this.resizeObserver = null;
    });
  }

  protected readonly rightItems = computed<readonly WordPairItem[]>(() => {
    const seed = this.roundSeed();
    const list = [...this.pairs()];
    for (let i = list.length - 1; i > 0; i--) {
      const j = (i * 7 + seed * 13 + list[i].target.length) % (i + 1);
      [list[i], list[j]] = [list[j], list[i]];
    }
    if (list.length > 1 && list.every((item, idx) => item.id === this.pairs()[idx]?.id)) {
      const first = list.shift()!;
      list.push(first);
    }
    return list;
  });

  protected readonly allMatched = computed(
    () => this.pairs().length > 0 && this.matchedIds().size >= this.pairs().length,
  );

  protected readonly arrows = computed<readonly ArrowConnector[]>(() => {
    const leftMap = this.leftPorts();
    const rightMap = this.rightPorts();
    const result: ArrowConnector[] = [];

    for (const id of this.matchedIds()) {
      const start = leftMap[id];
      const end = rightMap[id];
      if (start && end) {
        result.push({
          key: `matched-${id}`,
          path: buildBezierPath(start, end),
          kind: 'matched',
        });
      }
    }

    const wrong = this.wrongPair();
    if (wrong) {
      const start = leftMap[wrong.left];
      const end = rightMap[wrong.right];
      if (start && end) {
        result.push({
          key: `wrong-${wrong.left}-${wrong.right}`,
          path: buildBezierPath(start, end),
          kind: 'wrong',
        });
      }
    }

    const dragId = this.draggingLeftId();
    const cursor = this.dragCursor();
    if (dragId !== null && cursor) {
      const start = leftMap[dragId];
      if (start) {
        const hoverId = this.hoveredRightId();
        const end = hoverId !== null && rightMap[hoverId] ? rightMap[hoverId] : cursor;
        result.push({
          key: `draft-${dragId}`,
          path: buildBezierPath(start, end),
          kind: 'draft',
        });
      }
    }

    return result;
  });

  protected onSpeakItem(event: Event, targetText: string): void {
    event.stopPropagation();
    this.speakRequested.emit(targetText);
  }

  protected onLeftPointerDown(item: WordPairItem, event: PointerEvent): void {
    if (!event.isPrimary && event.pointerType === 'touch') return;
    if (this.matchedIds().has(item.id) || event.button !== 0) return;
    // Ignore pointer starts on the explicit speaker button
    if ((event.target as HTMLElement | null)?.closest('[data-speak-btn]')) {
      return;
    }

    this.measurePorts();
    this.wrongPair.set(null);
    this.dragStartClient = { x: event.clientX, y: event.clientY };
    this.dragActivated = false;
    this.draggingLeftId.set(item.id);
    this.hoveredRightId.set(null);
  }

  protected onWindowPointerMove(event: PointerEvent): void {
    const dragId = this.draggingLeftId();
    if (dragId === null || !this.dragStartClient) return;

    const dx = event.clientX - this.dragStartClient.x;
    const dy = event.clientY - this.dragStartClient.y;
    if (!this.dragActivated && Math.hypot(dx, dy) < 6) {
      return;
    }

    this.dragActivated = true;
    this.selectedLeftId.set(dragId);

    const board = this.boardRef()?.nativeElement;
    if (!board) return;
    const rect = board.getBoundingClientRect();
    this.dragCursor.set({
      x: event.clientX - rect.left,
      y: event.clientY - rect.top,
    });

    const targetRightId = this.findRightItemIdAtPoint(event.clientX, event.clientY);
    this.hoveredRightId.set(
      targetRightId !== null && !this.matchedIds().has(targetRightId) ? targetRightId : null,
    );
  }

  protected onWindowPointerUp(event: PointerEvent): void {
    const dragId = this.draggingLeftId();
    if (dragId === null) return;

    const wasDrag = this.dragActivated;
    const dropRightId = wasDrag
      ? this.findRightItemIdAtPoint(event.clientX, event.clientY)
      : null;

    this.clearDragState();

    if (!wasDrag && event.pointerType === 'touch') {
      this.toggleLeft(dragId);
    } else if (wasDrag && dropRightId !== null) {
      this.attemptMatch(dragId, dropRightId);
    }
  }

  protected onWindowPointerCancel(): void {
    this.clearDragState();
  }

  protected selectLeft(item: WordPairItem, event?: MouseEvent): void {
    if (event instanceof PointerEvent && event.pointerType === 'touch') return;
    this.toggleLeft(item.id);
  }

  private toggleLeft(id: number): void {
    if (this.matchedIds().has(id)) return;
    this.measurePorts();
    this.wrongPair.set(null);
    this.selectedLeftId.set(this.selectedLeftId() === id ? null : id);
  }

  protected selectRight(item: WordPairItem): void {
    if (this.matchedIds().has(item.id)) return;
    const leftId = this.selectedLeftId();
    if (leftId === null) return;
    this.attemptMatch(leftId, item.id);
  }

  protected reset(): void {
    this.matchedIds.set(new Set());
    this.selectedLeftId.set(null);
    this.wrongPair.set(null);
    this.clearDragState();
    this.roundSeed.update((s) => s + 1);
  }

  private attemptMatch(leftId: number, rightId: number): void {
    if (this.matchedIds().has(leftId) || this.matchedIds().has(rightId)) {
      return;
    }

    this.measurePorts();
    if (leftId === rightId) {
      this.wrongPair.set(null);
      this.selectedLeftId.set(null);
      const next = new Set([...this.matchedIds(), rightId]);
      this.matchedIds.set(next);
      if (next.size === this.pairs().length) {
        this.completed.emit();
      }
    } else {
      this.wrongPair.set({ left: leftId, right: rightId });
      this.selectedLeftId.set(leftId);
    }
  }

  private clearDragState(): void {
    this.draggingLeftId.set(null);
    this.dragCursor.set(null);
    this.hoveredRightId.set(null);
    this.dragStartClient = null;
    this.dragActivated = false;
  }

  private findRightItemIdAtPoint(clientX: number, clientY: number): number | null {
    if (typeof document === 'undefined') return null;
    const hit = document.elementFromPoint(clientX, clientY);
    const card = hit?.closest('[data-right-id]') as HTMLElement | null;
    if (!card) return null;
    const parsed = Number(card.dataset['rightId']);
    return Number.isFinite(parsed) ? parsed : null;
  }

  private ensureResizeObserver(): void {
    const board = this.boardRef()?.nativeElement;
    if (!board || this.resizeObserver || typeof ResizeObserver === 'undefined') return;
    this.resizeObserver = new ResizeObserver(() => this.measurePorts());
    this.resizeObserver.observe(board);
  }

  private measurePorts(): void {
    const board = this.boardRef()?.nativeElement;
    if (!board) return;
    const boardRect = board.getBoundingClientRect();
    if (boardRect.width === 0 && boardRect.height === 0) return;

    this.boardSize.set({ width: boardRect.width, height: boardRect.height });

    const nextLeft: Record<number, Point> = {};
    board.querySelectorAll<HTMLElement>('[data-left-port]').forEach((el) => {
      const id = Number(el.dataset['leftPort']);
      const rect = el.getBoundingClientRect();
      if (Number.isFinite(id)) {
        nextLeft[id] = {
          x: rect.left - boardRect.left + rect.width / 2,
          y: rect.top - boardRect.top + rect.height / 2,
        };
      }
    });

    const nextRight: Record<number, Point> = {};
    board.querySelectorAll<HTMLElement>('[data-right-port]').forEach((el) => {
      const id = Number(el.dataset['rightPort']);
      const rect = el.getBoundingClientRect();
      if (Number.isFinite(id)) {
        nextRight[id] = {
          x: rect.left - boardRect.left + rect.width / 2,
          y: rect.top - boardRect.top + rect.height / 2,
        };
      }
    });

    this.leftPorts.set(nextLeft);
    this.rightPorts.set(nextRight);
  }
}

function buildBezierPath(start: Point, end: Point): string {
  const dx = Math.abs(end.x - start.x) * 0.55;
  return `M ${start.x.toFixed(1)} ${start.y.toFixed(1)} C ${(start.x + dx).toFixed(1)} ${start.y.toFixed(1)}, ${(end.x - dx).toFixed(1)} ${end.y.toFixed(1)}, ${end.x.toFixed(1)} ${end.y.toFixed(1)}`;
}
