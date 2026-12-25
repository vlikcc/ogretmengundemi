import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { dilAdi, tarih } from '../cekirdek/bicim';
import { IcerikAyrinti, turAdi } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';
import { KartParcasi, Kaydet } from '../parca/kart';

@Component({
  selector: 'app-icerik',
  imports: [RouterLink, FormsModule, Kaydet, KartParcasi, Bekle],
  template: `
    <div class="sar sayfa">
    @if (v(); as v) {
      @let i = v.icerik;
      <article [class.yz]="yz()">
        <p class="kunye"><b>{{ turAdi(i.tur) }}</b><span>{{ i.kaynak }}@if (i.ulke) {, {{ i.ulke }}}</span>@if (i.yayinTarihi) { <time [attr.datetime]="i.yayinTarihi">{{ tarih(i.yayinTarihi) }}</time> }<span>Özgün dil: {{ dilAdi(i.ozgunDil) }}</span></p>
        <h1>{{ i.baslik }}</h1>
        @if (i.deneme) { <p class="kutu uyari ibare">Deneme modu: bu metin yapay zeka ile yazılmadı, kaynaktan otomatik seçilen cümlelerden oluşuyor.</p> }
        @if (i.gorsel) { <figure><img [src]="'/api/gorsel/' + i.id" alt="" width="960" height="540"><figcaption>Görsel: {{ i.kaynak }}</figcaption></figure> }
        <p class="ozet">{{ i.ozet }}</p>
        <h2>Ayrıntılar</h2>
        <ul class="ayrinti">@for (a of i.ayrintilar; track $index) { <li>{{ a }}</li> }</ul>
        <div class="onem"><h2>Neden önemli</h2><p>{{ i.nedenOnemli }}</p></div>

        @if (i.tur === 'Rapor' || i.yayimlayanKurum || i.pdfAdresi) {
          <dl class="kunye-liste">
            @if (i.yayimlayanKurum) { <div><dt>Yayımlayan</dt><dd>{{ i.yayimlayanKurum }}</dd></div> }
            @if (i.sayfaSayisi) { <div><dt>Uzunluk</dt><dd>{{ i.sayfaSayisi }} sayfa</dd></div> }
            @if (i.pdfAdresi) { <div><dt>PDF</dt><dd><a [href]="i.pdfAdresi" target="_blank" rel="noopener noreferrer">PDF’i aç</a></dd></div> }
          </dl>
        }
        @if (i.bolumOzetleri.length) {
          <section><h2>Bölüm bölüm özet</h2>
            @if (i.metinKesildi) { <p class="soluk">Rapor çok uzun olduğu için yalnızca ilk bölümleri özetlendi.</p> }
            <ol class="bolumler">@for (b of i.bolumOzetleri; track $index) { <li><h3>{{ b.baslik }}</h3><p>{{ b.ozet }}</p></li> }</ol></section>
        }
        <p class="soluk ibare">@if (!i.deneme) { Bu özet yapay zeka ile hazırlandı. }@if (i.yalnizcaOzet) { Çalışmanın tamamı değil, yayımlanan özeti esas alındı. } Kesin bilgi için kaynağa bakın.</p>
        <div class="islem">
          <a class="dugme" [href]="i.ozgunAdres" target="_blank" rel="noopener noreferrer">Kaynağın tamamı<span class="gizli"> (yeni sekmede açılır)</span></a>
          <app-kaydet [id]="i.id" [baslik]="i.baslik" [(kayitli)]="i.kayitli" />
          @if (i.bildirildi) { <span class="soluk">Hata bildiriminiz incelemede</span> }
          @else { <button type="button" class="bag" (click)="bildir.showModal()">Hata bildir</button> }
        </div>
        @if (i.etiketler.length || i.branslar.length) {
          <p class="etiketler">@for (b of i.branslar; track b.kod) { <a [routerLink]="['/brans', b.kod]" [queryParams]="{ bolum: b.bolum === 'YapayZeka' ? 'yapay-zeka' : null }">{{ b.ad }}</a> } @for (e of i.etiketler; track e) { <a routerLink="/ara" [queryParams]="{ etiket: e }">{{ e }}</a> }</p>
        }
      </article>
      @if (v.ilgili.length) { <section class="ilgili"><h2>İlgili içerikler</h2>@for (k of v.ilgili; track k.id) { <app-kart [k]="k" (kayit)="k.kayitli = $event" /> }</section> }
    } @else { <app-bekle [hata]="hata()" (yenile)="yukle(id())" /> }
    <dialog #bildir aria-labelledby="bildir-b"><form (ngSubmit)="hataBildir(bildir)">
      <h2 id="bildir-b">Hata bildir</h2>
      <div class="alan"><label for="aciklama">Yanlış ya da eksik olan ne?</label><textarea id="aciklama" name="aciklama" maxlength="1000" [(ngModel)]="aciklama" aria-describedby="ac-h"></textarea><span class="hata" id="ac-h" role="alert">{{ bildirimHatasi() }}</span></div>
      <div class="yan"><button class="dugme">Bildirimi gönder</button><button type="button" class="dugme ikincil" (click)="bildir.close()">Vazgeç</button></div>
    </form></dialog>
    </div>`,
  styles: `
    article, .ilgili { max-width: 46rem; margin: 0 auto; --renk: var(--alan); }
    article.yz { --renk: var(--yz); }
    .kunye { display: flex; flex-wrap: wrap; gap: .1rem 1rem; color: var(--soluk); font-size: .94rem; }
    .kunye b { color: var(--renk); font-weight: 680; }
    h1 { margin: .5rem 0 1.25rem; font-size: clamp(1.8rem, 1.2rem + 2.6vw, 2.9rem); line-height: 1.08; overflow-wrap: break-word; }
    figure { margin: 0 0 1.5rem; }
    figure img { display: block; width: 100%; height: auto; max-height: 28rem; aspect-ratio: 16 / 9; object-fit: cover; background: var(--golge); }
    figcaption { margin-top: .35rem; font-size: .84rem; color: var(--soluk); }
    .ozet { font-family: var(--okuma); font-size: clamp(1.2rem, 1.1rem + .5vw, 1.4rem); line-height: 1.5; overflow-wrap: anywhere; }
    article h2 { margin: 2rem 0 .5rem; }
    .ayrinti { margin: 0; padding: 0; list-style: none; font-family: var(--okuma); font-size: 1.12rem; line-height: 1.55; }
    .ayrinti li { padding: .7rem 0; border-top: 1px solid var(--cizgi); overflow-wrap: anywhere; }
    .onem { margin-top: 1.25rem; padding: 1.1rem 1.25rem 1.25rem; color: #fff; background: var(--renk); }
    .onem h2 { margin: 0 0 .35rem; font-size: 1.05rem; } .onem p { font-family: var(--okuma); font-size: 1.18rem; line-height: 1.5; }
    .kunye-liste { display: flex; flex-wrap: wrap; gap: .75rem 2.5rem; margin: 1.5rem 0 0; } dt { font-size: .875rem; color: var(--soluk); } dd { margin: 0; font-weight: 600; }
    .bolumler { padding-left: 1.4rem; } .bolumler li { padding: .5rem 0 .75rem .35rem; } .bolumler li::marker { font-weight: 680; color: var(--renk); } .bolumler p { margin-top: .3rem; font-family: var(--okuma); font-size: 1.1rem; line-height: 1.55; }
    .ibare { margin-top: 1.5rem; font-size: .94rem; } .kutu.ibare { margin: 0 0 1.25rem; }
    .islem { display: flex; flex-wrap: wrap; align-items: center; gap: .75rem 1.75rem; margin-top: 1rem; }
    .etiketler { display: flex; flex-wrap: wrap; gap: .35rem 1.1rem; margin-top: 1.5rem; padding-top: 1rem; border-top: 1px solid var(--cizgi); font-size: .94rem; } .etiketler a { padding: .2rem 0; }
    .ilgili { margin-top: 3rem; border-top: 2px solid var(--murekkep); padding-top: 1rem; } .ilgili app-kart + app-kart { border-top: 1px solid var(--cizgi); }`,
})
export class IcerikSayfasi {
  readonly id = input.required<string>();
  private api = inject(Api); private b = inject(Bildiri); private baslik = inject(Title);
  protected tarih = tarih; protected turAdi = turAdi; protected dilAdi = dilAdi;
  protected v = signal<IcerikAyrinti | null>(null);
  protected hata = signal<string | null>(null);
  protected aciklama = signal(''); protected bildirimHatasi = signal('');
  protected yz = computed(() => this.v()?.icerik.branslar[0]?.bolum === 'YapayZeka');
  constructor() { effect(() => { this.yukle(this.id()); }); }

  protected async yukle(id: string) {
    this.v.set(null); this.hata.set(null);
    try {
      const v = await this.api.al<IcerikAyrinti>('/icerik/' + id);
      if (id !== this.id()) return;
      this.v.set(v); this.baslik.setTitle(`${v.icerik.baslik} – Öğretmen Gündemi`);
    } catch (h) { this.hata.set((h as Sorun).kod === 404 ? 'Bu içerik bulunamadı ya da yayından kaldırıldı.' : (h as Error).message); }
  }
  protected async hataBildir(d: HTMLDialogElement) {
    this.bildirimHatasi.set('');
    try {
      await this.api.gonder(`/icerik/${this.id()}/bildir`, { aciklama: this.aciklama() });
      d.close(); this.aciklama.set('');
      this.v.update(v => v && { ...v, icerik: { ...v.icerik, bildirildi: true } });
      this.b.goster('Bildiriminiz ekibe ulaştı. Teşekkürler.');
    } catch (h) { const s = h as Sorun; this.bildirimHatasi.set(s.alanlar?.['aciklama'] ?? s.message); }
  }
}
