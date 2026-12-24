using System.Diagnostics;
using Cekirdek;
using Xunit.Abstractions;

namespace Testler;

// 14. hafta (başarım ve bellek): AylikBakiyeHesapla tek geçişli iyileştirmesinin
// doğruluk ve ayrılan bellek (bayt) kazancını sınayan testler.
public sealed class RaporBasarimTestleri(ITestOutputHelper cikti)
{
    private static List<Islem> OrnekVeriUret(int adet)
    {
        var liste = new List<Islem>(adet);
        for (int i = 0; i < adet; i++)
        {
            int ay = (i % 2 == 0) ? 12 : 11;
            var tur = (i % 5 == 0) ? IslemTuru.Gelir : IslemTuru.Gider;
            decimal tutar = 100m + ((i * 37) % 1_500);
            liste.Add(new Islem(
                i + 1,
                tur == IslemTuru.Gelir ? 1 : 2,
                tur,
                tutar,
                new DateTime(2026, ay, (i % 28) + 1),
                "Örnek"));
        }

        return liste;
    }

    // İyileştirme öncesi çok geçişli LINQ + ara liste sürümü (karşılaştırma referansı).
    private static AylikBakiyeOzeti EskiCokGecisliLinqHesapla(IReadOnlyList<Islem> islemler, int yil, int ay)
    {
        var aylik = islemler
            .Where(i => i.Tarih.Year == yil && i.Tarih.Month == ay)
            .ToList();

        decimal toplamGelir = aylik
            .Where(i => i.Tur == IslemTuru.Gelir)
            .Sum(i => i.Tutar);

        var giderler = aylik
            .Where(i => i.Tur == IslemTuru.Gider)
            .ToList();

        decimal toplamGider = giderler.Sum(i => i.Tutar);
        decimal ortalamaGider = giderler.Count > 0 ? Math.Round(giderler.Average(i => i.Tutar), 2) : 0m;

        return new AylikBakiyeOzeti(
            yil,
            ay,
            toplamGelir,
            toplamGider,
            toplamGelir - toplamGider,
            aylik.Count,
            ortalamaGider);
    }

    [Fact]
    public void Tek_gecisli_hesaplama_cok_gecisli_linq_ile_birebir_ayni_sonucu_verir()
    {
        var veri = OrnekVeriUret(10_000);

        var eskiSonuc = EskiCokGecisliLinqHesapla(veri, 2026, 12);
        var yeniSonuc = RaporServisi.AylikBakiyeHesapla(veri, 2026, 12);

        Assert.Equal(eskiSonuc, yeniSonuc);
    }

    [Fact]
    public void Tek_gecisli_hesaplama_eski_surume_gore_belirgin_olcekte_daha_az_bellek_ayirir()
    {
        var veri = OrnekVeriUret(50_000);

        // Isınma (JIT derleme bellek ölçümünü etkilemesin)
        _ = EskiCokGecisliLinqHesapla(veri, 2026, 12);
        _ = RaporServisi.AylikBakiyeHesapla(veri, 2026, 12);

        const int tekrar = 20;

        long onceBas = GC.GetAllocatedBytesForCurrentThread();
        var swOnce = Stopwatch.StartNew();
        for (int i = 0; i < tekrar; i++)
        {
            _ = EskiCokGecisliLinqHesapla(veri, 2026, 12);
        }

        swOnce.Stop();
        long onceBayt = (GC.GetAllocatedBytesForCurrentThread() - onceBas) / tekrar;

        long sonraBas = GC.GetAllocatedBytesForCurrentThread();
        var swSonra = Stopwatch.StartNew();
        for (int i = 0; i < tekrar; i++)
        {
            _ = RaporServisi.AylikBakiyeHesapla(veri, 2026, 12);
        }

        swSonra.Stop();
        long sonraBayt = (GC.GetAllocatedBytesForCurrentThread() - sonraBas) / tekrar;

        cikti.WriteLine($"50.000 işlem ({tekrar} tekrar ortalaması):");
        cikti.WriteLine($"  Önce (çok geçişli LINQ) : {onceBayt:N0} bayt | {swOnce.Elapsed.TotalMilliseconds / tekrar:N3} ms");
        cikti.WriteLine($"  Sonra (Span tek geçiş)  : {sonraBayt:N0} bayt | {swSonra.Elapsed.TotalMilliseconds / tekrar:N3} ms");

        // Eski sürüm iki ara List<Islem> ayırdığı için yüzlerce KB bellek harcar;
        // tek geçişli sürüm yalnızca dönen AylikBakiyeOzeti kaydını (~100 bayt) ayırır.
        Assert.True(onceBayt > 100_000, $"Beklenen eski bellek > 100.000 bayt, ölçülen: {onceBayt}");
        Assert.True(sonraBayt < 512, $"Beklenen yeni bellek < 512 bayt, ölçülen: {sonraBayt}");
    }

    [Fact]
    public void Bos_liste_ve_eslesmeyen_ayda_sifir_ozet_doner()
    {
        var ozet = RaporServisi.AylikBakiyeHesapla([], 2026, 12);

        Assert.Equal(0m, ozet.ToplamGelir);
        Assert.Equal(0m, ozet.ToplamGider);
        Assert.Equal(0m, ozet.NetBakiye);
        Assert.Equal(0, ozet.IslemSayisi);
        Assert.Equal(0m, ozet.OrtalamaGider);
    }

    [Fact]
    public void Null_liste_veya_gecersiz_ayda_istisna_firlatir()
    {
        Assert.Throws<ArgumentNullException>(() => RaporServisi.AylikBakiyeHesapla(null!, 2026, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => RaporServisi.AylikBakiyeHesapla([], 2026, 13));
    }
}
