import { Component, inject, signal } from '@angular/core';
import { Api } from '../cekirdek/api';

const taslak = `<p class="kutu uyari">Bu metin taslaktır. Yayına çıkmadan önce veri sorumlusunun unvanı ve adresi eklenmeli, metin hukukçu tarafından incelenmelidir.</p>`;

@Component({
  selector: 'app-aydinlatma',
  template: `
    <div class="sar sayfa metin"><h1>Aydınlatma metni</h1>${taslak}
      <h2>Hangi verileri işliyoruz?</h2><p>Ad soyad, e-posta adresi, branş, görev yapılan il, şifrenizin geri döndürülemeyen özeti, kaydettiğiniz içerikler, oluşturduğunuz sunumlar, sunum indirmeleri, hata bildirimleri ve günde kaç içerik açtığınız.</p>
      <h2>Ne için kullanıyoruz?</h2><p>Hesabınızı açmak ve korumak, branşınıza uygun içeriği göstermek, kayıtlarınızı saklamak ve hizmetin ne kadar kullanıldığını toplu sayılarla ölçmek için.</p>
      <h2>Kimlerle paylaşıyoruz?</h2><p>Kişisel verileriniz reklam amacıyla paylaşılmaz. Yapay zeka sağlayıcısına kullanıcı verisi gönderilmez, yalnızca haber metinleri gönderilir. Sunucu ve e-posta hizmeti sağlayıcıları verileri yalnızca hizmeti yürütmek için işler.</p>
      <h2>Ne kadar saklıyoruz?</h2><p>Hesabınız açık olduğu sürece. Hesabınızı sildiğinizde adınız, e-postanız, kayıtlarınız ve kişisel sunumlarınız hemen silinir; hata bildirimleri ve indirme sayıları kimliğinizle ilişkisi kesilerek kalır.</p>
      <h2>Çerezler</h2><p>Yalnızca oturumunuzu açık tutan zorunlu bir çerez kullanılır. Reklam ya da izleme çerezi yoktur.</p>
      <h2>Haklarınız</h2><p>6698 sayılı Kişisel Verilerin Korunması Kanunu’nun 11. maddesi uyarınca verilerinize erişme, düzeltilmesini ya da silinmesini isteme ve işlenmesine itiraz etme hakkınız vardır. Bilgilerinizi Profil sayfasından değiştirebilir, hesabınızı aynı sayfadan silebilirsiniz.@if (iletisim()) { Başvuru adresi: <a [href]="'mailto:' + iletisim()">{{ iletisim() }}</a> }</p>
    </div>`,
  styles: `.kutu { margin: 1.25rem 0; font-family: var(--arayuz); font-size: 1rem; }`,
})
export class Aydinlatma {
  protected iletisim = signal('');
  constructor() { inject(Api).al<{ iletisim: string }>('/tanitim').then(t => this.iletisim.set(t.iletisim ?? ''), () => {}); }
}

@Component({
  selector: 'app-acik-riza',
  template: `
    <div class="sar sayfa metin"><h1>Açık rıza metni</h1>${taslak}
      <p>Ad soyad, e-posta, branş ve il bilgilerimin; kaydettiğim içeriklerin, oluşturduğum sunumların ve kullanım sayılarımın bana branşıma uygun eğitim gündemi sunulması amacıyla işlenmesine, bu amaçla sınırlı olarak sunucu ve e-posta hizmeti sağlayıcılarına aktarılmasına açık rıza veriyorum.</p>
      <p>Rızamı dilediğim zaman Profil sayfasından hesabımı silerek geri alabileceğimi biliyorum.</p>
    </div>`,
  styles: `.kutu { margin: 1.25rem 0; font-family: var(--arayuz); font-size: 1rem; }`,
})
export class AcikRiza {}
