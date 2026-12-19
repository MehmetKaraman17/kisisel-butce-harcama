using Altyapi;
using Microsoft.Extensions.Hosting;

namespace Uygulama;

// Channel<LimitUyariOlayi> kuyruğunu uygulama yaşam döngüsü boyunca arka planda
// tüketen barındırılan servis (12. hafta: eşzamanlılık).
public sealed class LimitUyariArkaPlanHizmeti : BackgroundService
{
    private readonly LimitUyariKanali _kanal;
    private readonly LimitUyariIsleyici _isleyici;

    public LimitUyariArkaPlanHizmeti(LimitUyariKanali kanal, LimitUyariIsleyici isleyici)
    {
        ArgumentNullException.ThrowIfNull(kanal);
        ArgumentNullException.ThrowIfNull(isleyici);

        _kanal = kanal;
        _isleyici = isleyici;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => _isleyici.CalistirAsync(stoppingToken);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _kanal.Tamamla();

        if (ExecuteTask is not null)
        {
            await Task.WhenAny(ExecuteTask, Task.Delay(TimeSpan.FromSeconds(2), cancellationToken));
        }

        await base.StopAsync(cancellationToken);
    }
}
