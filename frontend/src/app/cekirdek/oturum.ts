import { HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { tap } from 'rxjs';
import { Api } from './api';
import { Kullanici } from './turler';

@Injectable({ providedIn: 'root' })
export class Oturum {
  private api = inject(Api);
  readonly kisi = signal<Kullanici | null>(null);
  readonly ilkBrans = computed(() => '/brans/' + (this.kisi()?.branslar[0]?.kod ?? 'sinif'));
  private yuklendi?: Promise<void>;

  hazir() {
    return this.yuklendi ??= this.api.al<Kullanici | null>('/hesap/ben').then(k => this.kisi.set(k), () => { this.yuklendi = undefined; });
  }
  async cik() {
    await this.api.gonder('/hesap/cikis');
    this.kisi.set(null);
  }
}

/** Yalnızca site içindeki bir yola dönülür. */
export const guvenliDonus = (d: string | null) => (d && /^\/(?![/\\])/.test(d) ? d : null);

export const girisGerekli: CanActivateFn = async (_, durum) => {
  const o = inject(Oturum), r = inject(Router);
  await o.hazir();
  return o.kisi() ? true : r.createUrlTree(['/giris'], { queryParams: { donus: durum.url } });
};
export const yalnizcaMisafir: CanActivateFn = async yol => {
  const o = inject(Oturum), r = inject(Router);
  await o.hazir();
  return o.kisi() ? r.parseUrl(guvenliDonus(yol.queryParamMap.get('donus')) ?? o.ilkBrans()) : true;
};
export const yonetici: CanActivateFn = async (_, durum) => {
  const o = inject(Oturum), r = inject(Router);
  await o.hazir();
  const k = o.kisi();
  if (!k) return r.createUrlTree(['/giris'], { queryParams: { donus: durum.url } });
  if (k.rol !== 'Yonetici') return r.parseUrl(o.ilkBrans());
  return k.yonetimAcik ? true : r.createUrlTree(['/iki-adim'], { queryParams: { donus: durum.url } });
};

/** Oturum başka bir yerde kapandıysa kullanıcı kaldığı sayfaya dönecek biçimde girişe gönderilir. */
export const oturumDustu: HttpInterceptorFn = (istek, sonraki) => {
  const o = inject(Oturum), r = inject(Router);
  return sonraki(istek).pipe(tap({
    error: h => {
      if (h.status === 401 && o.kisi() && !istek.url.startsWith('/api/hesap/')) {
        o.kisi.set(null);
        r.navigate(['/giris'], { queryParams: { donus: r.url } });
      }
    },
  }));
};
