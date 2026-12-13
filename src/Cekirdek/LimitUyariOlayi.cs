namespace Cekirdek;

public sealed record LimitUyariOlayi(
    Kategori Kategori,
    int Yil,
    int Ay,
    decimal ToplamHarcama,
    decimal Limit,
    decimal KullanimYuzdesi,
    ButceDurumu Durum);
