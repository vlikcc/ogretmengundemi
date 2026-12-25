import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { sayi, tarih, usd, zaman } from '../cekirdek/bicim';
import { Bekle } from '../parca/bekle';

interface OzetVerisi {
  gunler: { gun: string; toplanan: number; yayimlanan: number; hata: number; etkinKullanici: number; acilanIcerik: number; indirilenSunum: number; maliyetUsd: number }[];
  durumlar: Record<string, number>; acikBildirim: number; hataliKaynak: number; kullanici: number; aylikEtkin: number; aylikMaliyetUsd: number; gunlukSinirUsd: number;
  yapayZeka: { saglayici: string; deneme: boolean; uyari: string | null };
}
interface KayitSatiri { id: number; tarih: string; adim: string; basarili: boolean; sonuc: string | null; model: string | null; girdiToken: number; ciktiToken: number; maliyetUsd: number; sureMs: number; icerikId: string | null; kaynak: string | null; icerik: string | null }

@Component({
  selector: 'app-ozet',
  imports: [RouterLink, FormsModule, Bekle],
  template: `
    <h1>Özet</h1>
    @if (v(); as v) {
      @if (v.yapayZeka.uyari) { <p class="kutu uyari">{{ v.yapayZeka.uyari }}</p> }
      @if (v.yapayZeka.deneme) { <p class="kutu uyari">Deneme modu açık: yalnızca Türkçe içerik, yapay zeka kullanılmadan işleniyor. Gerçek özetler için .env dosyasında bir sağlayıcı seçip anahtarını yazın.</p> }
      @if (v.gunler[0].maliyetUsd >= v.gunlukSinirUsd && !v.yapayZeka.deneme) { <p class="kutu sorun">Bugünkü yapay zeka harcaması sınıra ulaştı. Yeni içerik yarın işlenecek.</p> }
      <h2>Bekleyen işler</h2>
      <ul class="isler">
        <li><a routerLink="onay">{{ sayi(v.durumlar['OnayBekliyor'] ?? 0) }} içerik onay bekliyor</a></li>
        <li><a routerLink="bildirimler">{{ sayi(v.acikBildirim) }} açık hata bildirimi</a></li>
        <li><a routerLink="kaynaklar" [queryParams]="{ goster: 'hatali' }">{{ sayi(v.hataliKaynak) }} kaynak hata veriyor</a></li>
        <li><a routerLink="icerikler" [queryParams]="{ durum: 'Kuyrukta' }">{{ sayi(v.durumlar['Kuyrukta'] ?? 0) }} içerik işlenmeyi bekliyor</a></li>
      </ul>
      <h2>Son 14 gün</h2>
      <p class="soluk">{{ sayi(v.kullanici) }} kayıtlı öğretmen, son 30 günde {{ sayi(v.aylikEtkin) }} etkin. Son 30 günün yapay zeka gideri {{ usd(v.aylikMaliyetUsd) }}, günlük sınır {{ usd(v.gunlukSinirUsd) }}.</p>
      <div class="tablo-kap" tabindex="0" role="region" aria-label="Son 14 gün"><table><thead><tr><th>Gün</th><th class="sayi">Toplanan</th><th class="sayi">Yayımlanan</th><th class="sayi">Hata</th><th class="sayi">Etkin öğretmen</th><th class="sayi">Açılan içerik</th><th class="sayi">İndirilen sunum</th><th class="sayi">Yapay zeka gideri</th></tr></thead>
        <tbody>@for (g of v.gunler; track g.gun) { <tr><td>{{ tarih(g.gun) }}</td><td class="sayi">{{ sayi(g.toplanan) }}</td><td class="sayi">{{ sayi(g.yayimlanan) }}</td><td class="sayi">{{ sayi(g.hata) }}</td><td class="sayi">{{ sayi(g.etkinKullanici) }}</td><td class="sayi">{{ sayi(g.acilanIcerik) }}</td><td class="sayi">{{ sayi(g.indirilenSunum) }}</td><td class="sayi">{{ usd(g.maliyetUsd) }}</td></tr> }</tbody></table></div>
      <h2>İşlem kaydı</h2>
      <div class="yan suz"><label for="adim">Adım</label><select id="adim" [ngModel]="adim()" (ngModelChange)="adim.set($event); kayitYukle()"><option value="">Tümü</option>@for (a of adimlar; track a[0]) { <option [value]="a[0]">{{ a[1] }}</option> }</select><label class="onay"><input type="checkbox" [ngModel]="hatali()" (ngModelChange)="hatali.set($event); kayitYukle()"><span>Yalnızca hatalar</span></label></div>
      <div class="tablo-kap" tabindex="0" role="region" aria-label="İşlem kaydı"><table><thead><tr><th>Zaman</th><th>Adım</th><th>Kaynak ve içerik</th><th>Sonuç</th><th class="sayi">Gider</th></tr></thead>
        <tbody>@for (k of kayitlar(); track k.id) { <tr><td class="dar-h">{{ zaman(k.tarih) }}</td><td>{{ adimAdi(k.adim) }}</td><td>{{ k.kaynak }}@if (k.icerikId) { <br><a [routerLink]="['icerikler', k.icerikId]">{{ k.icerik }}</a> }</td><td [class.hata]="!k.basarili">{{ k.sonuc ?? k.model }}</td><td class="sayi">{{ k.maliyetUsd ? usd(k.maliyetUsd) : '' }}</td></tr> } @empty { <tr><td colspan="5" class="soluk">Kayıt yok.</td></tr> }</tbody></table></div>
    } @else { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }`,
  styles: `h2 { margin: 2rem 0 .5rem; } .kutu { margin-top: 1rem; } .isler { margin: 0; padding: 0; list-style: none; } .isler li { padding: .5rem 0; border-top: 1px solid var(--cizgi); max-width: 30rem; } .tablo-kap { margin-top: .75rem; } .suz select { width: auto; } .suz label { font-weight: 620; } .dar-h { white-space: nowrap; } td.hata { font-weight: 400; }`,
})
export class Ozet {
  private api = inject(Api);
  protected sayi = sayi; protected usd = usd; protected tarih = tarih; protected zaman = zaman;
  protected v = signal<OzetVerisi | null>(null); protected hata = signal<string | null>(null);
  protected kayitlar = signal<KayitSatiri[]>([]); protected adim = signal(''); protected hatali = signal(false);
  protected adimlar = [['Toplama', 'Toplama'], ['TamMetin', 'Tam metin'], ['Siniflandirma', 'Sınıflandırma'], ['Yazim', 'Yazım'], ['Denetim', 'Doğruluk denetimi'], ['Sunum', 'Sunum'], ['Yonetim', 'Yönetim']];
  protected adimAdi = (a: string) => this.adimlar.find(x => x[0] === a)?.[1] ?? a;
  constructor() { this.yukle(); this.kayitYukle(); }
  protected yukle() { this.hata.set(null); this.api.al<OzetVerisi>('/yonetim/ozet').then(v => this.v.set(v), h => this.hata.set(h.message)); }
  protected kayitYukle() { this.api.al<KayitSatiri[]>('/yonetim/kayitlar', { adim: this.adim(), hatali: this.hatali() || null }).then(k => this.kayitlar.set(k), () => {}); }
}
