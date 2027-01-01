# Kişisel Bütçe Hesaplama

![Testler](https://github.com/MehmetKaraman17/kisisel-butce-harcama/actions/workflows/test.yml/badge.svg)

Gelir ve gider işlemlerini kategori bazında takip eden, kategori limitlerine göre bütçe uyarıları üreten ve aylık özet raporları sunan katmanlı bir C# konsol uygulamasıdır. Bireysel harcamalarını kontrol altında tutmak ve dönemlik nakit akışını görmek isteyen kullanıcılar için geliştirilmiştir.

**Alan:** Kişisel Bütçe Hesaplama · **Geliştiren:** MehmetKaraman17

İleri Programlama I (C# · .NET 10) dersinin dönem projesi olarak geliştirildi.

## Çalıştırma

.NET 10 SDK gerekir (`dotnet --version`).

```
dotnet run --project src/Uygulama
```

Testler:

```
dotnet test
```

## Örnek kullanım

```
=== KİŞİSEL BÜTÇE HESAPLAMA ===
1) Gelir ekle
2) Gider ekle
3) İşlemleri listele / filtrele
4) İşlem sil
5) Kategorileri yönet
6) Aylık bakiye özeti
7) Kategori bazlı harcama ve limit raporu
8) Ayın en yüksek harcamaları
9) İşlem güncelle
10) Limit uyarı geçmişini görüntüle
11) Önceki ayla harcama karşılaştırması
0) Çıkış
Seçiminiz: 1

--- GELİR EKLE ---
  [1] Maaş
  [2] Burs
  [3] Ek Gelir
Kategori ID: 1
Tutar (TL): 28000
Açıklama: Aralık maaşı
Tarih (gg.aa.yyyy, bugün için boş bırakın): 01.12.2026
İşlem eklendi: #1 · 28.000,00 TL · Yüksek Gelir

Seçiminiz: 2

--- GİDER EKLE ---
  [4] Gıda (Aylık limit: 6.000,00 TL)
  [5] Ulaşım (Aylık limit: 2.000,00 TL)
  [6] Fatura (Aylık limit: 3.000,00 TL)
  [7] Eğitim (Aylık limit: 2.500,00 TL)
  [8] Eğlence (Aylık limit: 1.500,00 TL)
  [9] Diğer
Kategori ID: 4
Tutar (TL): 5200
Açıklama: Aylık market alışverişi
Tarih (gg.aa.yyyy, bugün için boş bırakın): 10.12.2026
[!] LİMİT UYARISI: 'Gıda' (12/2026) harcaması 5.200,00 TL / 6.000,00 TL (%86,7)
İşlem eklendi: #2 · 5.200,00 TL · Yüksek Gider

Seçiminiz: 6
Dönem (aa.yyyy, bu ay için boş bırakın [12.2026]): 12.2026

--- AYLIK BAKİYE ÖZETİ (12/2026) ---
Toplam Gelir  : 28.000,00 TL
Toplam Gider  : 6.050,00 TL
Net Bakiye    : 21.950,00 TL
İşlem Sayısı  : 3
Ortalama Gider: 3.025,00 TL

Seçiminiz: 7
Dönem (aa.yyyy, bu ay için boş bırakın [12.2026]): 12.2026

--- KATEGORİ BAZLI HARCAMA RAPORU (12/2026) ---
Gıda         |   5.200,00 TL (1 işlem) | Limit: 6.000,00 TL (%86,7) | Kalan: 800,00 TL | Durum: Uyari
Ulaşım       |     850,00 TL (1 işlem) | Limit: 2.000,00 TL (%42,5) | Kalan: 1.150,00 TL | Durum: Rahat

Seçiminiz: 8
Dönem (aa.yyyy, bu ay için boş bırakın [12.2026]): 12.2026
Kaç harcama gösterilsin (varsayılan 5): 3

--- EN YÜKSEK 3 HARCAMA (12/2026) ---
1.   5.200,00 TL | 10.12.2026 | [Yüksek Gider] Aylık market alışverişi
2.     850,00 TL | 11.12.2026 | [Orta Gider] Aylık otobüs kartı
```

## Mimari

| Proje | Sorumluluk |
| ----- | ---------- |
| `src/Cekirdek` | Alan kayıtları (`Kategori`, `Islem`, rapor ve olay kayıtları), iş kuralları (`ButceKurallari`), servisler (`KategoriServisi`, `ButceServisi`, `RaporServisi`), `IDepo<T>`, `Sonuc<T>`, `ButceAyarlari` ve uyarı kuyruğu/geçmişi arayüzleri (`ILimitUyariKuyrugu`, `ILimitUyariGecmisi`) |
| `src/Altyapi` | `IDepo<T>` için JSON dosya deposu (`JsonDepo<T>`), `DepoAyarlari` ve `Channel<LimitUyariOlayi>` tabanlı arka plan uyarı kanalı/işleyicisi (`LimitUyariKanali`, `LimitUyariIsleyici`) |
| `src/Uygulama` | Generic Host, bağımlılık enjeksiyonu kayıtları (`Program.cs`), arka plan hizmeti (`LimitUyariArkaPlanHizmeti`), özel öznitelikli konsol menüsü (`Menu.cs`, `MenuKomutuAttribute.cs`, `MenuKomutToplayici.cs`), `appsettings.json` |
| `tests/Testler` | Bellek içi sahte depo (`SahteDepo<T>`), `Channel<T>` arka plan işleyicisi, yansıma komut toplayıcısı ve rapor başarım/bellek ölçümü için xUnit birim testleri |

İş mantığı tamamen `Cekirdek` katmanında toplanmıştır. `KategoriServisi` gelir ve gider kategorilerini (`IDepo<Kategori>`) ve aylık limitlerini yönetir; `ButceServisi` işlemleri (`IDepo<Islem>`) kaydeder, yapılandırmadaki (`appsettings.json`) azami işlem tutarı ve uyarı eşiği kurallarını uygular ve aylık limit eşiğine ulaşıldığında ya da aşıldığında `LimitUyarisiTetiklendi` olayını yayımlar. `RaporServisi` ise LINQ ile kategori bazlı gruplama, tarih/tür/kategori filtreleme, en yüksek harcamalar ve aylık bakiye özetini üretir. `ButceKurallari` sınıfındaki `switch` ifadeleri ilişkisel ve özellik desenleriyle bütçe durumunu ve işlem etiketini sınıflandırır.

Hata yönetiminde üç durum birbirinden ayrılmıştır: programcı hataları ve geçersiz servis/rapor parametreleri için koruma cümleleri (`ArgumentNullException`, `ArgumentOutOfRangeException`, `ArgumentException`), tanımsız enum durumları için `InvalidOperationException`, kullanıcının olağan iş kuralı ihlalleri için ise `Sonuc<T>` (`Basarili<T>` / `Hatali<T>`) döndürülür. Konsoldan alınan metin girdileri `TryParse` kalıbıyla ayrıştırılır.

## Artı puan

**12. hafta · Eşzamanlılık (`Channel<T>` ile arka plan bildirimi):**

Bir gider eklendiğinde veya güncellendiğinde kategori aylık limiti uyarı eşiğine (%80) ulaşırsa ya da aşılırsa, `ButceServisi` konsol akışını bekletmeden uyarıyı sınırlı bir `Channel<LimitUyariOlayi>` kuyruğuna gönderir. Uygulama yaşam döngüsüne bağlı çalışan `BackgroundService`, kuyruktaki uyarıları arka planda sırayla okuyup `veri/limit-uyarilari.log` dosyasına tarih-saatle kaydeder ve uygulama kapanırken kuyruktaki bekleyen uyarıları tamamlayarak temiz biçimde durur. Kullanıcı kaydettiği uyarı geçmişini menüdeki `10) Limit uyarı geçmişini görüntüle` seçeneğinden okuyabilir.

- **Kuyruk ve geçmiş soyutlamaları:** `src/Cekirdek/ILimitUyariKuyrugu.cs`, `src/Cekirdek/ButceServisi.cs`
- **`Channel<T>` ve arka plan dosya işleyici:** `src/Altyapi/LimitUyariKanali.cs`, `src/Altyapi/LimitUyariIsleyici.cs`
- **Barındırılan arka plan hizmeti ve DI kaydı:** `src/Uygulama/LimitUyariArkaPlanHizmeti.cs`, `src/Uygulama/Program.cs`, `src/Uygulama/Menu.cs`
- **Birim testleri:** `tests/Testler/LimitUyariKanaliTestleri.cs` (sıralı arka plan yazımı, boş geçmiş, iptal belirteci ve `ButceServisi` entegrasyonu)

**13. hafta · Yansıma ve öznitelik (özel öznitelikle menü komutlarını toplama):**

Konsol menüsündeki sabit `switch` bloğu ve elle listelenen menü satırları kaldırıldı. Her menü komutu özel `[MenuKomutu(anahtar, baslik, sira)]` özniteliğiyle işaretlenir; `MenuKomutToplayici`, yansımayla (`MethodInfo.GetCustomAttribute` ve `CreateDelegate`) işaretli metotları toplayıp sıraya dizer, çakışan anahtarları ve hatalı metot imzalarını başlangıçta yakalar.

- **Öznitelik ve yansıma toplayıcı:** `src/Uygulama/MenuKomutuAttribute.cs`, `src/Uygulama/MenuKomutToplayici.cs`
- **Kullanıldığı yer:** `src/Uygulama/Menu.cs` (tüm 11 menü komutu)
- **Birim testleri:** `tests/Testler/MenuKomutToplayiciTestleri.cs` (sıralı toplama ve çağırma, çakışan anahtar, yanlış imza, geçersiz öznitelik ve gerçek `Menu` doğrulaması)

**14. hafta · Başarım ve bellek (`AylikBakiyeOzeti` raporunun ölçülüp iyileştirilmesi):**

`RaporServisi.AylikBakiyeOzetiAsync` metodunun ilk sürümü, seçilen aya ait işlemleri ve giderleri iki ayrı ara `List<Islem>` koleksiyonuna kopyalayıp aynı veri üzerinde toplam 5 geçiş yapıyordu. Bu hesaplama `CollectionsMarshal.AsSpan` (`ReadOnlySpan<Islem>`) kullanılarak tek geçişli ve ara bellek ayırmayan `RaporServisi.AylikBakiyeHesapla` metoduna dönüştürüldü (diğer üç rapor LINQ sorgusu olarak korundu).

50.000 işlem üzerinde (`Release`, 20 tekrar ortalaması, `GC.GetAllocatedBytesForCurrentThread` + `Stopwatch`):

| Sürüm | Ayrılan bellek | Ortalama süre |
| ----- | -------------- | ------------- |
| Önce (çok geçişli LINQ + 2 ara liste) | 360.594 bayt | 1,812 ms |
| Sonra (`ReadOnlySpan<Islem>` tek geçiş) | 98 bayt | 0,238 ms |

- **İyileştirilen rapor:** `src/Cekirdek/RaporServisi.cs` (`AylikBakiyeOzetiAsync`, `AylikBakiyeHesapla`)
- **Doğruluk ve bellek ölçüm testleri:** `tests/Testler/RaporBasarimTestleri.cs` (eski LINQ sürümüyle sonuç eşitliği, ayrılan bayt karşılaştırması, boş liste ve koruma cümleleri)

## Yapay zekâ kullanımı

Bu projede yapay zekâ araçlarını nasıl kullandığım [`YAPAY-ZEKA.md`](YAPAY-ZEKA.md) dosyasında.
