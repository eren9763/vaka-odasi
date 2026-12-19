# Test Planı — Vaka Odası

## 1. Otomatik Birim ve Entegrasyon Testleri (Unity Test Framework — NUnit)
### EditMode Testleri (`Assets/_Game/Tests/EditMode`)
- `BrandConfigTests`: Çalışma adının (`Vaka Odası`) tek ayardan değiştirilebilmesi ve boş değer koruması.
- `CharacterCatalogTests`: 12 karakterin (6 kadın, 6 erkek) benzersiz kimlik, geçerli portre referansı ve oynanış avantajı içermemesi.
- `EvidenceServiceTests`: Aynı anda yalnızca 1 belge tutulabilmesi, bırakınca durumun sıfırlanması, geçersiz belge reddi.
- `SettingsStoreTests`: Hareket azaltma, kamera sallantısı, hassasiyet, genel ses, ortam sesi ve yerel profil kaydının round-trip doğruluğu.
- `JoinCodeValidatorTests`: Boş, hatalı biçim ve geçerli oda kodu/şifre doğrulaması.
- `TurkishGlyphTests`: Zorunlu glif setinin (`I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`) metin yardımcılarında bozulmadan korunması.
- `Stage2AnnotationTests`: 0–1 normalize içerik koordinatı dönüşümü (kenar boşluğu, zoom, pan, 90° döndürme), yazar bazlı silme/geri alma yetkisi, başka odaya taşınmama (`sessionId`), bağlantı kaybında `PendingAck` ve eski sahiplik döneminden (`ownershipEpoch`) gelen yazmanın reddi.
- `Stage3NetworkingEditModeTests`: Özel odanın açık listeden gizlenmesi, PBKDF2-SHA256 tuzlu şifre doğrulaması, 6 oyuncu kapasitesi + 7. oyuncu reddi, tekil delil sahipliği (`"Bu belgeyi Deniz inceliyor"`) ve eski `holdId` bırakma mesajının yoksayılması.

### PlayMode Testleri (`Assets/_Game/Tests/PlayMode`)
- `RoomInteractionPlayModeTests`: Görüş hattı engel kontrolü (duvar arkasından etkileşim engeli), çekmece aç/kapa durum geçişi, TV aç/kapa ve tam ekran geçişi.
- `SceneReloadCleanlinessTests`: Sahne yeniden yüklendiğinde yinelenen `AudioListener`, servis veya olay aboneliği oluşmaması.

## 2. Aşama 3 Gerçek Çok Süreçli (Multi-Process) Ağ Testleri (`ServerTools/MultiProcessNetTest`)
Tek bir süreç içinde 6 görsel kukla üretmek ağ testi sayılmaz. `ServerTools\RunMultiProcessNetTests.bat` (`MultiProcessNetTestSuite.cs`) bağımsız işletim sistemi süreçlerinde 1 adet yetkili sunucu (`VakaOdasiDedicatedServer.exe`) ve en fazla 7 adet bağımsız istemci işçisi (`--client-worker`) başlatarak gerçek TCP/WebSocket üzerinden uçtan uca doğrulama yapar.

### Kaydedilen Doğrulama Sonucu (19.12.2026 — Tümü Başarılı: 10/10 PASS, Çıkış Kodu `0`)
1. **[1/10] Bağımsız Sunucu Süreci:** `VakaOdasiDedicatedServer.exe` ayrı OS sürecinde (`PID=2096`, `ws://127.0.0.1:18778`) ayağa kalktı.
2. **[2/10] 2 Gerçek İstemci Süreci:** 2 ayrı istemci süreci (`Kaya PID=276`, `Deniz PID=8980`) gerçek WebSocket üzerinden kimlik doğrulayıp aynı odaya bağlandı.
3. **[3/10] Özel Oda Gizliliği ve Şifre Güvenliği:** Özel oda `directory.list` sorgusunda görünmedi; yanlış şifre denemeleri genel hata mesajıyla (`Odaya katılınamadı. Oda bilgilerini veya erişim iznini kontrol edin.`) reddedildi; deneme sınırı (rate-limit) doğrulandı; şifre istemciye veya loglara yazılmadı.
4. **[4/10] Eşzamanlı Karakter Seçimi Yarışı (Race Condition):** İki ayrı istemci sürecinin aynı anda `det_m04` karakterine gönderdiği istek sunucuda atomik çözüldü; yalnızca 1 istemci kazandı, kaybedenin önceki karakter seçimi korundu ve güncel koltuk durumu yayınlandı.
5. **[5/10] 6 Gerçek İstemci + 7. Katılım Reddi:** 6 ayrı OS istemci süreci aynı odayı doldurdu (`6/6`); 7. ayrı istemci süreci (`PID=10224`) doğru şifreyle bile reddedildi.
6. **[6/10] Hazır Kapısı ve Çift Başlatma Koruması:** Hazır olmayan oyuncu varken başlatma reddedildi; 6 oyuncunun tamamı hazır olduğunda eşzamanlı iki `room.start` isteğinden yalnızca ilki işlendi, ikincisi yoksayıldı.
7. **[7/10] Atomik Fiziksel Delil Kilidi, Not Devri ve Eski `holdId` Koruması:** Eşzamanlı `test_doc_a` alma yarışında kazanan tekil `holdId` aldı; kaybeden istemci `"Bu belgeyi Deniz inceliyor"` mesajını aldı; belge üzerindeki 0–1 normalize çizim notu belge bırakıldığında sıradaki oyuncuya eksiksiz geçti; eski sahibin gecikmiş `evidence.release` (`old holdId`) paketi yeni sahibin belgesini düşürmedi.
8. **[8/10] Gecikme ve Paket Kaybı Dayanıklılığı:** `120 ms` gecikme ve `%25` paket kaybı altında pozisyon/yön/animasyon senkronizasyonu ve oturum durumu kopmadan sürdü.
9. **[9/10] Oda Sahibi Kopması, Belge/Koltuk Toleransı ve Yeniden Giriş:** Oda sahibi (`Kaya`) koptuğunda oyun düşmedi ve yöneticilik otomatik olarak `Deniz`'e devredildi; elde tutulan belge kısa tolerans (`DocumentDropGraceSeconds`, varsayılan `15 sn`) sonunda masadaki güvenli yerine döndü; oyun başladıktan sonra tek başına oda koduyla yeni giriş reddedildi; kopan üye `reconnectSecret` ile koltuk süresi (`SeatReconnectGraceSeconds`, varsayılan `120 sn`) içinde aynı karakteriyle geri döndü ve oturum saati uzamadı/sıfırlanmadı.
10. **[10/10] Oturum Süresi Uyarıları (`30/10/5 dk`), `"Dosya düştü"` Kapanışı ve Sunucu Yeniden Başlatma:** Sunucu saatine göre `30`, `10` ve `5` dakika kala sessiz uyarılar yayınlandı; süre dolduğunda yeni işlemler reddedildi, tüm delil kilitleri çözüldü, oda açık listeden kaldırıldı ve tüm istemcilere `"Dosya düştü"` bildirimi gönderildi; sunucu süreci kapatılıp yeniden başlatıldığında (`Yeni PID=9688`) istemciler temiz biçimde yeni oturum açabildi.

## 3. Manuel Doğrulama ve Android Cihaz Ölçümleri
1. **Bulut / Tarayıcı WebGL Çoklu Sekme Testi:** Yerelde `ServerTools\RunDedicatedServer.bat` çalıştırılıp WebGL derlemesi iki ayrı tarayıcı penceresinde açılarak canlı lobi, karakter seçimi, sandalye oturma, yürüyüş ve belge kilidi (`"Bu belgeyi ... inceliyor"`) gözlemlenir. *(Not: HTTPS üzerinden açılan bulut sayfasından `ws://127.0.0.1:7778` adresine bağlanırken tarayıcı karma içerik engeli uygularsa WebGL derlemesi indirilip `http://localhost` üzerinden açılmalı veya `wss://` tüneli kullanılmalıdır.)*
2. **Performans ve Termal (Gerçek Android Cihazda Ölçülecek):** Orta sınıf Android ARM64 referans telefonda 15+ dakika 6 oyunculu oturumda ortalama FPS (hedef ≥ 30 FPS), bellek kullanımı, ısınma ve pil tüketimi kaydedilecek. Gerçek cihaz ölçümü yapılmadan performans başarısı ilan edilmeyecek.
