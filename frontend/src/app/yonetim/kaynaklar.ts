import { Component, ElementRef, computed, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, Sorun } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { sayi, tarih, zaman } from '../cekirdek/bicim';
import { Brans, TURLER, turAdi } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';

interface Kaynak { id: number; ad: string; adres: string; tur: string; toplayici: string; dil: string; ulke: string; taramaSaat: number; sonTarama: string | null; sonrakiTarama: string | null; sonIcerik: string | null; hataSayisi: number; sonHata: string | null; etkin: boolean; genelYayin: boolean; branslar: string[]; baglantiDeseni: string | null; koken: string | null; notu: string | null; yayimlanan: number }
const bos = (): Kaynak => ({ id: 0, ad: '', adres: '', tur: 'Haber', toplayici: 'Rss', dil: 'tr', ulke: 'Türkiye', taramaSaat: 1, sonTarama: null, sonrakiTarama: null, sonIcerik: null, hataSayisi: 0, sonHata: null, etkin: true, genelYayin: false, branslar: [], baglantiDeseni: null, koken: null, notu: null, yayimlanan: 0 });

@Component({
  selector: 'app-kaynaklar',
  imports: [FormsModule, Bekle],
  template: `
    <div class="ust-alt"><h1>Kaynaklar</h1><button type="button" class="dugme" (click)="ac(null)">Kaynak ekle</button></div>
    @if (!v()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
    @else {
      <div class="suz"><label class="gizli" for="q">Kaynak ara</label><input id="q" type="search" placeholder="Ad ya da adres" [(ngModel)]="q">
        <label class="gizli" for="g">Durum</label><select id="g" [(ngModel)]="secim"><option value="hepsi">Tümü ({{ v()!.length }})</option><option value="etkin">Etkin ({{ say('etkin') }})</option><option value="hatali">Hata veren ({{ say('hatali') }})</option><option value="durmus">Durdurulmuş ({{ say('durmus') }})</option></select>
        <label class="gizli" for="t">Tür</label><select id="t" [(ngModel)]="tur"><option value="">Tüm türler</option>@for (t of turler; track t.kod) { <option [value]="t.kod">{{ t.ad }}</option> }</select></div>
      <div class="tablo-kap" tabindex="0" role="region" aria-label="Kaynak listesi"><table><thead><tr><th>Kaynak</th><th>Tür</th><th>Durum</th><th>Son tarama</th><th class="sayi">7 günde yayımlanan</th><th><span class="gizli">İşlemler</span></th></tr></thead>
        <tbody>@for (k of gosterilen(); track k.id) { <tr><td class="ad"><b>{{ k.ad }}</b><a class="kucuk" [href]="k.adres" target="_blank" rel="noopener noreferrer">{{ k.adres }}</a></td><td>{{ turAdi(k.tur) }}</td>
          <td class="durum">@if (!k.etkin) { Durduruldu<span class="kucuk soluk">{{ k.notu }}</span> } @else if (k.hataSayisi) { <span class="hata">{{ k.hataSayisi }} kez hata verdi</span><span class="kucuk soluk">{{ k.sonHata }}</span> } @else { {{ k.sonTarama ? 'Çalışıyor' : 'İlk tarama bekleniyor' }} }</td>
          <td>{{ zaman(k.sonTarama) }}</td><td class="sayi">{{ sayi(k.yayimlanan) }}</td>
          <td class="tuslar"><button type="button" class="bag" (click)="ac(k)">Düzenle<span class="gizli">: {{ k.ad }}</span></button><button type="button" class="bag" (click)="durdur(k)">{{ k.etkin ? 'Durdur' : 'Başlat' }}<span class="gizli">: {{ k.ad }}</span></button>@if (k.etkin) { <button type="button" class="bag" (click)="tara(k)">Şimdi tara<span class="gizli">: {{ k.ad }}</span></button> }</td></tr> } @empty { <tr><td colspan="6" class="soluk">Bu ölçütlere uyan kaynak yok.</td></tr> }</tbody></table></div>
    }
    <dialog #d aria-labelledby="k-b"><form (ngSubmit)="kaydet()" novalidate>
      <h2 id="k-b">{{ f().id ? 'Kaynağı düzenle' : 'Kaynak ekle' }}</h2>
      <div class="alan"><label for="ad">Ad</label><input id="ad" name="ad" [ngModel]="f().ad" (ngModelChange)="yaz({ ad: $event })"><span class="hata">{{ h()['ad'] }}</span></div>
      <div class="alan"><label for="adres">Adres</label><input id="adres" name="adres" type="url" [ngModel]="f().adres" (ngModelChange)="yaz({ adres: $event })"><span class="hata">{{ h()['adres'] }}</span></div>
      <div class="ikili">
        <div class="alan"><label for="top">Toplama yöntemi</label><select id="top" name="top" [ngModel]="f().toplayici" (ngModelChange)="yaz({ toplayici: $event })">@for (t of toplayicilar; track t[0]) { <option [value]="t[0]">{{ t[1] }}</option> }</select></div>
        <div class="alan"><label for="tur">Tür</label><select id="tur" name="tur" [ngModel]="f().tur" (ngModelChange)="yaz({ tur: $event })">@for (t of turler; track t.kod) { <option [value]="t.kod">{{ t.ad }}</option> }</select></div>
        <div class="alan"><label for="dil">Dil kodu</label><input id="dil" name="dil" maxlength="2" [ngModel]="f().dil" (ngModelChange)="yaz({ dil: $event })"></div>
        <div class="alan"><label for="ulke">Ülke</label><input id="ulke" name="ulke" [ngModel]="f().ulke" (ngModelChange)="yaz({ ulke: $event })"></div>
        <div class="alan"><label for="saat">Kaç saatte bir taransın?</label><input id="saat" name="saat" type="number" min="1" max="168" [ngModel]="f().taramaSaat" (ngModelChange)="yaz({ taramaSaat: $event })"><span class="hata">{{ h()['taramaSaat'] }}</span></div>
      </div>
      @if (f().toplayici === 'Sayfa') { <div class="alan"><label for="desen">İzlenecek bağlantı deseni</label><input id="desen" name="desen" [ngModel]="f().baglantiDeseni" (ngModelChange)="yaz({ baglantiDeseni: $event })" aria-describedby="desen-y"><span class="yardim" id="desen-y">Düzenli ifade. Örneğin /yayinlar/.+ yalnızca yayın sayfalarını izler.</span><span class="hata">{{ h()['baglantiDeseni'] }}</span></div> }
      <div class="alan"><label for="br">Özellikle ilgilendirdiği branş (isteğe bağlı)</label><select id="br" name="br" multiple size="5" [ngModel]="f().branslar" (ngModelChange)="yaz({ branslar: $event })">@for (b of branslar(); track b.kod) { <option [value]="b.kod">{{ b.ad }}</option> }</select></div>
      <div class="alan"><label class="onay duz"><input type="checkbox" name="genel" [ngModel]="f().genelYayin" (ngModelChange)="yaz({ genelYayin: $event })"><span>Eğitim dışı konular da yayımlıyor; branş sözcükleriyle süz</span></label></div>
      <div class="alan"><label class="onay duz"><input type="checkbox" name="etkin" [ngModel]="f().etkin" (ngModelChange)="yaz({ etkin: $event })"><span>Etkin</span></label></div>
      <div class="alan"><label for="not">Not</label><input id="not" name="not" [ngModel]="f().notu" (ngModelChange)="yaz({ notu: $event })"></div>
      @if (deneme(); as x) { <div class="kutu" [class.sorun]="x.hata" [class.tamam]="!x.hata" role="status">@if (x.hata) { {{ x.hata }} } @else { <p>{{ x.sayi }} bağlantı bulundu.</p><ul>@for (o of x.ornekler; track o.adres) { <li>{{ o.baslik }}@if (o.tarih) { ({{ tarih(o.tarih) }}) }</li> }</ul> }</div> }
      <div class="yan tus"><button class="dugme">Kaydet</button><button type="button" class="dugme ikincil" [disabled]="deniyor()" (click)="dene()">{{ deniyor() ? 'Deneniyor…' : 'Kaynağı dene' }}</button><button type="button" class="dugme ikincil" (click)="d.close()">Vazgeç</button></div>
    </form></dialog>`,
  styles: `.suz { display: flex; flex-wrap: wrap; gap: .5rem; margin: 1rem 0; } .suz input { flex: 1 1 14rem; width: auto; } .suz select { width: auto; } .ad b, .ad a { display: block; } .ad a { max-width: 26rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: var(--soluk); } .durum { max-width: 22rem; } .durum .kucuk { display: block; } .tuslar { white-space: nowrap; } .tuslar button { margin-right: .9rem; min-height: 1.75rem; } td { white-space: normal; } .ikili { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0 1rem; } .duz { font-weight: 400 !important; } .hata:empty { display: none; } select[multiple] { padding: .3rem; } .tus { margin-top: 1rem; } dialog ul { margin: .4rem 0 0; padding-left: 1.1rem; }`,
})
export class Kaynaklar {
  readonly goster = input<string>();
  private api = inject(Api); private b = inject(Bildiri); private d = viewChild.required<ElementRef<HTMLDialogElement>>('d');
  protected turler = TURLER; protected turAdi = turAdi; protected zaman = zaman; protected tarih = tarih; protected sayi = sayi;
  protected toplayicilar = [['Rss', 'RSS ya da Atom akışı'], ['Sayfa', 'Yayın sayfası takibi'], ['Eric', 'ERIC araması'], ['DergiPark', 'DergiPark dergisi (OAI)'], ['DunyaBankasi', 'Dünya Bankası raporları'], ['Arama', 'Haber araması (yedek)']];
  protected v = signal<Kaynak[] | null>(null); protected hata = signal<string | null>(null); protected branslar = signal<Brans[]>([]);
  protected q = signal(''); protected tur = signal(''); protected secim = linkedSignal(() => this.goster() ?? 'hepsi');
  protected f = signal<Kaynak>(bos()); protected h = signal<Record<string, string>>({}); protected deniyor = signal(false);
  protected deneme = signal<{ sayi?: number; ornekler?: { baslik: string; adres: string; tarih: string | null }[]; hata?: string } | null>(null);
  protected gosterilen = computed(() => { const q = this.q().toLocaleLowerCase('tr'); return (this.v() ?? []).filter(k => this.uyar(k, this.secim()) && (!this.tur() || k.tur === this.tur()) && (!q || (k.ad + ' ' + k.adres).toLocaleLowerCase('tr').includes(q))); });
  constructor() { this.yukle(); this.api.al<Brans[]>('/branslar').then(b => this.branslar.set(b), () => {}); }
  private uyar(k: Kaynak, s: string) { return s === 'etkin' ? k.etkin : s === 'hatali' ? k.etkin && k.hataSayisi > 0 : s === 'durmus' ? !k.etkin : true; }
  protected say(s: string) { return this.v()!.filter(k => this.uyar(k, s)).length; }
  protected async yukle() { this.hata.set(null); try { this.v.set(await this.api.al<Kaynak[]>('/yonetim/kaynaklar')); } catch (h) { this.hata.set((h as Error).message); } }
  protected ac(k: Kaynak | null) { this.f.set(k ? { ...k } : bos()); this.h.set({}); this.deneme.set(null); this.d().nativeElement.showModal(); }
  protected yaz(d: Partial<Kaynak>) { this.f.update(f => ({ ...f, ...d })); }
  protected async dene() {
    this.deniyor.set(true); this.deneme.set(null); this.h.set({});
    try { this.deneme.set(await this.api.gonder('/yonetim/kaynaklar/dene', this.f())); } catch (x) { const s = x as Sorun; this.h.set(s.alanlar ?? {}); this.deneme.set({ hata: s.message }); }
    this.deniyor.set(false);
  }
  protected async kaydet() {
    this.h.set({});
    try { const f = this.f(); await (f.id ? this.api.yaz('/yonetim/kaynaklar/' + f.id, f) : this.api.gonder('/yonetim/kaynaklar', f)); this.d().nativeElement.close(); this.b.goster('Kaynak kaydedildi.'); await this.yukle(); }
    catch (x) { const s = x as Sorun; this.h.set(s.alanlar ?? {}); this.deneme.set({ hata: s.message }); }
  }
  protected async durdur(k: Kaynak) { try { await this.api.yaz('/yonetim/kaynaklar/' + k.id, { ...k, etkin: !k.etkin }); this.b.goster(k.etkin ? 'Kaynak durduruldu.' : 'Kaynak başlatıldı.'); await this.yukle(); } catch (h) { this.b.hata(h); } }
  protected async tara(k: Kaynak) { try { await this.api.gonder(`/yonetim/kaynaklar/${k.id}/tara`); this.b.goster('Kaynak bir dakika içinde taranacak.'); } catch (h) { this.b.hata(h); } }
}
