# Refactor: Yerel Docker Yığınının Boştaki Maliyeti

## Ne Yaptık?

| Ayar | Eskiden | Şimdi |
| :-- | :-- | :-- |
| RabbitMQ sağlık kontrolü | 10 saniyede bir | Açılışta 5, sonra 30 saniyede bir |
| Vault sağlık kontrolü | `vault status` | `wget` ile `/v1/sys/health` |
| RabbitMQ bellek freni | 2,5 GB (makinenin %40'ı) | 320 MB |

Boştaki yığının CPU kullanımı tek çekirdeğin %11,7'sinden %8,4'üne indi (50 saniyelik ölçüm).

## Neden Yaptık?

* **Sağlık kontrolü bedava değildir.** `rabbitmq-diagnostics` her seferinde bir Erlang sanal makinesi açar: 0,33 saniye CPU. RabbitMQ'nun boştaki CPU'sunun %80'i buydu. `vault status` 429 MB'lık programı baştan yükler; 256 MB sınırına sığmadığı için bir günde diskten 2,3 GB okudu.
* **Bellek freni konteyneri görmüyordu.** RabbitMQ sınırı makinenin belleğinden hesaplıyordu. Kuyruk büyüseydi yayıncıları yavaşlatamadan 512 MB sınırında öldürülürdü.
* **Neden .NET servislerine dokunmadık?** Her biri boşta çekirdeğin %0,2-0,8'ini ve 50-95 MB bellek kullanıyor. Kazanılacak bir şey yok.

## Hangi Pattern'leri Kullandık?

* **Startup / steady-state ayrımı:** `start_interval` açılışta sık, sonra seyrek kontrol eder. `docker compose up` yavaşlamaz (Docker Engine 25+).
* **Backpressure:** Broker belleği dolmadan yayıncıları durdurur; mesajlar outbox'ta bekler.

## Nasıl Test Edilir?

```bash
docker exec shuffleseries_rabbitmq rabbitmq-diagnostics -q status
```

| Senaryo | Beklenen |
| :--- | :--- |
| `Memory high watermark setting` satırı | 0,3355 gb |
| `docker compose ... up -d` | Vault ve RabbitMQ birkaç saniyede `healthy` |
| `python3 e2e_tests/run_all.py` | Bütün paketler geçer |

## Bilinmesi Gerekenler

* RabbitMQ çalışırken takılırsa `unhealthy` görünmesi artık yaklaşık 90 saniye sürer (eskiden 50). Yerel yığında buna bağlı bir davranış yok.
* `docker-compose.yml` içindeki 512 MB sınırı değişirse `docker/rabbitmq/20-memory.conf` da değişmelidir.
