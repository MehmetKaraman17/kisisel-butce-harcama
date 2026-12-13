namespace Cekirdek;

public static class ButceKurallari
{
    public static ButceDurumu LimitDurumuHesapla(decimal harcama, decimal limit, decimal uyariEsigiYuzdesi)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(harcama);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        if (uyariEsigiYuzdesi is <= 0m or > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(uyariEsigiYuzdesi),
                "Uyarı eşiği 1 ile 100 arasında olmalıdır.");
        }

        if (limit == 0m)
        {
            return ButceDurumu.Limitsiz;
        }

        decimal kullanimYuzdesi = (harcama / limit) * 100m;
        return kullanimYuzdesi switch
        {
            > 100m => ButceDurumu.Asildi,
            _ when kullanimYuzdesi >= uyariEsigiYuzdesi => ButceDurumu.Uyari,
            >= 50m => ButceDurumu.Normal,
            _ => ButceDurumu.Rahat,
        };
    }

    public static string IslemEtiketiOlustur(Islem islem, decimal yuksekHarcamaSiniri)
    {
        ArgumentNullException.ThrowIfNull(islem);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(yuksekHarcamaSiniri);

        return islem switch
        {
            { Tur: IslemTuru.Gelir, Tutar: >= 20_000m } => "Yüksek Gelir",
            { Tur: IslemTuru.Gelir } => "Gelir",
            { Tur: IslemTuru.Gider } when islem.Tutar >= yuksekHarcamaSiniri => "Yüksek Gider",
            { Tur: IslemTuru.Gider, Tutar: >= 500m } => "Orta Gider",
            { Tur: IslemTuru.Gider } => "Küçük Gider",
            _ => throw new InvalidOperationException($"Tanımsız işlem türü: {islem.Tur}"),
        };
    }
}
