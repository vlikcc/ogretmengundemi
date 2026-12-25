import { Component, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Oturum, guvenliDonus } from '../cekirdek/oturum';
import { Kullanici } from '../cekirdek/turler';

@Component({
  selector: 'app-dogrula',
  imports: [RouterLink],
  template: `
    <div class="sar dar sayfa">
      @if (hata()) { <h1>Doğrulama yapılamadı</h1><p class="aciklama">{{ hata() }}</p><a class="dugme" routerLink="/giris">Giriş sayfasına git</a> }
      @else { <h1>E-postanızı doğrulayın</h1><p class="aciklama">Hesabınızı etkinleştirmek için düğmeye basın.</p><button type="button" class="dugme" [disabled]="surer()" (click)="dogrula()">{{ surer() ? 'Doğrulanıyor…' : 'Hesabımı etkinleştir' }}</button> }
    </div>`,
  styles: `.aciklama { margin: .75rem 0 1.5rem; }`,
})
export class Dogrula {
  readonly jeton = input<string>();
  readonly donus = input<string>();
  private api = inject(Api); private o = inject(Oturum); private r = inject(Router);
  protected hata = signal(''); protected surer = signal(false);

  // Bağlantıyı önizleyen e-posta tarayıcıları jetonu tüketmesin diye doğrulama düğmeyle yapılır.
  protected async dogrula() {
    this.surer.set(true);
    try {
      this.o.kisi.set(await this.api.gonder<Kullanici>('/hesap/dogrula', { jeton: this.jeton() }));
      await this.r.navigateByUrl(guvenliDonus(this.donus() ?? null) ?? this.o.ilkBrans(), { replaceUrl: true });
    } catch (h) { this.hata.set((h as Error).message); }
    this.surer.set(false);
  }
}
