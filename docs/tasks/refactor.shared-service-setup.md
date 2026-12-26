# Refactor: Servis Kurulumunun Tek Yerde Toplanması

## Ne Yaptık?

Beş serviste kopyalanan üç şeyi `Shared.Core`'a taşıdık. Davranış değişmedi.

| Eskiden her serviste | Şimdi |
| :-- | :-- |
| Handler hattı: doğrulama, loglama, süre ölçümü | `opts.UseSharedApplicationMessaging(assembly)` |
| `DbContext`: havuz, üç interceptor, sağlık kontrolü, `IUnitOfWork` | `services.AddSharedDbContext<TDbContext>(configuration)` |
| Test token'ı, bekleme, kuyruğa olay gönderme | `ShuffleSeries.Shared.Core.Testing` projesi |

İskelet betiği de aynı metotları üretir.

## Neden Yaptık?

* **Kopyalar ayrışır.** Betik hâlâ havuzsuz `AddDbContext` üretiyordu, servisler havuzlu kullanıyordu. Hiçbir derleme bunu göstermez.
* **Yeni kural tek yerden gelir.** Bütün servislere bir middleware veya interceptor eklemek artık tek satırdır.
* **Neden ayrı test projesi?** Test anahtarı ve yardımcıları, servislerin yayımladığı projelere girmemeli. Hiçbir servis bu projeye bağlı değildir.
* **Neden bu kadarla bıraktık?** `Program.cs` dosyaları benzer görünür ama servise göre ayrışır (hız sınırı, statik dosya, gRPC). Tek metoda toplamak seçeneklerle dolu bir ayar nesnesi doğururdu.

## Hangi Pattern'leri Kullandık?

* **Extension method ile ortak kurulum:** Servise özgü değer (assembly, `DbContext` tipi) dışarıdan verilir; ortak kod hiçbir servisin adını bilmez.

## Nasıl Test Edilir?

```bash
dotnet test
```

| Senaryo | Beklenen |
| :--- | :--- |
| Bütün servislerin testleri | Değişmeden geçer |
| `scripts/wolverine-codegen.sh --check` | Üretilen kod güncel |
| İskelet betiğiyle yeni servis | Derlenir, testleri geçer |
