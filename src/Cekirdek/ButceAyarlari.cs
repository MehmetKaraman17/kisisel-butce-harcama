namespace Cekirdek;

// appsettings.json dosyasındaki "Butce" bölümü bu sınıfa bağlanır.
public sealed class ButceAyarlari
{
    public decimal UyariEsigiYuzdesi { get; set; } = 80m;

    public decimal YuksekHarcamaSiniri { get; set; } = 5_000m;

    public decimal TekIslemAzamiTutari { get; set; } = 1_000_000m;

    public string ParaBirimi { get; set; } = "TL";
}
