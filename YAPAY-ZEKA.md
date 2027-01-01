# Yapay Zekâ Kullanım Günlüğü

Bu projede yapay zekâ araçlarını kullanmanız serbesttir. Bu dosya, onları
**nasıl** kullandığınızı gösterir: ne istediniz, ne aldınız, neyi kabul
ettiniz, neyi düzelttiniz ya da reddettiniz ve doğru olduğundan nasıl emin
oldunuz.

İyi bir kayıt kısa ve dürüsttür. "Hepsini yapay zekâ yazdı, çalıştı" bir
kayıt değildir; "testim kırıldı, nedeni şuydu, şöyle düzelttim" bir
kayda örnektir. **Reddettiğiniz ya da düzelttiğiniz öneriler, kabul ettiklerinizden
daha değerlidir.**

Her önemli adımda (yeni bir servis, bir hata, bir tasarım kararı) tabloya
bir satır ekleyin. Commit'lerinizle aynı gün yazın; sonradan hatırlamak zordur.

| Tarih | Araç | Ne istedim | Ne aldım | Ne yaptım: kabul / düzelttim / reddettim, neden | Nasıl doğruladım |
| ----- | ---- | ---------- | -------- | ----------------------------------------------- | ---------------- |
| 13.12 | Antigravity | Yanlışlıkla `ConsoleApp11` yüklenen repoya resmi SD329 şablonunu geri kurmak | Yeni temiz `main` dalı açılıp şablonun 4 projesi geri yüklendi | Kabul ettim; mevcut `master` dalını bozmadan temiz `main` dalı üzerinden ilerledik | `dotnet test` ile 5/5 şablon testi geçti, 0 uyarı |
| 13.12 | Antigravity | Kişisel bütçe alanı için kayıt ve katman tasarımı | İlk taslaktaki `enum Kategori` yerine `IDepo<Kategori>` ile saklanan `record Kategori` ve `record Islem` önerildi | İlk `ConsoleApp11` denememdeki sabit `enum` yaklaşımını değiştirip `record` yapısını kabul ettim; böylece her kategoriye dinamik aylık limit tanımlanabildi ve `IDepo<T>` iki farklı tiple anlamlı biçimde kullanıldı | `Cekirdek` projesi 0 uyarıyla derlendi |
| 13.12 | Antigravity | İş kuralları, bütçe limiti olayı, desen eşleme ve LINQ rapor servislerinin yazılması | `ButceKurallari`, `KategoriServisi`, `ButceServisi`, `RaporServisi` sınıfları üretildi | Kabul ettim; gelir kategorisine limit tanımlanamaması, işlemi olan kategorinin silinememesi ve ayar doğrulamalarının koruma cümlesiyle yapılması kurallarını netleştirdik | `dotnet build` ile 0 uyarı, `dotnet test` ile doğrulandı |
| 13.12 | Antigravity | Konsol menüsü, DI kayıtları ve `appsettings.json` entegrasyonu | `Program.cs`, `Menu.cs` ve `appsettings.json` oluşturuldu; ilk sürümde `Console.InputEncoding = Encoding.UTF8` eklendi | Düzelttim: `InputEncoding` değişikliği Windows'ta girdi yönlendirmesinde sorun çıkardığı için kaldırdım, yalnızca `OutputEncoding` için BOM'suz `UTF8Encoding(false)` kullandım | Konsol uygulamasını örnek girdilerle uçtan uca çalıştırıp çıktı ve JSON kayıtlarını inceledim |
| 13.12 | Antigravity | Servisler, sınır değerler, olay tetiklenmesi ve LINQ raporları için xUnit birim testleri | `SahteDepo<T>`, `KategoriServisiTestleri`, `ButceServisiTestleri`, `RaporServisiTestleri` yazıldı | Kabul ettim; dosya sistemine dokunmayan `SahteDepo<T>` ile boş depo, sınır yüzdeleri (%50, %80, %100), geçersiz girdiler ve `CancellationToken` iptali sınandı | `dotnet test` ile 52/52 test durumu geçti (0 uyarı, 0 hata) |
| 17.12 | Antigravity | Mevcut mimariyi bozmadan işlem güncelleme (`IslemGuncelleAsync`) özelliği ve menü bağlantısı eklemek | `ButceServisi` içinde ortak doğrulama ve limit kontrolü yardımcıları çıkarıldı, `with` ifadesiyle güncelleme ve 4 yeni birim testi eklendi | Kabul ettim; mevcut menü numaralarını (1–8) bozmamak için 9. madde olarak eklendi ve gider tutarı güncellenince limit uyarısının da tekrar kontrol edilmesi sağlandı | `dotnet build` (0 uyarı) ve `dotnet test` ile 56/56 test geçti |
| 19.12 | Antigravity | 12. hafta artı puanı için `Channel<T>` ile arka plan limit uyarısı işleyicisi, testleri ve `README.md` `Artı puan` bölümü eklemek | `Cekirdek`'te `ILimitUyariKuyrugu`/`ILimitUyariGecmisi`, `Altyapi`'da sınırlı `Channel<LimitUyariOlayi>` (`LimitUyariKanali`) ve `LimitUyariIsleyici`, `Uygulama`'da `LimitUyariArkaPlanHizmeti` (`BackgroundService`) ve 5 birim testi eklendi | Kabul ettim; mevcut `ButceServisi` testlerini bozmamak için kuyruk bağımlılığı isteğe bağlı parametre olarak eklendi ve `Program.cs`'te `host.StartAsync`/`StopAsync` ile kapanışta bekleyen uyarıların dosyaya yazılması güvenceye alındı | `dotnet build` (0 uyarı), `dotnet test` (61/61 geçti) ve uçtan uca konsol çalıştırmasında `veri/limit-uyarilari.log` çıktısı kontrol edildi |
| 21.12 | Antigravity | 13. hafta (yansıma ve öznitelik) için menü komutlarını özel öznitelikle işaretleyip yansımayla toplamak ve testlerini yazmak | `MenuKomutuAttribute`, `MenuKomutToplayici` (`CreateDelegate` ile), `Menu.cs` dönüşümü ve `MenuKomutToplayiciTestleri` (5 test) üretildi | Düzelttim: testteki çakışan anahtar ve yanlış imza yardımcı metotları ilk taslakta `static` yazılmıştı; toplayıcı yalnızca örnek (`BindingFlags.Instance`) metotlarını taradığı için bunları örnek metotlara çevirdim | `dotnet build` (0 uyarı), `dotnet test` (66/66 geçti) ve konsol menüsünü uçtan uca çalıştırarak tüm 10 komutun sıralı listelendiğini doğruladım |
| 24.12 | Antigravity | 14. hafta (başarım ve bellek) için bir raporu ölçüp iyileştirmek ve önce/sonra sonuçlarını test ve `README.md` ile belgelemek | `RaporServisi.AylikBakiyeOzetiAsync` içindeki 5 geçişli + 2 ara `List<Islem>` ayıran akış `ReadOnlySpan<Islem>` (`CollectionsMarshal.AsSpan`) ile tek geçişli `AylikBakiyeHesapla` metoduna çevrildi; `RaporBasarimTestleri` (4 test) eklendi | Kabul ettim; zorunlu 3 LINQ raporu (`KategoriBazliAylikOzetAsync`, `IslemleriFiltreleAsync`, `EnYuksekHarcamalarAsync`) korunarak yalnızca 4. rapor optimize edildi ve eski sürümle birebir sonuç eşitliği sınandı | `dotnet build` (0 uyarı), `dotnet test` (70/70 geçti) ve `Release` ölçümünde 50.000 işlemde bellek 360.594 bayttan 98 bayta, süre 1,812 ms'den 0,238 ms'ye indi |
| 01.01 | Antigravity | Son teslim öncesi mevcut yapıyı bozmadan önceki ayla harcama karşılaştırması raporu, menü komutu ve testlerini eklemek | `AylikKarsilastirma` kaydı, `RaporServisi.AylikKarsilastirmaAsync`, `[MenuKomutu("11", ...)]` ve 3 yeni birim testi eklendi | Kabul ettim; Ocak ayında bir önceki yılın Aralık ayına geçiş (`DateOnly.AddMonths(-1)`) ve önceki ayda gider 0 iken sıfıra bölme yerine `null` yüzde dönmesi kontrol edildi | `dotnet build` (0 uyarı) ve `dotnet test` (73/73 geçti) ile doğrulandı |

## Değişiklik isteği

Son teslimden sonra reponuza bir **issue** açılacak ve sizden bir değişiklik
istenecek. O değişikliği yaparken kullandığınız yapay zekâ adımlarını da bu
tabloya ekleyin ve pull request açıklamasında bu bölüme bağlantı verin.
