# Refactor: Gateway'i Aynı Wi-Fi'daki Telefona İsteğe Bağlı Açma

## 1. Ne Yaptık?
- `docker-compose.apps.yml`: `api-gateway` portu `${GATEWAY_BIND_ADDRESS:-127.0.0.1}:5001:8080` oldu. Varsayılan aynı kaldı; diğer bütün portlar sabit `127.0.0.1`.
- `.env.example`: `GATEWAY_BIND_ADDRESS=127.0.0.1` eklendi.
- `README.md`: Telefondan erişim ve geri alma adımları yazıldı.

---

## 2. Neden Yaptık?
- **Neden gerekli?** Gerçek telefon Mac'in `127.0.0.1` adresine ulaşamaz. Mobil geliştirme Gateway'e telefondan düzenli erişim ister.
- **Neden yalnız Gateway?** Kimlik doğrulama ve hız sınırı orada uygulanır. Vault dev modu, veritabanları ve iç servisler ağa açılmamalıdır.
- **Neden `0.0.0.0` değil, belirli bir adres?** `0.0.0.0` portu VPN dahil bütün arayüzlere açar. Belirli adres yalnızca o ağa açar.
- **Bedeli:** Açıkken `localhost:5001` yanıt vermez ve trafik şifresiz HTTP'dir. Yalnız güvenilen ağda kullanılır, iş bitince geri alınır.

---

## 3. Hangi Pattern'leri Kullandık?
- **Secure by Default / Opt-in:** Değişken yoksa veya boşsa port loopback'te kalır.
- **Tek Gerçeklik Kaynağı:** Ayar, diğerleri gibi kök `.env` dosyasından okunur.

---

## 4. Nasıl Test Edilir?
```bash
docker compose -f docker-compose.yml -f docker-compose.apps.yml config | grep host_ip
GATEWAY_BIND_ADDRESS=192.168.1.20 docker compose -f docker-compose.yml -f docker-compose.apps.yml config | grep host_ip
```

| # | Senaryo | Beklenen |
| :-- | :--- | :--- |
| 1 | Değişken yok, boş veya `127.0.0.1` | Bütün portlar `127.0.0.1` |
| 2 | `GATEWAY_BIND_ADDRESS=192.168.1.20` | Yalnız `api-gateway` `192.168.1.20`, diğerleri `127.0.0.1` |
| 3 | Mac'te olmayan bir adres | Docker Gateway'i başlatamaz |
