import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

type Sorgu = Record<string, string | number | boolean | null | undefined>;

/** Sunucunun döndürdüğü sorun: genel ileti ve alan bazında hatalar. */
export class Sorun extends Error {
  constructor(message: string, readonly kod: number, readonly alanlar: Record<string, string> = {}, readonly govde: Record<string, unknown> = {}) { super(message); }
}

@Injectable({ providedIn: 'root' })
export class Api {
  private http = inject(HttpClient);

  al<T>(yol: string, sorgu: Sorgu = {}) { return this.istek<T>('GET', yol, undefined, sorgu); }
  gonder<T = void>(yol: string, govde: unknown = {}) { return this.istek<T>('POST', yol, govde); }
  yaz<T = void>(yol: string, govde: unknown = {}) { return this.istek<T>('PUT', yol, govde); }
  sil(yol: string) { return this.istek<void>('DELETE', yol); }

  private async istek<T>(yontem: string, yol: string, govde?: unknown, sorgu: Sorgu = {}): Promise<T> {
    const params: Record<string, string> = {};
    for (const [a, d] of Object.entries(sorgu)) if (d !== null && d !== undefined && d !== '') params[a] = String(d);
    try {
      return await firstValueFrom(this.http.request<T>(yontem, '/api' + yol, { body: govde, params }));
    } catch (h) {
      throw cevir(h);
    }
  }
}

function cevir(h: unknown): Sorun {
  if (!(h instanceof HttpErrorResponse)) return new Sorun('Beklenmeyen bir hata oluştu.', 0);
  if (h.status === 0) return new Sorun('Sunucuya ulaşılamadı. İnternet bağlantınızı denetleyip yeniden deneyin.', 0);
  const g = (h.error && typeof h.error === 'object' ? h.error : {}) as { title?: string; errors?: Record<string, string[]> };
  if (g.errors) {
    const alanlar = Object.fromEntries(Object.entries(g.errors).map(([a, d]) => [a, d[0]]));
    return new Sorun('İşaretli alanları düzeltin.', h.status, alanlar);
  }
  const genel = h.status === 404 ? 'Aradığınız kayıt bulunamadı.' : 'İşlem tamamlanamadı. Biraz sonra yeniden deneyin.';
  // Çerçevenin kendi İngilizce iletileri gösterilmez.
  const ileti = g.title && !/^[A-Z][a-z]+( [A-Z]?[a-z]+)*\.?$/.test(g.title) ? g.title : genel;
  return new Sorun(ileti, h.status, {}, g);
}
