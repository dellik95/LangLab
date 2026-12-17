import { computed, DestroyRef, effect, inject, signal, untracked, type Signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { EMPTY, of, Subscription, switchMap } from 'rxjs';
import type {
  AiConversationSummaryDto, AiMessageDto, CreateAiConversationRequest,
} from '../../../core/ai/ai.models';
import { TutorApi } from '../../../core/ai/tutor-api.service';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { aiErrors } from '../ai-error';
import { aiContext } from '../ai-tool';
import { ChatIntent, chatMessages } from '../chat-messages';
import { TutorTransport } from './tutor-transport';

export class TutorDialog {
  private readonly api = inject(TutorApi);
  private readonly transport = inject(TutorTransport);
  private readonly usage = inject(AiUsageApi);
  private readonly intent = new ChatIntent();
  private operation?: Subscription;
  private initial?: Subscription;
  private generation = 0;
  readonly conversations = signal<readonly AiConversationSummaryDto[]>([]);
  readonly active = signal<AiConversationSummaryDto | null>(null);
  readonly messages = signal<readonly AiMessageDto[]>([]);
  readonly loadingList = signal(false);
  readonly loading = signal(false);
  readonly sending = signal(false);
  readonly partial = signal('');
  readonly draft = signal('');
  readonly errors = aiErrors(() => this.context.key());
  private readonly quotaSource = rxResource({
    params: () => this.allowed() ? this.context.key() : undefined,
    stream: () => this.usage.getQuota('tutor'),
  });
  readonly quota = computed(() => this.quotaSource.hasValue() ? this.quotaSource.value() : null);

  constructor(
    private readonly context: ReturnType<typeof aiContext>,
    private readonly allowed: Signal<boolean>,
    private readonly settings: () => CreateAiConversationRequest,
  ) {
    effect(() => {
      const owner = context.key();
      const enabled = allowed();
      untracked(() => {
        this.reset(null);
        this.conversations.set([]);
        if (!enabled || !owner.language) return;
        this.loadingList.set(true);
        const current = this.ticket();
        this.initial = this.api.listConversations().subscribe({
          next: rows => {
            if (!current()) return;
            this.loadingList.set(false);
            const list = rows.filter(row => row.targetLanguage === owner.language);
            this.conversations.set(list);
            if (list.length) this.select(list[0]);
          },
          error: error => this.fail(current, error),
        });
      });
    });
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  private ticket() {
    const valid = this.context.capture();
    const generation = this.generation;
    return () => generation === this.generation && valid() && this.allowed();
  }

  stop() {
    this.generation++;
    this.operation?.unsubscribe();
    this.initial?.unsubscribe();
    this.loadingList.set(false);
    this.loading.set(false);
    this.sending.set(false);
    this.partial.set('');
  }

  private reset(conversation: AiConversationSummaryDto | null) {
    this.stop();
    this.errors.clear();
    this.active.set(conversation);
    this.messages.set([]);
    this.intent.clear();
    this.draft.set('');
  }

  private fail(current: () => boolean, error: unknown) {
    if (!current()) return;
    this.stop();
    this.errors.show(error);
  }

  private activate(conversation: AiConversationSummaryDto) {
    this.active.set(conversation);
    this.conversations.update(rows => [conversation, ...rows.filter(row => row.id !== conversation.id)]);
  }

  create() {
    if (!this.allowed() || this.loading()) return;
    this.reset(null);
    const current = this.ticket();
    this.loading.set(true);
    this.operation = this.api.createConversation(this.settings()).subscribe({
      next: row => {
        if (!current()) return;
        this.activate(row);
        this.loading.set(false);
      },
      error: error => this.fail(current, error),
    });
  }

  select(row: AiConversationSummaryDto) {
    this.reset(row);
    const current = this.ticket();
    this.loading.set(true);
    this.operation = this.api.getConversationMessages(row.id).subscribe({
      next: detail => {
        if (!current()) return;
        this.loading.set(false);
        if (detail.conversation.id !== row.id) return;
        this.active.set(detail.conversation);
        this.messages.set(chatMessages(row.id, detail.messages));
      },
      error: error => this.fail(current, error),
    });
  }

  remove(id: string) {
    this.conversations.update(rows => rows.filter(row => row.id !== id));
    if (this.active()?.id !== id) return;
    const first = this.conversations()[0];
    if (first) this.select(first);
    else this.reset(null);
  }

  send(retry?: AiMessageDto) {
    if (!this.allowed() || this.sending() || this.loading()) return;
    const content = retry?.content ?? this.draft().trim();
    if (!content || (retry && retry.conversationId !== this.active()?.id)) return;
    this.stop();
    this.errors.clear();
    const current = this.ticket();
    const previous = this.active();
    this.sending.set(true);
    const conversation = previous ? of(previous) : this.api.createConversation(this.settings());
    this.operation = conversation.pipe(switchMap(row => {
      if (!current()) return EMPTY;
      this.activate(row);
      return this.transport.send(row.id, this.intent.begin(row.id, content, retry), current);
    })).subscribe({
      next: result => {
        if (!current()) return;
        if (typeof result === 'string') {
          this.partial.set(result);
          return;
        }
        const id = this.active()?.id;
        if (id !== result.conversation.id || result.userMessage.conversationId !== id ||
            result.assistantMessage.conversationId !== id) {
          this.fail(current, new Error('Unexpected conversation'));
          return;
        }
        this.activate(result.conversation);
        this.messages.update(rows => chatMessages(id, [...rows, result.userMessage, result.assistantMessage]));
        if (!retry && this.draft().trim() === content) this.draft.set('');
        this.intent.clear();
        this.partial.set('');
        this.sending.set(false);
        this.quotaSource.reload();
      },
      error: error => this.fail(current, error),
    });
  }
}
