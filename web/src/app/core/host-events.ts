import { Injectable, NgZone, inject } from '@angular/core';
import { Observable, Subject, filter } from 'rxjs';

/** Messages the desktop window posts to the interface. */
export interface HostMessage {
  type: 'sessions-changed' | 'records-changed';
}

/** The part of WebView2's window.chrome.webview the interface uses. */
interface WebViewBridge {
  addEventListener(type: 'message', listener: (event: MessageEvent<HostMessage>) => void): void;
}

/**
 * Messages from the desktop window, such as a new session written to the folder.
 * Outside the app (a plain browser, tests) there are none.
 */
@Injectable({ providedIn: 'root' })
export class HostEvents {
  private readonly messages = new Subject<HostMessage>();

  /** A session was recorded, changed or deleted in the sessions folder. */
  readonly sessionsChanged: Observable<HostMessage> = this.ofType('sessions-changed');

  /** The game wrote records.ini: a new personal best. */
  readonly recordsChanged: Observable<HostMessage> = this.ofType('records-changed');

  constructor() {
    const zone = inject(NgZone);
    const bridge = (window as { chrome?: { webview?: WebViewBridge } }).chrome?.webview;
    bridge?.addEventListener('message', (event) => zone.run(() => this.messages.next(event.data)));
  }

  private ofType(type: HostMessage['type']): Observable<HostMessage> {
    return this.messages.pipe(filter((m) => m.type === type));
  }
}
