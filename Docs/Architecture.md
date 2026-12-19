# Teknik Mimari — Vaka Odası (Aşama 3 Güncellemesi)

## 1. Resmi Unity 6 Ağ Paketleri Doğrulaması ve Seçim Gerekçesi
Unity 6 (`6000.0 LTS` / `6000.x`) resmi belgelerinden doğrulanan paketler:
- **Netcode for GameObjects (`com.unity.netcode.gameobjects` `2.1.x`)**
- **Unity Transport (`com.unity.transport` `2.7.5`)** — UDP ve WebSocket taşıma desteği
- **Multiplayer Services SDK (`com.unity.services.multiplayer` `1.1.x`)** — Eski bağımsız Lobby/Relay paketlerinin yerini alan birleşik Sessions/Lobby/Relay API'si.

**Neden Otomatik Olarak Birlikte Zorunlu Tutulmadı ve Relay Neden Kalıcı Sunucu Yerine Konmadı?**
1. **Relay P2P Sınırı:** Relay bir oyun sunucusu değildir; oyunculardan birinin telefonunu "Listen Server / Host" yapan NAT geçiş tünelidir. Mobil ağda oda sahibinin telefonu kapandığında veya uygulama arka plana düştüğünde P2P host kesilir; host migration sırasında bile istemci saatinden bağımsız oturum süresi (`startAt` / `expiresAt`), gizli oda şifre doğrulaması ve atomik tekil delil kilidi (`holdId` + `holdVersion`) güvenli biçimde garanti edilemez.
2. **Bağımsız İnce Otoriter Sunucu (`DedicatedServerHost` + `AuthoritativeRoomServerEngine`):**
   Oyun otoritesi oyuncu telefonlarından tamamen ayrı bir sunucu sürecinde çalışır. Oda sahibinin telefonu kapansa dahi sunucu odayı yaşatır, yönetici rolünü kalan uygun oyuncuya aktarır ve oturum saati sıfırlanmaz.
3. **Çapraz Platform WebSocket Taşıması (`CrossPlatformWebSocketTransport`):**
   Hem **WebGL tarayıcısı** (`VakaOdasiWebSocket.jslib`) hem **Android / Masaüstü** (`.NET ClientWebSocket`) aynı `ws://` / `wss://` sunucusuna bağlanır. Taşıma katmanı `INetworkClientTransport` arayüzü arkasında izole edildiği için gerektiğinde Unity Transport (`com.unity.transport`) veya NGO adaptörüyle değiştirilebilir.

## 2. Dörtlü Sorumluluk Ayrımı
| Sorumluluk | Arayüz / Sınıf | Görev ve Güvenlik Sınırı |
|---|---|---|
| **1. Kimlik Doğrulama** | `ISessionAuthAuthority` (`SessionAuthAuthority`) | Oturum kimliği (`memberId`) ve imzalı yetki jetonu (`authToken`) üretir. Oda kodunu tek başına yetki kabul etmez. |
| **2. Oda Keşfi** | `IRoomDirectoryAuthority` | Yalnızca açık (`isPublic == true`) ve aktif odaları listeler. Özel odalar ve şifre verileri keşif katmanına asla çıkmaz. |
| **3. Bağlantı Taşıma** | `INetworkClientTransport` (`CrossPlatformWebSocketTransport`) | Ham çerçeve iletimi, kopma algılama, gecikme/paket kaybı enjeksiyonu. Oyun kuralı içermez. |
| **4. Oyun Otoritesi** | `AuthoritativeRoomServerEngine` | PBKDF2-SHA256 şifre doğrulama + deneme sınırı, 6 koltuk, atomik karakter ve delil kilitleri (`holdId`/`holdVersion`), ortak not günlüğü, 15s/120s kopma toleransları ve `startAt`/`expiresAt` oturum sayacı. |

## 3. Sunucu Sağlayıcısı, Devamlı Maliyet ve Dağıtım Seçenekleri (Ürün Sahibi Onayı Bekleyen Karar)
Canlı internet dağıtımı için üç seçenek değerlendirilmiştir (onay olmadan bulut hesabı veya harcama başlatılmamıştır):

| Seçenek | Mimari | Tahmini Devamlı Maliyet | Avantaj / Dezavantaj |
|---|---|---|---|
| **A. Hafif Konteyner Otoriter C# Sunucu (Önerilen)** | `AuthoritativeRoomServerEngine` (.NET Linux Docker + TLS/Caddy `wss://`) — örn. Hetzner / DigitalOcean / AWS Lightsail (Frankfurt veya İstanbul) | **~6 – 15 USD / ay** sabit (2 vCPU / 4 GB RAM tek düğümde aynı anda 200+ aktif 6 kişilik oda taşır) | Oda başına headless Unity süreci açmadığı için RAM tüketimi oda başına < 5 MB'tır; maliyet çok düşüktür, WebGL + Android aynı anda bağlanır. |
| **B. Unity Multiplay Hosting + MPS Sessions** | Her oda/oturum için tam Linux Headless Unity Server süreci | Kullanım bazlı + minimum filo maliyeti (**~50 – 200+ USD / ay**) | Resmi Unity Dashboard orkestrasyonu vardır ancak oda başına ~400 MB RAM tükettiği için birim maliyeti yüksektir. |
| **C. Yönetilen PaaS Konteyner (Fly.io / Google Cloud Run WebSockets)** | Otomatik ölçeklenen Docker konteyneri (`min_machines=1`) | **~10 – 30 USD / ay** | Sunucu bakımı minimumdur; kalıcı bellek içi odalar için tekil/bölgesel sticky routing gerektirir. |
