import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Suzgecler, TURLER } from '../cekirdek/turler';

export type Sorgu = Record<string, string | undefined>;
export const SUZGEC_ALANLARI = ['tur', 'kaynak', 'ulke', 'etiket', 'baslangic', 'bitis'] as const;

/** Tür süzgeci ile kaynak, tarih, ülke ve etiket süzgeçleri. Durum adres çubuğunda tutulur; süzülmüş liste paylaşılabilir. */
@Component({
  selector: 'app-suzgec',
  imports: [FormsModule],
  template: `
    <div class="turler" role="group" aria-label="İçerik türü">
      <button type="button" [attr.aria-pressed]="!sorgu()['tur']" (click)="yaz({ tur: undefined })">Tümü</button>
      @for (t of turler; track t.kod) { <button type="button" [attr.aria-pressed]="secili(t.kod)" (click)="turDegistir(t.kod)">{{ t.ad }}</button> }
      <button type="button" class="ayrinti" [attr.aria-expanded]="acik()" aria-controls="suzgec-ayrinti" (click)="acik.set(!acik())">{{ digerSayisi() ? 'Süzgeçler (' + digerSayisi() + ')' : 'Süzgeçler' }}</button>
    </div>
    @if (acik()) {
      <div id="suzgec-ayrinti" class="panel">
        <label>Kaynak<select [ngModel]="sorgu()['kaynak'] ?? ''" (ngModelChange)="yaz({ kaynak: $event || undefined })"><option value="">Tümü</option>@for (k of secenek()?.kaynaklar; track k.id) { <option [value]="k.id">{{ k.ad }}</option> }</select></label>
        <label>Ülke<select [ngModel]="sorgu()['ulke'] ?? ''" (ngModelChange)="yaz({ ulke: $event || undefined })"><option value="">Tümü</option>@for (u of secenek()?.ulkeler; track u) { <option [value]="u">{{ u }}</option> }</select></label>
        <label>Etiket<select [ngModel]="sorgu()['etiket'] ?? ''" (ngModelChange)="yaz({ etiket: $event || undefined })"><option value="">Tümü</option>@for (e of etiketler(); track e) { <option [value]="e">{{ e }}</option> }</select></label>
        <label>Başlangıç<input type="date" [ngModel]="sorgu()['baslangic'] ?? ''" (ngModelChange)="yaz({ baslangic: $event || undefined })"></label>
        <label>Bitiş<input type="date" [ngModel]="sorgu()['bitis'] ?? ''" (ngModelChange)="yaz({ bitis: $event || undefined })"></label>
        @if (digerSayisi()) { <button type="button" class="dugme ikincil" (click)="temizle()">Süzgeçleri temizle</button> }
      </div>
    }`,
  styles: `
    .turler { display: flex; gap: .4rem; overflow-x: auto; padding: .25rem; margin: 0 -.25rem; scrollbar-width: none; }
    @media (min-width: 44rem) { .turler { flex-wrap: wrap; } }
    .turler button { flex: none; min-height: 2.5rem; padding: .35rem .85rem; font: 560 .94rem var(--arayuz); color: var(--murekkep); background: #fff; border: 1px solid var(--kontrol); border-radius: 3px; cursor: pointer; }
    .turler button:hover { background: var(--golge); }
    .turler [aria-pressed=true] { color: #fff; background: var(--murekkep); border-color: var(--murekkep); }
    .turler .ayrinti { border-color: transparent; color: var(--alan); text-decoration: underline; text-underline-offset: .2em; }
    .panel { display: grid; grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr)); align-items: end; gap: .9rem; margin-top: .75rem; padding: 1rem; background: var(--golge); }
    label { display: grid; gap: .3rem; font-size: .9rem; font-weight: 620; }
    label select, label input { font-weight: 400; font-size: 1rem; }`,
})
export class Suzgec {
  readonly sorgu = input.required<Sorgu>();
  readonly brans = input<string>();
  private api = inject(Api);
  private yonlendirici = inject(Router);
  protected turler = TURLER;
  protected secenek = signal<Suzgecler | null>(null);
  protected acik = signal(false);
  protected digerSayisi = computed(() => SUZGEC_ALANLARI.filter(a => a !== 'tur' && this.sorgu()[a]).length);
  /** Etiket sayfasından gelen seçim ilk 60 etiket arasında olmayabilir. */
  protected etiketler = computed(() => [...new Set([...(this.sorgu()['etiket'] ? [this.sorgu()['etiket']!] : []), ...(this.secenek()?.etiketler ?? [])])]);

  constructor() {
    effect(() => {
      const b = this.brans();
      if (this.acik()) this.api.al<Suzgecler>('/suzgecler', { brans: b }).then(s => this.secenek.set(s), () => {});
    });
  }
  ngOnInit() { this.acik.set(this.digerSayisi() > 0); }

  private secimler() { return (this.sorgu()['tur'] ?? '').split(',').filter(Boolean); }
  protected secili(t: string) { return this.secimler().includes(t); }
  protected turDegistir(t: string) {
    const s = this.secimler();
    this.yaz({ tur: (s.includes(t) ? s.filter(x => x !== t) : [...s, t]).join(',') || undefined });
  }
  protected temizle() { this.yaz({ kaynak: undefined, ulke: undefined, etiket: undefined, baslangic: undefined, bitis: undefined }); }
  protected yaz(d: Sorgu) { this.yonlendirici.navigate([], { queryParams: d, queryParamsHandling: 'merge', replaceUrl: true }); }
}
