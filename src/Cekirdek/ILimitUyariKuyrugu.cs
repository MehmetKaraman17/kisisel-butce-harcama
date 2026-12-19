namespace Cekirdek;

// Limit uyarılarını arka planda işlenmek üzere kuyruğa alan soyutlama.
public interface ILimitUyariKuyrugu
{
    ValueTask KuyrugaEkleAsync(LimitUyariOlayi olay, CancellationToken iptal = default);
}

// Arka planda kaydedilmiş limit uyarı geçmişini okuyan soyutlama.
public interface ILimitUyariGecmisi
{
    Task<IReadOnlyList<string>> OkuAsync(CancellationToken iptal = default);
}
