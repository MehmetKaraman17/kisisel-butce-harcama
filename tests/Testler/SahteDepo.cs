using Cekirdek;

namespace Testler;

// Dosya sistemine dokunmadan servisleri sınamak için bellek içi sahte depo.
internal sealed class SahteDepo<T> : IDepo<T>
{
    private List<T> _ogeler;

    public SahteDepo(IEnumerable<T>? baslangic = null)
    {
        _ogeler = baslangic?.ToList() ?? [];
    }

    public Task<IReadOnlyList<T>> OkuAsync(CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<T>>(_ogeler.ToList());
    }

    public Task YazAsync(IReadOnlyList<T> ogeler, CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(ogeler);
        _ogeler = ogeler.ToList();
        return Task.CompletedTask;
    }
}
