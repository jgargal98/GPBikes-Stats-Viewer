import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { selected } from '../shared/format';
import { IdealEntry, PickerSession, idealLabel, lapLabel } from './lap-list';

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
      @if (ideals().length > 0) {
        <optgroup label="Ideal laps">
          @for (i of ideals(); track i.ideal.id) {
            <option [value]="i.ideal.id" [selected]="i.ideal.id === value()">
              {{ idealLabel(i.ideal) }}
            </option>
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
  /** Each bike's ideal laps, listed after the sessions. */
  readonly ideals = input<IdealEntry[]>([]);
  /** Id of the lap shown; undefined for none. */
  readonly value = input<string | undefined>();
  /** Offers "No comparison", picked as 'none'. */
  readonly allowNone = input(false);
  readonly picked = output<string>();

  protected readonly lapLabel = lapLabel;
  protected readonly idealLabel = idealLabel;
  protected readonly selected = selected;
}
