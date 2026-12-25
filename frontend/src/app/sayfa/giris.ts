import { Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';
import { Oturum, guvenliDonus } from '../cekirdek/oturum';
import { Kullanici } from '../cekirdek/turler';

@Component({
  selector: 'app-giris',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="sar dar sayfa">
      <h1>Giriş yap</h1>
      @if (donus()) { <p class="soluk not">Açmak istediğiniz sayfa girişten sonra açılır.</p> }
      <form (ngSubmit)="gir()" novalidate>
        @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
        @if (dogrulama()) {
          <div class="kutu uyari" role="alert"><p>E-posta adresinizi henüz doğrulamadınız. Gelen kutunuzdaki bağlantıyı açın.</p>
            @if (gonderildi()) { <p><b>Yeni bağlantı gönderildi.</b></p> } @else { <button type="button" class="bag" (click)="yeniden()">Bağlantıyı yeniden gönder</button> }</div>
        }
        @if (!kodIste()) {
          <div class="alan"><label for="eposta">E-posta</label><input id="eposta" name="eposta" type="email" autocomplete="username" required [(ngModel)]="eposta"></div>
          <div class="alan"><label for="sifre">Şifre</label><input id="sifre" name="sifre" type="password" autocomplete="current-password" required [(ngModel)]="sifre"></div>
        } @else {
          <div class="alan"><label for="kod">Doğrulama kodu</label><input id="kod" name="kod" inputmode="numeric" autocomplete="one-time-code" maxlength="6" [(ngModel)]="kod" aria-describedby="kod-y"><span class="yardim" id="kod-y">Doğrulama uygulamanızdaki 6 haneli kodu yazın.</span></div>
        }
        <button class="dugme" [disabled]="surer()">{{ surer() ? 'Giriş yapılıyor…' : 'Giriş yap' }}</button>
      </form>
      <p class="alt"><a routerLink="/sifremi-unuttum">Şifremi unuttum</a><a routerLink="/kayit" [queryParams]="{ donus: donus() }">Hesabım yok, kayıt olacağım</a></p>
    </div>`,
  styles: `.not { margin-top: .5rem; } form { margin-top: 1.5rem; } .kutu { margin-bottom: 1.15rem; } .alt { display: flex; flex-wrap: wrap; gap: .6rem 1.75rem; margin-top: 1.75rem; }`,
})
export class Giris {
  readonly donus = input<string>();
  private api = inject(Api);
  private o = inject(Oturum);
  private r = inject(Router);
  protected eposta = signal('');
  protected sifre = signal('');
  protected kod = signal('');
  protected kodIste = signal(false);
  protected hata = signal('');
  protected dogrulama = signal(false);
  protected gonderildi = signal(false);
  protected surer = signal(false);

  protected async gir() {
    if (!this.eposta() || !this.sifre()) { this.hata.set('E-posta adresinizi ve şifrenizi yazın.'); return; }
    this.surer.set(true); this.hata.set(''); this.dogrulama.set(false);
    try {
      this.o.kisi.set(await this.api.gonder<Kullanici>('/hesap/giris', { eposta: this.eposta(), sifre: this.sifre(), kod: this.kod().trim() || null }));
      await this.r.navigateByUrl(guvenliDonus(this.donus() ?? null) ?? this.o.ilkBrans());
    } catch (h) {
      const s = h as Sorun;
      if (s.govde?.['ikiAdimGerekli']) this.kodIste.set(true);
      else if (s.govde?.['dogrulamaGerekli']) this.dogrulama.set(true);
      else this.hata.set(s.message);
    } finally { this.surer.set(false); }
  }
  protected async yeniden() {
    try { await this.api.gonder('/hesap/dogrulama-gonder', { eposta: this.eposta(), donus: this.donus() }); this.gonderildi.set(true); }
    catch (h) { this.hata.set((h as Error).message); }
  }
}
