# Sanat Yönü — Vaka Odası

## 1. Atmosfer ve Dünya
- **Mekân:** Gece vardiyasındaki bir soruşturma bürosu. Ana menü ile oynanan 3D oda aynı mekândır; ana menü masa hizasından sinematik ama kesintisiz bir açı sunar.
- **Referans Duygu:** Yağmurlu bir akşam, pencere jaluzilerinden sızan soğuk şehir ışığı, masa lambasının sıcak ışığında kalan kâğıt lifleri, koyu ahşap, mat metal ve eski dosya dolapları.
- **Ölçülü Gerçekçilik:** Gerçekçi oranlar (yaklaşık 8×6 m oda, 2.9 m tavan, 0.76 m masa yüksekliği, 1.65 m göz hizası) ve mobil GPU bütçesine uygun PBR materyaller. Korku, kan, karikatür veya neon siberpunk yasaktır.

## 2. Renk Paleti
| Rol | Ad | Hex | Kullanım |
|---|---|---|---|
| Zemin / Koyu Yüzey | Kömür | `#171B1D` | Menü paneli, HUD arka planı, koyu metal |
| Ana Metin / Kâğıt | Kırık Beyaz | `#EFE7D5` | Okunabilir metin, test belgeleri, ışık vurgusu |
| İkincil Vurgu | Soluk Petrol | `#315C5A` | İkincil düğmeler, soğuk pencere yansıması |
| Ana Eylem / Vurgu | Pirinç | `#C39B62` | Birincil eylem, etkileşim kenar vurgusu, sıcak lamba |
| Uyarı / Hata | Uyarı Bordosu | `#963F39` | Hata durumları, dolu/kapalı uyarıları, ayrılma |

- Karanlık ortamda etkileşimli nesneler (test belgeleri, çekmece, pano, TV) odaklanıldığında pirinç tonlu hafif kenar/emissive vurgusu ve kısa bağlamsal eylem metni ile ayrışır.
- Renk tek başına durum belirtmez; her durum ikon + metin etiketiyle desteklenir.

## 3. Tipografi
- **Başlıklar (Editoryal Serif):** `Newsreader` (SIL OFL 1.1) — Türkçe karakter desteği tam.
- **Kontroller ve Gövde (Sade Sans):** `Inter` (SIL OFL 1.1) — yüksek mobil okunabilirlik.
- **Belge Numaraları / Kodlar (Monospace):** `JetBrains Mono` (SIL OFL 1.1).
- Doğrulanması zorunlu Türkçe glif seti: `I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`.
- Fontlar proje içine eklendikten sonra TextMeshPro SDF atlası bu karakter aralığını kapsayacak şekilde üretilir.

## 4. Mobil UX Kuralları
- İri kart yığınları, aşırı cam (glassmorphism) efektleri ve her nesnenin üzerinde sürekli yüzen etiketler kullanılmaz.
- Etkileşim hedefleri en az ~48 dp (1080p yatay referansta ~96 px) olacak şekilde tasarlanır.
- `SafeAreaFitter` bileşeni kamera çentiği ve yuvarlatılmış ekran kenarlarını otomatik korur.
- Ölçeklenebilir metin desteği (`Ayarlar > Metin Ölçeği`) ve hareket azaltma / kamera sallantısı kapatma seçenekleri bulunur.

## 5. Ses Tasarımı
- Hafif yağmur, havalandırma, uzaktan şehir uğultusu (ortam kanalı); kâğıt alma/bırakma, çekmece açma/kapama, TV açma/kapama (etkileşim kanalı).
- Müzik konuşmayı bastırmaz (Aşama 1'de hafif ortam dokusu önceliklidir).
- Aşama 1'de harici lisanslı ses dosyaları mevcut olmadığından, `ProceduralAudioGenerator` ile temiz yerel yer tutucu ortam/SFX klipleri üretilir; lisanslı prodüksiyon seslerinin eksikliği `Progress.md` ve `THIRD_PARTY_NOTICES.md` içinde açıkça belirtilir.

## 6. Karakter Yönü (12 Dedektif)
6 kadın, 6 erkek yetişkin dedektif; farklı yaş, yüz hatları, ten tonu ve beden oranları. Oynanış avantajı yok.
- **Kadın (F01–F06):** Kısa saçlı trençkotlu; kıvırcık saçlı blazer ceketli; örgülü saçlı saha montlu; gri saçlı yelekli; gözlüklü uzun paltolu; topuzlu deri ceketli.
- **Erkek (M01–M06):** Kır saçlı pardösülü; sakallı gömlek askılı; genç saha ceketli; kel ve gözlüklü takım elbiseli; dalgalı saçlı süet montlu; bıyıklı yün ceketli.
- Aşama 1 teslimi: 12 sabit kimlikli veri tanımı, 12 özgün portre görseli, en az bir temsili 3D dedektif önizleme modeli + 12 ayırt edilebilir geçici 3D siluet varyantı (boş kapsül değildir; geçici olduğu açıkça etiketlidir). Aşama 2'de ortak rig/animasyonla tamamlanır.
