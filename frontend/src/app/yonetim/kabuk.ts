import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-yonetim',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="sar sayfa">
      <nav aria-label="Yönetim">
        @for (b of baglar; track b[0]) { <a [routerLink]="b[0]" routerLinkActive="secili" ariaCurrentWhenActive="page" [routerLinkActiveOptions]="{ exact: b[0] === '/yonetim' }">{{ b[1] }}</a> }
      </nav>
      <router-outlet />
    </div>`,
  styles: `
    .sar { --en: 84rem; } nav { display: flex; gap: .25rem 1.5rem; overflow-x: auto; margin-bottom: 1.75rem; border-bottom: 1px solid var(--cizgi); }
    a { flex: none; padding: .6rem 0; color: var(--soluk); text-decoration: none; border-bottom: 3px solid transparent; } a:hover { color: var(--murekkep); } .secili { color: var(--murekkep); font-weight: 680; border-color: var(--yz); }`,
})
export class Kabuk {
  protected baglar = [['/yonetim', 'Özet'], ['/yonetim/onay', 'Onay kuyruğu'], ['/yonetim/icerikler', 'İçerikler'], ['/yonetim/bildirimler', 'Hata bildirimleri'], ['/yonetim/kaynaklar', 'Kaynaklar'], ['/yonetim/branslar', 'Branşlar'], ['/yonetim/ayarlar', 'Ayarlar']];
}
