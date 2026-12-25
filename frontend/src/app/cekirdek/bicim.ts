const DILIM = 'Europe/Istanbul';
const gunAnahtari = new Intl.DateTimeFormat('en-CA', { timeZone: DILIM, dateStyle: 'short' });
const uzun = new Intl.DateTimeFormat('tr-TR', { timeZone: DILIM, day: 'numeric', month: 'long', year: 'numeric' });
const gunlu = new Intl.DateTimeFormat('tr-TR', { timeZone: DILIM, day: 'numeric', month: 'long' });
const haftaGunu = new Intl.DateTimeFormat('tr-TR', { timeZone: DILIM, weekday: 'long' });
const saatli = new Intl.DateTimeFormat('tr-TR', { timeZone: DILIM, day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
const dil = new Intl.DisplayNames('tr', { type: 'language' });

/** "2026-12-25" biçimli günler öğle vakti sayılır; saat dilimi günü kaydırmaz. */
const coz = (t: string) => new Date(t.length === 10 ? t + 'T12:00:00+03:00' : t);

export const gun = (t: string) => gunAnahtari.format(coz(t));
export const tarih = (t: string | null) => (t ? uzun.format(coz(t)) : '');
export const zaman = (t: string | null) => (t ? saatli.format(coz(t)) : '–');
export const dilAdi = (k: string) => { try { return dil.of(k) ?? k; } catch { return k; } };
export const sayi = (n: number) => n.toLocaleString('tr-TR');
export const usd = (n: number) => n.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' $';

export function gunBasligi(t: string): { ust: string; alt: string } {
  const g = gun(t), simdi = Date.now();
  if (g === gunAnahtari.format(simdi)) return { ust: 'Bugün', alt: gunlu.format(coz(t)) };
  if (g === gunAnahtari.format(simdi - 864e5)) return { ust: 'Dün', alt: gunlu.format(coz(t)) };
  return { ust: gunlu.format(coz(t)), alt: haftaGunu.format(coz(t)) };
}

export function gunlereAyir<T>(liste: T[], al: (x: T) => string): { gun: string; ust: string; alt: string; ogeler: T[] }[] {
  const s: { gun: string; ust: string; alt: string; ogeler: T[] }[] = [];
  for (const x of liste) {
    const g = gun(al(x));
    if (s.at(-1)?.gun !== g) s.push({ gun: g, ...gunBasligi(al(x)), ogeler: [] });
    s.at(-1)!.ogeler.push(x);
  }
  return s;
}

/** Kartta gösterilen tek cümle: özetin ilk cümlesi. */
export function ilkCumle(s: string): string {
  const m = s.match(/^.{40,}?[.!?…](?=\s+[A-ZÇĞİÖŞÜ"“])/s);
  return m ? m[0] : s;
}
