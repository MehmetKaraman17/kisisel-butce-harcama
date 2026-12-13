namespace Cekirdek;

public sealed record Kategori(
    int Id,
    string Ad,
    decimal AylikLimit,
    IslemTuru Tur);
