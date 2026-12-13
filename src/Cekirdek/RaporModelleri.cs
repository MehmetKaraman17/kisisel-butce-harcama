namespace Cekirdek;

public sealed record KategoriHarcamaOzeti(
    Kategori Kategori,
    decimal ToplamHarcama,
    int IslemSayisi,
    decimal KalanLimit,
    decimal KullanimYuzdesi,
    ButceDurumu Durum);

public sealed record AylikBakiyeOzeti(
    int Yil,
    int Ay,
    decimal ToplamGelir,
    decimal ToplamGider,
    decimal NetBakiye,
    int IslemSayisi,
    decimal OrtalamaGider);
