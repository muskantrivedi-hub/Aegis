import { Component, computed, input } from '@angular/core';

/** Lightweight SVG line chart with optional warning/critical threshold guides. No dependencies. */
@Component({
  selector: 'aegis-sparkline',
  standalone: true,
  template: `
    <svg [attr.viewBox]="'0 0 ' + width() + ' ' + height()" preserveAspectRatio="none" class="spark" role="img"
      [attr.aria-label]="label()">
      @if (warnY() !== null) {
        <line x1="0" [attr.x2]="width()" [attr.y1]="warnY()" [attr.y2]="warnY()" class="guide warn" />
      }
      @if (critY() !== null) {
        <line x1="0" [attr.x2]="width()" [attr.y1]="critY()" [attr.y2]="critY()" class="guide crit" />
      }
      @if (points()) {
        <polyline [attr.points]="points()" class="line" [style.stroke]="color()" />
      }
    </svg>
  `
})
export class Sparkline {
  readonly values = input<number[]>([]);
  readonly max = input<number | null>(null);
  readonly warn = input<number | null>(null);
  readonly crit = input<number | null>(null);
  readonly color = input('#3f6f99');
  readonly label = input('trend');
  readonly width = input(240);
  readonly height = input(48);

  private readonly top = computed(() => {
    const explicit = this.max();
    if (explicit !== null) return explicit;
    const highest = Math.max(1, ...this.values(), this.crit() ?? 0);
    return highest * 1.1;
  });

  private y(v: number): number {
    const h = this.height() - 4;
    return 2 + h - (Math.min(v, this.top()) / this.top()) * h;
  }

  readonly points = computed(() => {
    const v = this.values();
    if (v.length === 0) return '';
    if (v.length === 1) return `0,${this.y(v[0])} ${this.width()},${this.y(v[0])}`;
    const step = this.width() / (v.length - 1);
    return v.map((value, i) => `${(i * step).toFixed(1)},${this.y(value).toFixed(1)}`).join(' ');
  });

  readonly warnY = computed(() => (this.warn() === null ? null : this.y(this.warn()!)));
  readonly critY = computed(() => (this.crit() === null ? null : this.y(this.crit()!)));
}

/** Horizontal bar list for categorical counts. */
@Component({
  selector: 'aegis-bar-list',
  standalone: true,
  template: `
    @for (item of items(); track item.label) {
      <div class="bar-row">
        <span class="bar-label" [title]="item.label">{{ item.label }}</span>
        <span class="bar-track"><span class="bar-fill" [class]="'bar-fill tone-' + tone(item.label)"
            [style.width.%]="pct(item.count)"></span></span>
        <span class="bar-value">{{ item.count }}</span>
      </div>
    } @empty {
      <p class="muted small">No data yet.</p>
    }
  `
})
export class BarList {
  readonly items = input<{ label: string; count: number }[]>([]);
  private readonly maxCount = computed(() => Math.max(1, ...this.items().map(i => i.count)));

  pct(count: number): number {
    return (count / this.maxCount()) * 100;
  }

  tone(label: string): string {
    return label.toLowerCase().replace(/[^a-z0-9]+/g, '-');
  }
}

/** Vertical column chart (one or two series). */
@Component({
  selector: 'aegis-columns',
  standalone: true,
  template: `
    <div class="columns" [style.height.px]="height()">
      @for (c of data(); track $index) {
        <div class="column" [title]="c.label + ': ' + c.value + (c.value2 !== undefined ? ' / ' + c.value2 : '')">
          <div class="column-bars">
            <span class="col a" [style.height.%]="pct(c.value)"></span>
            @if (c.value2 !== undefined) {
              <span class="col b" [style.height.%]="pct(c.value2)"></span>
            }
          </div>
          @if (showLabels()) {
            <small>{{ c.label }}</small>
          }
        </div>
      }
    </div>
  `
})
export class Columns {
  readonly data = input<{ label: string; value: number; value2?: number }[]>([]);
  readonly height = input(120);
  readonly showLabels = input(true);
  private readonly maxValue = computed(() =>
    Math.max(1, ...this.data().map(d => Math.max(d.value, d.value2 ?? 0))));

  pct(v: number): number {
    return v === 0 ? 0 : Math.max(3, (v / this.maxValue()) * 100);
  }
}
