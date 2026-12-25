import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, Injectable, inject, provideBrowserGlobalErrorListeners } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy, provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { routes } from './app.routes';
import { oturumDustu } from './cekirdek/oturum';

@Injectable()
class SayfaBasligi extends TitleStrategy {
  private baslik = inject(Title);
  updateTitle(d: RouterStateSnapshot) {
    const b = this.buildTitle(d);
    this.baslik.setTitle(b ? `${b} – Öğretmen Gündemi` : 'Öğretmen Gündemi');
  }
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(withInterceptors([oturumDustu])),
    provideRouter(routes, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'enabled', anchorScrolling: 'enabled' })),
    { provide: TitleStrategy, useClass: SayfaBasligi },
  ],
};
