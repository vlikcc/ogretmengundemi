import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api, Sorun } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { Oturum } from '../cekirdek/oturum';
import { Brans, Kullanici } from '../cekirdek/turler';
import { BransSecici } from '../parca/brans-secici';

@Component({
  selector: 'app-profil',
  imports: [FormsModule, RouterLink, BransSecici],
  template: `
    <div class="sar sayfa ic">
      <div class="ust-alt"><h1>Profil</h1><button type="button" class="dugme ikincil" (click)="cik()">Çıkış yap</button></div>
      <form (ngSubmit)="kaydet()" novalidate>
        <h2>Bilgilerim</h2>
        <div class="alan"><span class="etiket">E-posta</span><span>{{ k.eposta }}</span></div>
        <div class="alan"><label for="ad">Ad soyad</label><input id="ad" name="ad" autocomplete="name" [(ngModel)]="ad" [attr.aria-invalid]="!!h()['ad']" aria-describedby="ad-h"><span class="hata" id="ad-h">{{ h()['ad'] }}</span></div>
        <div class="alan"><label for="il">Görev yaptığınız il</label><select id="il" name="il" [(ngModel)]="il">@for (i of iller(); track i) { <option>{{ i }}</option> }</select></div>
        <app-brans-secici [branslar]="branslar()" [(secili)]="secili" [hata]="h()['branslar']" />
        <button class="dugme">Değişiklikleri kaydet</button>
      </form>
      <form (ngSubmit)="sifreDegistir()" novalidate>
        <h2>Şifre</h2>
        <input class="gizli" type="email" autocomplete="username" [value]="k.eposta" tabindex="-1" aria-hidden="true" readonly>
        <div class="alan"><label for="eski">Şu anki şifre</label><input id="eski" name="eski" type="password" autocomplete="current-password" [(ngModel)]="eski" aria-describedby="eski-h"><span class="hata" id="eski-h">{{ h()['eski'] }}</span></div>
        <div class="alan"><label for="yeni">Yeni şifre</label><input id="yeni" name="yeni" type="password" autocomplete="new-password" [(ngModel)]="yeni" aria-describedby="yeni-y yeni-h"><span class="yardim" id="yeni-y">En az 10 karakter. Diğer cihazlardaki oturumlarınız kapanır.</span><span class="hata" id="yeni-h">{{ h()['yeni'] }}</span></div>
        <button class="dugme ikincil" [disabled]="!eski() || !yeni()">Şifreyi değiştir</button>
      </form>
      @if (k.rol === 'Yonetici') { <section><h2>İki adımlı doğrulama</h2><p>{{ k.totpEtkin ? 'Açık. Girişte doğrulama uygulamanızdaki kod istenir.' : 'Yönetim paneli için gereklidir.' }}</p>@if (!k.totpEtkin) { <a routerLink="/iki-adim">Kur</a> }</section> }
      <section><h2>Hesabı sil</h2><p>Hesabınız, kayıtlarınız ve kişisel sunumlarınız hemen silinir. Bu işlem geri alınamaz.</p><button type="button" class="dugme tehlike" (click)="d.showModal()">Hesabımı sil</button></section>
      <dialog #d aria-labelledby="sil-b"><form class="silme" (ngSubmit)="sil()"><h2 id="sil-b">Hesabınız kalıcı olarak silinsin mi?</h2><div class="alan"><label for="silsifre">Onaylamak için şifrenizi yazın</label><input id="silsifre" name="silsifre" type="password" autocomplete="current-password" [(ngModel)]="silSifre" aria-describedby="sil-h"><span class="hata" id="sil-h" role="alert">{{ h()['sifre'] }}</span></div><div class="yan"><button class="dugme tehlike" [disabled]="!silSifre()">Hesabımı sil</button><button type="button" class="dugme ikincil" (click)="d.close()">Vazgeç</button></div></form></dialog>
    </div>`,
  styles: `.ic { max-width: 42rem; } form, section { margin-top: 2rem; padding-top: 1.25rem; border-top: 1px solid var(--cizgi); } h2 { margin-bottom: 1rem; } section p { margin-bottom: .9rem; } .silme { margin: 0; padding: 0; border: 0; } .hata:empty { display: none; }`,
})
export class Profil {
  private api = inject(Api); private o = inject(Oturum); private r = inject(Router); private b = inject(Bildiri);
  protected k = this.o.kisi()!;
  protected branslar = signal<Brans[]>([]); protected iller = signal<string[]>([this.k.il]);
  protected ad = signal(this.k.ad); protected il = signal(this.k.il); protected secili = signal(this.k.branslar.map(b => b.kod));
  protected eski = signal(''); protected yeni = signal(''); protected silSifre = signal('');
  protected h = signal<Record<string, string>>({});
  constructor() { this.api.al<{ branslar: Brans[]; iller: string[] }>('/tanitim').then(t => { this.branslar.set(t.branslar); this.iller.set(t.iller); }, h => this.b.hata(h)); }

  private async dene(is: () => Promise<void>) {
    this.h.set({});
    try { await is(); } catch (x) { const s = x as Sorun; this.h.set(s.alanlar ?? {}); if (!Object.keys(s.alanlar ?? {}).length) this.b.hata(s); }
  }
  protected kaydet() { return this.dene(async () => { this.o.kisi.set(await this.api.yaz<Kullanici>('/hesap/profil', { ad: this.ad(), il: this.il(), branslar: this.secili() })); this.b.goster('Bilgileriniz kaydedildi.'); }); }
  protected sifreDegistir() { return this.dene(async () => { await this.api.gonder('/hesap/sifre', { eski: this.eski(), yeni: this.yeni() }); this.eski.set(''); this.yeni.set(''); this.b.goster('Şifreniz değişti.'); }); }
  protected sil() { return this.dene(async () => { await this.api.gonder('/hesap/sil', { sifre: this.silSifre() }); this.o.kisi.set(null); await this.r.navigateByUrl('/'); this.b.goster('Hesabınız silindi.'); }); }
  protected async cik() { try { await this.o.cik(); await this.r.navigateByUrl('/'); } catch (h) { this.b.hata(h); } }
}
