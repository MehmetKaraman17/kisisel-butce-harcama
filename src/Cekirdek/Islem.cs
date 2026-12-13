namespace Cekirdek;

public sealed record Islem(
    int Id,
    int KategoriId,
    IslemTuru Tur,
    decimal Tutar,
    DateTime Tarih,
    string Aciklama);
