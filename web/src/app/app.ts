import { Component } from '@angular/core';
import { SessionList } from './sessions/session-list';

@Component({
  selector: 'app-root',
  imports: [SessionList],
  template: `
    <header>
      <h1>GPBikes Stats</h1>
    </header>
    <main>
      <app-session-list />
    </main>
  `,
  styles: `
    header {
      padding: 16px 24px;
      border-bottom: 1px solid var(--line);
    }
    h1 {
      margin: 0;
      font-size: 18px;
      font-weight: 600;
    }
    main {
      padding: 16px 24px;
    }
  `,
})
export class App {}
