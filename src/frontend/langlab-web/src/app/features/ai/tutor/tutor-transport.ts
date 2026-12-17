import { inject, Service } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { Observable } from 'rxjs';
import type { SendTutorMessageRequest, SendTutorMessageResponse } from '../../../core/ai/ai.models';
import { TutorApi } from '../../../core/ai/tutor-api.service';
import { ApiErrorKind } from '../../../core/api/api-error.model';
import { API_ROUTES } from '../../../core/constants/api-routes';
import { SessionStore } from '../../../core/session/session.store';

export type TutorChunk =
  | { type: 'delta'; delta: string }
  | { type: 'completed'; response: SendTutorMessageResponse }
  | { type: 'error'; errorCode?: string; errorMessage?: string; traceId?: string };

export interface TutorConnection {
  start(): Promise<void>;
  stop(): Promise<void>;
  stream(method: string, id: string, text: string, key: string): signalR.IStreamResult<TutorChunk>;
}

@Service()
export class TutorTransport {
  private readonly session = inject(SessionStore);
  private readonly api = inject(TutorApi);

  protected connect(): TutorConnection | null {
    if (!this.session.accessToken() || typeof window === 'undefined') return null;
    return new signalR.HubConnectionBuilder()
      .withUrl(API_ROUTES.aiHub, { accessTokenFactory: () => this.session.accessToken() ?? '' })
      .configureLogging(signalR.LogLevel.Warning)
      .build();
  }

  send(id: string, request: SendTutorMessageRequest, current: () => boolean) {
    return new Observable<string | SendTutorMessageResponse>(subscriber => {
      let connection: TutorConnection | null = null;
      let stream: signalR.ISubscription<TutorChunk> | undefined;
      let partial = '';
      let fallbackStarted = false;
      const active = () => !subscriber.closed && current();
      const close = () => {
        const previous = connection;
        connection = null;
        const handle = stream;
        stream = undefined;
        handle?.dispose();
        if (previous) void previous.stop().catch(() => undefined);
      };
      const fallback = () => {
        if (fallbackStarted || !active()) return;
        fallbackStarted = true;
        close();
        subscriber.next('');
        this.api.sendTutorMessage(id, request).subscribe(subscriber);
      };
      const start = async () => {
        connection = this.connect();
        if (!connection) return fallback();
        await connection.start();
        if (!active() || !connection) return;
        stream = connection.stream('StreamReply', id, request.content, request.clientMessageId).subscribe({
          next: chunk => {
            if (fallbackStarted || !active()) return;
            if (chunk.type === 'delta') {
              partial += chunk.delta;
              subscriber.next(partial);
            } else if (chunk.type === 'completed') {
              subscriber.next(chunk.response);
              subscriber.complete();
            } else {
              subscriber.error({
                kind: ApiErrorKind.Server, status: 0, fieldErrors: {}, code: chunk.errorCode,
                detail: chunk.errorMessage ?? '', traceId: chunk.traceId ?? null,
              });
            }
          },
          error: fallback,
          complete: fallback,
        });
        if (!active() || fallbackStarted) close();
      };
      void start().catch(fallback);
      return close;
    });
  }
}
