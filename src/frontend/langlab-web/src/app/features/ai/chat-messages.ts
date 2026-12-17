import { newActionId } from '../../core/api/action-id';
import type { AiMessageDto } from '../../core/ai/ai.models';

export function chatMessages(conversationId: string, messages: readonly AiMessageDto[]) {
  const unique = new Map<string, AiMessageDto>();
  for (const message of messages) {
    if (message.conversationId === conversationId) unique.set(message.id, message);
  }
  return [...unique.values()].sort((a, b) => a.sequence - b.sequence);
}

export class ChatIntent {
  private pending?: { conversationId: string; content: string; clientMessageId: string };

  begin(conversationId: string, content: string, retry?: AiMessageDto) {
    const previous = this.pending;
    const same = previous?.conversationId === conversationId && previous.content === content;
    const clientMessageId = retry?.clientMessageId || (same ? previous.clientMessageId : newActionId());
    this.pending = { conversationId, content, clientMessageId };
    return { clientMessageId, content };
  }

  clear() {
    this.pending = undefined;
  }
}
