# Üçüncü Parti Bildirimleri ve Varlık Kaydı (THIRD_PARTY_NOTICES)

Bu dosya projede kullanılan veya kurulum rehberiyle eklenmesi önerilen her harici paket, font, ses, doku ve model için kaynak ve lisans kaydını tutar.

## 1. Unity Resmi Paketleri (`Packages/manifest.json`)
| Paket | Sürüm | Üretici | Lisans |
|---|---|---|---|
| `com.unity.render-pipelines.universal` | 17.0.3 | Unity Technologies | Unity Companion License |
| `com.unity.inputsystem` | 1.11.2 | Unity Technologies | Unity Companion License |
| `com.unity.ugui` (TextMeshPro dahil) | 2.0.0 | Unity Technologies | Unity Companion License |
| `com.unity.test-framework` | 1.4.5 | Unity Technologies | Unity Companion License |

## 2. Tipografi (Önerilen SIL OFL Fontlar — Kurulumda Eklenecek)
Aşağıdaki fontlar ticari oyun dağıtımına uygundur ve tam Türkçe karakter (`I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü`) desteği sunar. Harici indirme otomatik yapılmamıştır; Unity kurulumunda `Assets/_Game/Art/Fonts/` içine yerleştirilmelidir.

| Eser Adı | Üretici | Kaynak URL | Lisans | Değişiklik |
|---|---|---|---|---|
| Newsreader | Production Type | https://fonts.google.com/specimen/Newsreader | SIL Open Font License 1.1 | Yok (TMP SDF atlası üretilecek) |
| Inter | Rasmus Andersson | https://fonts.google.com/specimen/Inter | SIL Open Font License 1.1 | Yok (TMP SDF atlası üretilecek) |
| JetBrains Mono | JetBrains | https://fonts.google.com/specimen/JetBrains+Mono | SIL Open Font License 1.1 | Yok (TMP SDF atlası üretilecek) |

## 3. Görsel ve 3D Varlıklar (Aşama 1)
- **12 Dedektif Portresi (`Assets/_Game/Art/Portraits/portrait_*.png`):** Proje için özgün üretilmiş portreler (gerçek kişi veya telifli karakter kullanılmamıştır).
- **3D Büro Mobilyaları ve Geçici Karakter Siluetleri:** `Stage1ProjectSetupTool` tarafından kodla üretilen özgün geçici/prototip 3D geometri ve prosedürel PBR dokular. Ticari dış kaynak bağımlılığı yoktur.
- **Test Belgeleri (`TEST BELGESİ A/B/C`) ve TV Kalibrasyon Deseni:** Proje içi özgün prosedürel dokular.

## 4. Ses Varlıkları (Aşama 1)
- **Eksiklik Bildirimi:** Aşama 1 tesliminde doğrulanmış ticari lisanslı harici ses kayıtları (yağmur, havalandırma, şehir uğultusu, kâğıt, çekmece) projeye dahil edilmemiştir.
- **Geçici Çözüm:** `ProceduralAudioGenerator` sınıfı çalışma zamanında telifsiz, tamamen özgün sentetik ortam ve etkileşim sesleri (filtrelenmiş yağmur/havalandırma gürültüsü, kâğıt hışırtısı, çekmece tıkırtısı, TV açma tıkı) üretir. Aşama 2'de CC0 / ticari lisanslı foley kayıtlarıyla değiştirilecektir.
