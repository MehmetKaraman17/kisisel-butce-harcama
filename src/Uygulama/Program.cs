using System.Text;
using Altyapi;
using Cekirdek;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Uygulama;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
{
    ValidateScopes = true,
    ValidateOnBuild = true,
}));

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o => o.SingleLine = true);

builder.Services.Configure<DepoAyarlari>(builder.Configuration.GetSection("Depo"));
builder.Services.Configure<ButceAyarlari>(builder.Configuration.GetSection("Butce"));
builder.Services.AddSingleton(typeof(IDepo<>), typeof(JsonDepo<>));

builder.Services.AddSingleton<LimitUyariKanali>();
builder.Services.AddSingleton<ILimitUyariKuyrugu>(sp => sp.GetRequiredService<LimitUyariKanali>());
builder.Services.AddSingleton<LimitUyariIsleyici>();
builder.Services.AddSingleton<ILimitUyariGecmisi>(sp => sp.GetRequiredService<LimitUyariIsleyici>());
builder.Services.AddHostedService<LimitUyariArkaPlanHizmeti>();

builder.Services.AddSingleton<KategoriServisi>();
builder.Services.AddSingleton<ButceServisi>();
builder.Services.AddSingleton<RaporServisi>();
builder.Services.AddSingleton<Menu>();

using var host = builder.Build();

using var iptal = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    iptal.Cancel();
};

await host.StartAsync(iptal.Token);
try
{
    await host.Services.GetRequiredService<Menu>().CalistirAsync(iptal.Token);
}
finally
{
    await host.StopAsync();
}
