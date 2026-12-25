import { Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';

@Component({
  selector: 'app-sifremi-unuttum',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="sar dar sayfa"><h1>Şifremi unuttum</h1>
      @if (tamam()) { <p class="kutu tamam" role="status">Bu adresle bir hesap varsa şifre yenileme bağlantısı gönderdik. Bağlantı 1 saat geçerlidir.</p> }
      @else {
        <form (ngSubmit)="gonder()" novalidate>
          @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
          <div class="alan"><label for="eposta">E-posta</label><input id="eposta" name="eposta" type="email" autocomplete="username" [(ngModel)]="eposta"></div>
          <button class="dugme" [disabled]="!eposta()">Yenileme bağlantısı gönder</button>
        </form> }
      <p class="alt"><a routerLink="/giris">Giriş sayfasına dön</a></p></div>`,
  styles: `form, .kutu { margin-top: 1.5rem; } .alt { margin-top: 1.75rem; }`,
})
export class SifremiUnuttum {
  private api = inject(Api);
  protected eposta = signal(''); protected tamam = signal(false); protected hata = signal('');
  protected gonder() { this.api.gonder('/hesap/sifre-unuttum', { eposta: this.eposta() }).then(() => this.tamam.set(true), h => this.hata.set(h.message)); }
}

@Component({
  selector: 'app-sifre-yenile',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="sar dar sayfa"><h1>Yeni şifre belirle</h1>
      @if (tamam()) { <p class="kutu tamam" role="status">Şifreniz değişti. Diğer cihazlardaki oturumlarınız kapatıldı.</p><a class="dugme" routerLink="/giris">Giriş yap</a> }
      @else {
        <form (ngSubmit)="kaydet()" novalidate>
          @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
          <div class="alan"><label for="sifre">Yeni şifre</label><input id="sifre" name="sifre" type="password" autocomplete="new-password" [(ngModel)]="sifre" aria-describedby="s-y"><span class="yardim" id="s-y">En az 10 karakter.</span></div>
          <button class="dugme" [disabled]="!sifre()">Şifreyi değiştir</button>
        </form>
        <p class="alt"><a routerLink="/sifremi-unuttum">Yeni bağlantı iste</a></p> }</div>`,
  styles: `form { margin-top: 1.5rem; } .kutu { margin: 1.5rem 0; } .alt { margin-top: 1.75rem; }`,
})
export class SifreYenile {
  readonly jeton = input<string>();
  private api = inject(Api);
  protected sifre = signal(''); protected tamam = signal(false); protected hata = signal('');
  protected kaydet() {
    this.api.gonder('/hesap/sifre-yenile', { jeton: this.jeton(), sifre: this.sifre() }).then(() => this.tamam.set(true), (h: Sorun) => this.hata.set(h.alanlar['sifre'] ?? h.message));
  }
}
