using System.Globalization;
using System.Text;
using Cekirdek;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Altyapi;

// LimitUyariKanali'ndan gelen olayları arka planda dosyaya kaydeder ve
// kayıtlı geçmişi okur.
public sealed class LimitUyariIsleyici : ILimitUyariGecmisi
{
    private static readonly CultureInfo TurkceKultur = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Encoding Utf8Bomsuz = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly LimitUyariKanali _kanal;
    private readonly string _klasor;
    private readonly string _dosya;
    private readonly string _paraBirimi;
    private readonly ILogger<LimitUyariIsleyici> _gunluk;

    public LimitUyariIsleyici(
        LimitUyariKanali kanal,
        IOptions<DepoAyarlari> depoAyarlari,
        IOptions<ButceAyarlari> butceAyarlari,
        ILogger<LimitUyariIsleyici> gunluk)
    {
        ArgumentNullException.ThrowIfNull(kanal);
        ArgumentNullException.ThrowIfNull(depoAyarlari);
        ArgumentNullException.ThrowIfNull(butceAyarlari);
        ArgumentNullException.ThrowIfNull(gunluk);

        _kanal = kanal;
        _klasor = depoAyarlari.Value.Klasor;
        _dosya = Path.Combine(_klasor, "limit-uyarilari.log");
        _paraBirimi = butceAyarlari.Value.ParaBirimi;
        _gunluk = gunluk;
    }

    public async Task CalistirAsync(CancellationToken iptal)
    {
        await foreach (var olay in _kanal.OkuAsync(iptal))
        {
            Directory.CreateDirectory(_klasor);
            string satir = SatirBicimle(olay);
            await File.AppendAllTextAsync(_dosya, satir + Environment.NewLine, Utf8Bomsuz, iptal);

            _gunluk.LogInformation(
                "Limit uyarısı arka planda kaydedildi: {Kategori} ({Ay:00}/{Yil})",
                olay.Kategori.Ad,
                olay.Ay,
                olay.Yil);
        }
    }

    public async Task<IReadOnlyList<string>> OkuAsync(CancellationToken iptal = default)
    {
        if (!File.Exists(_dosya))
        {
            return [];
        }

        string[] satirlar = await File.ReadAllLinesAsync(_dosya, Utf8Bomsuz, iptal);
        return satirlar;
    }

    private string SatirBicimle(LimitUyariOlayi olay)
    {
        string zaman = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss", TurkceKultur);
        string baslik = olay.Durum == ButceDurumu.Asildi ? "LİMİT AŞILDI" : "LİMİT UYARISI";
        string harcama = olay.ToplamHarcama.ToString("N2", TurkceKultur);
        string limit = olay.Limit.ToString("N2", TurkceKultur);
        string yuzde = olay.KullanimYuzdesi.ToString("N1", TurkceKultur);

        return $"{zaman} | [{baslik}] | {olay.Kategori.Ad} ({olay.Ay:00}/{olay.Yil}) | " +
               $"{harcama} / {limit} {_paraBirimi} (%{yuzde})";
    }
}
