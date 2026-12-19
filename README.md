# Vaka Odası

Android telefonlar için yatay ekranda oynanan, gerçek zamanlı, en fazla altı kişilik, işbirliğine dayalı 3D dedektiflik oyunu projesi (Unity 6000.0 LTS, C#, URP, Input System, uGUI / TextMeshPro).

> **Durum Notu (Aşama 0 & Aşama 1):** Bu geliştirme makinesinde Unity Hub / Unity Editor kurulu olmadığı için sahne, prefab ve build çıktıları henüz Unity Editor içinde çalıştırılıp doğrulanmamıştır. Tüm C# kaynak kodları, tekrarlanabilir Unity Editor kurulum aracı, portre varlıkları, testler ve ayarlar hazır edilmiştir. Editörde açılıp test edilene kadar proje **oynanabilir olarak kabul edilmemelidir**.

## Hızlı Kurulum (Unity Editor)

1. **Unity Hub** üzerinden kararlı **Unity 6000.0 LTS** (ör. `6000.0.23f1` veya güncel `6000.0.x` LTS) ve **Android Build Support** (Android SDK & NDK Tools, OpenJDK) modüllerini kurun.
2. Unity Hub'da **Add > Add project from disk** ile `f:\dedektif_oyun` klasörünü açın.
3. Proje açıldığında paketlerin (`com.unity.render-pipelines.universal`, `com.unity.inputsystem`, `com.unity.ugui`, `com.unity.test-framework`) çözümlenmesini bekleyin.
4. Gerekirse `Window > TextMeshPro > Import TMP Essential Resources` ile TMP temel kaynaklarını içe aktarın.
5. Üst menüden tek komutla kurulumu çalıştırın:
   **`Vaka Odasi > Setup > Run Stage 1 Setup`**
   - Bu araç idempotenttir: var olan sahneyi/elle düzenlenmiş nesneleri ezmeden veya çoğaltmadan URP, Android Player ayarları, ScriptableObject konfigürasyonları, 3D soruşturma bürosu, tüm Aşama 1 arayüz ekranları, karakter portre import ayarları ve Build Settings sahne listesini kurar.
6. Türkçe karakter desteği (`I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`) için `THIRD_PARTY_NOTICES.md` içinde listelenen SIL OFL fontları (`Newsreader`, `Inter`, `JetBrains Mono`) indirip `Assets/_Game/Art/Fonts/` altına ekleyin ve **`Vaka Odasi > Setup > Refresh Fonts & TMP Assets`** komutunu çalıştırın.
7. `Assets/_Game/Scenes/InvestigationRoom.unity` sahnesini açıp Play'e basın veya Android cihazda geliştirme APK'sı alın (`Vaka Odasi > Build > Android Development APK`).

## Çalışma Adını Değiştirme

Oyun adı (`Vaka Odası`) tek bir merkezi konfigürasyon olan `Assets/_Game/Data/BrandConfig.asset` (`ProjectBrandConfig`) üzerinden yönetilir. Uygulama başlığı, ana menü, Android ürün adı ve pencere başlıkları bu kaynaktan beslenir.

## Dizin Yapısı

- `Assets/_Game/Scenes` — Unity Editor kurulum aracıyla üretilen sahneler (`Bootstrap`, `InvestigationRoom`)
- `Assets/_Game/Prefabs` — Karakter önizleme, oda mobilyası, etkileşimli belgeler ve UI prefabları
- `Assets/_Game/Scripts` — Modüler C# kaynak kodu (`Core`, `Data`, `Services`, `Room`, `Interaction`, `Player`, `UI`, `Audio`, `Dev`)
- `Assets/_Game/Art` — Portre görselleri, kalibrasyon/test dokuları, materyaller ve fontlar
- `Assets/_Game/Audio` — Ortam ve etkileşim ses kaynakları (Aşama 1'de harici lisanslı sesler için kurulum notu + prosedürel yer tutucu ses üreteci)
- `Assets/_Game/UI` — uGUI bileşenleri, tema ve ekran denetleyicileri
- `Assets/_Game/Data` — ScriptableObject tanımları (`ProjectBrandConfig`, `CharacterCatalog`, `AudioConfig`, vb.)
- `Assets/_Game/Editor` — Tekrarlanabilir Aşama 1 sahne/prefab/ayar kurulum aracı
- `Assets/_Game/Tests` — NUnit EditMode ve PlayMode testleri
- `Docs/` — Ürün, sanat yönü, mimari, test planı ve ilerleme kayıtları

## Dokümantasyon

- [Docs/Product.md](Docs/Product.md)
- [Docs/ArtDirection.md](Docs/ArtDirection.md)
- [Docs/Architecture.md](Docs/Architecture.md)
- [Docs/TestPlan.md](Docs/TestPlan.md)
- [Docs/Progress.md](Docs/Progress.md)
- [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)
