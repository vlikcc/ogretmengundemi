import { Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Oturum, guvenliDonus } from '../cekirdek/oturum';
import { Kullanici } from '../cekirdek/turler';

@Component({
  selector: 'app-iki-adim',
  imports: [FormsModule],
  template: `
    <div class="sar dar sayfa"><h1>İki adımlı doğrulama</h1>
      @if (o.kisi()!.totpEtkin) {
        @if (o.kisi()!.yonetimAcik) { <p class="kutu tamam">Açık. Girişte doğrulama uygulamanızdaki kod istenir.</p> }
        @else { <p class="kutu uyari">Bu oturum kodla açılmamış. Yönetim paneli için çıkış yapıp kodla yeniden giriş yapın.</p><button type="button" class="dugme" (click)="yenidenGir()">Çıkış yap ve yeniden gir</button> }
      } @else {
        <p>Yönetim paneli için şifreye ek olarak telefonunuzdaki doğrulama uygulamasının ürettiği kod istenir. Google Authenticator, Microsoft Authenticator ya da benzeri bir uygulama kullanabilirsiniz.</p>
        @if (!kur()) { <button type="button" class="dugme" (click)="baslat()">Kuruluma başla</button> }
        @else {
          <ol><li>Uygulamada yeni hesap ekleyip bu kodu okutun.<img [src]="kur()!.qr" width="220" height="220" alt="Doğrulama uygulaması için QR kod"><span class="soluk kucuk">Okutamıyorsanız elle girin: <code>{{ kur()!.giz }}</code></span></li><li>Uygulamanın gösterdiği 6 haneli kodu yazın.</li></ol>
          <form (ngSubmit)="onayla()"><div class="alan"><label for="kod">Doğrulama kodu</label><input id="kod" name="kod" inputmode="numeric" autocomplete="one-time-code" maxlength="6" [(ngModel)]="kod"></div><button class="dugme" [disabled]="kod().length !== 6">Doğrulamayı aç</button></form>
        }
      }
      @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
    </div>`,
  styles: `p, .dugme { margin-top: 1rem; } form .dugme { margin: 0; } ol { padding-left: 1.2rem; } li { margin: 1rem 0; } img { display: block; margin: .75rem 0; } code { overflow-wrap: anywhere; }`,
})
export class IkiAdim {
  readonly donus = input<string>();
  protected o = inject(Oturum); private api = inject(Api); private r = inject(Router);
  protected kur = signal<{ giz: string; qr: string } | null>(null); protected kod = signal(''); protected hata = signal('');
  protected baslat() { this.api.gonder<{ giz: string; qr: string }>('/hesap/iki-adim/kur').then(k => this.kur.set(k), h => this.hata.set(h.message)); }
  protected async onayla() {
    this.hata.set('');
    try { this.o.kisi.set(await this.api.gonder<Kullanici>('/hesap/iki-adim/onayla', { kod: this.kod() })); await this.r.navigateByUrl(guvenliDonus(this.donus() ?? null) ?? '/yonetim'); }
    catch (h) { this.hata.set((h as Error).message); }
  }
  protected async yenidenGir() { await this.o.cik(); await this.r.navigate(['/giris'], { queryParams: { donus: this.donus() ?? '/yonetim' } }); }
}
