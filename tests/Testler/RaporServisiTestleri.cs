using Cekirdek;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public sealed class RaporServisiTestleri
{
    private static readonly Kategori[] OrnekKategoriler =
    [
        new(1, "Maaş", 0m, IslemTuru.Gelir),
        new(2, "Gıda", 2_000m, IslemTuru.Gider),
        new(3, "Ulaşım", 1_000m, IslemTuru.Gider),
        new(4, "Fatura", 1_500m, IslemTuru.Gider),
    ];

    private static RaporServisi ServisKur(IEnumerable<Islem>? islemler = null)
    {
        return new RaporServisi(
            new SahteDepo<Islem>(islemler),
            new SahteDepo<Kategori>(OrnekKategoriler),
            Options.Create(new ButceAyarlari { UyariEsigiYuzdesi = 80m }),
            NullLogger<RaporServisi>.Instance);
    }

    [Fact]
    public async Task Bos_depoda_aylik_bakiye_ozeti_sifir_doner()
    {
        var servis = ServisKur();

        var ozet = await servis.AylikBakiyeOzetiAsync(2026, 12);

        Assert.Equal(0m, ozet.ToplamGelir);
        Assert.Equal(0m, ozet.ToplamGider);
        Assert.Equal(0m, ozet.NetBakiye);
        Assert.Equal(0, ozet.IslemSayisi);
        Assert.Equal(0m, ozet.OrtalamaGider);
    }

    [Fact]
    public async Task Aylik_bakiye_ozeti_yalnizca_secilen_ayi_hesaplar()
    {
        Islem[] islemler =
        [
            new(1, 1, IslemTuru.Gelir, 30_000m, new DateTime(2026, 12, 1), "Aralık maaşı"),
            new(2, 2, IslemTuru.Gider, 1_200m, new DateTime(2026, 12, 5), "Market"),
            new(3, 3, IslemTuru.Gider, 600m, new DateTime(2026, 12, 10), "Akbil"),
            new(4, 2, IslemTuru.Gider, 5_000m, new DateTime(2026, 11, 20), "Geçen ay"),
        ];
        var servis = ServisKur(islemler);

        var ozet = await servis.AylikBakiyeOzetiAsync(2026, 12);

        Assert.Equal(30_000m, ozet.ToplamGelir);
        Assert.Equal(1_800m, ozet.ToplamGider);
        Assert.Equal(28_200m, ozet.NetBakiye);
        Assert.Equal(3, ozet.IslemSayisi);
        Assert.Equal(900m, ozet.OrtalamaGider);
    }

    [Fact]
    public async Task Kategori_bazli_ozet_gruplar_toplar_ve_azalan_siralar()
    {
        Islem[] islemler =
        [
            new(1, 2, IslemTuru.Gider, 900m, new DateTime(2026, 12, 2), "Market 1"),
            new(2, 2, IslemTuru.Gider, 1_300m, new DateTime(2026, 12, 8), "Market 2"),
            new(3, 3, IslemTuru.Gider, 850m, new DateTime(2026, 12, 4), "Otobüs"),
            new(4, 1, IslemTuru.Gelir, 20_000m, new DateTime(2026, 12, 1), "Maaş"),
        ];
        var servis = ServisKur(islemler);

        var ozet = await servis.KategoriBazliAylikOzetAsync(2026, 12);

        Assert.Equal(2, ozet.Count);
        Assert.Equal("Gıda", ozet[0].Kategori.Ad);
        Assert.Equal(2_200m, ozet[0].ToplamHarcama);
        Assert.Equal(2, ozet[0].IslemSayisi);
        Assert.Equal(ButceDurumu.Asildi, ozet[0].Durum);

        Assert.Equal("Ulaşım", ozet[1].Kategori.Ad);
        Assert.Equal(850m, ozet[1].ToplamHarcama);
        Assert.Equal(ButceDurumu.Uyari, ozet[1].Durum);
    }

    [Fact]
    public async Task Islemleri_filtreleme_tarih_tur_ve_kategoriye_gore_calisir()
    {
        Islem[] islemler =
        [
            new(1, 1, IslemTuru.Gelir, 10_000m, new DateTime(2026, 12, 1), "Maaş"),
            new(2, 2, IslemTuru.Gider, 400m, new DateTime(2026, 12, 5), "Market 1"),
            new(3, 2, IslemTuru.Gider, 600m, new DateTime(2026, 12, 12), "Market 2"),
            new(4, 3, IslemTuru.Gider, 200m, new DateTime(2026, 12, 15), "Otobüs"),
        ];
        var servis = ServisKur(islemler);

        var sonuc = await servis.IslemleriFiltreleAsync(
            baslangic: new DateTime(2026, 12, 4),
            bitis: new DateTime(2026, 12, 14),
            tur: IslemTuru.Gider,
            kategoriId: 2);

        Assert.Equal(2, sonuc.Count);
        Assert.Equal(3, sonuc[0].Id);
        Assert.Equal(2, sonuc[1].Id);
    }

    [Fact]
    public async Task Baslangic_tarihi_bitis_tarihinden_buyukse_istisna_firlatir()
    {
        var servis = ServisKur();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.IslemleriFiltreleAsync(
                baslangic: new DateTime(2026, 12, 20),
                bitis: new DateTime(2026, 12, 10)));
    }

    [Fact]
    public async Task En_yuksek_harcamalar_tutara_gore_azalan_ve_sinirli_doner()
    {
        Islem[] islemler =
        [
            new(1, 2, IslemTuru.Gider, 300m, new DateTime(2026, 12, 1), "Küçük"),
            new(2, 4, IslemTuru.Gider, 1_400m, new DateTime(2026, 12, 2), "Elektrik"),
            new(3, 2, IslemTuru.Gider, 950m, new DateTime(2026, 12, 3), "Market"),
            new(4, 1, IslemTuru.Gelir, 50_000m, new DateTime(2026, 12, 4), "Maaş"),
        ];
        var servis = ServisKur(islemler);

        var enYuksek = await servis.EnYuksekHarcamalarAsync(2026, 12, adet: 2);

        Assert.Equal(2, enYuksek.Count);
        Assert.Equal(1_400m, enYuksek[0].Tutar);
        Assert.Equal(950m, enYuksek[1].Tutar);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task En_yuksek_harcamalarda_sifir_veya_negatif_adet_istisna_firlatir(int gecersizAdet)
    {
        var servis = ServisKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.EnYuksekHarcamalarAsync(2026, 12, adet: gecersizAdet));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task Gecersiz_ay_degerinde_rapor_istisna_firlatir(int gecersizAy)
    {
        var servis = ServisKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.AylikBakiyeOzetiAsync(2026, gecersizAy));
    }

    [Fact]
    public async Task Aylik_karsilastirma_fark_ve_degisim_yuzdesini_dogru_hesaplar()
    {
        Islem[] islemler =
        [
            new(1, 2, IslemTuru.Gider, 2_000m, new DateTime(2026, 11, 10), "Kasım market"),
            new(2, 2, IslemTuru.Gider, 2_500m, new DateTime(2026, 12, 12), "Aralık market"),
            new(3, 1, IslemTuru.Gelir, 30_000m, new DateTime(2026, 12, 1), "Maaş"),
        ];
        var servis = ServisKur(islemler);

        var sonuc = await servis.AylikKarsilastirmaAsync(2026, 12);

        Assert.Equal(2026, sonuc.OncekiYil);
        Assert.Equal(11, sonuc.OncekiAy);
        Assert.Equal(2_000m, sonuc.OncekiAyGider);
        Assert.Equal(2_500m, sonuc.BuAyGider);
        Assert.Equal(500m, sonuc.Fark);
        Assert.Equal(25.0m, sonuc.DegisimYuzdesi);
    }

    [Fact]
    public async Task Ocak_ayi_karsilastirmasi_onceki_yilin_aralik_ayiyla_yapilir()
    {
        Islem[] islemler =
        [
            new(1, 2, IslemTuru.Gider, 4_000m, new DateTime(2026, 12, 20), "Aralık"),
            new(2, 2, IslemTuru.Gider, 3_000m, new DateTime(2027, 1, 1), "Ocak"),
        ];
        var servis = ServisKur(islemler);

        var sonuc = await servis.AylikKarsilastirmaAsync(2027, 1);

        Assert.Equal(2026, sonuc.OncekiYil);
        Assert.Equal(12, sonuc.OncekiAy);
        Assert.Equal(-1_000m, sonuc.Fark);
        Assert.Equal(-25.0m, sonuc.DegisimYuzdesi);
    }

    [Fact]
    public async Task Onceki_ayda_gider_yoksa_degisim_yuzdesi_null_doner()
    {
        Islem[] islemler =
        [
            new(1, 2, IslemTuru.Gider, 1_500m, new DateTime(2027, 1, 1), "Ocak market"),
        ];
        var servis = ServisKur(islemler);

        var sonuc = await servis.AylikKarsilastirmaAsync(2027, 1);

        Assert.Equal(0m, sonuc.OncekiAyGider);
        Assert.Equal(1_500m, sonuc.BuAyGider);
        Assert.Null(sonuc.DegisimYuzdesi);
    }
}
