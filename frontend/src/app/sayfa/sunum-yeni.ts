import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Kart, turAdi } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';

@Component({
  selector: 'app-sunum-yeni',
  imports: [FormsModule, RouterLink, Bekle],
  template: `
    <div class="sar sayfa"><h1>Yeni sunum</h1>
      @if (!kayitlar()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
      @else if (kayitlar()!.length < 3) { <div class="bos"><h2>Önce en az üç içerik kaydedin</h2><p>Sunum, kaydettiğiniz içeriklerden hazırlanır. Şu anda {{ kayitlar()!.length }} kaydınız var.</p><p><a [routerLink]="'/kaydettiklerim'">Kaydettiklerim</a></p></div> }
      @else {
        <form (ngSubmit)="olustur()">
          <div class="alan ad"><label for="baslik">Sunum başlığı</label><input id="baslik" name="baslik" maxlength="90" placeholder="Seçtiğim gündem" [(ngModel)]="baslik"></div>
          <div class="iki">
            <fieldset><legend>Kaydettiklerim</legend><p class="soluk kucuk">3 ile 15 arasında içerik seçin.</p>
              <ul>@for (k of kayitlar(); track k.id) { <li><label class="onay"><input type="checkbox" [checked]="secili().includes(k)" [disabled]="!secili().includes(k) && secili().length >= 15" (change)="degistir(k)"><span>{{ k.baslik }}<small>{{ turAdi(k.tur) }}, {{ k.kaynak }}</small></span></label></li> }</ul></fieldset>
            <section aria-labelledby="sira-b"><h2 id="sira-b">Sunumdaki sıra ({{ secili().length }})</h2>
              @if (!secili().length) { <p class="soluk">Soldan seçtikleriniz buraya eklenir.</p> }
              <ol>@for (k of secili(); track k.id; let n = $index) { <li><span>{{ k.baslik }}</span><span class="tus"><button type="button" [disabled]="n === 0" [attr.aria-label]="'Yukarı taşı: ' + k.baslik" (click)="tasi(n, -1)">↑</button><button type="button" [disabled]="n === secili().length - 1" [attr.aria-label]="'Aşağı taşı: ' + k.baslik" (click)="tasi(n, 1)">↓</button></span></li> }</ol>
              @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
              <button class="dugme" [disabled]="secili().length < 3 || surer()">{{ surer() ? 'Gönderiliyor…' : 'Sunumu hazırla' }}</button>
              @if (secili().length < 3) { <p class="soluk kucuk">En az {{ 3 - secili().length }} içerik daha seçin.</p> } @else { <p class="soluk kucuk">{{ sayfa() }} sayfa olacak. Hazırlanması bir dakikadan kısa sürer.</p> }
            </section>
          </div>
        </form>
      }
    </div>`,
  styles: `
    .ad { max-width: 34rem; margin-top: 1.25rem; } .iki { display: grid; gap: 2rem; } ul, ol { margin: .75rem 0 1.25rem; padding: 0; list-style: none; } li { border-top: 1px solid var(--cizgi); }
    ul label { padding: .75rem 0; cursor: pointer; line-height: 1.35; } small { display: block; margin-top: .15rem; color: var(--soluk); font-size: .875rem; }
    ol { counter-reset: s; } ol li { display: flex; gap: .75rem; align-items: flex-start; justify-content: space-between; padding: .65rem 0; line-height: 1.35; counter-increment: s; } ol li::before { content: counter(s); min-width: 1.4rem; font-weight: 700; color: var(--alan); } ol li > span:first-child { flex: 1; }
    .tus { display: flex; gap: .3rem; } .tus button { width: 2.5rem; height: 2.5rem; font-size: 1.1rem; color: var(--alan); background: #fff; border: 1px solid var(--kontrol); border-radius: 3px; cursor: pointer; } .tus button[disabled] { opacity: .4; }
    .kutu { margin-bottom: 1rem; } section .kucuk { margin-top: .5rem; } section h2 { font-size: 1.1rem; } .bos { margin-top: 1.5rem; } .bos p { margin-top: .5rem; }
    @media (min-width: 56rem) { .iki { grid-template-columns: 1fr 1fr; gap: 3rem; } section { position: sticky; top: 1rem; align-self: start; } }`,
})
export class SunumYeni {
  private api = inject(Api); private r = inject(Router);
  protected turAdi = turAdi; protected kayitlar = signal<Kart[] | null>(null); protected secili = signal<Kart[]>([]);
  protected baslik = signal(''); protected hata = signal<string | null>(null); protected surer = signal(false);
  protected sayfa = computed(() => 1 + this.secili().length * 2 + Math.ceil(this.secili().length / 12));
  constructor() { this.yukle(); }
  protected yukle() { this.hata.set(null); this.api.al<Kart[]>('/kayitlar').then(k => this.kayitlar.set(k), h => this.hata.set(h.message)); }
  protected degistir(k: Kart) { this.secili.update(s => s.includes(k) ? s.filter(x => x !== k) : [...s, k]); }
  protected tasi(n: number, yon: number) { this.secili.update(s => { const y = [...s]; [y[n], y[n + yon]] = [y[n + yon], y[n]]; return y; }); }
  protected async olustur() {
    this.surer.set(true); this.hata.set(null);
    try { await this.api.gonder('/sunumlar', { baslik: this.baslik(), icerikler: this.secili().map(k => k.id) }); await this.r.navigateByUrl('/sunumlarim'); }
    catch (h) { this.hata.set((h as Error).message); }
    this.surer.set(false);
  }
}
