import { Component, computed, input, model, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Brans } from '../cekirdek/turler';

/** Çoklu branş seçimi. İlk seçilen branş girişten sonra açılan sayfadır. */
@Component({
  selector: 'app-brans-secici',
  imports: [FormsModule],
  template: `
    <fieldset [attr.aria-describedby]="hata() ? 'brans-hata' : 'brans-yardim'">
      <legend>Branşınız</legend>
      <p class="yardim" id="brans-yardim">{{ secili().length ? 'Seçilen: ' + adlar() + '. İlk sıradaki, giriş yapınca açılır.' : 'Birden çok branş seçebilirsiniz.' }}</p>
      <div class="liste">
        @for (b of branslar(); track b.kod) {
          <label class="onay"><input type="checkbox" [checked]="secili().includes(b.kod)" (change)="degistir(b.kod)"><span>{{ b.ad }}</span></label>
        }
      </div>
      @if (hata()) { <p class="hata" id="brans-hata">{{ hata() }}</p> }
    </fieldset>`,
  styles: `
    .yardim { color: var(--soluk); font-size: .875rem; margin-bottom: .5rem; }
    .liste { display: grid; grid-template-columns: repeat(auto-fill, minmax(14.5rem, 1fr)); border: 1px solid var(--kontrol); border-radius: 3px; padding: .5rem .8rem; }
    label { padding: .5rem 0; cursor: pointer; }`,
})
export class BransSecici {
  readonly branslar = input.required<Brans[]>();
  readonly secili = model.required<string[]>();
  readonly hata = input<string>();
  protected adlar = computed(() => this.secili().map(k => this.branslar().find(b => b.kod === k)?.ad ?? k).join(', '));
  protected degistir(kod: string) { this.secili.update(s => s.includes(kod) ? s.filter(x => x !== kod) : [...s, kod]); }
}
