import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { TURLER } from '../cekirdek/turler';

@Component({
  selector: 'app-icerik-ekle',
  imports: [FormsModule, RouterLink],
  template: `
    <p><a routerLink="/yonetim/icerikler">İçerikler</a></p><h1>İçerik ekle</h1>
    @if (eklenen()) { <div class="kutu tamam" role="status"><p>İçerik kuyruğa alındı. Özeti hazırlanınca onay kuyruğuna düşer.</p><p class="yan"><a [routerLink]="['/yonetim/icerikler', eklenen()]">İçeriği aç</a><button type="button" class="bag" (click)="eklenen.set('')">Bir tane daha ekle</button></p></div> }
    @else {
      <form (ngSubmit)="ekle()" novalidate>
        @if (hata()) { <p class="kutu sorun" role="alert">{{ hata() }}</p> }
        <div class="alan"><label for="a">Bağlantı</label><input id="a" name="a" type="url" placeholder="https://" [(ngModel)]="adres" aria-describedby="a-y"><span class="yardim" id="a-y">Haber, makale ya da rapor sayfası. PDF yüklüyorsanız boş bırakabilirsiniz.</span></div>
        <div class="alan"><label for="p">PDF</label><input id="p" type="file" accept="application/pdf" (change)="sec($event)" aria-describedby="p-y"><span class="yardim" id="p-y">En fazla 40 MB. Yüklenen PDF, yayımlanınca giriş yapan öğretmenlere açılır.</span></div>
        <div class="alan"><label for="t">Tür</label><select id="t" name="t" [(ngModel)]="tur">@for (t of turler; track t.kod) { <option [value]="t.kod">{{ t.ad }}</option> }</select></div>
        <div class="alan"><label for="b">Özgün başlık (isteğe bağlı)</label><input id="b" name="b" [(ngModel)]="baslik"></div>
        <div class="alan"><label for="y">Yayımlayan (isteğe bağlı)</label><input id="y" name="y" [(ngModel)]="yayinci"></div>
        <div class="alan"><label for="d">Yayın tarihi (isteğe bağlı)</label><input id="d" name="d" type="date" [(ngModel)]="tarih"></div>
        <button class="dugme" [disabled]="surer() || (!adres() && !dosya)">{{ surer() ? 'Yükleniyor…' : 'Kuyruğa ekle' }}</button>
      </form> }`,
  styles: `:host { display: block; max-width: 38rem; } h1 { margin: .3rem 0 1.25rem; } .kutu { margin-bottom: 1rem; } .kutu .yan { margin-top: .5rem; gap: 1.25rem; }`,
})
export class IcerikEkle {
  private api = inject(Api);
  protected turler = TURLER; protected adres = signal(''); protected tur = signal('EkipIcerigi'); protected baslik = signal(''); protected yayinci = signal(''); protected tarih = signal('');
  protected hata = signal(''); protected eklenen = signal(''); protected surer = signal(false); protected dosya?: File;
  protected sec(e: Event) { this.dosya = (e.target as HTMLInputElement).files?.[0]; }
  protected async ekle() {
    const f = new FormData();
    for (const [a, d] of Object.entries({ adres: this.adres(), tur: this.tur(), baslik: this.baslik(), yayinci: this.yayinci(), tarih: this.tarih() })) f.set(a, d ?? '');
    if (this.dosya) f.set('pdf', this.dosya);
    this.surer.set(true); this.hata.set('');
    try { this.eklenen.set((await this.api.gonder<{ id: string }>('/yonetim/icerikler', f)).id); this.adres.set(''); this.baslik.set(''); this.yayinci.set(''); this.tarih.set(''); this.dosya = undefined; }
    catch (h) { this.hata.set((h as Error).message); }
    this.surer.set(false);
  }
}
