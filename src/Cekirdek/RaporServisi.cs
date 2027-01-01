using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cekirdek;

public sealed class RaporServisi
{
    private readonly IDepo<Islem> _islemDepo;
    private readonly IDepo<Kategori> _kategoriDepo;
    private readonly ButceAyarlari _ayarlar;
    private readonly ILogger<RaporServisi> _gunluk;

    public RaporServisi(
        IDepo<Islem> islemDepo,
        IDepo<Kategori> kategoriDepo,
        IOptions<ButceAyarlari> ayarlar,
        ILogger<RaporServisi> gunluk)
    {
        ArgumentNullException.ThrowIfNull(islemDepo);
        ArgumentNullException.ThrowIfNull(kategoriDepo);
        ArgumentNullException.ThrowIfNull(ayarlar);
        ArgumentNullException.ThrowIfNull(gunluk);

        _islemDepo = islemDepo;
        _kategoriDepo = kategoriDepo;
        _ayarlar = ayarlar.Value;
        _gunluk = gunluk;
    }

    // LINQ Rapor 1: Gruplama + Toplama + Sıralama (kategori bazlı aylık harcama ve limit kullanımı)
    public async Task<IReadOnlyList<KategoriHarcamaOzeti>> KategoriBazliAylikOzetAsync(
        int yil,
        int ay,
        CancellationToken iptal = default)
    {
        AyDogrula(yil, ay);

        var islemler = await _islemDepo.OkuAsync(iptal);
        var kategoriler = (await _kategoriDepo.OkuAsync(iptal))
            .ToDictionary(k => k.Id);

        var ozet = islemler
            .Where(i => i.Tur == IslemTuru.Gider && i.Tarih.Year == yil && i.Tarih.Month == ay)
            .GroupBy(i => i.KategoriId)
            .Select(grup =>
            {
                decimal toplam = grup.Sum(i => i.Tutar);
                var kategori = kategoriler.TryGetValue(grup.Key, out var bulunan)
                    ? bulunan
                    : new Kategori(grup.Key, $"Kategori #{grup.Key}", 0m, IslemTuru.Gider);

                decimal kalanLimit = kategori.AylikLimit > 0m ? kategori.AylikLimit - toplam : 0m;
                decimal kullanimYuzdesi = kategori.AylikLimit > 0m
                    ? Math.Round((toplam / kategori.AylikLimit) * 100m, 1)
                    : 0m;
                var durum = ButceKurallari.LimitDurumuHesapla(
                    toplam,
                    kategori.AylikLimit,
                    _ayarlar.UyariEsigiYuzdesi);

                return new KategoriHarcamaOzeti(
                    kategori,
                    toplam,
                    grup.Count(),
                    kalanLimit,
                    kullanimYuzdesi,
                    durum);
            })
            .OrderByDescending(o => o.ToplamHarcama)
            .ToList();

        _gunluk.LogInformation("Kategori bazlı aylık özet oluşturuldu: {Yil}-{Ay} ({Sayi} kategori)", yil, ay, ozet.Count);
        return ozet;
    }

    // LINQ Rapor 2: Çoklu Filtreleme + Sıralama
    public async Task<IReadOnlyList<Islem>> IslemleriFiltreleAsync(
        DateTime? baslangic = null,
        DateTime? bitis = null,
        IslemTuru? tur = null,
        int? kategoriId = null,
        CancellationToken iptal = default)
    {
        if (baslangic.HasValue && bitis.HasValue && baslangic.Value > bitis.Value)
        {
            throw new ArgumentException("Başlangıç tarihi bitiş tarihinden büyük olamaz.", nameof(baslangic));
        }

        var islemler = await _islemDepo.OkuAsync(iptal);

        IEnumerable<Islem> sorgu = islemler;

        if (baslangic.HasValue)
        {
            sorgu = sorgu.Where(i => i.Tarih.Date >= baslangic.Value.Date);
        }

        if (bitis.HasValue)
        {
            sorgu = sorgu.Where(i => i.Tarih.Date <= bitis.Value.Date);
        }

        if (tur.HasValue)
        {
            sorgu = sorgu.Where(i => i.Tur == tur.Value);
        }

        if (kategoriId.HasValue)
        {
            sorgu = sorgu.Where(i => i.KategoriId == kategoriId.Value);
        }

        return sorgu
            .OrderByDescending(i => i.Tarih)
            .ThenByDescending(i => i.Id)
            .ToList();
    }

    // LINQ Rapor 3: Filtreleme + Sıralama + Take (ayın en yüksek harcamaları)
    public async Task<IReadOnlyList<Islem>> EnYuksekHarcamalarAsync(
        int yil,
        int ay,
        int adet = 5,
        CancellationToken iptal = default)
    {
        AyDogrula(yil, ay);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(adet);

        var islemler = await _islemDepo.OkuAsync(iptal);

        return islemler
            .Where(i => i.Tur == IslemTuru.Gider && i.Tarih.Year == yil && i.Tarih.Month == ay)
            .OrderByDescending(i => i.Tutar)
            .ThenByDescending(i => i.Tarih)
            .Take(adet)
            .ToList();
    }

    // Rapor 4: Aylık genel bakiye özeti (14. hafta: ReadOnlySpan ile tek geçişli, ara bellek ayırmayan sürüm)
    public async Task<AylikBakiyeOzeti> AylikBakiyeOzetiAsync(
        int yil,
        int ay,
        CancellationToken iptal = default)
    {
        AyDogrula(yil, ay);

        var islemler = await _islemDepo.OkuAsync(iptal);
        return AylikBakiyeHesapla(islemler, yil, ay);
    }

    public static AylikBakiyeOzeti AylikBakiyeHesapla(IReadOnlyList<Islem> islemler, int yil, int ay)
    {
        ArgumentNullException.ThrowIfNull(islemler);
        AyDogrula(yil, ay);

        decimal toplamGelir = 0m;
        decimal toplamGider = 0m;
        int islemSayisi = 0;
        int giderSayisi = 0;

        if (islemler is List<Islem> liste)
        {
            ReadOnlySpan<Islem> span = CollectionsMarshal.AsSpan(liste);
            for (int i = 0; i < span.Length; i++)
            {
                Islem islem = span[i];
                if (islem.Tarih.Year != yil || islem.Tarih.Month != ay)
                {
                    continue;
                }

                islemSayisi++;
                if (islem.Tur == IslemTuru.Gelir)
                {
                    toplamGelir += islem.Tutar;
                }
                else if (islem.Tur == IslemTuru.Gider)
                {
                    toplamGider += islem.Tutar;
                    giderSayisi++;
                }
            }
        }
        else
        {
            for (int i = 0; i < islemler.Count; i++)
            {
                Islem islem = islemler[i];
                if (islem.Tarih.Year != yil || islem.Tarih.Month != ay)
                {
                    continue;
                }

                islemSayisi++;
                if (islem.Tur == IslemTuru.Gelir)
                {
                    toplamGelir += islem.Tutar;
                }
                else if (islem.Tur == IslemTuru.Gider)
                {
                    toplamGider += islem.Tutar;
                    giderSayisi++;
                }
            }
        }

        decimal ortalamaGider = giderSayisi > 0 ? Math.Round(toplamGider / giderSayisi, 2) : 0m;

        return new AylikBakiyeOzeti(
            yil,
            ay,
            toplamGelir,
            toplamGider,
            toplamGelir - toplamGider,
            islemSayisi,
            ortalamaGider);
    }

    // Seçilen ayın toplam giderini bir önceki ayla (Ocak için önceki yılın Aralık ayıyla) karşılaştırır.
    public async Task<AylikKarsilastirma> AylikKarsilastirmaAsync(
        int yil,
        int ay,
        CancellationToken iptal = default)
    {
        AyDogrula(yil, ay);

        var oncekiDonem = new DateOnly(yil, ay, 1).AddMonths(-1);
        if (oncekiDonem.Year < 2000)
        {
            throw new ArgumentOutOfRangeException(nameof(yil), "Karşılaştırma için önceki dönem 2000 yılından küçük olamaz.");
        }

        var islemler = await _islemDepo.OkuAsync(iptal);
        var buAy = AylikBakiyeHesapla(islemler, yil, ay);
        var oncekiAy = AylikBakiyeHesapla(islemler, oncekiDonem.Year, oncekiDonem.Month);

        decimal fark = buAy.ToplamGider - oncekiAy.ToplamGider;
        decimal? degisimYuzdesi = oncekiAy.ToplamGider > 0m
            ? Math.Round((fark / oncekiAy.ToplamGider) * 100m, 1)
            : null;

        return new AylikKarsilastirma(
            yil,
            ay,
            oncekiDonem.Year,
            oncekiDonem.Month,
            buAy.ToplamGider,
            oncekiAy.ToplamGider,
            fark,
            degisimYuzdesi);
    }

    private static void AyDogrula(int yil, int ay)
    {
        if (yil is < 2000 or > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(yil), "Yıl 2000 ile 2100 arasında olmalıdır.");
        }

        if (ay is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(ay), "Ay 1 ile 12 arasında olmalıdır.");
        }
    }
}
