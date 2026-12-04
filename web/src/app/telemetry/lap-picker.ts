import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { selected } from '../shared/format';
import { PickerSession, lapLabel } from './lap-list';

/** A lap select grouped by session, with each run's conditions and setup as a heading. */
@Component({
  selector: 'app-lap-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <select [attr.aria-label]="label()" (change)="picked.emit(selected($event))">
      @if (allowNone()) {
        <option value="none" [selected]="value() === undefined">No comparison</option>
      }
      @for (session of sessions(); track session.label) {
        <optgroup [label]="session.label">
          @for (run of session.runs; track run.label) {
            <option disabled>{{ run.label }}</option>
            @for (e of run.laps; track e.lap.id) {
              <option [value]="e.lap.id" [selected]="e.lap.id === value()">
                {{ lapLabel(e.lap) }}
              </option>
            }
          }
        </optgroup>
      }
    </select>
  `,
  styles: `
    select {
      width: 100%;
      font: inherit;
      font-size: 0.9375rem;
      color: var(--text);
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: 6px;
      padding: 6px 10px;
    }
  `,
})
export class LapPicker {
  readonly label = input.required<string>();
  readonly sessions = input.required<PickerSession[]>();
  /** Id of the lap shown; undefined for none. */
  readonly value = input<string | undefined>();
  /** Offers "No comparison", picked as 'none'. */
  readonly allowNone = input(false);
  readonly picked = output<string>();

  protected readonly lapLabel = lapLabel;
  protected readonly selected = selected;
}
