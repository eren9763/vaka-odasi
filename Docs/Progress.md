# İlerleme Kaydı — Vaka Odası

## Aşama 0 & Aşama 1 — Ortam, Sanat Yönü ve Bulut WebGL Derlemesi (Tamamlandı & Doğrulandı)
- Proje `https://github.com/eren9763/vaka-odasi` deposuna bağlandı ve **Unity Build Automation** (`PrepareCloudBuild` Pre-Export metodu, Unity `6000.7.0f1`) üzerinden WebGL çıktısı alınıp tarayıcıda doğrulandı.
- Kömür/pirinç/soluk petrol/kırık beyaz gece vardiyası bürosu, 12 özgün dedektif portresi, Türkçe arayüz akışı ve güvenli metin katmanı (`UiLabel` / `UiInput`) devreye alındı.

## Aşama 2 — Karakterler, Fiziksel Belge, Sandalye/Bakış İyileştirmeleri ve Ortak Not Modeli (Tamamlandı & Doğrulandı)
- **Aydınlatma, Oturma ve Bakış Düzeltmeleri:** Daha dengeli Trilight + 2 tavan armatürü, 6 adet pürüzsüz oturulabilir sandalye (`OfficeChairInteractable` + `0.32 sn` odak histerezisi), tam 2 eksenli (`-75°..+75°` dikey, `360°` yatay) kamera bakışı ve prosedürel PBR yüzey dokuları kullanıcı tarafından tarayıcıda doğrulandı.
- **12 Karakter Ortak Rig ve İşaretleme Katmanı:** 12 karakter için organik insansı rig + tak-çalıştır Humanoid FBX köprüsü (`DetectiveHumanoidRig`), eldeki kâğıt soketi, 0–1 normalize çoklu dokunmatik çizim/metin notu katmanı (`DocumentInspectorPanel`, `AnnotationOverlayRenderer`) ve kimlikli işlem günlüğü (`CollaborativeAnnotationService`) tamamlandı.

## Aşama 3 — Gerçek Ağ, Lobi ve Oturum (Tamamlandı — Sunucu Sağlayıcısı Onayı Bekliyor)
**Doğrulananlar ve Uygulananlar:**
- **Resmi Paket Doğrulaması ve Sorumluluk Ayrımı (`Docs/Architecture.md`):**
  - Unity 6 uyumlu `Netcode for GameObjects` (`2.1.x`), `Unity Transport` (`2.7.5`, WebSocket destekli) ve `Multiplayer Services SDK` (`1.1.x`) resmi belgelerden doğrulandı; birbirine zorunlu bağımlı kılınmadan **Kimlik Doğrulama (`ISessionAuthAuthority`)**, **Oda Keşfi (`IRoomDirectoryAuthority`)**, **Bağlantı Taşıma (`INetworkClientTransport` / WebSocket)** ve **Oyun Otoritesi (`AuthoritativeRoomServerEngine`)** ayrıldı.
  - Relay kalıcı oyun sunucusu yerine konulmadı; oda sahibinin telefonu kapandığında oyunun düşmemesi için bağımsız süreçte çalışan yetkili sunucu (`ServerTools/DedicatedRoomServer/DedicatedServerHost.cs`) kuruldu.
- **6 Kişilik Oda, Şifre Güvenliği ve Lobi Kuralları:**
  - Oda sahibi dahil en fazla 6 oyuncu; özel odalar genel aramada (`directory.list`) kesinlikle gizlenir.
  - Şifreler PBKDF2-SHA256 + rastgele tuz ile özetlenir (`PasswordSecurity.cs`), sabit zamanlı karşılaştırılır, istemcilere/açık lobi verisine/loglara asla yazılmaz; IP/üye başına deneme sınırı (rate-limit) ve tek tip genel hata mesajı uygulanır; oda kodu tek başına yetki sayılmaz.
  - Eşzamanlı aynı karakter seçim yarışları sunucuda tek kilit altında atomik çözülür; kaybedenin eski seçimi korunur ve güncel koltuk tablosu gönderilir.
  - Herkes hazır olmadan başlatılmaz; yinelenen başlatma istekleri tek kez işlenir; oyun başladıktan sonra yeni katılımcı alınmaz, yalnızca mevcut üyeler `reconnectSecret` ile yeniden bağlanabilir.
- **Gerçek Zamanlı Oda ve Fiziksel Delil Otoritesi:**
  - Konum, yön (`yaw`), yürüyüş/oturma/okuma animasyonları, oturulan sandalye ve elde tutulan belge tüm oyunculara senkronize edilir (`RemoteNetworkPlayersPresenter.cs`); kamera dikey açısı, yakınlaştırma, açık UI panelleri ve okunan sayfa tamamen yerel kalır.
  - Taşınabilir belgeler sunucuda atomik kilitlenir (üyelik, aktif süre, mesafe, görüş hattı, oyuncu ve belge başına en fazla 1 aktif tutma kontrolü); kazanana benzersiz `holdId` ve `holdVersion` verilir; kaybeden `"Bu belgeyi [TakmaAd] inceliyor"` mesajını görür; istemci belge inceleme ekranını **yalnızca sunucu onayından sonra** açar; eski `holdId` taşıyan gecikmiş bırakma paketleri yeni sahibin belgesini düşürmez.
  - Belge bırakıldığında üzerindeki ortak notlar (`NetAnnotationOpDto`) sıradaki oyuncuya geçer.
- **Kopma Toleransları, Yönetici Devri ve Sunucu Oturum Saati:**
  - Yapılandırılabilir kopma süreleri: belge için varsayılan **`15 sn`** (`DocumentDropGraceSeconds`), koltuk ve karakter rezervasyonu için varsayılan **`120 sn`** (`SeatReconnectGraceSeconds`); bilinçli ayrılmada anında serbest bırakma; oda sahibi ayrıldığında/koptuğunda yöneticiliğin kalan uygun oyuncuya otomatik devri (oturum saatini sıfırlamadan).
  - Sunucu otoriteli `durationSeconds` (ör. `7200` / `10800` sn, serbest keşifte `0`; lobi süresi sayılmaz), `startAtUnixMs` ve `expiresAtUnixMs` kaydı; istemci saati, arka plana alma veya yeniden bağlanma süreyi uzatmaz; `30`, `10` ve `5` dakika kala sessiz uyarılar; süre bitiminde yeni işlemlerin reddi, kilitlerin çözülmesi, odanın listeden çıkarılması ve tüm oyunculara **`"Dosya düştü"`** ekranı (`revealSolutionOnExpire` dava bazlı bayrağı hazır).
- **Gerçek Çok Süreçli Ağ Testleri (`10/10 PASS`):**
  - `ServerTools\RunMultiProcessNetTests.bat` ile bağımsız sunucu süreci + 2 gerçek istemci süreci, 6 gerçek istemci + 7. istemci reddi, eşzamanlı karakter ve belge yarışları, `%25` paket kaybı + `120 ms` gecikme, oda sahibi kopması, `15 sn` / `120 sn` toleranslar, `30/10/5 dk` uyarıları, `"Dosya düştü"` kapanışı ve sunucu yeniden başlatma testleri ayrı işletim sistemi süreçlerinde çalıştırılıp doğrulandı (`Docs/TestPlan.md`).

**Açıklar / Karar Bekleyenler:**
- Canlı internet dağıtımı için `Docs/Architecture.md` içinde sunulan **3 Sunucu Sağlayıcısı, Maliyet ve Dağıtım Seçeneğinden** birinin ürün sahibi tarafından onaylanması.
- Gerçek Android ARM64 cihazda FPS, bellek, pil ve termal ölçüm yapılması; ticari lisanslı harici foley ses dosyaları ve TTF/OTF font dosyalarının eklenmesi.

**Devam Noktası:**
- Ürün sahibinin sunucu sağlayıcısı / dağıtım modeli onayından ve Unity Cloud WebGL derlemesi kontrolünden sonra Aşama 4 kapsamına geçilecek.
