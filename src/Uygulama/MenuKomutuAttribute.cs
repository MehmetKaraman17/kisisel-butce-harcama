namespace Uygulama;

// Konsol menüsündeki bir komutu tanımlayan özel öznitelik (13. hafta: öznitelik ve yansıma).
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class MenuKomutuAttribute : Attribute
{
    public MenuKomutuAttribute(string anahtar, string baslik, int sira)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(anahtar);
        ArgumentException.ThrowIfNullOrWhiteSpace(baslik);

        Anahtar = anahtar.Trim();
        Baslik = baslik.Trim();
        Sira = sira;
    }

    public string Anahtar { get; }

    public string Baslik { get; }

    public int Sira { get; }
}
