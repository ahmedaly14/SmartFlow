import { Component, computed, input } from '@angular/core';

/** Fill level against the reorder point: the bar is full at 3x the minimum. */
@Component({
  selector: 'app-stock-bar',
  template: `<span class="bar" [attr.data-level]="level()"><i [style.inline-size.%]="pct()"></i></span><b>{{ available() }}</b>`,
  styles: [`
    :host { display: inline-flex; align-items: center; gap: 10px; min-inline-size: 150px; }
    .bar { flex: 1; block-size: 8px; border-radius: 4px; background: #dfe6e6; overflow: hidden; }
    i { display: block; block-size: 100%; border-radius: 4px; background: #2f8f83; }
    [data-level='low'] i { background: #e0a21b; } [data-level='out'] i { background: #c0392b; }
    b { min-inline-size: 28px; font-weight: 600; text-align: end; font-variant-numeric: tabular-nums; }`],
})
export class StockBar {
  readonly available = input.required<number>();
  readonly minimum = input.required<number>();
  readonly level = computed(() => (this.available() <= 0 ? 'out' : this.available() <= this.minimum() ? 'low' : 'ok'));
  readonly pct = computed(() => Math.max(4, Math.min(100, (this.available() / Math.max(1, this.minimum() * 3)) * 100)));
}
