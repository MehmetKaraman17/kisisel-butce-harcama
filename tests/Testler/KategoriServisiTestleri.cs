using Cekirdek;
using Microsoft.Extensions.Logging.Abstractions;

namespace Testler;

public sealed class KategoriServisiTestleri
{
    private static (KategoriServisi Servis, SahteDepo<Kategori> KategoriDepo, SahteDepo<Islem> IslemDepo) ServisKur(
        IEnumerable<Kategori>? kategoriler = null,
        IEnumerable<Islem>? islemler = null)
    {
        var kategoriDepo = new SahteDepo<Kategori>(kategoriler);
        var islemDepo = new SahteDepo<Islem>(islemler);
        var servis = new KategoriServisi(kategoriDepo, islemDepo, NullLogger<KategoriServisi>.Instance);
        return (servis, kategoriDepo, islemDepo);
    }

    [Fact]
    public async Task Bos_depoda_varsayilan_kategoriler_yuklenir()
    {
        var (servis, _, _) = ServisKur();

        await servis.VarsayilanKategorileriYukleAsync();
        var liste = await servis.ListeleAsync();

        Assert.NotEmpty(liste);
        Assert.Contains(liste, k => k.Ad == "Maaş" && k.Tur == IslemTuru.Gelir);
        Assert.Contains(liste, k => k.Ad == "Gıda" && k.Tur == IslemTuru.Gider);
    }

    [Fact]
    public async Task Dolu_depoda_varsayilan_kategoriler_tekrar_eklenmez()
    {
        var mevcut = new Kategori(1, "Özel", 1000m, IslemTuru.Gider);
        var (servis, _, _) = ServisKur(kategoriler: [mevcut]);

        await servis.VarsayilanKategorileriYukleAsync();
        var liste = await servis.ListeleAsync();

        Assert.Single(liste);
        Assert.Equal("Özel", liste[0].Ad);
    }

    [Fact]
    public async Task Gecerli_gider_kategorisi_eklenir()
    {
        var (servis, _, _) = ServisKur();

        var sonuc = await servis.EkleAsync("  Sağlık  ", 2_000m, IslemTuru.Gider);

        var basarili = Assert.IsType<Basarili<Kategori>>(sonuc);
        Assert.Equal(1, basarili.Deger.Id);
        Assert.Equal("Sağlık", basarili.Deger.Ad);
        Assert.Equal(2_000m, basarili.Deger.AylikLimit);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bos_kategori_adi_hatali_sonuc_doner(string gecersizAd)
    {
        var (servis, _, _) = ServisKur();

        var sonuc = await servis.EkleAsync(gecersizAd, 500m, IslemTuru.Gider);

        Assert.IsType<Hatali<Kategori>>(sonuc);
    }

    [Fact]
    public async Task Negatif_aylik_limit_hatali_sonuc_doner()
    {
        var (servis, _, _) = ServisKur();

        var sonuc = await servis.EkleAsync("Gıda", -100m, IslemTuru.Gider);

        Assert.IsType<Hatali<Kategori>>(sonuc);
    }

    [Fact]
    public async Task Gelir_kategorisine_harcama_limiti_tanimlanamaz()
    {
        var (servis, _, _) = ServisKur();

        var sonuc = await servis.EkleAsync("Freelance", 5_000m, IslemTuru.Gelir);

        Assert.IsType<Hatali<Kategori>>(sonuc);
    }

    [Fact]
    public async Task Ayni_isimli_ve_turlu_kategori_tekrar_eklenemez()
    {
        var (servis, _, _) = ServisKur(kategoriler: [new(1, "Gıda", 3_000m, IslemTuru.Gider)]);

        var sonuc = await servis.EkleAsync("gıda", 4_000m, IslemTuru.Gider);

        Assert.IsType<Hatali<Kategori>>(sonuc);
    }

    [Fact]
    public async Task Gider_kategorisinin_limiti_guncellenir()
    {
        var (servis, _, _) = ServisKur(kategoriler: [new(1, "Ulaşım", 1_000m, IslemTuru.Gider)]);

        var sonuc = await servis.LimitGuncelleAsync(1, 2_500m);

        var basarili = Assert.IsType<Basarili<Kategori>>(sonuc);
        Assert.Equal(2_500m, basarili.Deger.AylikLimit);
    }

    [Fact]
    public async Task Islemi_olan_kategori_silinemez_islem_yoksa_silinir()
    {
        Kategori[] kategoriler =
        [
            new(1, "Gıda", 3_000m, IslemTuru.Gider),
            new(2, "Hobi", 500m, IslemTuru.Gider),
        ];
        Islem[] islemler =
        [
            new(1, 1, IslemTuru.Gider, 250m, new DateTime(2026, 12, 5), "Market"),
        ];
        var (servis, _, _) = ServisKur(kategoriler, islemler);

        var kullanilanSonuc = await servis.SilAsync(1);
        var kullanilmayanSonuc = await servis.SilAsync(2);

        Assert.IsType<Hatali<Kategori>>(kullanilanSonuc);
        var silinen = Assert.IsType<Basarili<Kategori>>(kullanilmayanSonuc);
        Assert.Equal("Hobi", silinen.Deger.Ad);
    }
}
