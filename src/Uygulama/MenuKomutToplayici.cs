using System.Reflection;

namespace Uygulama;

public sealed record MenuKomutu(
    string Anahtar,
    string Baslik,
    int Sira,
    Func<CancellationToken, Task> CalistirAsync);

// [MenuKomutu] özniteliğiyle işaretlenmiş metotları yansımayla (reflection)
// keşfedip sıraya dizen yardımcı sınıf (13. hafta).
public static class MenuKomutToplayici
{
    private const BindingFlags AramaBayraklari =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static IReadOnlyList<MenuKomutu> Topla(object hedef)
    {
        ArgumentNullException.ThrowIfNull(hedef);

        var komutlar = new List<MenuKomutu>();
        var anahtarlar = new HashSet<string>(StringComparer.Ordinal);

        foreach (var metot in hedef.GetType().GetMethods(AramaBayraklari))
        {
            var oznitelik = metot.GetCustomAttribute<MenuKomutuAttribute>();
            if (oznitelik is null)
            {
                continue;
            }

            var parametreler = metot.GetParameters();
            if (metot.ReturnType != typeof(Task)
                || parametreler.Length != 1
                || parametreler[0].ParameterType != typeof(CancellationToken))
            {
                throw new InvalidOperationException(
                    $"'{metot.Name}' metodu Task(CancellationToken) imzasına sahip olmalıdır.");
            }

            if (!anahtarlar.Add(oznitelik.Anahtar))
            {
                throw new InvalidOperationException(
                    $"'{oznitelik.Anahtar}' menü anahtarı birden fazla metotta kullanılmış.");
            }

            var delege = metot.CreateDelegate<Func<CancellationToken, Task>>(hedef);
            komutlar.Add(new MenuKomutu(oznitelik.Anahtar, oznitelik.Baslik, oznitelik.Sira, delege));
        }

        return komutlar.OrderBy(k => k.Sira).ToList();
    }
}
