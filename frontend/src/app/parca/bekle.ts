import { Component, input, output } from '@angular/core';

/** Yükleniyor ve hata durumları için ortak parça. */
@Component({
  selector: 'app-bekle',
  template: `
    @if (hata()) {
      <div class="kutu sorun" role="alert"><p>{{ hata() }}</p><button type="button" class="bag" (click)="yenile.emit()">Yeniden dene</button></div>
    } @else { <p class="soluk" role="status">Yükleniyor…</p> }`,
  styles: `:host { display: block; padding: 1.5rem 0; min-height: 40vh; }`,
})
export class Bekle {
  readonly hata = input<string | null>(null);
  readonly yenile = output<void>();
}
