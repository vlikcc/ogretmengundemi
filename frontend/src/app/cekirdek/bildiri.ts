import { Injectable, signal } from '@angular/core';

/** İşlem sonucunu ekranın altında kısa süre gösterir; ekran okuyucuya da duyurulur. */
@Injectable({ providedIn: 'root' })
export class Bildiri {
  readonly ileti = signal<{ metin: string; sorun: boolean } | null>(null);
  private sayac?: ReturnType<typeof setTimeout>;
  goster(metin: string, sorun = false) {
    clearTimeout(this.sayac);
    this.ileti.set({ metin, sorun });
    this.sayac = setTimeout(() => this.ileti.set(null), sorun ? 8000 : 4000);
  }
  hata(h: unknown) { this.goster(h instanceof Error ? h.message : 'Beklenmeyen bir hata oluştu.', true); }
}
