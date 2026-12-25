import { Component, computed, inject, input, model, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { ilkCumle, tarih } from '../cekirdek/bicim';
import { Kart, turAdi } from '../cekirdek/turler';

/** Kaydet / kaydı geri al düğmesi. */
@Component({
  selector: 'app-kaydet',
  template: `
    <button type="button" [attr.aria-pressed]="kayitli()" [disabled]="surer()" (click)="degistir()">
      <svg viewBox="0 0 16 20" aria-hidden="true"><path d="M1.5 1.5h13v16.2L8 13.2l-6.5 4.5z"/></svg>
      {{ kayitli() ? 'Kaydedildi' : 'Kaydet' }}<span class="gizli">: {{ baslik() }}</span>
    </button>`,
  styles: `
    button { display: inline-flex; align-items: center; gap: .45rem; min-height: 2.5rem; padding: .3rem 0; font: 560 .9rem var(--arayuz); color: var(--alan); background: none; border: 0; cursor: pointer; }
    button:hover { text-decoration: underline; text-underline-offset: .2em; }
    svg { width: .85rem; fill: none; stroke: currentColor; stroke-width: 1.8; }
    [aria-pressed=true] svg { fill: currentColor; }`,
})
export class Kaydet {
  readonly id = input.required<string>();
  readonly baslik = input.required<string>();
  readonly kayitli = model.required<boolean>();
  private api = inject(Api);
  private b = inject(Bildiri);
  protected surer = signal(false);

  protected async degistir() {
    const yeni = !this.kayitli();
    this.surer.set(true);
    this.kayitli.set(yeni);
    try {
      await (yeni ? this.api.yaz(`/kayitlar/${this.id()}`) : this.api.sil(`/kayitlar/${this.id()}`));
      this.b.goster(yeni ? 'Kaydettiklerim listesine eklendi.' : 'Kayıt kaldırıldı.');
    } catch (h) { this.kayitli.set(!yeni); this.b.hata(h); }
    this.surer.set(false);
  }
}

@Component({
  selector: 'app-kart',
  imports: [RouterLink, Kaydet],
  template: `
    <article [class.gorselli]="k().gorsel">
      <div class="govde">
        <p class="kunye"><b [class.yz]="k().yapayZeka">{{ tur() }}</b><span>{{ k().kaynak }}</span>@if (k().yayinTarihi) { <time [attr.datetime]="k().yayinTarihi">{{ tarih(k().yayinTarihi) }}</time> }</p>
        <h3><a [routerLink]="['/icerik', k().id]">{{ k().baslik }}</a></h3>
        <p class="ozet">{{ cumle() }}</p>
        <app-kaydet [id]="k().id" [baslik]="k().baslik" [kayitli]="k().kayitli" (kayitliChange)="kayit.emit($event)" />
      </div>
      @if (k().gorsel) { <a class="resim" [routerLink]="['/icerik', k().id]" tabindex="-1" aria-hidden="true"><img [src]="'/api/gorsel/' + k().id" alt="" loading="lazy" width="240" height="150"></a> }
    </article>`,
  styles: `
    :host { display: block; }
    article { display: grid; gap: 0 1.25rem; padding: 1.15rem 0 .55rem; }
    .gorselli { grid-template-columns: minmax(0, 1fr) 6.5rem; }
    .kunye { display: flex; flex-wrap: wrap; gap: 0 .9rem; font-size: .875rem; color: var(--soluk); }
    b { font-weight: 660; color: var(--alan); }
    b.yz { color: var(--yz); }
    h3 { margin: .3rem 0 .35rem; font-size: 1.22rem; line-height: 1.22; }
    h3 a { color: var(--murekkep); text-decoration: none; }
    h3 a:hover { text-decoration: underline; }
    .ozet { max-width: 40rem; font-family: var(--okuma); font-size: 1.04rem; line-height: 1.5; color: #2c3747; display: -webkit-box; -webkit-line-clamp: 4; -webkit-box-orient: vertical; overflow: hidden; overflow-wrap: anywhere; }
    img { display: block; width: 100%; height: auto; aspect-ratio: 8 / 5; object-fit: cover; background: var(--golge); }
    .resim { margin-top: .3rem; }
    @media (min-width: 44rem) { .gorselli { grid-template-columns: minmax(0, 1fr) 12rem; } h3 { font-size: 1.3rem; } }`,
})
export class KartParcasi {
  readonly k = input.required<Kart>();
  readonly kayit = output<boolean>();
  protected tarih = tarih;
  protected tur = computed(() => turAdi(this.k().tur));
  protected cumle = computed(() => ilkCumle(this.k().ozet));
}
