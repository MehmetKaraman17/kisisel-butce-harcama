using Microsoft.Extensions.Logging;

namespace Cekirdek;

public sealed class KategoriServisi
{
    private readonly IDepo<Kategori> _kategoriDepo;
    private readonly IDepo<Islem> _islemDepo;
    private readonly ILogger<KategoriServisi> _gunluk;

    public KategoriServisi(
        IDepo<Kategori> kategoriDepo,
        IDepo<Islem> islemDepo,
        ILogger<KategoriServisi> gunluk)
    {
        ArgumentNullException.ThrowIfNull(kategoriDepo);
        ArgumentNullException.ThrowIfNull(islemDepo);
        ArgumentNullException.ThrowIfNull(gunluk);

        _kategoriDepo = kategoriDepo;
        _islemDepo = islemDepo;
        _gunluk = gunluk;
    }

    public async Task VarsayilanKategorileriYukleAsync(CancellationToken iptal = default)
    {
        var mevcut = await _kategoriDepo.OkuAsync(iptal);
        if (mevcut.Count > 0)
        {
            return;
        }

        Kategori[] varsayilanlar =
        [
            new(1, "Maaş", 0m, IslemTuru.Gelir),
            new(2, "Burs", 0m, IslemTuru.Gelir),
            new(3, "Ek Gelir", 0m, IslemTuru.Gelir),
            new(4, "Gıda", 6_000m, IslemTuru.Gider),
            new(5, "Ulaşım", 2_000m, IslemTuru.Gider),
            new(6, "Fatura", 3_000m, IslemTuru.Gider),
            new(7, "Eğitim", 2_500m, IslemTuru.Gider),
            new(8, "Eğlence", 1_500m, IslemTuru.Gider),
            new(9, "Diğer", 0m, IslemTuru.Gider),
        ];

        await _kategoriDepo.YazAsync(varsayilanlar, iptal);
        _gunluk.LogInformation("{Sayi} varsayılan kategori yüklendi", varsayilanlar.Length);
    }

    public async Task<IReadOnlyList<Kategori>> ListeleAsync(CancellationToken iptal = default)
    {
        var kategoriler = await _kategoriDepo.OkuAsync(iptal);
        return kategoriler.OrderBy(k => k.Tur).ThenBy(k => k.Id).ToList();
    }

    public async Task<Kategori?> BulAsync(int kategoriId, CancellationToken iptal = default)
    {
        var kategoriler = await _kategoriDepo.OkuAsync(iptal);
        return kategoriler.FirstOrDefault(k => k.Id == kategoriId);
    }

    public async Task<Sonuc<Kategori>> EkleAsync(
        string ad,
        decimal aylikLimit,
        IslemTuru tur,
        CancellationToken iptal = default)
    {
        if (string.IsNullOrWhiteSpace(ad))
        {
            return new Hatali<Kategori>("Kategori adı boş olamaz.");
        }

        if (aylikLimit < 0m)
        {
            return new Hatali<Kategori>("Aylık limit negatif olamaz.");
        }

        if (tur == IslemTuru.Gelir && aylikLimit > 0m)
        {
            return new Hatali<Kategori>("Gelir kategorisine harcama limiti tanımlanamaz.");
        }

        string temizAd = ad.Trim();
        var mevcut = (await _kategoriDepo.OkuAsync(iptal)).ToList();

        if (mevcut.Any(k => k.Ad.Equals(temizAd, StringComparison.OrdinalIgnoreCase) && k.Tur == tur))
        {
            return new Hatali<Kategori>($"'{temizAd}' adlı {tur} kategorisi zaten kayıtlı.");
        }

        int yeniId = mevcut.Count == 0 ? 1 : mevcut.Max(k => k.Id) + 1;
        var yeniKategori = new Kategori(yeniId, temizAd, aylikLimit, tur);
        mevcut.Add(yeniKategori);

        await _kategoriDepo.YazAsync(mevcut, iptal);
        _gunluk.LogInformation("Yeni kategori eklendi: {Ad} ({Tur}, Limit: {Limit})", yeniKategori.Ad, yeniKategori.Tur, yeniKategori.AylikLimit);

        return new Basarili<Kategori>(yeniKategori);
    }

    public async Task<Sonuc<Kategori>> LimitGuncelleAsync(
        int kategoriId,
        decimal yeniLimit,
        CancellationToken iptal = default)
    {
        if (yeniLimit < 0m)
        {
            return new Hatali<Kategori>("Aylık limit negatif olamaz.");
        }

        var mevcut = (await _kategoriDepo.OkuAsync(iptal)).ToList();
        int indeks = mevcut.FindIndex(k => k.Id == kategoriId);
        if (indeks < 0)
        {
            return new Hatali<Kategori>($"{kategoriId} numaralı kategori bulunamadı.");
        }

        var eski = mevcut[indeks];
        if (eski.Tur == IslemTuru.Gelir && yeniLimit > 0m)
        {
            return new Hatali<Kategori>("Gelir kategorisine harcama limiti tanımlanamaz.");
        }

        var guncel = eski with { AylikLimit = yeniLimit };
        mevcut[indeks] = guncel;

        await _kategoriDepo.YazAsync(mevcut, iptal);
        _gunluk.LogInformation("Kategori limiti güncellendi: {Ad} -> {YeniLimit}", guncel.Ad, guncel.AylikLimit);

        return new Basarili<Kategori>(guncel);
    }

    public async Task<Sonuc<Kategori>> SilAsync(int kategoriId, CancellationToken iptal = default)
    {
        var kategoriler = (await _kategoriDepo.OkuAsync(iptal)).ToList();
        var silinecek = kategoriler.FirstOrDefault(k => k.Id == kategoriId);
        if (silinecek is null)
        {
            return new Hatali<Kategori>($"{kategoriId} numaralı kategori bulunamadı.");
        }

        var islemler = await _islemDepo.OkuAsync(iptal);
        if (islemler.Any(i => i.KategoriId == kategoriId))
        {
            return new Hatali<Kategori>($"'{silinecek.Ad}' kategorisine bağlı işlemler bulunduğu için silinemez.");
        }

        kategoriler.Remove(silinecek);
        await _kategoriDepo.YazAsync(kategoriler, iptal);
        _gunluk.LogInformation("Kategori silindi: {Ad} (ID: {Id})", silinecek.Ad, silinecek.Id);

        return new Basarili<Kategori>(silinecek);
    }
}
