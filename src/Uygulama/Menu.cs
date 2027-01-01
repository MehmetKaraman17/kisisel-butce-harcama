using System.Globalization;
using Cekirdek;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Uygulama;

// Konsol menüsü yalnızca kullanıcı etkileşimini yönetir; iş kuralları Cekirdek'te durur.
public sealed class Menu
{
    private static readonly CultureInfo TurkceKultur = CultureInfo.GetCultureInfo("tr-TR");

    private readonly KategoriServisi _kategoriler;
    private readonly ButceServisi _butce;
    private readonly RaporServisi _raporlar;
    private readonly ILimitUyariGecmisi _uyariGecmisi;
    private readonly ButceAyarlari _ayarlar;
    private readonly ILogger<Menu> _gunluk;
    private readonly IReadOnlyList<MenuKomutu> _komutlar;
    private readonly Dictionary<string, MenuKomutu> _komutHaritasi;

    public Menu(
        KategoriServisi kategoriler,
        ButceServisi butce,
        RaporServisi raporlar,
        ILimitUyariGecmisi uyariGecmisi,
        IOptions<ButceAyarlari> ayarlar,
        ILogger<Menu> gunluk)
    {
        ArgumentNullException.ThrowIfNull(kategoriler);
        ArgumentNullException.ThrowIfNull(butce);
        ArgumentNullException.ThrowIfNull(raporlar);
        ArgumentNullException.ThrowIfNull(uyariGecmisi);
        ArgumentNullException.ThrowIfNull(ayarlar);
        ArgumentNullException.ThrowIfNull(gunluk);

        _kategoriler = kategoriler;
        _butce = butce;
        _raporlar = raporlar;
        _uyariGecmisi = uyariGecmisi;
        _ayarlar = ayarlar.Value;
        _gunluk = gunluk;
        _komutlar = MenuKomutToplayici.Topla(this);
        _komutHaritasi = _komutlar.ToDictionary(k => k.Anahtar, StringComparer.Ordinal);
    }

    public async Task CalistirAsync(CancellationToken iptal)
    {
        _gunluk.LogInformation("Kişisel bütçe uygulaması başladı");
        _butce.LimitUyarisiTetiklendi += LimitUyarisiYazdir;

        try
        {
            await _kategoriler.VarsayilanKategorileriYukleAsync(iptal);

            while (!iptal.IsCancellationRequested)
            {
                Console.WriteLine();
                Console.WriteLine("=== KİŞİSEL BÜTÇE HESAPLAMA ===");
                foreach (var komut in _komutlar)
                {
                    Console.WriteLine($"{komut.Anahtar}) {komut.Baslik}");
                }

                Console.WriteLine("0) Çıkış");
                Console.Write("Seçiminiz: ");

                string? secim = Console.ReadLine();
                if (secim is null or "0")
                {
                    break;
                }

                if (_komutHaritasi.TryGetValue(secim.Trim(), out var secilen))
                {
                    await secilen.CalistirAsync(iptal);
                }
                else
                {
                    Console.WriteLine("Geçersiz seçim.");
                }
            }
        }
        finally
        {
            _butce.LimitUyarisiTetiklendi -= LimitUyarisiYazdir;
            _gunluk.LogInformation("Kişisel bütçe uygulaması kapanıyor");
        }
    }

    private void LimitUyarisiYazdir(object? sender, LimitUyariOlayi olay)
    {
        string baslik = olay.Durum == ButceDurumu.Asildi ? "LİMİT AŞILDI" : "LİMİT UYARISI";
        Console.WriteLine(
            $"[!] {baslik}: '{olay.Kategori.Ad}' ({olay.Ay:00}/{olay.Yil}) " +
            $"harcaması {TutarBicimle(olay.ToplamHarcama)} / {TutarBicimle(olay.Limit)} " +
            $"(%{olay.KullanimYuzdesi.ToString("N1", TurkceKultur)})");
    }

    [MenuKomutu("1", "Gelir ekle", 1)]
    private Task GelirEkleAsync(CancellationToken iptal) => IslemEkleAsync(IslemTuru.Gelir, iptal);

    [MenuKomutu("2", "Gider ekle", 2)]
    private Task GiderEkleAsync(CancellationToken iptal) => IslemEkleAsync(IslemTuru.Gider, iptal);

    private async Task IslemEkleAsync(IslemTuru tur, CancellationToken iptal)
    {
        var kategoriler = (await _kategoriler.ListeleAsync(iptal))
            .Where(k => k.Tur == tur)
            .ToList();

        if (kategoriler.Count == 0)
        {
            Console.WriteLine($"Kayıtlı {tur} kategorisi yok. Önce kategori ekleyin.");
            return;
        }

        Console.WriteLine($"\n--- {(tur == IslemTuru.Gelir ? "GELİR" : "GİDER")} EKLE ---");
        foreach (var k in kategoriler)
        {
            string limitBilgisi = k.AylikLimit > 0m ? $" (Aylık limit: {TutarBicimle(k.AylikLimit)})" : string.Empty;
            Console.WriteLine($"  [{k.Id}] {k.Ad}{limitBilgisi}");
        }

        Console.Write("Kategori ID: ");
        if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, TurkceKultur, out int kategoriId))
        {
            Console.WriteLine("Geçersiz kategori numarası.");
            return;
        }

        if (!kategoriler.Any(k => k.Id == kategoriId))
        {
            Console.WriteLine($"Seçilen numara bir {tur} kategorisine ait değil.");
            return;
        }

        Console.Write($"Tutar ({_ayarlar.ParaBirimi}): ");
        if (!decimal.TryParse(Console.ReadLine(), NumberStyles.Number, TurkceKultur, out decimal tutar))
        {
            Console.WriteLine("Geçersiz tutar.");
            return;
        }

        Console.Write("Açıklama: ");
        string aciklama = Console.ReadLine() ?? string.Empty;

        Console.Write("Tarih (gg.aa.yyyy, bugün için boş bırakın): ");
        string? tarihGirdisi = Console.ReadLine();
        DateTime? tarih = null;
        if (!string.IsNullOrWhiteSpace(tarihGirdisi))
        {
            if (!DateTime.TryParseExact(
                    tarihGirdisi.Trim(),
                    "dd.MM.yyyy",
                    TurkceKultur,
                    DateTimeStyles.None,
                    out DateTime ayrilanTarih))
            {
                Console.WriteLine("Geçersiz tarih biçimi. Örnek: 15.12.2026");
                return;
            }

            tarih = ayrilanTarih;
        }

        var sonuc = await _butce.IslemEkleAsync(kategoriId, tutar, aciklama, tarih, iptal);
        Console.WriteLine(sonuc switch
        {
            Basarili<Islem>(var islem) => $"İşlem eklendi: #{islem.Id} · {TutarBicimle(islem.Tutar)} · {_butce.Etiketle(islem)}",
            Hatali<Islem>(var neden) => $"Eklenemedi: {neden}",
            _ => "Beklenmeyen sonuç.",
        });
    }

    [MenuKomutu("3", "İşlemleri listele / filtrele", 3)]
    private async Task IslemleriListeleAsync(CancellationToken iptal)
    {
        Console.WriteLine("\nFiltre: 1) Tümü  2) Sadece Gelirler  3) Sadece Giderler");
        Console.Write("Seçiminiz (boş = Tümü): ");
        string secim = (Console.ReadLine() ?? string.Empty).Trim();

        IslemTuru? tur = secim switch
        {
            "2" => IslemTuru.Gelir,
            "3" => IslemTuru.Gider,
            _ => null,
        };

        var islemler = await _raporlar.IslemleriFiltreleAsync(tur: tur, iptal: iptal);
        var kategoriHaritasi = (await _kategoriler.ListeleAsync(iptal))
            .ToDictionary(k => k.Id, k => k.Ad);

        if (islemler.Count == 0)
        {
            Console.WriteLine("Kayıtlı işlem bulunamadı.");
            return;
        }

        Console.WriteLine();
        foreach (var islem in islemler)
        {
            string kategoriAdi = kategoriHaritasi.TryGetValue(islem.KategoriId, out var ad) ? ad : $"#{islem.KategoriId}";
            string etiket = _butce.Etiketle(islem);
            Console.WriteLine(
                $"#{islem.Id,-3} | {islem.Tarih.ToString("dd.MM.yyyy", TurkceKultur)} | " +
                $"{islem.Tur,-5} | {kategoriAdi,-12} | {TutarBicimle(islem.Tutar),14} | [{etiket}] {islem.Aciklama}");
        }
    }

    [MenuKomutu("4", "İşlem sil", 4)]
    private async Task IslemSilAsync(CancellationToken iptal)
    {
        Console.Write("Silinecek işlem ID: ");
        if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, TurkceKultur, out int islemId))
        {
            Console.WriteLine("Geçersiz işlem numarası.");
            return;
        }

        var sonuc = await _butce.IslemSilAsync(islemId, iptal);
        Console.WriteLine(sonuc switch
        {
            Basarili<Islem>(var silinen) => $"İşlem silindi: #{silinen.Id} ({silinen.Aciklama} - {TutarBicimle(silinen.Tutar)})",
            Hatali<Islem>(var neden) => $"Silinemedi: {neden}",
            _ => "Beklenmeyen sonuç.",
        });
    }

    [MenuKomutu("9", "İşlem güncelle", 9)]
    private async Task IslemGuncelleAsync(CancellationToken iptal)
    {
        Console.Write("Güncellenecek işlem ID: ");
        if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, TurkceKultur, out int islemId))
        {
            Console.WriteLine("Geçersiz işlem numarası.");
            return;
        }

        Console.Write($"Yeni tutar ({_ayarlar.ParaBirimi}): ");
        if (!decimal.TryParse(Console.ReadLine(), NumberStyles.Number, TurkceKultur, out decimal yeniTutar))
        {
            Console.WriteLine("Geçersiz tutar.");
            return;
        }

        Console.Write("Yeni açıklama: ");
        string yeniAciklama = Console.ReadLine() ?? string.Empty;

        Console.Write("Yeni tarih (gg.aa.yyyy, değiştirmemek için boş bırakın): ");
        string? tarihGirdisi = Console.ReadLine();
        DateTime? yeniTarih = null;
        if (!string.IsNullOrWhiteSpace(tarihGirdisi))
        {
            if (!DateTime.TryParseExact(
                    tarihGirdisi.Trim(),
                    "dd.MM.yyyy",
                    TurkceKultur,
                    DateTimeStyles.None,
                    out DateTime ayrilanTarih))
            {
                Console.WriteLine("Geçersiz tarih biçimi. Örnek: 17.12.2026");
                return;
            }

            yeniTarih = ayrilanTarih;
        }

        var sonuc = await _butce.IslemGuncelleAsync(islemId, yeniTutar, yeniAciklama, yeniTarih, iptal);
        Console.WriteLine(sonuc switch
        {
            Basarili<Islem>(var guncel) => $"İşlem güncellendi: #{guncel.Id} · {TutarBicimle(guncel.Tutar)} · {guncel.Aciklama}",
            Hatali<Islem>(var neden) => $"Güncellenemedi: {neden}",
            _ => "Beklenmeyen sonuç.",
        });
    }

    [MenuKomutu("10", "Limit uyarı geçmişini görüntüle", 10)]
    private async Task UyariGecmisiniYazdirAsync(CancellationToken iptal)
    {
        var kayitlar = await _uyariGecmisi.OkuAsync(iptal);
        Console.WriteLine("\n--- LİMİT UYARI GEÇMİŞİ ---");
        if (kayitlar.Count == 0)
        {
            Console.WriteLine("Henüz kaydedilmiş limit uyarısı yok.");
            return;
        }

        foreach (string satir in kayitlar)
        {
            Console.WriteLine(satir);
        }
    }

    [MenuKomutu("5", "Kategorileri yönet", 5)]
    private async Task KategorileriYonetAsync(CancellationToken iptal)
    {
        Console.WriteLine("\n--- KATEGORİ YÖNETİMİ ---");
        Console.WriteLine("1) Kategorileri listele");
        Console.WriteLine("2) Yeni kategori ekle");
        Console.WriteLine("3) Kategori limitini güncelle");
        Console.WriteLine("4) Kategori sil");
        Console.Write("Seçiminiz: ");
        string? secim = Console.ReadLine();

        switch (secim?.Trim())
        {
            case "1":
                var liste = await _kategoriler.ListeleAsync(iptal);
                foreach (var k in liste)
                {
                    string limitMetni = k.Tur == IslemTuru.Gelir
                        ? "-"
                        : k.AylikLimit > 0m ? TutarBicimle(k.AylikLimit) : "Limitsiz";
                    Console.WriteLine($"#{k.Id,-3} | {k.Tur,-5} | {k.Ad,-14} | Aylık Limit: {limitMetni}");
                }

                break;

            case "2":
                Console.Write("Kategori adı: ");
                string ad = Console.ReadLine() ?? string.Empty;

                Console.Write("Tür (1 = Gelir, 2 = Gider): ");
                string? turGirdisi = Console.ReadLine();
                IslemTuru? tur = turGirdisi?.Trim() switch
                {
                    "1" => IslemTuru.Gelir,
                    "2" => IslemTuru.Gider,
                    _ => null,
                };

                if (!tur.HasValue)
                {
                    Console.WriteLine("Geçersiz tür.");
                    return;
                }

                decimal limit = 0m;
                if (tur == IslemTuru.Gider)
                {
                    Console.Write($"Aylık limit ({_ayarlar.ParaBirimi}, limitsiz için 0): ");
                    if (!decimal.TryParse(Console.ReadLine(), NumberStyles.Number, TurkceKultur, out limit))
                    {
                        Console.WriteLine("Geçersiz limit değeri.");
                        return;
                    }
                }

                var ekleSonuc = await _kategoriler.EkleAsync(ad, limit, tur.Value, iptal);
                Console.WriteLine(ekleSonuc switch
                {
                    Basarili<Kategori>(var k) => $"Kategori eklendi: #{k.Id} {k.Ad} ({k.Tur})",
                    Hatali<Kategori>(var neden) => $"Eklenemedi: {neden}",
                    _ => "Beklenmeyen sonuç.",
                });
                break;

            case "3":
                Console.Write("Kategori ID: ");
                if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, TurkceKultur, out int guncelId))
                {
                    Console.WriteLine("Geçersiz kategori numarası.");
                    return;
                }

                Console.Write($"Yeni aylık limit ({_ayarlar.ParaBirimi}, limitsiz için 0): ");
                if (!decimal.TryParse(Console.ReadLine(), NumberStyles.Number, TurkceKultur, out decimal yeniLimit))
                {
                    Console.WriteLine("Geçersiz limit değeri.");
                    return;
                }

                var guncelleSonuc = await _kategoriler.LimitGuncelleAsync(guncelId, yeniLimit, iptal);
                Console.WriteLine(guncelleSonuc switch
                {
                    Basarili<Kategori>(var k) => $"Güncellendi: {k.Ad} yeni limiti {TutarBicimle(k.AylikLimit)}",
                    Hatali<Kategori>(var neden) => $"Güncellenemedi: {neden}",
                    _ => "Beklenmeyen sonuç.",
                });
                break;

            case "4":
                Console.Write("Silinecek kategori ID: ");
                if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, TurkceKultur, out int silId))
                {
                    Console.WriteLine("Geçersiz kategori numarası.");
                    return;
                }

                var silSonuc = await _kategoriler.SilAsync(silId, iptal);
                Console.WriteLine(silSonuc switch
                {
                    Basarili<Kategori>(var k) => $"Kategori silindi: {k.Ad}",
                    Hatali<Kategori>(var neden) => $"Silinemedi: {neden}",
                    _ => "Beklenmeyen sonuç.",
                });
                break;

            default:
                Console.WriteLine("Geçersiz seçim.");
                break;
        }
    }

    [MenuKomutu("6", "Aylık bakiye özeti", 6)]
    private async Task AylikBakiyeOzetiYazdirAsync(CancellationToken iptal)
    {
        if (!DonemOku(out int yil, out int ay))
        {
            return;
        }

        var ozet = await _raporlar.AylikBakiyeOzetiAsync(yil, ay, iptal);
        Console.WriteLine($"\n--- AYLIK BAKİYE ÖZETİ ({ay:00}/{yil}) ---");
        Console.WriteLine($"Toplam Gelir  : {TutarBicimle(ozet.ToplamGelir)}");
        Console.WriteLine($"Toplam Gider  : {TutarBicimle(ozet.ToplamGider)}");
        Console.WriteLine($"Net Bakiye    : {TutarBicimle(ozet.NetBakiye)}");
        Console.WriteLine($"İşlem Sayısı  : {ozet.IslemSayisi}");
        Console.WriteLine($"Ortalama Gider: {TutarBicimle(ozet.OrtalamaGider)}");
    }

    [MenuKomutu("7", "Kategori bazlı harcama ve limit raporu", 7)]
    private async Task KategoriHarcamaRaporuYazdirAsync(CancellationToken iptal)
    {
        if (!DonemOku(out int yil, out int ay))
        {
            return;
        }

        var rapor = await _raporlar.KategoriBazliAylikOzetAsync(yil, ay, iptal);
        Console.WriteLine($"\n--- KATEGORİ BAZLI HARCAMA RAPORU ({ay:00}/{yil}) ---");

        if (rapor.Count == 0)
        {
            Console.WriteLine("Bu dönem için gider kaydı bulunamadı.");
            return;
        }

        foreach (var satir in rapor)
        {
            string limitBilgisi = satir.Kategori.AylikLimit > 0m
                ? $"Limit: {TutarBicimle(satir.Kategori.AylikLimit)} (%{satir.KullanimYuzdesi.ToString("N1", TurkceKultur)}) | Kalan: {TutarBicimle(satir.KalanLimit)}"
                : "Limit: Yok";

            Console.WriteLine(
                $"{satir.Kategori.Ad,-12} | {TutarBicimle(satir.ToplamHarcama),13} ({satir.IslemSayisi} işlem) | " +
                $"{limitBilgisi} | Durum: {satir.Durum}");
        }
    }

    [MenuKomutu("8", "Ayın en yüksek harcamaları", 8)]
    private async Task EnYuksekHarcamalariYazdirAsync(CancellationToken iptal)
    {
        if (!DonemOku(out int yil, out int ay))
        {
            return;
        }

        Console.Write("Kaç harcama gösterilsin (varsayılan 5): ");
        string? adetGirdisi = Console.ReadLine();
        int adet = 5;
        if (!string.IsNullOrWhiteSpace(adetGirdisi))
        {
            if (!int.TryParse(adetGirdisi, NumberStyles.Integer, TurkceKultur, out adet) || adet <= 0)
            {
                Console.WriteLine("Geçersiz adet.");
                return;
            }
        }

        var harcamalar = await _raporlar.EnYuksekHarcamalarAsync(yil, ay, adet, iptal);
        Console.WriteLine($"\n--- EN YÜKSEK {adet} HARCAMA ({ay:00}/{yil}) ---");

        if (harcamalar.Count == 0)
        {
            Console.WriteLine("Bu dönem için gider kaydı bulunamadı.");
            return;
        }

        int sira = 1;
        foreach (var h in harcamalar)
        {
            Console.WriteLine(
                $"{sira++}. {TutarBicimle(h.Tutar),13} | {h.Tarih.ToString("dd.MM.yyyy", TurkceKultur)} | " +
                $"[{_butce.Etiketle(h)}] {h.Aciklama}");
        }
    }

    [MenuKomutu("11", "Önceki ayla harcama karşılaştırması", 11)]
    private async Task AylikKarsilastirmaYazdirAsync(CancellationToken iptal)
    {
        if (!DonemOku(out int yil, out int ay))
        {
            return;
        }

        var k = await _raporlar.AylikKarsilastirmaAsync(yil, ay, iptal);
        Console.WriteLine($"\n--- HARCAMA KARŞILAŞTIRMASI ({k.OncekiAy:00}/{k.OncekiYil} -> {k.Ay:00}/{k.Yil}) ---");
        Console.WriteLine($"Önceki Ay Gideri: {TutarBicimle(k.OncekiAyGider)}");
        Console.WriteLine($"Bu Ay Gideri    : {TutarBicimle(k.BuAyGider)}");

        string isaret = k.Fark > 0m ? "+" : string.Empty;
        string yuzdeMetni = k.DegisimYuzdesi.HasValue
            ? $" ({isaret}%{k.DegisimYuzdesi.Value.ToString("N1", TurkceKultur)})"
            : " (önceki ay gider yok)";
        Console.WriteLine($"Fark            : {isaret}{TutarBicimle(k.Fark)}{yuzdeMetni}");
    }

    private static bool DonemOku(out int yil, out int ay)
    {
        var simdi = DateTime.Now;
        Console.Write($"Dönem (aa.yyyy, bu ay için boş bırakın [{simdi:MM.yyyy}]): ");
        string? girdi = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(girdi))
        {
            yil = simdi.Year;
            ay = simdi.Month;
            return true;
        }

        string[] parcalar = girdi.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parcalar.Length == 2
            && int.TryParse(parcalar[0], NumberStyles.Integer, TurkceKultur, out ay)
            && int.TryParse(parcalar[1], NumberStyles.Integer, TurkceKultur, out yil)
            && ay is >= 1 and <= 12
            && yil is >= 2000 and <= 2100)
        {
            return true;
        }

        yil = 0;
        ay = 0;
        Console.WriteLine("Geçersiz dönem biçimi. Örnek: 12.2026");
        return false;
    }

    private string TutarBicimle(decimal tutar)
        => $"{tutar.ToString("N2", TurkceKultur)} {_ayarlar.ParaBirimi}";
}
