import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../cekirdek/api';
import { Brans } from '../cekirdek/turler';

@Component({
  selector: 'app-tanitim',
  imports: [RouterLink],
  template: `
    <section class="giris"><div class="sar">
      <h1>Branşınızın gündemi, her sabah hazır</h1>
      <p>Dünyadaki eğitim haberlerini, makaleleri, akademik çalışmaları ve raporları tarıyor, branşınıza ayırıyor ve kısa Türkçe özetlere dönüştürüyoruz. İsterseniz öğretmenler odasında göstereceğiniz sunum da hazır.</p>
      <div class="yan"><a class="dugme beyaz" routerLink="/kayit">Ücretsiz kayıt ol</a><a class="giris-bag" routerLink="/giris">Hesabım var, giriş yap</a></div>
    </div></section>

    <section class="sar iki">
      <div class="alan"><h2>Alanınızdan</h2><p>Dersinizi ve öğrenci grubunuzu ilgilendiren gelişmeler: öğretim yöntemleri, araştırma sonuçları, program değişiklikleri.</p></div>
      <div class="yz"><h2>Alanınızda yapay zeka</h2><p>Yapay zekanın dersinizdeki kullanımı: yeni araçlar, sınıf denemeleri, araştırmalar, kurallar ve tartışmalar.</p></div>
    </section>

    <section class="sar bolum">
      <h2>Branşlar</h2>
      <p class="soluk">Kayıt olurken bir ya da birden çok branş seçersiniz.</p>
      <ul class="branslar">@for (b of branslar(); track b.kod) { <li>{{ b.ad }}</li> }</ul>
    </section>

    <section class="sar bolum nasil">
      <h2>Bir içerikte neler var?</h2>
      <dl>
        <div><dt>İki üç cümlelik özet</dt><dd>Haberin özünü okumak için sayfayı kaydırmanız gerekmez.</dd></div>
        <div><dt>Ayrıntılar</dt><dd>Yöntem, kapsam, sayı ve tarihler üç ile beş maddede toplanır.</dd></div>
        <div><dt>Neden önemli</dt><dd>Gelişmenin eğitim açısından anlamı tek cümleyle anlatılır.</dd></div>
        <div><dt>Kaynağın tamamı</dt><dd>Her sayfada özgün metne bağlantı vardır. Özetleri yapay zeka yazar, ikinci bir denetim kaynakla karşılaştırır.</dd></div>
        <div><dt>Günlük ve haftalık sunum</dt><dd>Branşınızın öne çıkan haberleri PDF sunum olarak iner. Kaydettiklerinizden kendi sunumunuzu da kurabilirsiniz.</dd></div>
      </dl>
      @if (kaynak()) { <p class="soluk">Şu anda {{ kaynak() }} kaynak düzenli olarak taranıyor. İçerikleri okumak için giriş yapmanız gerekir.</p> }
      <a class="dugme" routerLink="/kayit">Ücretsiz kayıt ol</a>
    </section>`,
  styles: `
    .giris { background: var(--alan); color: #fff; padding: clamp(2.5rem, 7vw, 5.5rem) 0 clamp(3rem, 8vw, 6rem); }
    h1 { max-width: 17ch; font-size: clamp(2.3rem, 1.2rem + 5vw, 4.5rem); font-stretch: 82%; font-weight: 760; line-height: 1.02; letter-spacing: -.02em; }
    .giris p { max-width: 38rem; margin: 1.5rem 0 2rem; font-family: var(--okuma); font-size: clamp(1.12rem, 1rem + .5vw, 1.35rem); line-height: 1.5; }
    .giris .yan { gap: .75rem 1.5rem; }
    .beyaz { color: var(--alan); background: #fff; border-color: #fff; }
    .beyaz:hover { background: var(--alan-acik); }
    .giris-bag { color: #fff; padding: .6rem 0; }
    .iki { display: grid; gap: 0; padding: 0; margin-top: -1.5rem; }
    .iki div { padding: 1.75rem 1.5rem 2rem; background: var(--alan-acik); }
    .iki .yz { background: var(--yz-acik); }
    .iki .alan h2 { color: var(--alan); } .iki .yz h2 { color: var(--yz); }
    .iki .alan { margin: 0; display: block; }
    .iki p { margin-top: .5rem; font-family: var(--okuma); font-size: 1.1rem; max-width: 30rem; }
    .bolum { padding-top: 3.5rem; }
    .bolum h2 { font-size: 1.7rem; margin-bottom: .3rem; }
    .branslar { margin: 1.25rem 0 0; padding: 0; list-style: none; columns: 15rem; column-gap: 2rem; }
    .branslar li { padding: .5rem 0; border-top: 1px solid var(--cizgi); break-inside: avoid; font-weight: 560; }
    dl { margin: 1.25rem 0 1.5rem; }
    dl div { display: grid; gap: .2rem 2rem; padding: 1rem 0; border-top: 1px solid var(--cizgi); }
    dt { font-weight: 680; } dd { margin: 0; font-family: var(--okuma); font-size: 1.08rem; max-width: 40rem; }
    .nasil { padding-bottom: 4.5rem; } .nasil .dugme { margin-top: 1.25rem; }
    @media (min-width: 48rem) { .iki { grid-template-columns: 1fr 1fr; padding: 0 1.1rem; } .iki div { padding: 2rem; } dl div { grid-template-columns: 15rem 1fr; } }`,
})
export class Tanitim {
  protected branslar = signal<Brans[]>([]);
  protected kaynak = signal(0);
  constructor() {
    inject(Api).al<{ branslar: Brans[]; kaynakSayisi: number }>('/tanitim').then(t => { this.branslar.set(t.branslar); this.kaynak.set(t.kaynakSayisi); }, () => {});
  }
}
