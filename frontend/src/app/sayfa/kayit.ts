import { Component, ElementRef, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';
import { Brans } from '../cekirdek/turler';
import { BransSecici } from '../parca/brans-secici';

@Component({
  selector: 'app-kayit',
  imports: [FormsModule, RouterLink, BransSecici],
  template: `
    <div class="sar sayfa ic">
      @if (tamam()) {
        <h1 tabindex="-1">E-postanızı doğrulayın</h1>
        <p class="metin">{{ eposta() }} adresine bir bağlantı gönderdik. Bağlantıyı açınca hesabınız etkinleşir ve giriş yapmış olursunuz.</p>
        <p class="soluk kucuk">Birkaç dakika içinde gelmezse istenmeyen posta klasörüne bakın.</p>
        @if (yenilendi()) { <p role="status"><b>Bağlantı yeniden gönderildi.</b></p> } @else { <button type="button" class="dugme ikincil" (click)="yeniden()">Bağlantıyı yeniden gönder</button> }
      } @else {
        <h1>Kayıt ol</h1>
        <form (ngSubmit)="kaydol()" novalidate>
          @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
          <div class="alan"><label for="ad">Ad soyad</label><input id="ad" name="ad" autocomplete="name" [(ngModel)]="ad" [attr.aria-invalid]="!!h()['ad']" aria-describedby="ad-h"><span class="hata" id="ad-h">{{ h()['ad'] }}</span></div>
          <div class="alan"><label for="eposta">E-posta</label><input id="eposta" name="eposta" type="email" autocomplete="email" [(ngModel)]="eposta" [attr.aria-invalid]="!!h()['eposta']" aria-describedby="ep-h"><span class="hata" id="ep-h">{{ h()['eposta'] }}</span></div>
          <div class="alan"><label for="sifre">Şifre</label><input id="sifre" name="sifre" type="password" autocomplete="new-password" [(ngModel)]="sifre" [attr.aria-invalid]="!!h()['sifre']" aria-describedby="s-y s-h"><span class="yardim" id="s-y">En az 10 karakter.</span><span class="hata" id="s-h">{{ h()['sifre'] }}</span></div>
          <div class="alan"><label for="il">Görev yaptığınız il</label><select id="il" name="il" autocomplete="address-level1" [(ngModel)]="il" [attr.aria-invalid]="!!h()['il']" aria-describedby="il-h"><option value="">Seçin</option>@for (i of iller(); track i) { <option>{{ i }}</option> }</select><span class="hata" id="il-h">{{ h()['il'] }}</span></div>
          <app-brans-secici [branslar]="branslar()" [(secili)]="secili" [hata]="h()['branslar']" />
          <div class="alan"><label class="onay duz"><input type="checkbox" name="aydinlatma" [(ngModel)]="aydinlatma"><span><a routerLink="/aydinlatma" target="_blank">Aydınlatma metnini</a> okudum.</span></label><span class="hata">{{ h()['aydinlatma'] }}</span></div>
          <div class="alan"><label class="onay duz"><input type="checkbox" name="riza" [(ngModel)]="acikRiza"><span>Kişisel verilerimin <a routerLink="/acik-riza" target="_blank">açık rıza metninde</a> anlatılan biçimde işlenmesine rıza veriyorum.</span></label><span class="hata">{{ h()['acikRiza'] }}</span></div>
          <button class="dugme" [disabled]="surer()">{{ surer() ? 'Kaydediliyor…' : 'Kayıt ol' }}</button>
        </form>
        <p class="alt"><a routerLink="/giris" [queryParams]="{ donus: donus() }">Zaten hesabım var</a></p>
      }
    </div>`,
  styles: `.ic { max-width: 42rem; } form { margin-top: 1.5rem; } .kutu { margin-bottom: 1.15rem; } .duz { font-weight: 400 !important; } .hata:empty { display: none; } .alt { margin-top: 1.75rem; } .metin { margin: 1rem 0; } .dugme.ikincil { margin-top: 1.25rem; }`,
})
export class Kayit {
  readonly donus = input<string>();
  private api = inject(Api);
  private el = inject<ElementRef<HTMLElement>>(ElementRef);
  protected branslar = signal<Brans[]>([]);
  protected iller = signal<string[]>([]);
  protected ad = signal(''); protected eposta = signal(''); protected sifre = signal(''); protected il = signal('');
  protected secili = signal<string[]>([]);
  protected aydinlatma = signal(false); protected acikRiza = signal(false);
  protected h = signal<Record<string, string>>({});
  protected hata = signal(''); protected surer = signal(false); protected tamam = signal(false); protected yenilendi = signal(false);

  constructor() {
    this.api.al<{ branslar: Brans[]; iller: string[] }>('/tanitim').then(t => { this.branslar.set(t.branslar); this.iller.set(t.iller); }, h => this.hata.set(h.message));
  }
  protected async kaydol() {
    this.surer.set(true); this.hata.set(''); this.h.set({});
    try {
      await this.api.gonder('/hesap/kayit', { ad: this.ad(), eposta: this.eposta(), sifre: this.sifre(), il: this.il(), branslar: this.secili(), aydinlatma: this.aydinlatma(), acikRiza: this.acikRiza(), donus: this.donus() });
      this.tamam.set(true);
      setTimeout(() => { scrollTo(0, 0); this.el.nativeElement.querySelector('h1')?.focus(); });
    } catch (x) {
      const s = x as Sorun;
      this.h.set(s.alanlar); this.hata.set(s.message);
      setTimeout(() => (this.el.nativeElement.querySelector('[aria-invalid=true]') as HTMLElement | null ?? this.el.nativeElement.querySelector('.kutu.sorun'))?.focus());
    } finally { this.surer.set(false); }
  }
  protected async yeniden() {
    await this.api.gonder('/hesap/dogrulama-gonder', { eposta: this.eposta(), donus: this.donus() }).then(() => this.yenilendi.set(true), x => this.hata.set(x.message));
  }
}
