import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Bildiri } from '../cekirdek/bildiri';
import { zaman } from '../cekirdek/bicim';
import { Bekle } from '../parca/bekle';
import { DURUMLAR } from './icerikler';

interface Satir { id: number; aciklama: string; tarih: string; kapanmaTarihi: string | null; durum: string; icerik: { id: string; baslik: string; ozgunAdres: string; durum: string; kaynak: string } }

@Component({
  selector: 'app-bildirimler',
  imports: [RouterLink, Bekle],
  template: `
    <h1>Hata bildirimleri</h1>
    <div class="yan sec" role="group" aria-label="Durum">@for (d of durumlar; track d[0]) { <button type="button" class="dugme ufak" [class.ikincil]="durum() !== d[0]" [attr.aria-pressed]="durum() === d[0]" (click)="durum.set(d[0]); yukle()">{{ d[1] }}</button> }</div>
    @if (!v()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
    @else { <ul>@for (s of v(); track s.id) { <li><div><p class="aciklama">{{ s.aciklama }}</p><p><a [routerLink]="['/yonetim/icerikler', s.icerik.id]">{{ s.icerik.baslik }}</a></p><p class="kucuk soluk">{{ s.icerik.kaynak }}, içerik durumu: {{ DURUMLAR[s.icerik.durum] }}, bildirim {{ zaman(s.tarih) }}</p></div>
        @if (s.durum === 'Acik') { <div class="yan"><button type="button" class="dugme ufak" (click)="kapat(s, 'Cozuldu')">Çözüldü</button><button type="button" class="dugme ikincil ufak" (click)="kapat(s, 'Reddedildi')">Hata yok</button></div> }</li> } @empty { <li class="soluk">Bu durumda bildirim yok.</li> }</ul>
      @if (durum() === 'Acik') { <p class="soluk kucuk">Bir içeriğe üç açık bildirim gelince içerik kendiliğinden gizlenir. Bildirimleri kapattıktan sonra İçerikler sayfasından yeniden yayımlayabilirsiniz.</p> } }`,
  styles: `.sec { margin-top: 1rem; } ul { margin: 1.25rem 0; padding: 0; list-style: none; } li { display: flex; flex-wrap: wrap; justify-content: space-between; gap: .75rem 2rem; padding: 1rem 0; border-top: 1px solid var(--cizgi); } li > div:first-child { flex: 1 1 24rem; } .aciklama { font-family: var(--okuma); font-size: 1.1rem; margin-bottom: .35rem; overflow-wrap: anywhere; }`,
})
export class Bildirimler {
  private api = inject(Api); private b = inject(Bildiri);
  protected DURUMLAR = DURUMLAR; protected zaman = zaman; protected durumlar = [['Acik', 'Açık'], ['Cozuldu', 'Çözüldü'], ['Reddedildi', 'Hata yok']];
  protected durum = signal('Acik'); protected v = signal<Satir[] | null>(null); protected hata = signal<string | null>(null);
  constructor() { this.yukle(); }
  protected yukle() { this.hata.set(null); this.api.al<Satir[]>('/yonetim/bildirimler', { durum: this.durum() }).then(v => this.v.set(v), h => this.hata.set(h.message)); }
  protected async kapat(s: Satir, durum: string) { try { await this.api.gonder(`/yonetim/bildirimler/${s.id}/kapat`, { durum }); this.v.update(v => v!.filter(x => x.id !== s.id)); this.b.goster('Bildirim kapatıldı.'); } catch (h) { this.b.hata(h); } }
}
