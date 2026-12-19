using System.Threading.Channels;
using Cekirdek;

namespace Altyapi;

// Limit uyarılarını üretici (ButceServisi) ile arka plan tüketicisi arasında
// kilitsiz ve eşzamanlı aktaran sınırlı Channel<T> kuyruğu (12. hafta).
public sealed class LimitUyariKanali : ILimitUyariKuyrugu
{
    private readonly Channel<LimitUyariOlayi> _kanal;

    public LimitUyariKanali(int kapasite = 100)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(kapasite);

        _kanal = Channel.CreateBounded<LimitUyariOlayi>(new BoundedChannelOptions(kapasite)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public ValueTask KuyrugaEkleAsync(LimitUyariOlayi olay, CancellationToken iptal = default)
    {
        ArgumentNullException.ThrowIfNull(olay);
        return _kanal.Writer.WriteAsync(olay, iptal);
    }

    public IAsyncEnumerable<LimitUyariOlayi> OkuAsync(CancellationToken iptal = default)
        => _kanal.Reader.ReadAllAsync(iptal);

    public void Tamamla()
        => _kanal.Writer.TryComplete();
}
