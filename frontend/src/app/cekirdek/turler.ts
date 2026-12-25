export interface Brans { kod: string; ad: string }
export type Tur = 'Haber' | 'Makale' | 'Dergi' | 'AkademikCalisma' | 'Rapor' | 'EkipIcerigi';
export const TURLER: { kod: Tur; ad: string }[] = [
  { kod: 'Haber', ad: 'Haber' }, { kod: 'Makale', ad: 'Makale' }, { kod: 'Dergi', ad: 'Dergi' },
  { kod: 'AkademikCalisma', ad: 'Akademik çalışma' }, { kod: 'Rapor', ad: 'Rapor' }, { kod: 'EkipIcerigi', ad: 'Ekip içeriği' },
];
export const turAdi = (t: string) => TURLER.find(x => x.kod === t)?.ad ?? t;

export interface Kullanici { ad: string; eposta: string; il: string; rol: string; totpEtkin: boolean; yonetimAcik: boolean; branslar: Brans[] }
export interface Kart {
  id: string; baslik: string; ozet: string; kaynak: string; ulke: string; yayinTarihi: string | null; yayinaAlinma: string;
  tur: Tur; gorsel: boolean; kayitli: boolean; yapayZeka: boolean; kayitTarihi: string | null;
}
export interface SunumOzeti { id: string; tur: 'Gunluk' | 'Haftalik'; tarih: string; sayfaSayisi: number; icerik: number }
export interface Akis { brans: Brans; oneCikanlar: Kart[]; icerikler: Kart[]; dahaVar: boolean; sunumlar: SunumOzeti[] | null }
export interface Suzgecler { kaynaklar: { id: number; ad: string }[]; ulkeler: string[]; etiketler: string[] }
export interface IcerikAyrinti {
  icerik: {
    id: string; baslik: string; ozet: string; ayrintilar: string[]; nedenOnemli: string; bolumOzetleri: { baslik: string; ozet: string }[]; tur: Tur;
    ozgunAdres: string; ozgunBaslik: string; ozgunDil: string; kaynak: string; ulke: string; yayinTarihi: string | null; pdfAdresi: string | null; sayfaSayisi: number | null;
    yayimlayanKurum: string | null; yalnizcaOzet: boolean; metinKesildi: boolean; gorsel: boolean; deneme: boolean; kayitli: boolean; bildirildi: boolean;
    etiketler: string[]; branslar: { kod: string; ad: string; bolum: string }[];
  };
  ilgili: Kart[];
}
export interface KisiselSunum { id: string; baslik: string; tarih: string; durum: 'Hazirlaniyor' | 'Hazir' | 'Hata'; sayfaSayisi: number; icerik: number; hata: string | null }
