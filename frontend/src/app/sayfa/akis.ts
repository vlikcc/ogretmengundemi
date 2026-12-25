import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { gunlereAyir, tarih } from '../cekirdek/bicim';
import { Oturum } from '../cekirdek/oturum';
import { Akis, Kart, SunumOzeti } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';
import { KartParcasi } from '../parca/kart';
import { SUZGEC_ALANLARI, Suzgec } from '../parca/suzgec';

@Component({
  selector: 'app-akis',
  imports: [RouterLink, KartParcasi, Suzgec, Bekle],
  template: `
    <div class="sar sayfa" [class.yz]="yz()">
      @if (o.kisi()!.branslar.length > 1) {
        <nav class="branslarim" aria-label="Branşlarım">@for (b of o.kisi()!.branslar; track b.kod) { <a [routerLink]="['/brans', b.kod]" [attr.aria-current]="b.kod === kod() ? 'page' : null">{{ b.ad }}</a> }</nav>
      }
      <h1>{{ a()?.brans?.ad ?? 'Gündem' }}</h1>
      <nav class="bolumler" aria-label="Bölümler">
        <a [routerLink]="[]" [queryParams]="{ bolum: null }" queryParamsHandling="merge" class="alan" [attr.aria-current]="yz() ? null : 'page'">Alanınızdan</a>
        <a [routerLink]="[]" [queryParams]="{ bolum: 'yapay-zeka' }" queryParamsHandling="merge" class="yz" [attr.aria-current]="yz() ? 'page' : null">Alanınızda yapay zeka</a>
      </nav>

      <div class="duzen">
        <aside aria-label="Sunumlar">
          <h2>Sunumlar</h2>
          @for (s of sunumlar(); track s.id) {
            <a class="sunum" [href]="'/api/sunumlar/' + s.id + '/indir'" download><b>{{ s.tur === 'Gunluk' ? 'Bugünün sunumu' : 'Haftanın sunumu' }}</b><span>{{ tarih(s.tarih) }}, {{ s.icerik }} içerik, {{ s.sayfaSayisi }} sayfa PDF</span></a>
          } @empty { <p class="soluk kucuk">Bugün için hazır sunum yok. Yeterli yeni içerik birikince burada görünür.</p> }
          <p class="yan"><a [routerLink]="['/brans', kod(), 'sunumlar']">Geçmiş sunumlar</a><a routerLink="/sunumlarim/yeni">Kendi sunumunu hazırla</a></p>
        </aside>

        <div class="akis">
          <app-suzgec [sorgu]="sorgu()" [brans]="kod()" />
          @if (!a() || hata()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
          @else {
            <div [class.bekliyor]="surer()" [attr.aria-busy]="surer()">
            @if (a()!.oneCikanlar.length) {
              <section class="one" aria-labelledby="one-baslik"><h2 id="one-baslik">Öne çıkanlar</h2>@for (k of a()!.oneCikanlar; track k.id) { <app-kart [k]="k" (kayit)="k.kayitli = $event" /> }</section>
            }
            @for (g of gunler(); track g.gun) {
              <section class="gun" [attr.aria-label]="g.ust + ', ' + g.alt"><h2><span>{{ g.ust }}</span> <small>{{ g.alt }}</small></h2><div>@for (k of g.ogeler; track k.id) { <app-kart [k]="k" (kayit)="k.kayitli = $event" /> }</div></section>
            } @empty {
              @if (!a()!.oneCikanlar.length) { <div class="bos">
                @if (suzgecVar()) { <h2>Bu süzgeçlere uyan içerik yok</h2><p>Süzgeçlerden birini kaldırın ya da tarih aralığını genişletin.</p> }
                @else { <h2>Bu bölümde henüz içerik yok</h2><p>Kaynaklar gün boyu taranıyor; yeni içerik yayımlandıkça burada görünür.</p> } </div> }
            }
            @if (a()!.dahaVar) { <button type="button" class="dugme ikincil daha" [disabled]="surer()" (click)="dahaFazla()">{{ surer() ? 'Yükleniyor…' : 'Daha eski içerikleri göster' }}</button> }
            </div>
          }
        </div>
      </div>
    </div>`,
  styles: `
    .branslarim { display: flex; gap: 1.25rem; overflow-x: auto; margin-bottom: 1.1rem; font-size: .94rem; }
    .branslarim a { flex: none; padding: .35rem 0; color: var(--soluk); }
    .branslarim [aria-current] { color: var(--murekkep); font-weight: 680; text-decoration: none; }
    .bolumler { display: flex; margin-top: 1.25rem; border-bottom: 4px solid var(--alan); }
    .yz .bolumler { border-color: var(--yz); }
    .bolumler a { flex: 1; padding: .8rem .9rem; font-weight: 660; line-height: 1.2; text-align: center; text-decoration: none; }
    .bolumler .alan { margin: 0; display: block; color: var(--alan); background: var(--alan-acik); }
    .bolumler .yz { color: var(--yz); background: var(--yz-acik); }
    .bolumler .alan[aria-current] { color: #fff; background: var(--alan); }
    .bolumler .yz[aria-current] { color: #fff; background: var(--yz); }
    .duzen { display: grid; gap: 1.75rem; margin-top: 1.5rem; }
    aside h2 { font-size: 1.05rem; margin-bottom: .5rem; }
    .sunum { display: grid; gap: .1rem; padding: .75rem .9rem; margin-bottom: .5rem; background: var(--golge); text-decoration: none; }
    .sunum b { text-decoration: underline; text-underline-offset: .18em; } .sunum span { color: var(--soluk); font-size: .875rem; }
    aside .yan { margin-top: .7rem; gap: .4rem 1.25rem; font-size: .94rem; }
    .akis { min-width: 0; }
    .one { margin-top: 1.25rem; padding: 1rem 1rem .25rem; background: var(--alan-acik); }
    .yz .one { background: var(--yz-acik); }
    .one h2 { font-size: 1.05rem; }
    .one app-kart + app-kart { border-top: 1px solid var(--cizgi); }
    .gun { margin-top: 1.75rem; border-top: 2px solid var(--murekkep); }
    .gun > h2 { padding-top: .8rem; font-size: 1.15rem; }
    .gun small { margin-left: .35rem; margin-left: .35rem; font-size: .9rem; font-weight: 400; color: var(--soluk); font-stretch: 100%; }
    .gun app-kart + app-kart { border-top: 1px solid var(--cizgi); }
    .daha { margin-top: 1.5rem; }
    .bekliyor { opacity: .6; }
    .bos { border: 0; }
    @media (min-width: 44rem) { .bolumler a { flex: none; padding: .8rem 1.5rem; } }
    @media (min-width: 62rem) {
      .duzen { grid-template-columns: minmax(0, 1fr) 16rem; gap: 3rem; } aside { order: 2; } aside .yan { display: grid; justify-items: start; }
      .gun { display: grid; grid-template-columns: 7.5rem minmax(0, 1fr); gap: 1.5rem; } .gun > h2 { position: sticky; top: 0; align-self: start; padding-top: 1.1rem; } .gun h2 span { display: block; }
    }`,
})
export class AkisSayfasi {
  readonly kod = input.required<string>();
  protected o = inject(Oturum);
  private api = inject(Api); private b = inject(Bildiri); private baslik = inject(Title);
  protected tarih = tarih;
  protected sorgu = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map(p => Object.fromEntries(p.keys.map(k => [k, p.get(k) ?? undefined])))), { requireSync: true });
  protected yz = computed(() => this.sorgu()['bolum'] === 'yapay-zeka');
  protected suzgecVar = computed(() => SUZGEC_ALANLARI.some(a => this.sorgu()[a]));
  protected a = signal<Akis | null>(null);
  protected sunumlar = signal<SunumOzeti[]>([]);
  protected hata = signal<string | null>(null);
  protected surer = signal(false);
  protected gunler = computed(() => gunlereAyir(this.a()?.icerikler ?? [], (k: Kart) => k.yayinaAlinma));
  private sira = 0;

  constructor() { effect(() => { this.kod(); this.sorgu(); untracked(() => this.yukle()); }); }

  private iste(atla: number) { return this.api.al<Akis>('/akis/' + this.kod(), { ...this.sorgu(), atla }); }

  protected async yukle() {
    const n = ++this.sira;
    this.hata.set(null); this.surer.set(true);
    if (this.a()?.brans.kod !== this.kod()) this.a.set(null);
    try {
      const a = await this.iste(0);
      if (n !== this.sira) return;
      this.a.set(a); this.sunumlar.set(a.sunumlar ?? []);
      this.baslik.setTitle(`${a.brans.ad} – Öğretmen Gündemi`);
    } catch (h) { if (n === this.sira) this.hata.set((h as Error).message); }
    if (n === this.sira) this.surer.set(false);
  }
  protected async dahaFazla() {
    const n = ++this.sira, eski = this.a()!;
    this.surer.set(true);
    try {
      const y = await this.iste(eski.icerikler.length);
      const var_ = new Set(eski.icerikler.map(k => k.id));
      if (n === this.sira) this.a.set({ ...eski, icerikler: [...eski.icerikler, ...y.icerikler.filter(k => !var_.has(k.id))], dahaVar: y.dahaVar });
    } catch (h) { this.b.hata(h); }
    if (n === this.sira) this.surer.set(false);
  }
}
