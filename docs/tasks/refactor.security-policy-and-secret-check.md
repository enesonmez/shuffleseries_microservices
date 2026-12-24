# Refactor: Güvenlik Politikası, Changelog ve Gizli Bilgi Denetimi

## Ne Yaptık?

* `SECURITY.md`: açık bildirme yolu, hedef süreler, kapsam, var olan korumalar, sızıntıda yapılacaklar.
* `CHANGELOG.md`: "Keep a Changelog" biçiminde, henüz sürüm olmadığı için her şey "Unreleased" altında.
* `scripts/check_secrets.py`: commit'ten önce eklenen satırları tarar; CI aynı denetimi yeni commit'lerde tekrarlar.
* Kural `AGENTS.md` ve `.agents/rules/threat-modeling.md` içine eklendi.

## Neden Yaptık?

* **Neden commit'ten önce?** Depo public; GitHub'a ulaşan bir gizli bilgi, commit silinse de kopyalanmış sayılır ve iptal edilmek zorundadır.
* **Neden GitHub'ın taraması yetmiyor?** Açık ve çalışıyor, ama yalnızca bilinen sağlayıcıların anahtarlarını tanır. Kendi JWT'lerimizi, `.env` ve `.pfx` dosyalarını tanımaz.
* **Neden hazır bir araç değil?** Desen listesi kısa, Python zaten gerekli. Yeni kurulum gerekirse denetim atlanırdı.
* **Neden bütün geçmiş taranmıyor?** 22.12.2026 öncesindeki geliştirme token'ları geçmişte duruyor. Yerlerine yenisi geçti; geçmişi yeniden yazmak bütün klonları bozardı.

## Hangi Kalıpları Kullandık?

* **İki kapı:** Yerel denetim hızlıdır ama atlanabilir; CI atlananı yakalar.
* **Değer yazılmaz:** Denetim dosyayı ve türü söyler, bulduğu değeri kayda düşürmez.

## Nasıl Test Edilir?

| Kontrol | Sonuç (24.12.2026) |
| :--- | :--- |
| `python3 -m unittest scripts/test_check_secrets.py` | Geçti |
| Geçici depoda sahte anahtar ve `.env` commit'i | İkisi de durdu |
| `--no-verify` ile atlanan commit | Aralık denetimi yakaladı |
| Son 37 commit | Yanlış alarm yok |
| `dotnet` testleri | Çalıştırılmadı, C# kodu değişmedi; CI çalıştırır |
