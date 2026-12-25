import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, Sorun } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { sayi } from '../cekirdek/bicim';
import { Bekle } from '../parca/bekle';

interface Satir { kod: string; ad: string; anahtarSozcukler: string[]; sorguTr: string; sorguEn: string; etkin: boolean; ogretmen: number; alan: number; yapayZeka: number }

@Component({
  selector: 'app-branslar',
  imports: [FormsModule, Bekle],
  template: `
    <h1>Branşlar</h1><p class="soluk">Anahtar sözcükler sınıflandırmaya, sorgular akademik ve yedek haber aramasına yön verir. İçerik sayıları son 7 günde yayımlanan, branşa özel içeriklerdir.</p>
    @if (!v()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
    @else { <div class="tablo-kap" tabindex="0" role="region" aria-label="Branş listesi"><table><thead><tr><th>Branş</th><th class="sayi">Öğretmen</th><th class="sayi">Alan içeriği</th><th class="sayi">Yapay zeka içeriği</th><th>Anahtar sözcükler</th><th><span class="gizli">İşlem</span></th></tr></thead><tbody>@for (b of v(); track b.kod) { <tr><td><b>{{ b.ad }}</b>@if (!b.etkin) { <span class="soluk"> (kapalı)</span> }</td><td class="sayi">{{ sayi(b.ogretmen) }}</td><td class="sayi">{{ sayi(b.alan) }}</td><td class="sayi">{{ sayi(b.yapayZeka) }}</td><td class="soluk">{{ b.anahtarSozcukler.join(', ') }}</td><td><button type="button" class="bag" (click)="ac(b)">Düzenle<span class="gizli">: {{ b.ad }}</span></button></td></tr> }</tbody></table></div> }
    <dialog #d aria-labelledby="b-b"><form (ngSubmit)="kaydet()" novalidate><h2 id="b-b">Branşı düzenle</h2>
      <div class="alan"><label for="ad">Ad</label><input id="ad" name="ad" [(ngModel)]="ad"><span class="hata">{{ h()['ad'] }}</span></div>
      <div class="alan"><label for="s">Anahtar sözcükler</label><textarea id="s" name="s" [(ngModel)]="sozcuk" aria-describedby="s-y"></textarea><span class="yardim" id="s-y">Virgülle ayırın.</span><span class="hata">{{ h()['anahtarSozcukler'] }}</span></div>
      <div class="alan"><label for="tr">Türkçe arama sorgusu</label><input id="tr" name="tr" [(ngModel)]="tr"></div><div class="alan"><label for="en">İngilizce arama sorgusu</label><input id="en" name="en" [(ngModel)]="en"></div>
      <div class="alan"><label class="onay duz"><input type="checkbox" name="etkin" [(ngModel)]="etkin"><span>Sitede göster</span></label></div>
      <div class="yan"><button class="dugme">Kaydet</button><button type="button" class="dugme ikincil" (click)="d.close()">Vazgeç</button></div></form></dialog>`,
  styles: `.tablo-kap { margin-top: 1rem; } td:first-child { white-space: nowrap; } .duz { font-weight: 400 !important; } .hata:empty { display: none; }`,
})
export class Branslar {
  private api = inject(Api); private b = inject(Bildiri); private d = viewChild.required<ElementRef<HTMLDialogElement>>('d');
  protected sayi = sayi; protected v = signal<Satir[] | null>(null); protected hata = signal<string | null>(null); protected h = signal<Record<string, string>>({});
  private kod = ''; protected ad = signal(''); protected sozcuk = signal(''); protected tr = signal(''); protected en = signal(''); protected etkin = signal(true);
  constructor() { this.yukle(); }
  protected async yukle() { this.hata.set(null); try { this.v.set(await this.api.al<Satir[]>('/yonetim/branslar')); } catch (h) { this.hata.set((h as Error).message); } }
  protected ac(b: Satir) { this.kod = b.kod; this.ad.set(b.ad); this.sozcuk.set(b.anahtarSozcukler.join(', ')); this.tr.set(b.sorguTr); this.en.set(b.sorguEn); this.etkin.set(b.etkin); this.h.set({}); this.d().nativeElement.showModal(); }
  protected async kaydet() {
    try { await this.api.yaz('/yonetim/branslar/' + this.kod, { ad: this.ad(), anahtarSozcukler: this.sozcuk().split(','), sorguTr: this.tr(), sorguEn: this.en(), etkin: this.etkin() }); this.d().nativeElement.close(); this.b.goster('Branş kaydedildi.'); await this.yukle(); }
    catch (x) { const s = x as Sorun; this.h.set(s.alanlar ?? {}); this.b.hata(s); }
  }
}
