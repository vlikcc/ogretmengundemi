using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using NpgsqlTypes;

#nullable disable

namespace OgretmenGundemi.Veri.Gocler
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "Ayarlar",
                columns: table => new
                {
                    Anahtar = table.Column<string>(type: "text", nullable: false),
                    Deger = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ayarlar", x => x.Anahtar);
                });

            migrationBuilder.CreateTable(
                name: "Branslar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kod = table.Column<string>(type: "text", nullable: false),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    AnahtarSozcukler = table.Column<List<string>>(type: "text[]", nullable: false),
                    SorguTr = table.Column<string>(type: "text", nullable: false),
                    SorguEn = table.Column<string>(type: "text", nullable: false),
                    Etkin = table.Column<bool>(type: "boolean", nullable: false),
                    Sira = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branslar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FriendlyName = table.Column<string>(type: "text", nullable: true),
                    Xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Etiketler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Anahtar = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Etiketler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IslemKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Adim = table.Column<string>(type: "text", nullable: false),
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: true),
                    KaynakId = table.Column<int>(type: "integer", nullable: true),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SureMs = table.Column<int>(type: "integer", nullable: false),
                    Model = table.Column<string>(type: "text", nullable: true),
                    GirdiToken = table.Column<int>(type: "integer", nullable: false),
                    CiktiToken = table.Column<int>(type: "integer", nullable: false),
                    MaliyetUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    Basarili = table.Column<bool>(type: "boolean", nullable: false),
                    Sonuc = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IslemKayitlari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kaynaklar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Adres = table.Column<string>(type: "text", nullable: false),
                    Tur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Toplayici = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Dil = table.Column<string>(type: "text", nullable: false),
                    Ulke = table.Column<string>(type: "text", nullable: false),
                    TaramaSaat = table.Column<int>(type: "integer", nullable: false),
                    SonTarama = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SonrakiTarama = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SonIcerik = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    HataSayisi = table.Column<int>(type: "integer", nullable: false),
                    SonHata = table.Column<string>(type: "text", nullable: true),
                    Onayli = table.Column<bool>(type: "boolean", nullable: false),
                    Etkin = table.Column<bool>(type: "boolean", nullable: false),
                    GenelYayin = table.Column<bool>(type: "boolean", nullable: false),
                    BransKodlari = table.Column<List<string>>(type: "text[]", nullable: false),
                    BaglantiDeseni = table.Column<string>(type: "text", nullable: true),
                    Koken = table.Column<string>(type: "text", nullable: true),
                    Notu = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kaynaklar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanicilar",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ad = table.Column<string>(type: "text", nullable: false),
                    Eposta = table.Column<string>(type: "text", nullable: false),
                    SifreOzeti = table.Column<string>(type: "text", nullable: true),
                    Il = table.Column<string>(type: "text", nullable: false),
                    Rol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    KayitTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DogrulamaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    HariciSaglayici = table.Column<string>(type: "text", nullable: true),
                    HariciKimlik = table.Column<string>(type: "text", nullable: true),
                    GuvenlikDamgasi = table.Column<string>(type: "text", nullable: false),
                    HataliGiris = table.Column<int>(type: "integer", nullable: false),
                    KilitBitis = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TotpGizi = table.Column<string>(type: "text", nullable: true),
                    TotpEtkin = table.Column<bool>(type: "boolean", nullable: false),
                    TotpSonAdim = table.Column<long>(type: "bigint", nullable: false),
                    AydinlatmaSurumu = table.Column<string>(type: "text", nullable: false),
                    AydinlatmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AcikRizaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanicilar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Icerikler",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    KaynakId = table.Column<int>(type: "integer", nullable: false),
                    YayinciAdi = table.Column<string>(type: "text", nullable: true),
                    OzgunAdres = table.Column<string>(type: "text", nullable: false),
                    AdresAnahtari = table.Column<string>(type: "text", nullable: false),
                    OzgunBaslik = table.Column<string>(type: "text", nullable: false),
                    BaslikAnahtari = table.Column<string>(type: "text", nullable: false),
                    OzgunDil = table.Column<string>(type: "text", nullable: false),
                    Tur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    YayinTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EklenmeTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    YayinaAlinma = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Baslik = table.Column<string>(type: "text", nullable: true),
                    Ozet = table.Column<string>(type: "text", nullable: true),
                    Ayrintilar = table.Column<List<string>>(type: "text[]", nullable: false),
                    NedenOnemli = table.Column<string>(type: "text", nullable: true),
                    BolumOzetleri = table.Column<string>(type: "jsonb", nullable: false),
                    KaynakMetin = table.Column<string>(type: "text", nullable: true),
                    YalnizcaOzet = table.Column<bool>(type: "boolean", nullable: false),
                    MetinKesildi = table.Column<bool>(type: "boolean", nullable: false),
                    GorselKaynakAdresi = table.Column<string>(type: "text", nullable: true),
                    GorselDosyasi = table.Column<string>(type: "text", nullable: true),
                    PdfAdresi = table.Column<string>(type: "text", nullable: true),
                    SayfaSayisi = table.Column<int>(type: "integer", nullable: true),
                    YayimlayanKurum = table.Column<string>(type: "text", nullable: true),
                    Hassas = table.Column<bool>(type: "boolean", nullable: false),
                    OnayNedeni = table.Column<string>(type: "text", nullable: true),
                    Durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DurumNotu = table.Column<string>(type: "text", nullable: true),
                    DenemeSayisi = table.Column<int>(type: "integer", nullable: false),
                    SonrakiDeneme = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Yazan = table.Column<string>(type: "text", nullable: true),
                    EkleyenId = table.Column<Guid>(type: "uuid", nullable: true),
                    AramaMetni = table.Column<string>(type: "text", nullable: false),
                    AramaVektoru = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false, computedColumnSql: "to_tsvector('turkish', \"AramaMetni\")", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Icerikler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Icerikler_Kaynaklar_KaynakId",
                        column: x => x.KaynakId,
                        principalTable: "Kaynaklar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GunlukEtkinlikler",
                columns: table => new
                {
                    KullaniciId = table.Column<Guid>(type: "uuid", nullable: false),
                    Gun = table.Column<DateOnly>(type: "date", nullable: false),
                    AcilanIcerik = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GunlukEtkinlikler", x => new { x.KullaniciId, x.Gun });
                    table.ForeignKey(
                        name: "FK_GunlukEtkinlikler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Jetonlar",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KullaniciId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Ozet = table.Column<string>(type: "text", nullable: false),
                    SonGecerlilik = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Jetonlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Jetonlar_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KullaniciBranslari",
                columns: table => new
                {
                    KullaniciId = table.Column<Guid>(type: "uuid", nullable: false),
                    BransId = table.Column<int>(type: "integer", nullable: false),
                    Sira = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KullaniciBranslari", x => new { x.KullaniciId, x.BransId });
                    table.ForeignKey(
                        name: "FK_KullaniciBranslari_Branslar_BransId",
                        column: x => x.BransId,
                        principalTable: "Branslar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_KullaniciBranslari_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SunumIndirmeleri",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SunumId = table.Column<Guid>(type: "uuid", nullable: false),
                    KullaniciId = table.Column<Guid>(type: "uuid", nullable: true),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SunumIndirmeleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SunumIndirmeleri_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Sunumlar",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Tur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BransId = table.Column<int>(type: "integer", nullable: true),
                    SahibiId = table.Column<Guid>(type: "uuid", nullable: true),
                    Baslik = table.Column<string>(type: "text", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Hata = table.Column<string>(type: "text", nullable: true),
                    Dosya = table.Column<string>(type: "text", nullable: true),
                    SayfaSayisi = table.Column<int>(type: "integer", nullable: false),
                    DenemeSayisi = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sunumlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sunumlar_Branslar_BransId",
                        column: x => x.BransId,
                        principalTable: "Branslar",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Sunumlar_Kullanicilar_SahibiId",
                        column: x => x.SahibiId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HataBildirimleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: false),
                    BildirenId = table.Column<Guid>(type: "uuid", nullable: true),
                    Aciklama = table.Column<string>(type: "text", nullable: false),
                    Durum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    KapanmaTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HataBildirimleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HataBildirimleri_Icerikler_IcerikId",
                        column: x => x.IcerikId,
                        principalTable: "Icerikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HataBildirimleri_Kullanicilar_BildirenId",
                        column: x => x.BildirenId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "IcerikBranslari",
                columns: table => new
                {
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: false),
                    BransId = table.Column<int>(type: "integer", nullable: false),
                    IlgiPuani = table.Column<int>(type: "integer", nullable: false),
                    Bolum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OneCikarilma = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcerikBranslari", x => new { x.IcerikId, x.BransId });
                    table.ForeignKey(
                        name: "FK_IcerikBranslari_Branslar_BransId",
                        column: x => x.BransId,
                        principalTable: "Branslar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IcerikBranslari_Icerikler_IcerikId",
                        column: x => x.IcerikId,
                        principalTable: "Icerikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IcerikEtiketleri",
                columns: table => new
                {
                    EtiketlerId = table.Column<int>(type: "integer", nullable: false),
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IcerikEtiketleri", x => new { x.EtiketlerId, x.IcerikId });
                    table.ForeignKey(
                        name: "FK_IcerikEtiketleri_Etiketler_EtiketlerId",
                        column: x => x.EtiketlerId,
                        principalTable: "Etiketler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IcerikEtiketleri_Icerikler_IcerikId",
                        column: x => x.IcerikId,
                        principalTable: "Icerikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Kayitlar",
                columns: table => new
                {
                    KullaniciId = table.Column<Guid>(type: "uuid", nullable: false),
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: false),
                    KayitTarihi = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kayitlar", x => new { x.KullaniciId, x.IcerikId });
                    table.ForeignKey(
                        name: "FK_Kayitlar_Icerikler_IcerikId",
                        column: x => x.IcerikId,
                        principalTable: "Icerikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Kayitlar_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SunumIcerikleri",
                columns: table => new
                {
                    SunumId = table.Column<Guid>(type: "uuid", nullable: false),
                    IcerikId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sira = table.Column<int>(type: "integer", nullable: false),
                    Bolum = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SunumIcerikleri", x => new { x.SunumId, x.IcerikId });
                    table.ForeignKey(
                        name: "FK_SunumIcerikleri_Icerikler_IcerikId",
                        column: x => x.IcerikId,
                        principalTable: "Icerikler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SunumIcerikleri_Sunumlar_SunumId",
                        column: x => x.SunumId,
                        principalTable: "Sunumlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Branslar_Kod",
                table: "Branslar",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Etiketler_Anahtar",
                table: "Etiketler",
                column: "Anahtar",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HataBildirimleri_BildirenId",
                table: "HataBildirimleri",
                column: "BildirenId");

            migrationBuilder.CreateIndex(
                name: "IX_HataBildirimleri_Durum",
                table: "HataBildirimleri",
                column: "Durum");

            migrationBuilder.CreateIndex(
                name: "IX_HataBildirimleri_IcerikId",
                table: "HataBildirimleri",
                column: "IcerikId");

            migrationBuilder.CreateIndex(
                name: "IX_IcerikBranslari_BransId_Bolum",
                table: "IcerikBranslari",
                columns: new[] { "BransId", "Bolum" });

            migrationBuilder.CreateIndex(
                name: "IX_IcerikEtiketleri_IcerikId",
                table: "IcerikEtiketleri",
                column: "IcerikId");

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_AdresAnahtari",
                table: "Icerikler",
                column: "AdresAnahtari",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_AramaMetni",
                table: "Icerikler",
                column: "AramaMetni")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_AramaVektoru",
                table: "Icerikler",
                column: "AramaVektoru")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_BaslikAnahtari",
                table: "Icerikler",
                column: "BaslikAnahtari");

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_Durum_SonrakiDeneme",
                table: "Icerikler",
                columns: new[] { "Durum", "SonrakiDeneme" });

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_Durum_YayinaAlinma",
                table: "Icerikler",
                columns: new[] { "Durum", "YayinaAlinma" });

            migrationBuilder.CreateIndex(
                name: "IX_Icerikler_KaynakId",
                table: "Icerikler",
                column: "KaynakId");

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_IcerikId",
                table: "IslemKayitlari",
                column: "IcerikId");

            migrationBuilder.CreateIndex(
                name: "IX_IslemKayitlari_Tarih",
                table: "IslemKayitlari",
                column: "Tarih");

            migrationBuilder.CreateIndex(
                name: "IX_Jetonlar_KullaniciId",
                table: "Jetonlar",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Jetonlar_Ozet",
                table: "Jetonlar",
                column: "Ozet",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kayitlar_IcerikId",
                table: "Kayitlar",
                column: "IcerikId");

            migrationBuilder.CreateIndex(
                name: "IX_Kaynaklar_Adres",
                table: "Kaynaklar",
                column: "Adres",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kaynaklar_SonrakiTarama",
                table: "Kaynaklar",
                column: "SonrakiTarama");

            migrationBuilder.CreateIndex(
                name: "IX_KullaniciBranslari_BransId",
                table: "KullaniciBranslari",
                column: "BransId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_Eposta",
                table: "Kullanicilar",
                column: "Eposta",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_HariciSaglayici_HariciKimlik",
                table: "Kullanicilar",
                columns: new[] { "HariciSaglayici", "HariciKimlik" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SunumIcerikleri_IcerikId",
                table: "SunumIcerikleri",
                column: "IcerikId");

            migrationBuilder.CreateIndex(
                name: "IX_SunumIndirmeleri_KullaniciId",
                table: "SunumIndirmeleri",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_SunumIndirmeleri_Tarih",
                table: "SunumIndirmeleri",
                column: "Tarih");

            migrationBuilder.CreateIndex(
                name: "IX_Sunumlar_BransId_Tur_Tarih",
                table: "Sunumlar",
                columns: new[] { "BransId", "Tur", "Tarih" },
                unique: true,
                filter: "\"SahibiId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Sunumlar_Durum",
                table: "Sunumlar",
                column: "Durum");

            migrationBuilder.CreateIndex(
                name: "IX_Sunumlar_SahibiId",
                table: "Sunumlar",
                column: "SahibiId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ayarlar");

            migrationBuilder.DropTable(
                name: "DataProtectionKeys");

            migrationBuilder.DropTable(
                name: "GunlukEtkinlikler");

            migrationBuilder.DropTable(
                name: "HataBildirimleri");

            migrationBuilder.DropTable(
                name: "IcerikBranslari");

            migrationBuilder.DropTable(
                name: "IcerikEtiketleri");

            migrationBuilder.DropTable(
                name: "IslemKayitlari");

            migrationBuilder.DropTable(
                name: "Jetonlar");

            migrationBuilder.DropTable(
                name: "Kayitlar");

            migrationBuilder.DropTable(
                name: "KullaniciBranslari");

            migrationBuilder.DropTable(
                name: "SunumIcerikleri");

            migrationBuilder.DropTable(
                name: "SunumIndirmeleri");

            migrationBuilder.DropTable(
                name: "Etiketler");

            migrationBuilder.DropTable(
                name: "Icerikler");

            migrationBuilder.DropTable(
                name: "Sunumlar");

            migrationBuilder.DropTable(
                name: "Kaynaklar");

            migrationBuilder.DropTable(
                name: "Branslar");

            migrationBuilder.DropTable(
                name: "Kullanicilar");
        }
    }
}
