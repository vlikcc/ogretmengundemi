import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { map } from 'rxjs';
import { Api } from '../cekirdek/api';
import { sayi } from '../cekirdek/bicim';
import { Brans, Kart } from '../cekirdek/turler';
import { Bekle } from '../parca/bekle';
import { KartParcasi } from '../parca/kart';
import { SUZGEC_ALANLARI, Suzgec } from '../parca/suzgec';

interface Sonuc { toplam: number; icerikler: Kart[]; dahaVar: boolean }

@Component({
  selector: 'app-ara',
  imports: [FormsModule, Suzgec, KartParcasi, Bekle],
  template: `
    <div class="sar sayfa">
      <h1>Ara</h1>
      <form role="search" (ngSubmit)="git({ q: q() || undefined })"><label class="gizli" for="q">Aranacak sözcükler</label><input id="q" name="q" type="search" placeholder="Örneğin okuma becerisi" [(ngModel)]="q"><button class="dugme">Ara</button></form>
      <div class="brans"><label for="b">Branş</label><select id="b" [ngModel]="sorgu()['brans'] ?? ''" (ngModelChange)="git({ brans: $event || undefined })"><option value="">Tüm branşlar</option>@for (b of branslar(); track b.kod) { <option [value]="b.kod">{{ b.ad }}</option> }</select></div>
      <app-suzgec [sorgu]="sorgu()" [brans]="sorgu()['brans']" />
      @if (!aramaVar()) { <p class="soluk not">Başlık, özet ve etiketlerde arar. Türkçe karakter kullanmasanız da bulur.</p> }
      @else if (!s() || hata()) { <app-bekle [hata]="hata()" (yenile)="yukle()" /> }
      @else {
        <p class="sayac" role="status">{{ sayi(s()!.toplam) }} sonuç</p>
        <div class="liste" [style.opacity]="surer() ? .6 : 1">@for (k of s()!.icerikler; track k.id) { <app-kart [k]="k" (kayit)="k.kayitli = $event" /> } @empty { <div class="bos"><h2>Sonuç bulunamadı</h2><p>Daha genel bir sözcük deneyin ya da süzgeçleri kaldırın.</p></div> }</div>
        @if (s()!.dahaVar) { <button type="button" class="dugme ikincil" [disabled]="surer()" (click)="dahaFazla()">Daha fazla sonuç göster</button> }
      }
    </div>`,
  styles: `
    .sayfa { max-width: 56rem; } form { display: flex; gap: .5rem; margin: 1.1rem 0 1rem; } form input { flex: 1; min-width: 0; font-size: 1.1rem; }
    .brans { display: flex; align-items: center; gap: .7rem; margin-bottom: .75rem; } .brans label { font-weight: 620; } .brans select { width: auto; max-width: 100%; min-width: 0; }
    .not { margin-top: 1.5rem; } .sayac { margin: 1.25rem 0 .5rem; font-weight: 620; } .liste app-kart { border-top: 1px solid var(--cizgi); } .liste { margin-bottom: 1.25rem; }`,
})
export class Ara {
  private api = inject(Api); private r = inject(Router);
  protected sayi = sayi;
  protected sorgu = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map(p => Object.fromEntries(p.keys.map(k => [k, p.get(k) ?? undefined])))), { requireSync: true });
  protected q = signal('');
  protected branslar = signal<Brans[]>([]);
  protected s = signal<Sonuc | null>(null);
  protected hata = signal<string | null>(null); protected surer = signal(false);
  protected aramaVar = computed(() => !!this.sorgu()['q'] || !!this.sorgu()['brans'] || SUZGEC_ALANLARI.some(a => this.sorgu()[a]));
  private sira = 0;
  constructor() {
    this.api.al<Brans[]>('/branslar').then(b => this.branslar.set(b), () => {});
    effect(() => { const s = this.sorgu(); untracked(() => { this.q.set(s['q'] ?? ''); if (this.aramaVar()) this.yukle(); }); });
  }
  protected git(d: Record<string, string | undefined>) { this.r.navigate([], { queryParams: d, queryParamsHandling: 'merge' }); }
  protected async yukle(atla = 0) {
    const n = ++this.sira;
    this.hata.set(null); this.surer.set(true);
    try {
      const y = await this.api.al<Sonuc>('/ara', { ...this.sorgu(), atla });
      if (n === this.sira) this.s.set(atla ? { ...y, icerikler: [...this.s()!.icerikler, ...y.icerikler] } : y);
    } catch (h) { if (n === this.sira) this.hata.set((h as Error).message); }
    if (n === this.sira) this.surer.set(false);
  }
  protected dahaFazla() { this.yukle(this.s()!.icerikler.length); }
}
