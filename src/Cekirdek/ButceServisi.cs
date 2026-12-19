using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cekirdek;

public sealed class ButceServisi
{
    private readonly IDepo<Islem> _islemDepo;
    private readonly IDepo<Kategori> _kategoriDepo;
    private readonly ButceAyarlari _ayarlar;
    private readonly ILogger<ButceServisi> _gunluk;
    private readonly ILimitUyariKuyrugu? _uyariKuyrugu;

    public event EventHandler<LimitUyariOlayi>? LimitUyarisiTetiklendi;

    public ButceServisi(
        IDepo<Islem> islemDepo,
        IDepo<Kategori> kategoriDepo,
        IOptions<ButceAyarlari> ayarlar,
        ILogger<ButceServisi> gunluk,
        ILimitUyariKuyrugu? uyariKuyrugu = null)
    {
        ArgumentNullException.ThrowIfNull(islemDepo);
        ArgumentNullException.ThrowIfNull(kategoriDepo);
        ArgumentNullException.ThrowIfNull(ayarlar);
        ArgumentNullException.ThrowIfNull(gunluk);

        var deger = ayarlar.Value;
        if (deger.UyariEsigiYuzdesi is <= 0m or > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ayarlar),
                "UyariEsigiYuzdesi 1 ile 100 arasında olmalıdır.");
        }

        if (deger.TekIslemAzamiTutari <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ayarlar),
                "TekIslemAzamiTutari sıfırdan büyük olmalıdır.");
        }

        if (deger.YuksekHarcamaSiniri <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ayarlar),
                "YuksekHarcamaSiniri sıfırdan büyük olmalıdır.");
        }

        _islemDepo = islemDepo;
        _kategoriDepo = kategoriDepo;
        _ayarlar = deger;
        _gunluk = gunluk;
        _uyariKuyrugu = uyariKuyrugu;
    }

    public async Task<Sonuc<Islem>> IslemEkleAsync(
        int kategoriId,
        decimal tutar,
        string aciklama,
        DateTime? tarih = null,
        CancellationToken iptal = default)
    {
        if (TutarVeAciklamaDogrula(tutar, aciklama) is string hata)
        {
            return new Hatali<Islem>(hata);
        }

        var kategoriler = await _kategoriDepo.OkuAsync(iptal);
        var kategori = kategoriler.FirstOrDefault(k => k.Id == kategoriId);
        if (kategori is null)
        {
            return new Hatali<Islem>($"{kategoriId} numaralı kategori bulunamadı.");
        }

        var islemler = (await _islemDepo.OkuAsync(iptal)).ToList();
        int yeniId = islemler.Count == 0 ? 1 : islemler.Max(i => i.Id) + 1;
        DateTime islemTarihi = tarih ?? DateTime.Now;

        var yeniIslem = new Islem(
            yeniId,
            kategori.Id,
            kategori.Tur,
            tutar,
            islemTarihi,
            aciklama.Trim());

        islemler.Add(yeniIslem);
        await _islemDepo.YazAsync(islemler, iptal);

        _gunluk.LogInformation(
            "İşlem eklendi: ID={Id}, Tür={Tur}, Kategori={Kategori}, Tutar={Tutar}",
            yeniIslem.Id,
            yeniIslem.Tur,
            kategori.Ad,
            yeniIslem.Tutar);

        if (yeniIslem.Tur == IslemTuru.Gider && kategori.AylikLimit > 0m)
        {
            await LimitKontroluYapAsync(islemler, kategori, islemTarihi, iptal);
        }

        return new Basarili<Islem>(yeniIslem);
    }

    public async Task<Sonuc<Islem>> IslemGuncelleAsync(
        int islemId,
        decimal yeniTutar,
        string yeniAciklama,
        DateTime? yeniTarih = null,
        CancellationToken iptal = default)
    {
        if (TutarVeAciklamaDogrula(yeniTutar, yeniAciklama) is string hata)
        {
            return new Hatali<Islem>(hata);
        }

        var islemler = (await _islemDepo.OkuAsync(iptal)).ToList();
        int indeks = islemler.FindIndex(i => i.Id == islemId);
        if (indeks < 0)
        {
            return new Hatali<Islem>($"{islemId} numaralı işlem bulunamadı.");
        }

        var eski = islemler[indeks];
        var guncel = eski with
        {
            Tutar = yeniTutar,
            Aciklama = yeniAciklama.Trim(),
            Tarih = yeniTarih ?? eski.Tarih,
        };

        islemler[indeks] = guncel;
        await _islemDepo.YazAsync(islemler, iptal);

        _gunluk.LogInformation(
            "İşlem güncellendi: ID={Id}, EskiTutar={EskiTutar}, YeniTutar={YeniTutar}",
            guncel.Id,
            eski.Tutar,
            guncel.Tutar);

        if (guncel.Tur == IslemTuru.Gider)
        {
            var kategoriler = await _kategoriDepo.OkuAsync(iptal);
            var kategori = kategoriler.FirstOrDefault(k => k.Id == guncel.KategoriId);
            if (kategori is not null && kategori.AylikLimit > 0m)
            {
                await LimitKontroluYapAsync(islemler, kategori, guncel.Tarih, iptal);
            }
        }

        return new Basarili<Islem>(guncel);
    }

    private string? TutarVeAciklamaDogrula(decimal tutar, string aciklama)
    {
        if (tutar <= 0m)
        {
            return "İşlem tutarı sıfırdan büyük olmalıdır.";
        }

        if (tutar > _ayarlar.TekIslemAzamiTutari)
        {
            return $"Tek seferde en fazla {_ayarlar.TekIslemAzamiTutari:N2} {_ayarlar.ParaBirimi} tutarında işlem eklenebilir.";
        }

        if (string.IsNullOrWhiteSpace(aciklama))
        {
            return "Açıklama boş bırakılamaz.";
        }

        return null;
    }

    private async Task LimitKontroluYapAsync(
        List<Islem> islemler,
        Kategori kategori,
        DateTime islemTarihi,
        CancellationToken iptal)
    {
        decimal aylikToplam = islemler
            .Where(i => i.KategoriId == kategori.Id
                        && i.Tur == IslemTuru.Gider
                        && i.Tarih.Year == islemTarihi.Year
                        && i.Tarih.Month == islemTarihi.Month)
            .Sum(i => i.Tutar);

        var durum = ButceKurallari.LimitDurumuHesapla(
            aylikToplam,
            kategori.AylikLimit,
            _ayarlar.UyariEsigiYuzdesi);

        if (durum is ButceDurumu.Uyari or ButceDurumu.Asildi)
        {
            decimal yuzde = Math.Round((aylikToplam / kategori.AylikLimit) * 100m, 1);
            var olay = new LimitUyariOlayi(
                kategori,
                islemTarihi.Year,
                islemTarihi.Month,
                aylikToplam,
                kategori.AylikLimit,
                yuzde,
                durum);

            _gunluk.LogWarning(
                "Bütçe limiti uyarısı: {Kategori} ({Yil}-{Ay}) %{Yuzde} ({Toplam}/{Limit})",
                kategori.Ad,
                olay.Yil,
                olay.Ay,
                olay.KullanimYuzdesi,
                olay.ToplamHarcama,
                olay.Limit);

            LimitUyarisiTetiklendi?.Invoke(this, olay);

            if (_uyariKuyrugu is not null)
            {
                await _uyariKuyrugu.KuyrugaEkleAsync(olay, iptal);
            }
        }
    }

    public async Task<Sonuc<Islem>> IslemSilAsync(int islemId, CancellationToken iptal = default)
    {
        var islemler = (await _islemDepo.OkuAsync(iptal)).ToList();
        var silinecek = islemler.FirstOrDefault(i => i.Id == islemId);
        if (silinecek is null)
        {
            return new Hatali<Islem>($"{islemId} numaralı işlem bulunamadı.");
        }

        islemler.Remove(silinecek);
        await _islemDepo.YazAsync(islemler, iptal);
        _gunluk.LogInformation("İşlem silindi: ID={Id}, Tutar={Tutar}", silinecek.Id, silinecek.Tutar);

        return new Basarili<Islem>(silinecek);
    }

    public async Task<IReadOnlyList<Islem>> TumIslemleriGetirAsync(CancellationToken iptal = default)
    {
        var islemler = await _islemDepo.OkuAsync(iptal);
        return islemler
            .OrderByDescending(i => i.Tarih)
            .ThenByDescending(i => i.Id)
            .ToList();
    }

    public string Etiketle(Islem islem)
        => ButceKurallari.IslemEtiketiOlustur(islem, _ayarlar.YuksekHarcamaSiniri);
}
