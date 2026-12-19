# Test Planı — Vaka Odası

## 1. Otomatik Testler (Unity Test Framework — NUnit)
### EditMode Testleri (`Assets/_Game/Tests/EditMode`)
- `BrandConfigTests`: Çalışma adının (`Vaka Odası`) tek ayardan değiştirilebilmesi ve boş değer koruması.
- `CharacterCatalogTests`: 12 karakterin (6 kadın, 6 erkek) benzersiz kimlik, geçerli portre referansı ve oynanış avantajı içermemesi.
- `EvidenceServiceTests`: Aynı anda yalnızca 1 belge tutulabilmesi, bırakınca durumun sıfırlanması, geçersiz belge reddi.
- `SettingsStoreTests`: Hareket azaltma, kamera sallantısı, hassasiyet, genel ses, ortam sesi ve yerel profil kaydının round-trip doğruluğu.
- `JoinCodeValidatorTests`: Boş, hatalı biçim ve geçerli oda kodu/şifre doğrulaması.
- `TurkishGlyphTests`: Zorunlu glif setinin (`I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`) metin yardımcılarında bozulmadan korunması.

### PlayMode Testleri (`Assets/_Game/Tests/PlayMode`)
- `RoomInteractionPlayModeTests`: Görüş hattı engel kontrolü (duvar arkasından etkileşim engeli), çekmece aç/kapa durum geçişi, TV aç/kapa ve tam ekran geçişi.
- `SceneReloadCleanlinessTests`: Sahne yeniden yüklendiğinde yinelenen `AudioListener`, servis veya olay aboneliği oluşmaması.

## 2. Manuel Doğrulama (Unity Editor & Android Cihaz)
1. **Tek Komut Kurulum:** `Vaka Odasi > Setup > Run Stage 1 Setup` iki kez üst üste çalıştırıldığında sahnede çoğaltılmış nesne oluşmamalı.
2. **Ekran Akışı ve Geri Tuşu:** Ana Menü -> Profil / Oda Kur / Kodla Katıl / Açık Odalar / Bekleme Odası Önizlemesi / Karakter Seçimi / Odayı Keşfet. Android geri tuşu (veya Esc) önce en üst paneli kapatmalı, yanlışlıkla odadan çıkarmamalı.
3. **Geliştirici Önizleme Durumları:** Kodla Katıl hata durumları (boş, hatalı biçim, dolu, süresi dolmuş, bağlantı sorunu), Açık Odalar arayüz örneği, Bekleme Odası hazır olmayan oyuncu / dolu karakter, Yeniden Bağlanma ve Süre Sonu ekranları. Üretim derlemesinde (`DEVELOPMENT_BUILD` kapalı) geliştirici menüsü görünmemeli.
4. **3D Büro ve Kontroller:**
   - Çift parmak aynı anda yürüme + bakış (Android cihazda).
   - UI dokunuşlarının kamerayı döndürmemesi.
   - Duvardan geçmeme, mobilyaya takılmama, duvar arkasından belge alamama.
   - `TEST BELGESİ A/B/C` alma, yakınlaştır/kaydır/sıfırla/bırak, devre dışı çizim araçlarının görünümü.
   - Çekmece, mantar pano yakın inceleme ve TV aç/kapa + tam ekran kalibrasyon deseni.
5. **Tipografi ve Güvenli Alan:** `I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü` glifleri cihaz ekranında eksik/kutu olmadan görünmeli; kamera çentiği altında kalan kontrol olmamalı; dokunma hedefleri ≥ 48 dp olmalı.
6. **Performans ve Termal (Gerçek Cihazda Ölçülecek):** Orta sınıf Android cihazda 15+ dakika keşif oturumunda ortalama FPS (hedef ≥ 30 FPS), bellek kullanımı, ısınma ve pil tüketimi kaydedilecek. Gerçek cihaz ölçümü yapılmadan performans başarısı ilan edilmeyecek.
