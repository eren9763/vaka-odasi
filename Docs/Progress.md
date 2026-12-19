# İlerleme Kaydı — Vaka Odası

## Aşama 0 & Aşama 1 — Ortam, Sanat Yönü ve Bulut WebGL Derlemesi (Tamamlandı & Doğrulandı)
- Proje `https://github.com/eren9763/vaka-odasi` deposuna bağlandı ve **Unity Build Automation** (`PrepareCloudBuild` Pre-Export metodu) üzerinden WebGL çıktısı alınıp tarayıcıda açıldı.
- Geri bildirim üzerine Aşama 2 ile birlikte şu 4 görsel/kontrol iyileştirmesi uygulandı:
  1. **Daha Aydınlık Gece Bürosu:** Masa lambasının sıcak odak ışığı korunarak Trilight ortam aydınlatması, tavanda 2 adet sıcak-nötr sarkıt armatür, pano aplik ışığı ve medya köşesi dolgu ışığı eklendi.
  2. **6 Adet Oturulabilir Büro Sandalyesi (`OfficeChairInteractable`):** Masanın iki uzun kenarına 3+3 koltuk eklendi; oyuncu istediği sandalyeye oturup masaya bakabilir, etrafı inceleyebilir ve istediğinde ayağa kalkıp serbestçe yürüyebilir.
  3. **Tam 2 Eksenli (Yukarı/Aşağı + Sağa/Sola) Bakış:** WebGL, masaüstü ve mobilde sağ ekran sürükleme, sağ tık basılı tutma, `L` tuşu / HUD düğmesiyle doğrudan FPS fare kilidi ve klavye yön tuşlarıyla tam 360° yatay + `-75°..+75°` dikey bakış sağlandı.
  4. **Prosedürel PBR Dokular ve Detaylı Varlıklar:** Ceviz parke zemin, damarlı koyu ahşap, sıva duvar, doğal mantar, deri koltuk döşemesi dokuları; süpürgelik, tavan kirişi, buzlu camlı kapı, radyatör, yeşil camlı bankacı masa lambası, masa telefonu, klasörler, kupa, 4 çekmeceli etiketli arşiv dolapları ve palto askılığı eklendi.

## Aşama 2 — Karakterler, Fiziksel Belge ve Ortak Not Modeli (Tamamlandı — Bulut Build Doğrulaması Bekliyor)
**Uygulananlar:**
- **12 Karakter Ortak Eklemli Rig ve Animasyonlar (`DetectiveHumanoidRig`):**
  - 12 dedektifin tamamı için ortak eklemli iskelet (`Pelvis`, `Spine`, `Chest`, `Neck`, `Head`, omuz/dirsek/bilek, kalça/diz/ayak + `RightHandPaperSocket`).
  - Yürüme (`Walk`), bekleme (`Idle`), belge alma (`PickUp`), tutma (`Hold`), okuma (`Read`), bırakma (`Release`) ve oturma (`Seated`) animasyonları.
  - Belge alındığında sağ elde / iki el arasında uzaktan okunabilir içerik çoğaltmadan hafif 3D belge kâğıdı görünümü.
  - **Yerel Dış Görünüm Doğrulaması:** Odada bulunan `RemoteDetectiveTestActor` ve oyuncunun kendi karakterini dışarıdan gösteren `Dış Görünüm (V)` modu.
- **Fiziksel Belge Üstü Ayrı İşaretleme Katmanı (`DocumentInspectorPanel` + `AnnotationOverlayRenderer`):**
  - Orijinal belge dokusuna dokunmadan ayrı katmanda **Kalem (`Pen`)**, **Yarı Saydam İşaretleyici (`Highlighter`)**, **Çizgi Üstü Karalama (`Strikeout`)**, **Silgi (`Eraser`)** ve **Küçük Metin Notu (`TextNote`)**; 5 renk, 3 kalınlık, **Geri Al (`Undo`)** ve **Yinele (`Redo`)**.
  - **0–1 Normalize İçerik Koordinatları:** Kenar boşlukları, zoom, pan, ekran oranı ve 90° döndürme dönüşümlerini hesaba katan `TryScreenToNormalizedContent`.
  - **Tek Parmak Çizim / İki Parmak Zoom-Pan Koruması:** İkinci parmak ekrana değdiği anda taslak tek parmak çizimi iptal edilip silinir; istenmeyen çizgi oluşmaz.
- **Kimlikli İşlem Günlüğü (OpLog), Yetki, Kalıcılık ve Sahiplik Koruması (`CollaborativeAnnotationService`):**
  - Her çizimde `sessionId`, `caseVersion`, `evidenceId`, `pageId`, `strokeId`, `authorId`, `tool`, `colorHex`, `width`, `points` ve `revision` tutulur; silmeler de kimlikli işlem (`DeleteStroke`) olarak kaydedilir.
  - Varsayılan olarak herkesin notu görünür; yalnızca yazarı kendi notunu silebilir veya geri alabilir; `Ekip Notları: Gizli/Açık` yerel görünüm ayarıdır; yeni `sessionId` ile başka odada açıldığında notlar taşınmaz.
  - Yerel JSON OpLog kalıcılığı, periyodik PNG görüntü kaydı (snapshot), belgeyi bırakmadan önce zorunlu kayıt (`FlushBeforeRelease`), bağlantı kaybında `PendingAck` (onay bekleyen işlem) ayrımı ve eski sahiplik döneminden (`ownershipEpoch`) gelen yazmaların sessizce uygulanmayıp `RejectedStaleOwnership` olarak açıkça reddedilmesi uygulandı.

**Açıklar / Doğrulanacaklar:**
- Unity Build Automation üzerinde yeni WebGL (ve Android APK) derlemesi alınıp aydınlatma, 6 sandalye otur/kalk, serbest bakış, 12 karakter dış görünüm animasyonları ve belge işaretleme akışı test edilecek.

**Devam Noktası:**
- Aşama 2 bulut derlemesi doğrulandıktan sonra gerçek zamanlı ağ ulaşımı (6 oyunculu canlı oda senkronizasyonu / Aşama 3) aşamasına geçilecek.
