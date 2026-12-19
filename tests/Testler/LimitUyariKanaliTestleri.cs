using Altyapi;
using Cekirdek;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public sealed class LimitUyariKanaliTestleri : IDisposable
{
    private readonly string _klasor =
        Path.Combine(Path.GetTempPath(), "sd329-uyari-test-" + Guid.NewGuid().ToString("N"));

    private LimitUyariIsleyici IsleyiciKur(LimitUyariKanali kanal)
        => new(
            kanal,
            Options.Create(new DepoAyarlari { Klasor = _klasor }),
            Options.Create(new ButceAyarlari { ParaBirimi = "TL" }),
            NullLogger<LimitUyariIsleyici>.Instance);

    [Fact]
    public async Task Kuyruga_eklenen_uyarilar_arka_planda_sirayla_dosyaya_yazilir()
    {
        var kanal = new LimitUyariKanali();
        var isleyici = IsleyiciKur(kanal);
        var kategori = new Kategori(1, "Gıda", 1_000m, IslemTuru.Gider);

        var arkaPlanGorevi = Task.Run(() => isleyici.CalistirAsync(CancellationToken.None));

        await kanal.KuyrugaEkleAsync(new LimitUyariOlayi(kategori, 2026, 12, 850m, 1_000m, 85m, ButceDurumu.Uyari));
        await kanal.KuyrugaEkleAsync(new LimitUyariOlayi(kategori, 2026, 12, 1_150m, 1_000m, 115m, ButceDurumu.Asildi));
        kanal.Tamamla();

        await arkaPlanGorevi;

        var satirlar = await isleyici.OkuAsync();
        Assert.Equal(2, satirlar.Count);
        Assert.Contains("LİMİT UYARISI", satirlar[0], StringComparison.Ordinal);
        Assert.Contains("Gıda (12/2026)", satirlar[0], StringComparison.Ordinal);
        Assert.Contains("LİMİT AŞILDI", satirlar[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dosya_yokken_uyari_gecmisi_bos_liste_doner()
    {
        var isleyici = IsleyiciKur(new LimitUyariKanali());

        var kayitlar = await isleyici.OkuAsync();

        Assert.Empty(kayitlar);
    }

    [Fact]
    public async Task Iptal_edilen_token_ile_arka_plan_isleyici_iptal_olur()
    {
        var kanal = new LimitUyariKanali();
        var isleyici = IsleyiciKur(kanal);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => isleyici.CalistirAsync(cts.Token));
    }

    [Fact]
    public async Task ButceServisi_limit_uyarisinda_kanala_olay_ekler_ve_dosyaya_kaydedilir()
    {
        var kanal = new LimitUyariKanali();
        var isleyici = IsleyiciKur(kanal);
        var gida = new Kategori(1, "Gıda", 1_000m, IslemTuru.Gider);

        var servis = new ButceServisi(
            new SahteDepo<Islem>(),
            new SahteDepo<Kategori>([gida]),
            Options.Create(new ButceAyarlari { UyariEsigiYuzdesi = 80m }),
            NullLogger<ButceServisi>.Instance,
            kanal);

        var arkaPlanGorevi = Task.Run(() => isleyici.CalistirAsync(CancellationToken.None));

        await servis.IslemEkleAsync(gida.Id, 900m, "Aylık market", new DateTime(2026, 12, 19));
        kanal.Tamamla();
        await arkaPlanGorevi;

        var kayitlar = await isleyici.OkuAsync();
        Assert.Single(kayitlar);
        Assert.Contains("Gıda (12/2026)", kayitlar[0], StringComparison.Ordinal);
        Assert.Contains("LİMİT UYARISI", kayitlar[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ButceServisi_esik_altindaki_giderde_kanala_olay_eklemez()
    {
        var kanal = new LimitUyariKanali();
        var isleyici = IsleyiciKur(kanal);
        var gida = new Kategori(1, "Gıda", 1_000m, IslemTuru.Gider);

        var servis = new ButceServisi(
            new SahteDepo<Islem>(),
            new SahteDepo<Kategori>([gida]),
            Options.Create(new ButceAyarlari { UyariEsigiYuzdesi = 80m }),
            NullLogger<ButceServisi>.Instance,
            kanal);

        var arkaPlanGorevi = Task.Run(() => isleyici.CalistirAsync(CancellationToken.None));

        await servis.IslemEkleAsync(gida.Id, 400m, "Küçük alışveriş", new DateTime(2026, 12, 19));
        kanal.Tamamla();
        await arkaPlanGorevi;

        var kayitlar = await isleyici.OkuAsync();
        Assert.Empty(kayitlar);
    }

    public void Dispose()
    {
        if (Directory.Exists(_klasor))
        {
            Directory.Delete(_klasor, recursive: true);
        }
    }
}
