import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-bulunamadi', imports: [RouterLink],
  template: `<div class="sar dar sayfa"><h1>Sayfa bulunamadı</h1><p>Adres yanlış yazılmış ya da sayfa kaldırılmış olabilir.</p><a class="dugme" routerLink="/">Ana sayfaya git</a></div>`,
  styles: `p { margin: .75rem 0 1.5rem; }`,
})
export class Bulunamadi {}
