import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Api } from './api';
import { gunlereAyir, ilkCumle } from './bicim';
import { guvenliDonus } from './oturum';
import { Kaydet } from '../parca/kart';

describe('guvenliDonus', () => {
  it('yalnızca site içi adrese izin verir', () => {
    expect(guvenliDonus('/icerik/1?a=b')).toBe('/icerik/1?a=b');
    for (const k of ['//kotu.test', '/\\kotu.test', 'https://kotu.test', 'javascript:alert(1)', '', null]) expect(guvenliDonus(k)).toBeNull();
  });
});

describe('gunlereAyir', () => {
  it('günü Türkiye saatine göre belirler', () => {
    // 21.30 UTC, Türkiye'de ertesi gün 00.30'dur.
    const g = gunlereAyir(['2026-03-02T21:30:00Z', '2026-03-02T20:30:00Z'], x => x);
    expect(g.map(x => [x.gun, x.ust, x.alt])).toEqual([['2026-03-03', '3 Mart', 'Salı'], ['2026-03-02', '2 Mart', 'Pazartesi']]);
  });
});

describe('ilkCumle', () => {
  it('kısaltmada ve kısa girişte kesmez', () => {
    expect(ilkCumle('Okullarda okuma becerileri son beş yılda düzenli olarak arttı. İkinci cümle.')).toBe('Okullarda okuma becerileri son beş yılda düzenli olarak arttı.');
    expect(ilkCumle('Tek cümle.')).toBe('Tek cümle.');
  });
});

describe('Kaydet', () => {
  it('kaydettikten sonra geri alınabilir', async () => {
    const cagri: string[] = [];
    TestBed.configureTestingModule({ providers: [{ provide: Api, useValue: { yaz: async (y: string) => { cagri.push('yaz ' + y); }, sil: async (y: string) => { cagri.push('sil ' + y); } } }] });
    const f = TestBed.createComponent(Kaydet);
    const r: ComponentRef<Kaydet> = f.componentRef;
    r.setInput('id', '1'); r.setInput('baslik', 'Haber'); r.setInput('kayitli', false);
    await f.whenStable();
    const d: HTMLButtonElement = f.nativeElement.querySelector('button');
    d.click(); await f.whenStable();
    expect(d.getAttribute('aria-pressed')).toBe('true');
    expect(d.disabled).toBe(false);
    d.click(); await f.whenStable();
    expect(cagri).toEqual(['yaz /kayitlar/1', 'sil /kayitlar/1']);
  });
});
