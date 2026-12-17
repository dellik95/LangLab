import { ChatIntent } from './chat-messages';

it('retries the same intent until confirmation and scopes the key to one conversation', () => {
  const intent = new ChatIntent();
  const first = intent.begin('A', 'Hola');
  expect(intent.begin('A', 'Hola')).toEqual(first);
  const next = intent.begin('B', 'Hola');
  expect(next.clientMessageId).not.toBe(first.clientMessageId);
  intent.clear();
  expect(intent.begin('B', 'Hola').clientMessageId).not.toBe(next.clientMessageId);
});
