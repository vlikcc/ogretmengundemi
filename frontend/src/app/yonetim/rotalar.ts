import { Routes } from '@angular/router';
import { Kabuk } from './kabuk';

export const rotalar: Routes = [{
  path: '', component: Kabuk, children: [
    { path: '', pathMatch: 'full', title: 'Yönetim özeti', loadComponent: () => import('./ozet').then(m => m.Ozet) },
    { path: 'onay', title: 'Onay kuyruğu', data: { onay: true }, loadComponent: () => import('./icerikler').then(m => m.Icerikler) },
    { path: 'icerikler', title: 'İçerikler', loadComponent: () => import('./icerikler').then(m => m.Icerikler) },
    { path: 'icerikler/ekle', title: 'İçerik ekle', loadComponent: () => import('./icerik-ekle').then(m => m.IcerikEkle) },
    { path: 'icerikler/:id', title: 'İçerik düzenle', loadComponent: () => import('./icerik-duzenle').then(m => m.IcerikDuzenle) },
    { path: 'bildirimler', title: 'Hata bildirimleri', loadComponent: () => import('./bildirimler').then(m => m.Bildirimler) },
    { path: 'kaynaklar', title: 'Kaynaklar', loadComponent: () => import('./kaynaklar').then(m => m.Kaynaklar) },
    { path: 'branslar', title: 'Branşlar', loadComponent: () => import('./branslar').then(m => m.Branslar) },
    { path: 'ayarlar', title: 'Ayarlar', loadComponent: () => import('./ayarlar').then(m => m.Ayarlar) },
  ],
}];
