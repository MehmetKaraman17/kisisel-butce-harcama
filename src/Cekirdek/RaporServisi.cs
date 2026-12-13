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

    // LINQ Rapor 4: Aylık genel bakiye özeti
    public async Task<AylikBakiyeOzeti> AylikBakiyeOzetiAsync(
        int yil,
        int ay,
        CancellationToken iptal = default)
    {
        AyDogrula(yil, ay);

        var islemler = await _islemDepo.OkuAsync(iptal);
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
