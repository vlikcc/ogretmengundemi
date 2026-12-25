import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { sayi, zaman } from '../cekirdek/bicim';
import { turAdi } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';

interface Satir { id: string; baslik: string; ozgunBaslik: string; ozgunAdres: string; kaynak: string; tur: string; durum: string; durumNotu: string | null; onayNedeni: string | null; hassas: boolean; eklenmeTarihi: string; yayinaAlinma: string | null; ozet: string | null; elle: boolean; oneCikan: boolean; branslar: string[] }
export const DURUMLAR: Record<string, string> = { Kuyrukta: 'Kuyrukta', Isleniyor: 'İşleniyor', OnayBekliyor: 'Onay bekliyor', Yayinda: 'Yayında', Reddedildi: 'Elendi', Gizlendi: 'Gizlendi', Kaldirildi: 'Kaldırıldı' };

@Component({
  selector: 'app-icerikler',
  imports: [FormsModule, RouterLink, Bekle],
  template: `
    <div class="ust-alt"><h1>{{ onay() ? 'Onay kuyruğu' : 'İçerikler' }}</h1><a class="dugme" routerLink="/yonetim/icerikler/ekle">İçerik ekle</a></div>
    @if (onay()) { <p class="soluk">Hassas konular, onaylı listede olmayan yayıncılar ve elle eklenenler yayımlanmadan önce burada bekler.</p> }
    @else {
      <form class="suz" (ngSubmit)="git({ q: aranan() || null })"><label class="gizli" for="q">Başlıkta ara</label><input id="q" name="q" type="search" placeholder="Başlıkta ara" [(ngModel)]="aranan"><label class="gizli" for="d">Durum</label><select id="d" name="d" [ngModel]="durum() ?? ''" (ngModelChange)="git({ durum: $event || null })"><option value="">Tüm durumlar</option>@for (d of durumlar; track d[0]) { <option [value]="d[0]">{{ d[1] }}</option> }</select><button class="dugme ikincil">Ara</button></form>
    }
    @if (!liste()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
    @else {
      <p class="soluk kucuk sayac">{{ sayi(toplam()) }} içerik</p>
      <ul>@for (i of liste(); track i.id) {
        <li><div class="g"><p class="kucuk soluk">{{ DURUMLAR[i.durum] }}, {{ turAdi(i.tur) }}, {{ i.kaynak }}, {{ zaman(i.yayinaAlinma ?? i.eklenmeTarihi) }}@if (i.oneCikan) {, öne çıkarıldı}</p>
          <h2><a [routerLink]="['/yonetim/icerikler', i.id]">{{ i.baslik }}</a></h2>
          @if (onay() && i.ozet) { <p class="ozet">{{ i.ozet }}</p> }
          @if (i.onayNedeni || i.durumNotu) { <p class="neden" [class.hassas]="i.hassas">{{ i.onayNedeni ?? i.durumNotu }}</p> }
          @if (i.branslar.length) { <p class="kucuk soluk">{{ i.branslar.join(', ') }}</p> }</div>
          <div class="yan">@switch (i.durum) {
            @case ('OnayBekliyor') { <button type="button" class="dugme ufak" (click)="islem(i, 'yayimla')">Yayımla</button><button type="button" class="dugme ikincil ufak" (click)="islem(i, 'reddet')">Reddet</button> }
            @case ('Gizlendi') { <button type="button" class="dugme ufak" (click)="islem(i, 'yayimla')">Yeniden yayımla</button><button type="button" class="dugme ikincil ufak" (click)="islem(i, 'kaldir')">Kaldır</button> }
            @case ('Yayinda') { <button type="button" class="dugme ikincil ufak" (click)="oneCikar(i)">{{ i.oneCikan ? 'Öne çıkarmayı kaldır' : 'Öne çıkar' }}</button><button type="button" class="dugme tehlike ufak" (click)="islem(i, 'kaldir')">Kaldır</button> }
            @case ('Kaldirildi') { <button type="button" class="dugme ikincil ufak" (click)="islem(i, 'yayimla')">Geri al</button> }
            @case ('Reddedildi') { <button type="button" class="dugme ikincil ufak" (click)="islem(i, 'yeniden-isle')">Yeniden işle</button> } }</div></li> }</ul>
      @if (!liste()!.length) { <div class="bos"><h2>{{ onay() ? 'Onay bekleyen içerik yok' : 'Bu ölçütlere uyan içerik yok' }}</h2></div> }
      @if (liste()!.length < toplam()) { <button type="button" class="dugme ikincil" (click)="yukle(liste()!.length)">Daha fazla göster</button> }
    }`,
  styles: `.suz { display: flex; flex-wrap: wrap; gap: .5rem; margin-top: 1rem; } .suz input { flex: 1 1 14rem; width: auto; } .suz select { width: auto; } .sayac { margin-top: 1rem; } ul { margin: .5rem 0 1.25rem; padding: 0; list-style: none; } li { display: grid; gap: .6rem 2rem; padding: 1rem 0; border-top: 1px solid var(--cizgi); } h2 { font-size: 1.12rem; margin: .15rem 0; } h2 a { color: var(--murekkep); } .ozet { font-family: var(--okuma); max-width: 46rem; margin: .3rem 0; } .neden { margin: .3rem 0; font-weight: 560; } .hassas { color: var(--hata); } @media (min-width: 60rem) { li { grid-template-columns: minmax(0, 1fr) auto; align-items: start; } }`,
})
export class Icerikler {
  readonly onay = input(false);
  readonly durum = input<string>();
  readonly q = input<string>();
  private api = inject(Api); private b = inject(Bildiri); private r = inject(Router);
  protected DURUMLAR = DURUMLAR; protected durumlar = Object.entries(DURUMLAR); protected turAdi = turAdi; protected zaman = zaman; protected sayi = sayi;
  protected aranan = signal(''); protected liste = signal<Satir[] | null>(null); protected toplam = signal(0); protected hata = signal<string | null>(null);
  private olcut = computed(() => ({ durum: this.onay() ? 'OnayBekliyor' : this.durum(), q: this.q() }));
  constructor() { effect(() => { this.olcut(); this.aranan.set(this.q() ?? ''); this.yukle(); }); }
  protected git(d: Record<string, string | null>) { this.r.navigate([], { queryParams: d, queryParamsHandling: 'merge' }); }
  protected async yukle(atla = 0) {
    const o = this.olcut(); this.hata.set(null);
    try {
      const y = await this.api.al<{ toplam: number; icerikler: Satir[] }>('/yonetim/icerikler', { ...o, atla });
      if (o !== this.olcut()) return;
      this.toplam.set(y.toplam); this.liste.set(atla ? [...this.liste()!, ...y.icerikler] : y.icerikler);
    } catch (h) { this.hata.set((h as Error).message); this.liste.set(null); }
  }
  protected async islem(i: Satir, islem: string) {
    try {
      await this.api.gonder(`/yonetim/icerikler/${i.id}/durum`, { islem });
      const yeni = { yayimla: 'Yayinda', kaldir: 'Kaldirildi', reddet: 'Reddedildi', 'yeniden-isle': 'Kuyrukta' }[islem]!;
      this.liste.update(l => this.onay() ? l!.filter(x => x.id !== i.id) : l!.map(x => x.id === i.id ? { ...x, durum: yeni, onayNedeni: null, durumNotu: null } : x));
      if (this.onay()) this.toplam.update(t => t - 1);
      this.b.goster({ yayimla: 'İçerik yayımlandı.', kaldir: 'İçerik yayından kaldırıldı.', reddet: 'İçerik reddedildi.', 'yeniden-isle': 'İçerik yeniden kuyruğa alındı.' }[islem]!);
    } catch (h) { this.b.hata(h); }
  }
  protected async oneCikar(i: Satir) {
    try { await this.api.gonder(`/yonetim/icerikler/${i.id}/one-cikar`, { acik: !i.oneCikan }); this.liste.update(l => l!.map(x => x.id === i.id ? { ...x, oneCikan: !i.oneCikan } : x)); this.b.goster(i.oneCikan ? 'Öne çıkarma kaldırıldı.' : 'İçerik branş sayfalarında üstte gösterilecek.'); }
    catch (h) { this.b.hata(h); }
  }
}
