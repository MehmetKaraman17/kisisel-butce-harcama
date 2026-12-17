using Cekirdek;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public sealed class ButceServisiTestleri
{
    private static readonly Kategori GelirKategorisi = new(1, "Maaş", 0m, IslemTuru.Gelir);
    private static readonly Kategori GidaKategorisi = new(2, "Gıda", 1_000m, IslemTuru.Gider);
    private static readonly Kategori LimitsizGider = new(3, "Diğer", 0m, IslemTuru.Gider);

    private static ButceServisi ServisKur(
        IEnumerable<Kategori>? kategoriler = null,
        IEnumerable<Islem>? islemler = null,
        ButceAyarlari? ayarlar = null)
    {
        var islemDepo = new SahteDepo<Islem>(islemler);
        var kategoriDepo = new SahteDepo<Kategori>(kategoriler ?? [GelirKategorisi, GidaKategorisi, LimitsizGider]);
        return new ButceServisi(
            islemDepo,
            kategoriDepo,
            Options.Create(ayarlar ?? new ButceAyarlari()),
            NullLogger<ButceServisi>.Instance);
    }

    [Fact]
    public async Task Gecerli_islem_eklenir_ve_turu_kategoriden_alinir()
    {
        var servis = ServisKur();
        var tarih = new DateTime(2026, 12, 10);

        var sonuc = await servis.IslemEkleAsync(GelirKategorisi.Id, 25_000m, "Aralık maaşı", tarih);

        var basarili = Assert.IsType<Basarili<Islem>>(sonuc);
        Assert.Equal(1, basarili.Deger.Id);
        Assert.Equal(IslemTuru.Gelir, basarili.Deger.Tur);
        Assert.Equal(25_000m, basarili.Deger.Tutar);
        Assert.Equal(tarih, basarili.Deger.Tarih);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-250.5)]
    public async Task Sifir_veya_negatif_tutar_hatali_sonuc_doner(decimal gecersizTutar)
    {
        var servis = ServisKur();

        var sonuc = await servis.IslemEkleAsync(GidaKategorisi.Id, gecersizTutar, "Market");

        Assert.IsType<Hatali<Islem>>(sonuc);
    }

    [Fact]
    public async Task Yapilandirmadaki_azami_tutari_asan_islem_hatali_sonuc_doner()
    {
        var servis = ServisKur(ayarlar: new ButceAyarlari { TekIslemAzamiTutari = 10_000m });

        var sonuc = await servis.IslemEkleAsync(GidaKategorisi.Id, 10_000.01m, "Aşırı tutar");

        Assert.IsType<Hatali<Islem>>(sonuc);
    }

    [Fact]
    public async Task Bos_aciklama_hatali_sonuc_doner()
    {
        var servis = ServisKur();

        var sonuc = await servis.IslemEkleAsync(GidaKategorisi.Id, 100m, "   ");

        Assert.IsType<Hatali<Islem>>(sonuc);
    }

    [Fact]
    public async Task Olmayan_kategori_icin_islem_eklenemez()
    {
        var servis = ServisKur();

        var sonuc = await servis.IslemEkleAsync(999, 100m, "Deneme");

        Assert.IsType<Hatali<Islem>>(sonuc);
    }

    [Fact]
    public async Task Var_olan_islem_silinir_olmayan_islem_hatali_doner()
    {
        var mevcut = new Islem(1, GidaKategorisi.Id, IslemTuru.Gider, 300m, new DateTime(2026, 12, 5), "Market");
        var servis = ServisKur(islemler: [mevcut]);

        var silinen = await servis.IslemSilAsync(1);
        var olmayan = await servis.IslemSilAsync(99);

        Assert.IsType<Basarili<Islem>>(silinen);
        Assert.IsType<Hatali<Islem>>(olmayan);
        Assert.Empty(await servis.TumIslemleriGetirAsync());
    }

    [Fact]
    public async Task Uyari_esigine_ulasan_giderde_limit_uyarisi_olayi_tetiklenir()
    {
        var servis = ServisKur(ayarlar: new ButceAyarlari { UyariEsigiYuzdesi = 80m });
        LimitUyariOlayi? alinanOlay = null;
        servis.LimitUyarisiTetiklendi += (_, olay) => alinanOlay = olay;

        await servis.IslemEkleAsync(GidaKategorisi.Id, 800m, "Aylık market", new DateTime(2026, 12, 12));

        Assert.NotNull(alinanOlay);
        Assert.Equal(ButceDurumu.Uyari, alinanOlay.Durum);
        Assert.Equal(80m, alinanOlay.KullanimYuzdesi);
        Assert.Equal(800m, alinanOlay.ToplamHarcama);
    }

    [Fact]
    public async Task Limiti_asan_giderde_asildi_durumuyla_olay_tetiklenir()
    {
        var mevcut = new Islem(1, GidaKategorisi.Id, IslemTuru.Gider, 700m, new DateTime(2026, 12, 2), "Market 1");
        var servis = ServisKur(islemler: [mevcut]);
        LimitUyariOlayi? alinanOlay = null;
        servis.LimitUyarisiTetiklendi += (_, olay) => alinanOlay = olay;

        await servis.IslemEkleAsync(GidaKategorisi.Id, 450m, "Market 2", new DateTime(2026, 12, 12));

        Assert.NotNull(alinanOlay);
        Assert.Equal(ButceDurumu.Asildi, alinanOlay.Durum);
        Assert.Equal(1_150m, alinanOlay.ToplamHarcama);
        Assert.Equal(115m, alinanOlay.KullanimYuzdesi);
    }

    [Fact]
    public async Task Uyari_esigi_altindaki_veya_limitsiz_giderde_olay_tetiklenmez()
    {
        var servis = ServisKur(ayarlar: new ButceAyarlari { UyariEsigiYuzdesi = 80m });
        int olaySayisi = 0;
        servis.LimitUyarisiTetiklendi += (_, _) => olaySayisi++;

        await servis.IslemEkleAsync(GidaKategorisi.Id, 799m, "Sınır altı", new DateTime(2026, 12, 10));
        await servis.IslemEkleAsync(LimitsizGider.Id, 5_000m, "Limitsiz gider", new DateTime(2026, 12, 10));

        Assert.Equal(0, olaySayisi);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Gecersiz_uyari_esigi_ile_servis_kurulursa_istisna_firlatir(decimal gecersizEsik)
    {
        var ayarlar = new ButceAyarlari { UyariEsigiYuzdesi = gecersizEsik };

        Assert.Throws<ArgumentOutOfRangeException>(() => ServisKur(ayarlar: ayarlar));
    }

    [Theory]
    [InlineData(500, 0, ButceDurumu.Limitsiz)]
    [InlineData(0, 1000, ButceDurumu.Rahat)]
    [InlineData(499, 1000, ButceDurumu.Rahat)]
    [InlineData(500, 1000, ButceDurumu.Normal)]
    [InlineData(799, 1000, ButceDurumu.Normal)]
    [InlineData(800, 1000, ButceDurumu.Uyari)]
    [InlineData(1000, 1000, ButceDurumu.Uyari)]
    [InlineData(1001, 1000, ButceDurumu.Asildi)]
    public void Limit_durumu_sinir_degerlerinde_dogru_siniflandirilir(
        decimal harcama,
        decimal limit,
        ButceDurumu beklenen)
    {
        var durum = ButceKurallari.LimitDurumuHesapla(harcama, limit, uyariEsigiYuzdesi: 80m);

        Assert.Equal(beklenen, durum);
    }

    [Theory]
    [InlineData(IslemTuru.Gelir, 25000, "Yüksek Gelir")]
    [InlineData(IslemTuru.Gelir, 3000, "Gelir")]
    [InlineData(IslemTuru.Gider, 5000, "Yüksek Gider")]
    [InlineData(IslemTuru.Gider, 500, "Orta Gider")]
    [InlineData(IslemTuru.Gider, 150, "Küçük Gider")]
    public void Islem_etiketi_desen_eslemeyle_dogru_atanir(
        IslemTuru tur,
        decimal tutar,
        string beklenenEtiket)
    {
        var servis = ServisKur(ayarlar: new ButceAyarlari { YuksekHarcamaSiniri = 5_000m });
        var islem = new Islem(1, 1, tur, tutar, new DateTime(2026, 12, 1), "Test");

        Assert.Equal(beklenenEtiket, servis.Etiketle(islem));
    }

    [Fact]
    public async Task Var_olan_islem_guncellenir()
    {
        var eskiTarih = new DateTime(2026, 12, 5);
        var mevcut = new Islem(1, GidaKategorisi.Id, IslemTuru.Gider, 250m, eskiTarih, "Market");
        var servis = ServisKur(islemler: [mevcut]);

        var sonuc = await servis.IslemGuncelleAsync(1, 400m, "Haftalık market");

        var basarili = Assert.IsType<Basarili<Islem>>(sonuc);
        Assert.Equal(400m, basarili.Deger.Tutar);
        Assert.Equal("Haftalık market", basarili.Deger.Aciklama);
        Assert.Equal(eskiTarih, basarili.Deger.Tarih);
    }

    [Fact]
    public async Task Olmayan_islem_guncellenirse_hatali_sonuc_doner()
    {
        var servis = ServisKur();

        var sonuc = await servis.IslemGuncelleAsync(99, 200m, "Deneme");

        Assert.IsType<Hatali<Islem>>(sonuc);
    }

    [Fact]
    public async Task Islem_guncellemede_gecersiz_tutar_veya_bos_aciklama_hatali_doner()
    {
        var mevcut = new Islem(1, GidaKategorisi.Id, IslemTuru.Gider, 250m, new DateTime(2026, 12, 5), "Market");
        var servis = ServisKur(islemler: [mevcut]);

        var gecersizTutar = await servis.IslemGuncelleAsync(1, 0m, "Market");
        var bosAciklama = await servis.IslemGuncelleAsync(1, 300m, "   ");

        Assert.IsType<Hatali<Islem>>(gecersizTutar);
        Assert.IsType<Hatali<Islem>>(bosAciklama);
    }

    [Fact]
    public async Task Gider_guncelleme_limiti_asarsa_limit_uyarisi_olayi_tetiklenir()
    {
        var mevcut = new Islem(1, GidaKategorisi.Id, IslemTuru.Gider, 300m, new DateTime(2026, 12, 10), "Market");
        var servis = ServisKur(islemler: [mevcut]);
        LimitUyariOlayi? alinanOlay = null;
        servis.LimitUyarisiTetiklendi += (_, olay) => alinanOlay = olay;

        var sonuc = await servis.IslemGuncelleAsync(1, 1_100m, "Büyük market alışverişi");

        Assert.IsType<Basarili<Islem>>(sonuc);
        Assert.NotNull(alinanOlay);
        Assert.Equal(ButceDurumu.Asildi, alinanOlay.Durum);
        Assert.Equal(1_100m, alinanOlay.ToplamHarcama);
    }

    [Fact]
    public async Task Iptal_edilen_token_ile_cagri_iptal_hatasi_firlatir()
    {
        var servis = ServisKur();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => servis.TumIslemleriGetirAsync(cts.Token));
    }
}
