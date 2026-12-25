# Task 2.8: Unutulmuş Cihazın Token'ı Hırsızlık Sayılmasın

## Ne Yaptık?

| Sorun | Düzeltme |
| :--- | :--- |
| Unutulmuş cihazın ölü token'ı kullanıcının bütün oturumlarını kapatıyordu | `RefreshTokenCommandHandler`: oturumu çıkışla veya toplu iptalle bitmiş token yalnızca `INVALID_REFRESH_TOKEN` alır |
| Çıkış, rotasyon kaydını silebiliyordu | `RefreshToken.Revoke` ilk iptal kaydını değiştirmez |
| Yanıtı kaybolmuş refresh'ten sonra çıkış, halef token'ı açık bırakıyordu | `User.RevokeRefreshToken` bu durumda halefi iptal eder |
| Hırsız token'ı iki kez döndürdükten sonra yapılan çıkış, onun oturumunu açık bırakıyordu | `RevokeTokenCommandHandler` bunu hırsızlık sayar: bütün oturumları kapatır, erişim token'larını kara listeye alır, yine `204` döner |

## Neden Yaptık?

* **Neden yalnızca `ReplacedByTokenHash` boş mu diye bakmadık?** Tabletin son refresh yanıtı parola değişiminden önce kaybolmuşsa elindeki token rotasyonludur. Yalnızca bu alana bakan düzeltmede telefonun oturumu yine kapandı; bunu entegrasyon testi gösterdi. `SecurityStamp` karşılaştırması iki durumu da kapsar ve ek sorgu gerektirmez.
* **Neden 30 saniyelik pencere aynı kaldı?** Pencere kaybolan yanıt içindir ve bilinçli bir karardır. Bu görev yalnızca pencere dışındaki yorumu değiştirir.

## Güvenlik Değerlendirmesi

İki birim testinin beklentisi, aşağıdaki bedel açıklandıktan sonra kullanıcı onayıyla değiştirildi.

### Sorun

`/api/auth/refresh`, iptal edilmiş her token'ın tekrarını hırsızlık sayıyordu. Parolasını değiştiren kullanıcının unuttuğu tablet günler sonra açıldığında, telefondaki yeni oturum da kapanıyordu.

### Hırsızlık tespiti neyi korur?

Refresh token'lar bir zincirdir: her kullanım eskisini iptal eder, yerine yenisini koyar. Eski bir token'ın yeniden gelmesi, zincirin iki kişide olduğunu gösterir ve canlı uçtaki token hırsızın elinde olabilir. Tespit bu canlı ucu kapatmak içindir. **Zincirin canlı ucu yoksa kapatılacak bir şey de yoktur.**

| Tekrar gelen token | Zincirin canlı ucu olabilir mi? | Önce | Sonra |
|---|---|---|---|
| Rotasyonla değişmiş, pencere dışında veya halefi kullanılmış | Evet | Hırsızlık | **Hırsızlık (aynı)** |
| Çıkışla iptal edilmiş, halefi yok | Hayır, çıkış ucu kapattı | Hırsızlık | Yalnızca bu istek reddedilir |
| Parola değişimi, misafir dönüşümü veya hırsızlık tespitinden önceki (`SecurityStamp` eski) | Hayır, toplu iptal bütün uçları kapattı | Hırsızlık | Yalnızca bu istek reddedilir |

### Çıkıştan sonraki tekrarı hırsızlık saymamanın bedeli

- **Kaybedilen:** Çıkıştan önce kopyalanmış bir token çıkıştan sonra denenirse artık alarm oluşmaz ve diğer cihazların oturumları kapanmaz. Kopya token yine reddedilir. Aynı cihazdan başka bir şey de çalınmışsa bunu bu yolla fark etmeyiz.
- **Kalan risk:** Hırsızın önceden aldığı bir erişim token'ı süresi dolana kadar (varsayılan en çok 60 dakika) çalışabilir. Önceden hırsızlık tespiti bunu da keserdi.
- **Kazanılan:** Ölü bir token'ı elinde tutan kişi (unutulmuş cihaz veya hırsız) kullanıcının bütün oturumlarını 30 gün boyunca tekrar tekrar kapatamaz. Çıkış isteğiyle yarışan bir refresh de diğer cihazları kapatmaz.

### Rol değişikliğinin küçük farkı

`SecurityStamp`'i yenileyen ama erişim token'larını kara listeye almayan bir işlemden (rol veya izin değişikliği) sonra gelen eski token da artık kara liste yazdırmaz. Hırsızın refresh token'ı yine ölüdür; erişim token'ı en çok süresi dolana kadar çalışır. Bugün mevcut kullanıcının rolünü yalnızca misafir dönüşümü değiştirir ve o akış kara listeyi zaten yazar.

### Kapatılan atlatma yolu

`/api/auth/revoke` kimlik doğrulaması istemez, ham token yeter. Çıkış, rotasyonla değişmiş token'ı yeniden iptal ederken `ReplacedByTokenHash` değerini siliyordu. Yeni kuralla hırsız çaldığı token'ı döndürüp eskisiyle çıkış yaparak izini silebilirdi; bu, testle gösterildi. Artık ilk iptal kaydı değişmez.

Bunun yan etkisi de kapatıldı: yanıtı kaybolmuş bir refresh'ten sonra eski token'la çıkış yapılırsa halefi de iptal edilir. Aksi hâlde eski token 30 saniyelik pencere içinde oturumu geri açabilirdi.

### Çıkışta hırsızlık tespiti

Kurban eski token'la çıkış yapınca uygulaması token'ı siler, yani hırsızlığı gösterecek bir refresh bir daha gelmez. Bu yüzden kanıt çıkış anında değerlendirilir (`User.IsContinuedBySomeoneElse`).

* **Ölçüt:** Sunulan token'ın halefi de rotasyona girmiş olmalı. Yalnızca iptal edilmiş halef, yanıtı kaybolduğu için tekrarlanan çıkıştır ve hırsızlık değildir.
* **Neden `204`?** Kullanıcı çıkmak istedi ve çıktı. Diğer cihazlar bir sonraki isteklerinde yeniden giriş ister.
* **Kalan sınır:** Hırsız token'ı kurbanın çıkışından önce yalnızca bir kez döndürdüyse kanıt yoktur; bu durumda çıkış onun refresh token'ını iptal eder, erişim token'ı en çok süresi dolana kadar çalışır.

## Hangi Pattern'leri Kullandık?

* **Refresh Token Rotation ve Reuse Detection:** Zincirin canlı ucu olabilecek her tekrar hâlâ bütün oturumları kapatır.
* **Security Stamp:** Toplu iptalden önceki bütün token ailelerini tek karşılaştırmayla ayırır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.Tests
```

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests
```

```bash
python3 e2e_tests/run_all.py
```

| Senaryo | Test |
| :--- | :--- |
| İki cihaz, parola değişimi, eski cihaz refresh; yeni oturum kalır (son yanıtı kaybolmuş cihaz dahil, PostgreSQL) | `RefreshToken_WhenForgottenDeviceReplaysAfterPasswordChange_ShouldKeepTheNewSession` |
| Hırsız döndürdüğü token'la çıkış yapsa da hırsızlık yakalanır (PostgreSQL) | `RefreshToken_WhenThiefRevokesTheRotatedToken_ShouldStillDetectTheft` |
| Yanıtı kaybolmuş refresh'ten sonra çıkış oturumu bitirir (PostgreSQL) | `RevokeToken_WhenLastRefreshResponseWasLost_ShouldEndTheSession_EvenWithinGrace` |
| Hırsızın devam ettirdiği oturumdan çıkış bütün oturumları kapatır (PostgreSQL) | `RevokeToken_WhenThiefAlreadyUsedTheSuccessor_ShouldEndEverySession` |
| Tekrarlanan çıkış diğer oturumlara dokunmaz (PostgreSQL) | `RevokeToken_WhenRepeatedAfterLostResponses_ShouldKeepOtherSessions` |
| Çıkışla iptal edilmiş token yalnızca reddedilir | `Handle_WhenTokenWasRevokedByLogout_ShouldRejectOnlyPresentedToken` |
| Toplu iptalden önceki rotasyonlu token yalnızca reddedilir | `Handle_WhenRotatedTokenIsOlderThanBulkRevocation_ShouldRejectOnlyPresentedToken` |
| Halefin damgası eskiyse pencere içinde bile token dönmez | `Handle_WhenSuccessorHasStaleSecurityStamp_ShouldNotReturnIt_EvenWithinGrace` |
| İkinci iptal rotasyon kaydını değiştirmez, halef iptal olur | `RevokeRefreshToken_WhenTokenWasRotated_ShouldRevokeItsSuccessor_AndKeepTheRotationRecord` |
