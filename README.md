# Vaka Odası

Android telefonlar için yatay ekranda oynanan, gerçek zamanlı, en fazla altı kişilik, işbirliğine dayalı 3D dedektiflik oyunu projesi (Unity 6 `6000.x`, C#, URP, Input System, uGUI / TextMeshPro, Yetkili WebSocket Oda Sunucusu).

## Mevcut Aşama Durumu (Aşama 3 — Gerçek Ağ, Lobi ve Oturum)

- **Aşama 0, 1 ve 2:** Unity Build Automation (Cloud Build WebGL) üzerinde derlenip tarayıcıda doğrulandı.
- **Aşama 3:** Bağımsız yetkili oda sunucusu (`DedicatedServerHost`), WebGL + Android çapraz platform WebSocket istemcisi (`CrossPlatformWebSocketTransport` + `.jslib`), 6 kişilik şifreli/açık oda lobisi, atomik fiziksel delil kilidi, ortak not devri, sunucu oturum saati (`"Dosya düştü"`) ve gerçek çok süreçli (multi-process) ağ test paketi tamamlandı.

## Yerel Bağımsız Sunucu ve Çok Süreçli Ağ Testleri (Unity Kurulumu Gerektirmez)

Windows üzerinde ek SDK kurmadan yerleşik `.NET Framework` derleyicisiyle doğrudan çalıştırabilirsiniz:

1. **Bağımsız Oda Sunucusunu Başlatma (`ws://127.0.0.1:7778/`):**
   ```bat
   ServerTools\RunDedicatedServer.bat
   ```
   *(Özel port için: `ServerTools\RunDedicatedServer.bat 7778`)*
2. **Gerçek Çok Süreçli (1 Sunucu + 7 Ayrı İstemci Süreci) Otomatik Ağ Testini Çalıştırma:**
   ```bat
   ServerTools\RunMultiProcessNetTests.bat
   ```
3. **Tarayıcı (WebGL) İstemcisiyle Bağlanma Notu:**
   - Ana menüden **Oda Kur**, **Kodla Katıl** veya **Açık Odalar** ekranındaki **Sunucu Adresi** alanından hedef `ws://` veya `wss://` adresini girebilirsiniz.
   - Unity Cloud Dashboard (`https://...`) gibi **HTTPS** bir sayfadan yerel `ws://127.0.0.1:7778` adresine bağlanırken modern tarayıcılar karma içerik (`Mixed Content`) kısıtlaması uygulayabilir. Yerel sunucuyla test ederken ya Unity Cloud'dan indirilen WebGL zip paketini yerel HTTP sunucusuyla (`http://localhost:8000`) açın ya da yerel sunucuyu bir `wss://` TLS tüneli arkasında çalıştırın.

## Bulut Derlemesi (Unity Build Automation) ve Unity Editor Kurulumu

- **Unity Build Automation Pre-Export Method:** `VakaOdasi.Editor.Stage1ProjectSetupTool.PrepareCloudBuild`
- **Unity Editor Tek Komut Kurulum:** Üst menüden **`Vaka Odasi > Setup > Run Stage 1 & 2 Setup`** komutunu çalıştırın. Sahne, URP, portreler, 3D büro, ağ bileşenleri (`VakaOdasiNetworkClient`, `RemoteNetworkPlayersPresenter`) ve UI otomatik kurulur.

## Çalışma Adını Değiştirme

Oyun adı (`Vaka Odası`) tek bir merkezi konfigürasyon olan `Assets/_Game/Data/BrandConfig.asset` (`Assets/_Game/Scripts/Data/ProjectBrandConfig.cs`) üzerinden yönetilir.

## Dizin Yapısı

- `Assets/_Game/Plugins/WebGL` — Tarayıcı yerel WebSocket köprüsü (`VakaOdasiWebSocket.jslib`)
- `Assets/_Game/Scripts/Networking` — Kimlik doğrulama, oda keşfi, PBKDF2 şifre güvenliği, yetkili oda/delil/süre motoru, taşıma katmanı ve uzak oyuncu senkronizasyonu
- `Assets/_Game/Scripts` — Modüler C# çalışma zamanı kodu (`Core`, `Data`, `Services`, `Room`, `Interaction`, `Player`, `Audio`)
- `Assets/_Game/UI` — Türkçe ekran akışı, canlı 6 kişilik lobi, karakter seçimi ve 0–1 normalize belge işaretleme arayüzü
- `Assets/_Game/Art` — 12 özgün dedektif portresi ve prosedürel PBR yüzey materyalleri
- `Assets/_Game/Editor` — Tekrarlanabilir sahne/prefab/ayar ve Cloud Build kurulum aracı
- `Assets/_Game/Tests` — NUnit EditMode ve PlayMode testleri
- `ServerTools/` — Bağımsız yetkili oda sunucusu (`DedicatedRoomServer`) ve çok süreçli gerçek ağ doğrulama aracı (`MultiProcessNetTest`)
- `Docs/` — Ürün, sanat yönü, mimari (ve sunucu sağlayıcısı/maliyet seçenekleri), test planı ve ilerleme kayıtları

## Dokümantasyon

- [Docs/Product.md](Docs/Product.md)
- [Docs/ArtDirection.md](Docs/ArtDirection.md)
- [Docs/Architecture.md](Docs/Architecture.md)
- [Docs/TestPlan.md](Docs/TestPlan.md)
- [Docs/Progress.md](Docs/Progress.md)
- [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)
