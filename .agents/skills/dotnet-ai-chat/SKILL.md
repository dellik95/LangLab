---
name: dotnet-ai-chat
description: Implement or review Microsoft.Extensions.AI IChatClient adapters, prompts, streaming, structured output, local models and multimodal requests.
---

# Chat and model adapters

Start in src/backend/Modules/Ai. Read [LangLab guidance](../../../docs/dotnet-ai.md) and verify installed APIs before editing.

1. Trace IAiChatProvider through AgentRunner and Infrastructure registration. Compare requested capabilities against the actual deployment, including local OpenAI-compatible endpoints. Keep provider types inside Infrastructure.
2. Compose IChatClient via DI. Use GetResponseAsync for complete results or GetStreamingResponseAsync for interactive text. Forward cancellation through enumeration. Preserve non-text content and usage updates. Never replay after emitting text.
3. Separate instructions, user content and examples. Start with zero examples, add a small contrasting pair only when evaluation improves. Budget history with a matching tokenizer and reserve output space.
4. For exercises, request a typed result with GetResponseAsync<T> where supported. Validate language, unique choices and answer membership separately. Treat refusal, truncation and malformed output as distinct outcomes. Never persist an incomplete exercise.
5. For media, check MIME type, decoded size and model support before transmission. Avoid logging bytes and signed links. For Azure use managed identity where available.
6. Test with a fake client returning fragmented text, cancellation, refusal and valid JSON with an invalid answer. Check quota settlement once per logical run.

Run the affected build and tests. Report evidence and any unverified provider behavior.

## Technical references

Read the relevant guide before implementing or reviewing that part of the task.

- [Автентифікація Azure та вибір розгортання](references/azure-identity.md)
- [IChatClient і потокові відповіді](references/chat-pipeline.md)
- [Генерація ілюстрацій через .NET](references/image-generation.md)
- [Промпти, токени та структурована відповідь](references/prompts-and-schema.md)
