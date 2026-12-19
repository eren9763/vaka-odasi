# Teknik Mimari — Vaka Odası

## 1. Mimari İlkeler
- Tek bir dev `GameManager` yoktur. Sorumluluklar **Core**, **Data**, **Services**, **Player**, **Interaction**, **Room**, **UI**, **Audio** ve **Dev** katmanlarına ayrılmıştır.
- Görünüm (`UI` / `Room`), oyun kuralları (`Interaction` / `Player`), veri (`Data`) ve servis bağımlılıkları (`Services`) arayüzlerle ayrılır.
- Ağ servisleri tamamen kapalıyken keşif sahnesi tek başına çalışır.
- Yerel örnek/önizleme verileri (`DeveloperPreviewData`) üretim servislerinden ayrı tutulur ve yalnızca geliştirme derlemelerinde erişilir.
- Tekrarlı sahne yüklemelerinde yinelenen servis, `AudioListener` veya olay aboneliği oluşmaz (`AppCompositionRoot` yaşam döngüsü tek noktadan yönetilir ve sahne kapanışında tüm abonelikler temizlenir).

## 2. Servis Sınırları
| Arayüz | Aşama 1 Uygulaması | Aşama 2+ Hedefi |
|---|---|---|
| `IRoomService` | `LocalOfflineRoomService` (gerçek boş katalog, canlı ağ isteği yok) | Çok oyunculu oda/lobi sunucusu |
| `IEvidenceService` | `LocalEvidenceService` (3 test belgesi, tek elde 1 belge kuralı) | Sunucu otoriter belge sahipliği & senkronizasyon |
| `IAnnotationStore` | `LocalStubAnnotationStore` (Aşama 1'de devre dışı, araç yerleşimi hazır) | Gerçek zamanlı vektör/işaretleme senkronizasyonu |
| `ISessionClock` | `FreeExplorationClock` (`Serbest keşif` modu) | Oturum süresi ve senkronize zamanlayıcı |
| `ICommunicationService` | `OfflineCommunicationService` (`Çevrim dışı`, mikrofon izni istemez) | Sesli sohbet ve metin kanalı |
| `IEntitlementService` | `LocalNoCatalogEntitlementService` (`Henüz yayımlanmış dava yok`) | Satın alma / dava paketi yetkilendirmesi |
| `ISettingsStore` | `PlayerPrefsSettingsStore` (yerel ayar ve profil kaydı) | Cihaz + isteğe bağlı bulut senkronizasyonu |

## 3. Sahne ve Akış Yapısı
- **Tek 3D Dünya Devamlılığı:** `InvestigationRoom.unity` sahnesi hem ana menüyü (masa hizası sinematik kamera) hem de birinci şahıs keşif modunu barındırır. `Bootstrap.unity` yalnızca temel başlangıç ve sahne geçişini yürütür (tekil yükleme garantisi).
- **Kamera Geçişi:** `RoomCameraDirector`, ana menü kamerasından birinci şahıs oyuncu kamerasına yumuşak geçiş yapar; oyuncu dokunarak veya tuşla geçişi atlayabilir. Hareket azaltma (`ReduceMotion`) açıkken geçiş anında/kısa çapraz geçişle tamamlanır.

## 4. Etkileşim ve Fizik Kuralları
- **Oyuncu Hareketi:** `CharacterController` tabanlı çarpışma (duvardan geçme ve mobilyaya takılmayı önleyen uygun yarıçap `0.32m` ve `stepOffset`).
- **Görüş Hattı ve Öncelik:** `InteractionScanner`, kamera merkezinden fiziksel `Physics.SphereCast` + duvar engel kontrolü (`Physics.Linecast`) uygular. Duvarın veya kapalı çekmecenin arkasındaki belge alınamaz.
- **Belge Taşıma:** Bir oyuncu aynı anda yalnızca 1 taşınabilir belge tutabilir (`IEvidenceService.HeldDocumentId`). Belge alındığında yumuşakça ele/inceleme kamerasına yaklaşır, yürüyüş ve bakış kilitlenir, bırakıldığında orijinal konum ve rotasyonuna geri döner.
- **Giriş Çakışması Önleme:** UI üzerindeki dokunuşlar (`EventSystem.IsPointerOverGameObject` + özel dokunmatik bölge ayrımı) kamera bakışına geçmez; sol başparmak joystick ile sağ bakış alanı çoklu dokunmayı (multi-touch fingerId takibi) destekler.

## 5. Android ve Performans Bütçesi
- **Hedef Platform:** Android, ARM64 (IL2CPP), yalnızca yatay iki yön (`LandscapeLeft`, `LandscapeRight`).
- **Derleme Çıktısı:** Geliştirme için APK, ileride dağıtım için imzalı AAB.
- **Performans Hedefi (Ölçülecek):** Orta sınıf referans telefonda sürdürülebilir 30 FPS, güçlü cihazlarda isteğe bağlı 60 FPS.
- **Kalite Kademeleri:** Düşük / Orta / Yüksek (gölge çözünürlüğü, MSAA, render ölçeği, doku mipmap limiti).
- **Bellek ve Tahsis Disiplini:** Ana döngüde (`Update`) GC tahsisinden kaçınılır; görünmeyen videolar çözülmez; yüksek çözünürlüklü belgeler yalnızca aktif incelemede yüklenir.
