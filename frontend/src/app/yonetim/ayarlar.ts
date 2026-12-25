import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { Bekle } from '../parca/bekle';

interface Ayar { anahtar: string; ad: string; aciklama: string; tur: 'sayi' | 'acikKapali' | 'metin'; varsayilan: string; deger: string }

@Component({
  selector: 'app-ayarlar',
  imports: [FormsModule, Bekle],
  template: `
    <h1>Ayarlar</h1>
    @if (!v()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
    @for (a of v(); track a.anahtar) {
      <form (ngSubmit)="kaydet(a)">
        @if (a.tur === 'acikKapali') { <label class="onay"><input type="checkbox" [name]="a.anahtar" [ngModel]="a.deger === 'true'" (ngModelChange)="a.deger = $event ? 'true' : 'false'"><span><b>{{ a.ad }}</b></span></label> }
        @else { <label [for]="a.anahtar"><b>{{ a.ad }}</b></label> }
        <p class="soluk" [id]="a.anahtar + '-y'">{{ a.aciklama }}</p>
        @if (a.tur === 'sayi') { <input class="kisa" [id]="a.anahtar" [name]="a.anahtar" inputmode="decimal" [(ngModel)]="a.deger" [attr.aria-describedby]="a.anahtar + '-y'"> }
        @if (a.tur === 'metin') { <textarea [id]="a.anahtar" [name]="a.anahtar" [(ngModel)]="a.deger" [attr.aria-describedby]="a.anahtar + '-y'"></textarea> }
        <button class="dugme ikincil ufak">Kaydet<span class="gizli">: {{ a.ad }}</span></button>
      </form> }`,
  styles: `:host { display: block; max-width: 46rem; } form { display: grid; gap: .45rem; justify-items: start; padding: 1.25rem 0; border-top: 1px solid var(--cizgi); } h1 { margin-bottom: 1.25rem; } .kisa { max-width: 9rem; } textarea { min-height: 8rem; }`,
})
export class Ayarlar {
  private api = inject(Api); private b = inject(Bildiri);
  protected v = signal<Ayar[] | null>(null); protected hata = signal<string | null>(null);
  constructor() { this.yukle(); }
  protected yukle() { this.hata.set(null); this.api.al<Ayar[]>('/yonetim/ayarlar').then(v => this.v.set(v), h => this.hata.set(h.message)); }
  protected async kaydet(a: Ayar) { try { await this.api.yaz('/yonetim/ayarlar/' + a.anahtar, { deger: String(a.deger) }); this.b.goster('Ayar kaydedildi.'); } catch (h) { this.b.hata(h); } }
}
