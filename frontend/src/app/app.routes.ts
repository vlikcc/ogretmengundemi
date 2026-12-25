import { Routes } from '@angular/router';
import { girisGerekli, yalnizcaMisafir, yonetici } from './cekirdek/oturum';

export const routes: Routes = [
  { path: '', pathMatch: 'full', canActivate: [yalnizcaMisafir], loadComponent: () => import('./sayfa/tanitim').then(m => m.Tanitim) },
  { path: 'giris', title: 'Giriş', canActivate: [yalnizcaMisafir], loadComponent: () => import('./sayfa/giris').then(m => m.Giris) },
  { path: 'kayit', title: 'Kayıt', canActivate: [yalnizcaMisafir], loadComponent: () => import('./sayfa/kayit').then(m => m.Kayit) },
  { path: 'dogrula', title: 'E-posta doğrulama', loadComponent: () => import('./sayfa/dogrula').then(m => m.Dogrula) },
  { path: 'sifremi-unuttum', title: 'Şifremi unuttum', loadComponent: () => import('./sayfa/sifre').then(m => m.SifremiUnuttum) },
  { path: 'sifre-yenile', title: 'Şifre yenileme', loadComponent: () => import('./sayfa/sifre').then(m => m.SifreYenile) },
  { path: 'aydinlatma', title: 'Aydınlatma metni', loadComponent: () => import('./sayfa/hukuki').then(m => m.Aydinlatma) },
  { path: 'acik-riza', title: 'Açık rıza metni', loadComponent: () => import('./sayfa/hukuki').then(m => m.AcikRiza) },
  {
    path: '', canActivate: [girisGerekli], children: [
      { path: 'brans/:kod', title: 'Gündem', loadComponent: () => import('./sayfa/akis').then(m => m.AkisSayfasi) },
      { path: 'brans/:kod/sunumlar', title: 'Sunum arşivi', loadComponent: () => import('./sayfa/sunumlar').then(m => m.SunumArsivi) },
      { path: 'icerik/:id', title: 'İçerik', loadComponent: () => import('./sayfa/icerik').then(m => m.IcerikSayfasi) },
      { path: 'ara', title: 'Arama', loadComponent: () => import('./sayfa/ara').then(m => m.Ara) },
      { path: 'kaydettiklerim', title: 'Kaydettiklerim', loadComponent: () => import('./sayfa/kaydettiklerim').then(m => m.Kaydettiklerim) },
      { path: 'sunumlarim', title: 'Sunumlarım', loadComponent: () => import('./sayfa/sunumlar').then(m => m.Sunumlarim) },
      { path: 'sunumlarim/yeni', title: 'Yeni sunum', loadComponent: () => import('./sayfa/sunum-yeni').then(m => m.SunumYeni) },
      { path: 'profil', title: 'Profil', loadComponent: () => import('./sayfa/profil').then(m => m.Profil) },
      { path: 'iki-adim', title: 'İki adımlı doğrulama', loadComponent: () => import('./sayfa/iki-adim').then(m => m.IkiAdim) },
    ],
  },
  { path: 'yonetim', canActivate: [yonetici], loadChildren: () => import('./yonetim/rotalar').then(m => m.rotalar) },
  { path: '**', title: 'Sayfa bulunamadı', loadComponent: () => import('./sayfa/bulunamadi').then(m => m.Bulunamadi) },
];
