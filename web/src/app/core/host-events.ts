import { Injectable, NgZone, inject } from '@angular/core';
import { Observable, Subject } from 'rxjs';

/** Messages the desktop window posts to the interface. */
export interface HostMessage {
  type: 'sessions-changed';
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

  readonly sessionsChanged: Observable<HostMessage> = this.messages.asObservable();

  constructor() {
    const zone = inject(NgZone);
    const bridge = (window as { chrome?: { webview?: WebViewBridge } }).chrome?.webview;
    bridge?.addEventListener('message', (event) => zone.run(() => this.messages.next(event.data)));
  }
}
