# Öğretmen Gündemi

Eğitim haberlerini, makaleleri, akademik çalışmaları ve raporları toplayan, branşlara ayıran, Türkçe özetleyen ve sunuma dönüştüren site.

## Çalıştırma

Gerekli olan yalnızca Docker.

```bash
cp .env.example .env
```

`.env` içinde `VT_SIFRE` ve `YONETICI_EPOSTA` alanlarını doldurun, sonra:

```bash
docker compose up -d --build
```

| Adres | Ne var? |
| --- | --- |
| http://localhost:8080 | Site |
| http://localhost:8025 | Geliştirmede giden e-postalar (doğrulama bağlantısı burada) |

`YONETICI_EPOSTA` ile kayıt olup e-postayı doğrulayan hesap yönetici olur. Yönetim paneli ilk girişte iki adımlı doğrulama kurdurur.

## Yapay zeka

`YZ_SAGLAYICI` değerini `Gemini`, `Claude` ya da `Yerel` yapıp ilgili anahtarı yazın ve `docker compose up -d` komutunu yeniden çalıştırın. Deneme modunda hazırlanan içerikler kendiliğinden yeniden işlenir.

- **Deneme** modu yapay zeka kullanmaz: yalnızca Türkçe kaynaklardan cümle seçer, yabancı içerik kuyrukta bekler.
- Sınıflandırma, yazım ve denetim adımları ayrı sağlayıcı ve model kullanabilir: `YapayZeka__Adimlar__Siniflandirma__Saglayici`, `…__Model`, `…__GirdiFiyati`, `…__CiktiFiyati`.
- Model adları ve gider hesabında kullanılan birim fiyatlar `backend/src/OgretmenGundemi/appsettings.json` içindedir. Fiyat değişince burayı güncelleyin.
- Günlük harcama sınırı yönetim panelindeki Ayarlar sayfasından değişir (başlangıç: 3 USD).
- Claude seçilirse, reddedilen istek sunucu tarafında başka bir Claude modeline aktarılır. `claude-opus-5-6` 30 günlük veri saklama gerektirir.

## Canlı ortam

`.env` içinde `COMPOSE_FILE` satırını açın, "Yalnızca canlı ortam" bölümünü doldurun ve alan adını sunucuya yönlendirin. Caddy HTTPS sertifikasını kendisi alır.

### Dokploy

Dokploy'da "Compose" servisi açıp dosya yolunu `./docker-compose.dokploy.yml` yapın. Alan adını `og-web` servisine, 8080 portuna bağlayın. Environment bölümü:

| Değişken | Açıklama |
| --- | --- |
| `VT_SIFRE` | Veritabanı şifresi. İlk kurulumdan sonra değiştirmeyin. |
| `ALAN_ADI` | Başında `https://` olmadan alan adı |
| `YONETICI_EPOSTA` | Yönetici olacak hesabın adresi; o adresle kayıt olmadan önce girin |
| `EPOSTA_SUNUCU`, `EPOSTA_PORT`, `EPOSTA_KULLANICI`, `EPOSTA_SIFRE`, `EPOSTA_GONDEREN` | SMTP bilgileri. Boşken doğrulama e-postası gitmez, kimse hesap açamaz. |
| `CLAUDE_ANAHTAR` | Boşken kaynaklar taranır, içerik kuyrukta bekler. |

Değişikliklerden sonra "Deploy" düğmesine basın.

Yayından önce:

- Aydınlatma ve açık rıza metinleri taslaktır (`frontend/src/app/sayfa/hukuki.ts`). Hukukçu incelemesinden sonra güncelleyin.
- Haber görsellerinin kullanımı için karar verin. Ayarlar sayfasındaki anahtar görselleri bütün sitede ve sunumlarda kapatır.
- Yedek alın. Veritabanı yedeği:

```bash
docker compose exec -T veritabani pg_dump -U ogretmengundemi ogretmengundemi | gzip > yedek.sql.gz
```

Görseller ve PDF'ler `dosyalar` biriminde ya da ayarladığınız S3 deposundadır; onları da yedekleyin.

## Nasıl çalışır?

Aynı imaj iki görevle çalışır. `web` istekleri yanıtlar. `isci` kaynakları tarar, içeriği işler, 05.30'dan sonra sunumları hazırlar.

```text
kaynak → tekrar denetimi → tam metin → sınıflandırma → yazım → doğruluk denetimi → yayın ya da onay kuyruğu
```

| Klasör | İçerik |
| --- | --- |
| `backend/src/OgretmenGundemi/Hat` | Toplama, tam metin, yapay zeka adımları |
| `…/Sunumlar` | Sunum seçimi, slayt tasarımı, PDF |
| `…/Hesap`, `…/Akis`, `…/Yonetim` | API uçları |
| `…/Tohum` | Branşlar ve başlangıç kaynakları |
| `frontend/src/app` | Angular arayüzü |

`Tohum/*.json` ilk kurulumda okunur; sonra kaynaklar yönetim panelinden düzenlenir. Dosyaya yeni satır eklerseniz `Veri/Tohumlayici.cs` içindeki `Surum` değerini artırın: yalnızca eksikler eklenir, paneldeki düzenlemeler korunur.

## Geliştirme

.NET 10 SDK ve Node 26 gerekir.

```bash
docker compose up -d veritabani gotenberg eposta
```

```bash
cd backend/src/OgretmenGundemi && ConnectionStrings__Veritabani="Host=localhost;Port=5442;Database=ogretmengundemi;Username=ogretmengundemi;Password=<VT_SIFRE>" Pdf__Adres=http://localhost:3010 YapayZeka__Saglayici=Deneme dotnet run --urls http://localhost:8080
```

```bash
cd frontend && npm ci && npm start
```

Testler (sunucu testleri geçici bir PostgreSQL konteyneri açar):

```bash
cd backend && dotnet test
```

```bash
cd frontend && npx ng test --watch=false
```
