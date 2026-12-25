import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { gunlereAyir } from '../cekirdek/bicim';
import { Kart, TURLER } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';
import { KartParcasi } from '../parca/kart';

@Component({
  selector: 'app-kaydettiklerim',
  imports: [RouterLink, KartParcasi, Bekle],
  template: `
    <div class="sar sayfa">
      <div class="ust-alt"><h1>Kaydettiklerim</h1>@if ((hepsi()?.length ?? 0) >= 3) { <a class="dugme" routerLink="/sunumlarim/yeni">Sunum hazırla</a> }</div>
      @if (!hepsi()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
      @else if (!hepsi()!.length) { <div class="bos"><h2>Henüz bir şey kaydetmediniz</h2><p>Kartlardaki “Kaydet” düğmesine bastığınız içerikler burada toplanır. En az üç içerikle kendi sunumunuzu hazırlayabilirsiniz.</p></div> }
      @else {
        <div class="turler" role="group" aria-label="İçerik türü"><button type="button" [attr.aria-pressed]="!tur()" (click)="tur.set('')">Tümü ({{ hepsi()!.length }})</button>@for (t of turler(); track t.kod) { <button type="button" [attr.aria-pressed]="tur() === t.kod" (click)="tur.set(t.kod)">{{ t.ad }} ({{ t.n }})</button> }</div>
        @for (g of gunler(); track g.gun) { <section><h2>{{ g.ust }} <small>{{ g.alt }}</small></h2>@for (k of g.ogeler; track k.id) { <app-kart [k]="k" (kayit)="k.kayitli = $event" /> }</section> }
      }
    </div>`,
  styles: `
    .sayfa { max-width: 56rem; } .turler { display: flex; gap: .4rem; overflow-x: auto; padding: .25rem; margin: 1rem -.25rem 0; }
    .turler button { flex: none; min-height: 2.5rem; padding: .35rem .85rem; font: 560 .94rem var(--arayuz); color: var(--murekkep); background: #fff; border: 1px solid var(--kontrol); border-radius: 3px; cursor: pointer; } .turler [aria-pressed=true] { color: #fff; background: var(--murekkep); }
    section { margin-top: 1.75rem; border-top: 2px solid var(--murekkep); padding-top: .8rem; } section h2 { font-size: 1.15rem; } small { font-size: .9rem; font-weight: 400; color: var(--soluk); } app-kart + app-kart { border-top: 1px solid var(--cizgi); } .bos { margin-top: 1.5rem; }`,
})
export class Kaydettiklerim {
  private api = inject(Api);
  protected hepsi = signal<Kart[] | null>(null); protected hata = signal<string | null>(null); protected tur = signal('');
  protected turler = computed(() => TURLER.map(t => ({ ...t, n: this.hepsi()?.filter(k => k.tur === t.kod).length ?? 0 })).filter(t => t.n));
  protected gunler = computed(() => gunlereAyir((this.hepsi() ?? []).filter(k => !this.tur() || k.tur === this.tur()), k => k.kayitTarihi!));
  constructor() { this.yukle(); }
  protected yukle() { this.hata.set(null); this.api.al<Kart[]>('/kayitlar').then(k => this.hepsi.set(k), h => this.hata.set(h.message)); }
}
