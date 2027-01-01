using Cekirdek;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Uygulama;

namespace Testler;

public sealed class MenuKomutToplayiciTestleri
{
    [Fact]
    public async Task Oznitelikli_metotlari_siraya_gore_toplar_ve_calistirir()
    {
        var hedef = new OrnekHedef();

        var komutlar = MenuKomutToplayici.Topla(hedef);

        Assert.Equal(2, komutlar.Count);
        Assert.Equal(["1", "2"], komutlar.Select(k => k.Anahtar).ToArray());
        Assert.Equal(["İlk komut", "İkinci komut"], komutlar.Select(k => k.Baslik).ToArray());

        await komutlar[1].CalistirAsync(CancellationToken.None);
        Assert.Equal("ikinci", hedef.SonCalisan);
    }

    [Fact]
    public void Ayni_anahtarli_iki_komutta_istisna_firlatir()
    {
        var hedef = new CakisanAnahtarHedef();

        Assert.Throws<InvalidOperationException>(() => MenuKomutToplayici.Topla(hedef));
    }

    [Fact]
    public void Yanlis_imzali_metotta_istisna_firlatir()
    {
        var hedef = new YanlisImzaHedef();

        Assert.Throws<InvalidOperationException>(() => MenuKomutToplayici.Topla(hedef));
    }

    [Fact]
    public void Bos_anahtar_veya_baslikla_oznitelik_kurulursa_istisna_firlatir()
    {
        Assert.Throws<ArgumentException>(() => new MenuKomutuAttribute(" ", "Başlık", 1));
        Assert.Throws<ArgumentException>(() => new MenuKomutuAttribute("1", "", 1));
    }

    [Fact]
    public void Gercek_menu_sinifindaki_tum_komutlar_eksiksiz_toplanir()
    {
        var kategoriDepo = new SahteDepo<Kategori>();
        var islemDepo = new SahteDepo<Islem>();
        var ayarlar = Options.Create(new ButceAyarlari());

        var menu = new Menu(
            new KategoriServisi(kategoriDepo, islemDepo, NullLogger<KategoriServisi>.Instance),
            new ButceServisi(islemDepo, kategoriDepo, ayarlar, NullLogger<ButceServisi>.Instance),
            new RaporServisi(islemDepo, kategoriDepo, ayarlar, NullLogger<RaporServisi>.Instance),
            new BosUyariGecmisi(),
            ayarlar,
            NullLogger<Menu>.Instance);

        var komutlar = MenuKomutToplayici.Topla(menu);

        Assert.Equal(11, komutlar.Count);
        Assert.Equal(
            ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11"],
            komutlar.Select(k => k.Anahtar).ToArray());
    }

    private sealed class OrnekHedef
    {
        public string? SonCalisan { get; private set; }

        [MenuKomutu("2", "İkinci komut", 2)]
        private Task IkinciAsync(CancellationToken iptal)
        {
            iptal.ThrowIfCancellationRequested();
            SonCalisan = "ikinci";
            return Task.CompletedTask;
        }

        [MenuKomutu("1", "İlk komut", 1)]
        private Task IlkAsync(CancellationToken iptal)
        {
            iptal.ThrowIfCancellationRequested();
            SonCalisan = "ilk";
            return Task.CompletedTask;
        }

        public static void OzniteliksizMetot()
        {
        }
    }

    private sealed class CakisanAnahtarHedef
    {
        private int _cagri;

        [MenuKomutu("1", "Birinci", 1)]
        private Task AAsync(CancellationToken _)
        {
            _cagri++;
            return Task.CompletedTask;
        }

        [MenuKomutu("1", "İkinci", 2)]
        private Task BAsync(CancellationToken _)
        {
            _cagri++;
            return Task.CompletedTask;
        }
    }

    private sealed class YanlisImzaHedef
    {
        private int _cagri;

        [MenuKomutu("1", "Bozuk", 1)]
        private void YanlisMetot()
        {
            _cagri++;
        }
    }

    private sealed class BosUyariGecmisi : ILimitUyariGecmisi
    {
        public Task<IReadOnlyList<string>> OkuAsync(CancellationToken iptal = default)
            => Task.FromResult<IReadOnlyList<string>>([]);
    }
}
