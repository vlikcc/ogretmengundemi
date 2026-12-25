import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { tarih } from '../cekirdek/bicim';
import { Brans, KisiselSunum, SunumOzeti } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';

const stil = `
  .sayfa { max-width: 56rem; } ul { margin: 1.5rem 0 0; padding: 0; list-style: none; } li { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .5rem 1.5rem; padding: .9rem 0; border-top: 1px solid var(--cizgi); }
  li h2 { font-size: 1.12rem; } li p { color: var(--soluk); font-size: .94rem; } .bos { margin-top: 1.5rem; }`;

@Component({
  selector: 'app-sunum-arsivi',
  imports: [RouterLink, Bekle],
  template: `
    <div class="sar sayfa">
      @if (v(); as v) {
        <p><a [routerLink]="['/brans', v.brans.kod]">{{ v.brans.ad }} gündemi</a></p><h1>Sunum arşivi</h1>
        <ul>@for (s of v.sunumlar; track s.id) { <li><div><h2>{{ s.tur === 'Gunluk' ? tarih(s.tarih) : tarih(s.tarih) + ' haftası' }}</h2><p>{{ s.tur === 'Gunluk' ? 'Günlük' : 'Haftalık' }} sunum, {{ s.icerik }} içerik, {{ s.sayfaSayisi }} sayfa</p></div><a class="dugme ikincil ufak" [href]="'/api/sunumlar/' + s.id + '/indir'" download>PDF indir<span class="gizli">: {{ tarih(s.tarih) }}</span></a></li> }</ul>
        @if (!v.sunumlar.length) { <div class="bos"><h2>Henüz sunum yok</h2><p>Bu branşta yeterli içerik birikince günlük ve haftalık sunumlar burada saklanır.</p></div> }
      } @else { <app-bekle [hata]="hata()" (yenile)="yukle(kod())" /> }
    </div>`,
  styles: stil,
})
export class SunumArsivi {
  readonly kod = input.required<string>();
  private api = inject(Api);
  protected tarih = tarih; protected hata = signal<string | null>(null);
  protected v = signal<{ brans: Brans; sunumlar: SunumOzeti[] } | null>(null);
  constructor() { effect(() => this.yukle(this.kod())); }
  protected yukle(kod: string) { this.hata.set(null); this.api.al<{ brans: Brans; sunumlar: SunumOzeti[] }>('/sunumlar/brans/' + kod).then(v => this.v.set(v), h => this.hata.set(h.message)); }
}

@Component({
  selector: 'app-sunumlarim',
  imports: [RouterLink, Bekle],
  template: `
    <div class="sar sayfa">
      <div class="ust-alt"><h1>Sunumlarım</h1><a class="dugme" routerLink="/sunumlarim/yeni">Yeni sunum</a></div>
      @if (!v()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
      @else if (!v()!.length) { <div class="bos"><h2>Henüz sunum hazırlamadınız</h2><p>Kaydettiğiniz içeriklerden 3 ile 15 arasında seçin, sıralayın; sunumunuz PDF olarak hazırlansın.</p></div> }
      @else { <ul aria-live="polite">@for (s of v(); track s.id) {
        <li><div><h2>{{ s.baslik }}</h2><p>{{ tarih(s.tarih) }}, {{ s.icerik }} içerik@if (s.durum === 'Hazir') {, {{ s.sayfaSayisi }} sayfa}</p></div>
          <div class="yan">@switch (s.durum) {
            @case ('Hazir') { <a class="dugme ikincil ufak" [href]="'/api/sunumlar/' + s.id + '/indir'" download>PDF indir<span class="gizli">: {{ s.baslik }}</span></a> }
            @case ('Hazirlaniyor') { <span class="soluk">Hazırlanıyor…</span> }
            @case ('Hata') { <span class="hata">Hazırlanamadı. Silip yeniden deneyin.</span> } }
            <button type="button" class="bag" (click)="sil(s)">Sil<span class="gizli">: {{ s.baslik }}</span></button></div></li> }</ul> }
    </div>`,
  styles: stil,
})
export class Sunumlarim {
  private api = inject(Api); private b = inject(Bildiri);
  protected tarih = tarih; protected v = signal<KisiselSunum[] | null>(null); protected hata = signal<string | null>(null);
  private sayac?: ReturnType<typeof setTimeout>; private bitti = false;
  constructor() { this.yukle(); inject(DestroyRef).onDestroy(() => { this.bitti = true; clearTimeout(this.sayac); }); }
  protected async yukle() {
    this.hata.set(null);
    try { this.v.set(await this.api.al<KisiselSunum[]>('/sunumlar')); } catch (h) { if (!this.v()) this.hata.set((h as Error).message); }
    clearTimeout(this.sayac);
    if (!this.bitti && this.v()?.some(s => s.durum === 'Hazirlaniyor')) this.sayac = setTimeout(() => this.yukle(), 2000);
  }
  protected async sil(s: KisiselSunum) {
    if (!confirm(`“${s.baslik}” sunumu kalıcı olarak silinsin mi?`)) return;
    try { await this.api.sil('/sunumlar/' + s.id); this.v.update(v => v!.filter(x => x.id !== s.id)); this.b.goster('Sunum silindi.'); } catch (h) { this.b.hata(h); }
  }
}
