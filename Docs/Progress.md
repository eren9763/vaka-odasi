# İlerleme Kaydı — Vaka Odası

## Aşama 0 — Ortam ve Proje Kontrolü (Tamamlandı)
**Doğrulananlar:**
- Hedef dizin `f:\dedektif_oyun` mevcut ve boş; mevcut Git deposu veya uyumsuz proje bulunmadı.
- `git`, `java` (Java 8 path) ve `.NET Runtime 8/9` kurulu (`.NET SDK` kurulu değil).
- `C:\Users\eren_\AppData\Local\Android\Sdk` altında Android SDK (`build-tools`, `platform-tools`, `platforms`, `emulator`, `sources`) mevcut; `ndk` klasörü mevcut değil.
- Unity 6000.0 LTS kararlı paket sürümleri resmi dokümandan doğrulandı ve `Packages/manifest.json` içine sabitlendi (`URP 17.0.3`, `Input System 1.11.2`, `uGUI 2.0.0` [TMP dahil], `Test Framework 1.4.5`).

**Açıklar / Eksikler:**
- Makinede **Unity Hub** ve **Unity Editor** kurulu değil; Unity Android Build Support (NDK/OpenJDK) mevcut değil.
- Sandbox ortamında `adb devices` komutu `C:\Users\eren_\.android` yazma izni nedeniyle bağlı cihaz listeleyemedi.

## Aşama 1 — Sanat Yönü ve Yerel Prototip Kaynakları (Üretildi — Editörde Doğrulama Bekliyor)
**Doğrulananlar ve Üretilenler:**
- Tüm dokümantasyon oluşturuldu: `README.md`, `Docs/Product.md`, `Docs/ArtDirection.md`, `Docs/Architecture.md`, `Docs/TestPlan.md`, `Docs/Progress.md`, `THIRD_PARTY_NOTICES.md`.
- 12 özgün yetişkin dedektif tanımı (6 kadın, 6 erkek, farklı yaş/ten/siluet, oynanış avantajı yok) ve 12 adet 512×512 özgün PNG portre (`Assets/_Game/Art/Portraits/portrait_det_*.png`) üretildi.
- Modüler servis katmanı ve Aşama 1 yerel çevrim dışı uygulamaları (`IRoomService`, `IEvidenceService`, `IAnnotationStore`, `ISessionClock`, `ICommunicationService`, `IEntitlementService`, `ISettingsStore`) yazıldı.
- 3D büro etkileşim ve kamera sistemleri (`FirstPersonMotor`, `RoomCameraDirector`, `InteractionScanner`, `HighlightableSurface`, `InspectableDocument`, `DeskDrawerInteractable`, `CorkboardInteractable`, `OfficeTvInteractable`, `CharacterPreviewRig`, `ProceduralRoomTextures`, `RoomExplorationController`) yazıldı.
- Prosedürel yer tutucu gece bürosu ortam ve etkileşim sesleri (`ProceduralAudioGenerator`, `RoomAudioController`) yazıldı.
- Tüm Aşama 1 ekran akışı, HUD, `SafeAreaFitter`, çift dokunmatik kontroller, belge inceleme, TV oynatıcı, 12 karakter seçimi ve yalnızca geliştirme derlemelerinde (`UNITY_EDITOR || DEVELOPMENT_BUILD`) açılan Geliştirici Önizleme Menüsü yazıldı.
- Tek menü komutuyla (`Vaka Odasi > Setup > Run Stage 1 Setup`) sahneleri (`Bootstrap`, `InvestigationRoom`), 8×6 m 3D büroyu, Android ayarlarını ve tüm Inspector bağlantılarını idempotent biçimde kuran `Stage1ProjectSetupTool` yazıldı.
- EditMode ve PlayMode NUnit testleri (`Stage1CoreEditModeTests`, `Stage1RoomPlayModeTests`) yazıldı.

**Açıklar / Doğrulanmayı Bekleyenler:**
- Proje henüz Unity Editor içinde açılmadı, derlenmedi ve Android cihazda çalıştırılmadı — **bu nedenle henüz "oynanabilir" olarak ilan edilmez**.
- Ticari lisanslı harici foley ses kayıtları (yağmur, havalandırma, kâğıt, çekmece) ve SIL OFL font dosyaları (`Newsreader`, `Inter`, `JetBrains Mono`) projeye henüz eklenmedi (geçici prosedürel ses ve kurulum rehberi mevcut).
- Türkçe glif doğrulaması (`I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`), çift parmak hareket+bakış ve 30/60 FPS performans/termal ölçümleri gerçek Android cihazda yapılacak.

**Devam Noktası:**
- Ürün sahibi onayından ve Unity 6000.0 LTS içinde `Vaka Odasi > Setup > Run Stage 1 Setup` çalıştırılıp Aşama 1 doğrulandıktan sonra Aşama 2'ye (ortak rig/animasyonlu 12 tam 3D karakter ve çok oyunculu mimari) geçilecektir.
