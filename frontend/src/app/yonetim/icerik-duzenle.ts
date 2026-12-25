import { Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { dilAdi, tarih } from '../cekirdek/bicim';
import { Brans, TURLER } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';
import { DURUMLAR } from './icerikler';

interface Ayrinti { id: string; baslik: string | null; ozet: string | null; ayrintilar: string[]; nedenOnemli: string | null; tur: string; durum: string; durumNotu: string | null; onayNedeni: string | null; ozgunBaslik: string; ozgunAdres: string; ozgunDil: string; kaynak: string; yayinTarihi: string | null; yazan: string | null; kaynakMetin: string | null; gorsel: boolean; etiketler: string[]; branslar: { kod: string; ad: string; ilgiPuani: number; bolum: string }[] }

@Component({
  selector: 'app-icerik-duzenle',
  imports: [FormsModule, RouterLink, Bekle],
  template: `
    <p><a routerLink="/yonetim/icerikler">İçerikler</a></p>
    @if (v(); as v) {
      <h1>İçerik düzenle</h1>
      <p class="soluk">{{ DURUMLAR[v.durum] }}@if (v.yazan) {, yazan: {{ v.yazan }}}</p>
      @if (v.onayNedeni || v.durumNotu) { <p class="kutu uyari">{{ v.onayNedeni ?? v.durumNotu }}</p> }
      <div class="iki">
        <form (ngSubmit)="kaydet(false)" novalidate>
          <div class="alan"><label for="b">Başlık</label><input id="b" name="b" maxlength="200" [(ngModel)]="baslik" [attr.aria-invalid]="!!h()['baslik']"><span class="hata">{{ h()['baslik'] }}</span></div>
          <div class="alan"><label for="o">Özet</label><textarea id="o" name="o" [(ngModel)]="ozet" [attr.aria-invalid]="!!h()['ozet']"></textarea><span class="hata">{{ h()['ozet'] }}</span></div>
          <div class="alan"><label for="a">Ayrıntılar</label><textarea id="a" name="a" class="uzun" [(ngModel)]="ayrintilar" [attr.aria-invalid]="!!h()['ayrintilar']" aria-describedby="a-y"></textarea><span class="yardim" id="a-y">Her satıra bir madde, 3 ile 5 arasında.</span><span class="hata">{{ h()['ayrintilar'] }}</span></div>
          <div class="alan"><label for="n">Neden önemli</label><textarea id="n" name="n" [(ngModel)]="neden" [attr.aria-invalid]="!!h()['nedenOnemli']"></textarea><span class="hata">{{ h()['nedenOnemli'] }}</span></div>
          <div class="alan"><label for="t">Tür</label><select id="t" name="t" [(ngModel)]="tur">@for (t of turler; track t.kod) { <option [value]="t.kod">{{ t.ad }}</option> }</select></div>
          <div class="alan"><label for="e">Etiketler</label><input id="e" name="e" [(ngModel)]="etiketler" aria-describedby="e-y"><span class="yardim" id="e-y">Virgülle ayırın.</span></div>
          <div class="alan"><label for="bol">Bölüm</label><select id="bol" name="bol" [(ngModel)]="bolum"><option value="Alan">Alanınızdan</option><option value="YapayZeka">Alanınızda yapay zeka</option></select></div>
          <fieldset><legend>Branşlar</legend><p class="yardim soluk kucuk">“Özel” işaretli branşlarda günlük sunuma girer; “genel” içerik yalnızca akışta görünür.</p>
            <div class="br">@for (b of branslar(); track b.kod) { <label>{{ b.ad }}<select [name]="'br-' + b.kod" [ngModel]="ilgi()[b.kod] ?? 0" (ngModelChange)="ilgiYaz(b.kod, +$event)"><option [ngValue]="0">Yok</option><option [ngValue]="30">Genel</option><option [ngValue]="80">Özel</option></select></label> }</div><span class="hata">{{ h()['branslar'] }}</span></fieldset>
          <div class="yan tus"><button class="dugme">Kaydet</button>@if (v.durum !== 'Yayinda') { <button type="button" class="dugme ikincil" (click)="kaydet(true)">Kaydet ve yayımla</button> } @else { <a [routerLink]="['/icerik', v.id]">Sitede gör</a> }</div>
        </form>
        <aside><h2>Kaynak</h2><p><b>{{ v.ozgunBaslik }}</b></p><p class="soluk">{{ v.kaynak }}@if (v.yayinTarihi) {, {{ tarih(v.yayinTarihi) }}}, {{ dilAdi(v.ozgunDil) }}</p><p><a [href]="v.ozgunAdres" target="_blank" rel="noopener noreferrer">Kaynağın tamamı</a></p>
          @if (v.gorsel) { <img [src]="'/api/gorsel/' + v.id" alt="Haberin görseli"> }
          @if (v.kaynakMetin) { <h3>Denetim için kaynak metin</h3><div class="km" tabindex="0">{{ v.kaynakMetin }}</div> } @else { <p class="soluk">Kaynak metin 30 gün sonra silinir.</p> }</aside>
      </div>
    } @else { <app-bekle [hata]="hata()" (yenile)="yukle(id())" /> }`,
  styles: `h1 { margin: .3rem 0; } .kutu { margin: 1rem 0; } .iki { display: grid; gap: 2rem; margin-top: 1.25rem; } .uzun { min-height: 12rem; } .hata:empty { display: none; } .br { display: grid; grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); gap: .4rem 1.5rem; margin-top: .5rem; } .br label { display: flex; align-items: center; justify-content: space-between; gap: .5rem; } .br select { width: 6.5rem; min-height: 2.25rem; padding: .25rem .4rem; } aside h2, aside h3 { margin-bottom: .5rem; } aside h3 { margin-top: 1.25rem; } aside img { display: block; margin-top: .75rem; } .km { max-height: 30rem; overflow: auto; padding: 1rem; white-space: pre-wrap; overflow-wrap: anywhere; font-family: var(--okuma); background: var(--golge); } @media (min-width: 64rem) { .iki { grid-template-columns: minmax(0, 3fr) minmax(0, 2fr); gap: 3rem; } }`,
})
export class IcerikDuzenle {
  readonly id = input.required<string>();
  private api = inject(Api); private b = inject(Bildiri);
  protected DURUMLAR = DURUMLAR; protected turler = TURLER; protected tarih = tarih; protected dilAdi = dilAdi;
  protected v = signal<Ayrinti | null>(null); protected hata = signal<string | null>(null); protected h = signal<Record<string, string>>({});
  protected branslar = signal<Brans[]>([]);
  protected baslik = signal(''); protected ozet = signal(''); protected ayrintilar = signal(''); protected neden = signal(''); protected tur = signal(''); protected etiketler = signal(''); protected bolum = signal('Alan'); protected ilgi = signal<Record<string, number>>({});
  constructor() { this.api.al<Brans[]>('/branslar').then(b => this.branslar.set(b), () => {}); effect(() => { this.yukle(this.id()); }); }
  protected ilgiYaz(kod: string, n: number) { this.ilgi.update(i => ({ ...i, [kod]: n })); }
  protected async yukle(id: string) {
    this.hata.set(null);
    try {
      const v = await this.api.al<Ayrinti>('/yonetim/icerikler/' + id);
      this.v.set(v); this.baslik.set(v.baslik ?? ''); this.ozet.set(v.ozet ?? ''); this.ayrintilar.set(v.ayrintilar.join('\n')); this.neden.set(v.nedenOnemli ?? ''); this.tur.set(v.tur); this.etiketler.set(v.etiketler.join(', '));
      this.bolum.set(v.branslar[0]?.bolum ?? 'Alan'); this.ilgi.set(Object.fromEntries(v.branslar.map(b => [b.kod, b.ilgiPuani >= 50 ? 80 : 30])));
    } catch (h) { this.hata.set((h as Error).message); }
  }
  protected async kaydet(yayimla: boolean) {
    this.h.set({});
    try {
      const onceki = Object.fromEntries(this.v()!.branslar.map(b => [b.kod, b.ilgiPuani]));
      await this.api.yaz('/yonetim/icerikler/' + this.id(), {
        baslik: this.baslik(), ozet: this.ozet(), ayrintilar: this.ayrintilar().split('\n'), nedenOnemli: this.neden(), tur: this.tur(), etiketler: this.etiketler().split(','),
        // Değiştirilmeyen branşın yapay zekadan gelen puanı korunur.
        branslar: Object.entries(this.ilgi()).filter(([, n]) => n > 0).map(([kod, n]) => ({ kod, ilgiPuani: onceki[kod] !== undefined && (onceki[kod] >= 50) === (n >= 50) ? onceki[kod] : n, bolum: this.bolum() })),
      });
      if (yayimla) await this.api.gonder(`/yonetim/icerikler/${this.id()}/durum`, { islem: 'yayimla' });
      this.b.goster(yayimla ? 'Kaydedildi ve yayımlandı.' : 'Değişiklikler kaydedildi.');
      await this.yukle(this.id());
    } catch (x) { const s = x as Sorun; this.h.set(s.alanlar ?? {}); this.b.hata(s); }
  }
}
