# Ürün Sözleşmesi — Vaka Odası

## 1. Vizyon ve Temel Deneyim
**Vaka Odası**, Android telefonlarda yatay (landscape) ekranda oynanan, gerçek zamanlı, en fazla 6 kişilik, işbirliğine dayalı 3D dedektiflik oyunudur. Fiziksel 15–20 sayfalık dava dosyalarını bir masanın etrafında birlikte inceleme hissini dijital, gerçek zamanlı bir 3D soruşturma bürosuna taşır.

**Ne Değildir:**
- Belge okuyucu veya kart tabanlı mobil panel değildir.
- Web sitesi veya sırayla ilerlenen quiz değildir.
- Korku oyunu, kanlı görseller veya karikatür/siberpunk estetiği içermez.

## 2. Marka ve Yerelleştirme
- **Çalışma adı:** `Vaka Odası` (tek kaynak: `ProjectBrandConfig.asset`).
- **İlk arayüz dili:** Türkçe.
- **Kod ve dosya adlandırma:** İngilizce.

## 3. Aşama 1 Kapsamı (Yerel Prototip)
- Gerçek zamanlı 3D soruşturma bürosu (yaklaşık 8×6 m) ve ana menüden kesintisiz sahne devamlılığı.
- Birinci şahıs serbest keşif kontrolleri (mobil çift dokunmatik + editörde WASD/Fare/E/Esc).
- 3 ayrı boş test belgesi (`TEST BELGESİ A/B/C`), açılıp kapanan çekmece, yakın incelenebilir mantar pano ve açılıp kapanan / tam ekran destekli test kalibrasyonlu TV.
- Belge alma, fiziksel olarak ele yaklaştırma, inceleme görünümü (yakınlaştır, kaydır, sıfırla, bırak) ve Aşama 1'de devre dışı gösterilen işaretleme araçları yerleşimi.
- Tüm temel ekran akışları: Ana Menü, Profil (yerel), Oda Kurma (devre dışı + Bekleme Odası Önizlemesi), Kodla Katıl (geliştirici durum önizlemeleri), Açık Odalar (gerçek boş durum + geliştirici örnek satırları), Bekleme Odası Önizlemesi, 12 Karakter Seçimi, Oyun İçi HUD (`Serbest keşif`, `Çevrim dışı` iletişim paneli), Duraklatma/Ayarlar, Yeniden Bağlanma ve Süre Sonu ekranları.
- Yalnızca geliştirme derlemelerinde (`UNITY_EDITOR || DEVELOPMENT_BUILD`) erişilen Geliştirici Önizleme Menüsü.

## 4. Aşama 1 Dışı (Kesin Sınırlar)
- Gerçek dava, cinayet hikâyesi, kurban, şüpheli, ipucu zinciri veya gizli çözüm **üretilmez**.
- Çalışan ödeme, gerçek kullanıcı hesabı, canlı ağ servisi veya sahte çevrim içi akış **oluşturulmaz**.
- Mikrofon izni istenmez; iletişim paneli `Çevrim dışı` olarak gösterilir.

## 5. Sonraki Aşamalar İçin Bağlayıcı Ürün Kuralları
- **Aşama 2:** 12 karakterin tamamının ortak rig ve animasyon sistemiyle tam 3D vücut modelleri, fiziksel/uzamsal çok oyunculu senkronizasyon (6 oyuncu), sunucu otoriter oda yaşam döngüsü ve gerçek zamanlı belge/işaretleme senkronizasyonu.
- **Aşama 3+:** Yayınlanmış dava paketi kataloğu, izin/yetki katmanı (`IEntitlementService`), gerçek zamanlı sesli sohbet ve oturum sayacı (`ISessionClock`).
- Hiçbir karakter oynanış avantajı sağlamaz.
- Gizli anahtarlar istemciye veya depoya yazılmaz.
