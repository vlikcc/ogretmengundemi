import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Bildiri } from './cekirdek/bildiri';
import { Oturum } from './cekirdek/oturum';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <a class="atla" href="#icerik" (click)="icerigeGec($event)">İçeriğe geç</a>
    <header>
      <div class="sar ust">
        <a class="marka" [routerLink]="o.kisi() ? o.ilkBrans() : '/'"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 5h20M2 12h20M2 19h11"/><path class="son" d="M17 19h5"/></svg>Öğretmen Gündemi</a>
        @if (o.kisi(); as k) {
          <button type="button" class="menu-dugme" [attr.aria-expanded]="acik()" aria-controls="menu" (click)="acik.set(!acik())">Menü</button>
          <nav id="menu" aria-label="Ana menü" [class.acik]="acik()">
            <a [routerLink]="o.ilkBrans()" routerLinkActive="secili" [class.secili]="gundemde()">Gündem</a>
            <a routerLink="/ara" routerLinkActive="secili">Ara</a>
            <a routerLink="/kaydettiklerim" routerLinkActive="secili">Kaydettiklerim</a>
            <a routerLink="/sunumlarim" routerLinkActive="secili">Sunumlarım</a>
            <a routerLink="/profil" routerLinkActive="secili">Profil</a>
            @if (k.rol === 'Yonetici') { <a routerLink="/yonetim" routerLinkActive="secili">Yönetim</a> }
          </nav>
        } @else {
          <nav class="misafir" aria-label="Hesap"><a routerLink="/giris">Giriş yap</a><a class="dugme ufak acik-renk" routerLink="/kayit">Kayıt ol</a></nav>
        }
      </div>
    </header>
    <main id="icerik" tabindex="-1" #ana><router-outlet /></main>
    <footer>
      <div class="sar alt">
        <p>Özetler yapay zeka ile hazırlanır. Karar vermeden önce kaynağın tamamına bakın.</p>
        <nav aria-label="Yasal"><a routerLink="/aydinlatma">Aydınlatma metni</a><a routerLink="/acik-riza">Açık rıza metni</a></nav>
      </div>
    </footer>
    <div class="bildiri" role="status" aria-live="polite">@if (b.ileti(); as i) { <p [class.sorun]="i.sorun">{{ i.metin }}</p> }</div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100dvh; }
    .atla { position: absolute; left: 1rem; top: -4rem; z-index: 10; padding: .6rem 1rem; background: #fff; }
    .atla:focus { top: .5rem; }
    header { background: var(--alan); color: #fff; }
    .ust { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; min-height: 3.75rem; gap: 0 1.5rem; }
    .marka { display: inline-flex; align-items: center; gap: .6rem; padding: .6rem 0; font-size: 1.15rem; font-weight: 740; font-stretch: 90%; color: #fff; text-decoration: none; }
    .marka svg { width: 1.35rem; stroke: #fff; stroke-width: 3; }
    .marka .son { stroke: #f0a064; }
    nav a { color: #fff; text-decoration: none; }
    #menu { display: none; width: 100%; padding-bottom: .75rem; }
    #menu.acik { display: grid; }
    #menu a { padding: .7rem 0; border-top: 1px solid rgb(255 255 255 / .22); }
    #menu a.secili { font-weight: 680; }
    .menu-dugme { min-height: 2.75rem; padding: 0 .9rem; font: 620 1rem var(--arayuz); color: #fff; background: none; border: 1px solid rgb(255 255 255 / .55); border-radius: 3px; }
    .misafir { display: flex; align-items: center; gap: 1.1rem; }
    .acik-renk { color: var(--alan) !important; background: #fff; border-color: #fff; }
    .acik-renk:hover { background: var(--alan-acik); }
    main { flex: 1; }
    footer { border-top: 1px solid var(--cizgi); color: var(--soluk); font-size: .875rem; }
    .alt { display: flex; flex-wrap: wrap; justify-content: space-between; gap: .5rem 2rem; padding-top: 1.1rem; padding-bottom: 1.5rem; }
    footer nav { display: flex; gap: 1.25rem; }
    footer a { color: var(--soluk); text-decoration: underline; }
    .bildiri { position: fixed; left: 50%; bottom: 1.25rem; z-index: 20; transform: translateX(-50%); width: max-content; max-width: calc(100vw - 2rem); }
    .bildiri p { padding: .75rem 1.1rem; color: #fff; background: #18212e; border-radius: 3px; }
    .bildiri p.sorun { background: var(--hata); }
    @media (min-width: 56rem) {
      .menu-dugme { display: none; }
      #menu { display: flex; width: auto; gap: 1.6rem; padding: 0; }
      #menu a { padding: 1.1rem 0 calc(1.1rem - 3px); border: 0; border-bottom: 3px solid transparent; }
      #menu a:hover { border-color: rgb(255 255 255 / .5); }
      #menu a.secili { border-color: #f0a064; }
    }
  `,
})
export class App {
  protected o = inject(Oturum);
  protected b = inject(Bildiri);
  protected acik = signal(false);
  protected gundemde = signal(false);
  private ana = viewChild.required<ElementRef<HTMLElement>>('ana');
  private yol = '';

  constructor() {
    this.o.hazir();   // giriş istemeyen sayfalarda da üst menü oturuma göre çizilir
    inject(Router).events.subscribe(e => {
      if (!(e instanceof NavigationEnd)) return;
      this.acik.set(false);
      const yeni = e.urlAfterRedirects.split(/[?#]/)[0];
      this.gundemde.set(yeni.startsWith('/brans/'));
      // Sayfa değişince odak içeriğe taşınır; ekran okuyucu yeni sayfanın başından okur.
      if (this.yol && this.yol !== yeni) this.ana().nativeElement.focus({ preventScroll: true });
      this.yol = yeni;
    });
  }
  protected icerigeGec(e: Event) { e.preventDefault(); this.ana().nativeElement.focus(); }
}
