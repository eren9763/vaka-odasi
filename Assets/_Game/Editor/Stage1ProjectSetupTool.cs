using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VakaOdasi.Audio;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
using VakaOdasi.Player;
using VakaOdasi.Room;
using VakaOdasi.UI;

namespace VakaOdasi.Editor
{
    public static class Stage1ProjectSetupTool
    {
        private const string DataFolder = "Assets/_Game/Data";
        private const string ScenesFolder = "Assets/_Game/Scenes";
        private const string PrefabsFolder = "Assets/_Game/Prefabs";
        private const string MaterialsFolder = "Assets/_Game/Art/Materials";
        private const string PortraitsFolder = "Assets/_Game/Art/Portraits";
        private const string FontsFolder = "Assets/_Game/Art/Fonts";
        private const string GeneratedRootName = "__Stage1GeneratedRoot";

        /// <summary>
        /// Unity Build Automation (Cloud Build) Pre-Export Method.
        /// UBA Advanced Options > Pre-Export Method Name:
        /// VakaOdasi.Editor.Stage1ProjectSetupTool.PrepareCloudBuild
        /// </summary>
        public static void PrepareCloudBuild()
        {
            Debug.Log("[Vaka Odasi] Unity Build Automation Pre-Export başlatıldı...");
            try
            {
                RunStage1Setup();
                Debug.Log("[Vaka Odasi] Unity Build Automation Pre-Export başarıyla tamamlandı.");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Vaka Odasi] PrepareCloudBuild HATASI: {ex}");
                throw;
            }
        }

        [MenuItem("Vaka Odasi/Setup/Run Stage 1 Setup", priority = 1)]
        public static void RunStage1Setup()
        {
            Debug.Log("[Vaka Odasi] Step 1/8: EnsureFolders");
            EnsureFolders();

            Debug.Log("[Vaka Odasi] Step 2/8: EnsureUrpPipelineAsset");
            EnsureUrpPipelineAsset();

            Debug.Log("[Vaka Odasi] Step 3/8: EnsureFallbackTmpFontAsset");
            EnsureFallbackTmpFontAsset();

            Debug.Log("[Vaka Odasi] Step 4/8: EnsureBothInputHandlersEnabled");
            EnsureBothInputHandlersEnabled();

            Debug.Log("[Vaka Odasi] Step 5/8: ConfigurePortraitsAsSprites");
            ConfigurePortraitsAsSprites();

            Debug.Log("[Vaka Odasi] Step 6/8: Brand & CharacterCatalog");
            ProjectBrandConfig brand = LoadOrCreateAsset<ProjectBrandConfig>($"{DataFolder}/BrandConfig.asset");
            CharacterCatalog catalog = LoadOrCreateAsset<CharacterCatalog>($"{DataFolder}/CharacterCatalog.asset");
            if (catalog.Characters == null || catalog.Characters.Count != 12)
            {
                catalog.PopulateDefaultRoster();
            }
            BindPortraitSpritesToCatalog(catalog);
            EditorUtility.SetDirty(catalog);

            Debug.Log("[Vaka Odasi] Step 7/8: ApplyAndroidAndPlayerSettings");
            ApplyAndroidAndPlayerSettings(brand);
            AssetDatabase.SaveAssets();

            string bootstrapScenePath = $"{ScenesFolder}/Bootstrap.unity";
            string roomScenePath = $"{ScenesFolder}/InvestigationRoom.unity";

            Debug.Log("[Vaka Odasi] Step 8/8: BuildScenes & ConfigureBuildScenes");
            BuildBootstrapScene(bootstrapScenePath);
            BuildInvestigationRoomScene(roomScenePath, brand, catalog);
            ConfigureBuildScenes(bootstrapScenePath, roomScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!Application.isBatchMode)
            {
                EditorSceneManager.OpenScene(roomScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[Vaka Odasi] Aşama 1 kurulumu tamamlandı. Sahne: " + roomScenePath);
        }

        [MenuItem("Vaka Odasi/Setup/Refresh Fonts & TMP Assets", priority = 2)]
        public static void RefreshFontsAndTmpAssets()
        {
            if (!Directory.Exists(FontsFolder))
            {
                Directory.CreateDirectory(FontsFolder);
                AssetDatabase.Refresh();
            }

            string[] fontGuids = AssetDatabase.FindAssets("t:Font", new[] { FontsFolder });
            if (fontGuids.Length == 0)
            {
                Debug.LogWarning($"[Vaka Odasi] {FontsFolder} içinde TTF/OTF font bulunamadı. THIRD_PARTY_NOTICES.md dosyasındaki SIL OFL fontları (Newsreader, Inter, JetBrains Mono) ekleyin.");
                return;
            }

            foreach (string guid in fontGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (sourceFont == null) continue;

                string outAssetPath = Path.ChangeExtension(path, ".asset");
                TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outAssetPath);
                if (existing != null) continue;

                TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(sourceFont);
                if (created != null)
                {
                    AssetDatabase.CreateAsset(created, outAssetPath);
                    Debug.Log($"[Vaka Odasi] TMP Font Asset oluşturuldu: {outAssetPath}");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("Vaka Odasi/Build/Android Development APK", priority = 20)]
        public static void BuildAndroidDevelopmentApk()
        {
            string buildDir = "Builds/Android";
            Directory.CreateDirectory(buildDir);
            string apkPath = Path.Combine(buildDir, "VakaOdasi_Stage1_Dev.apk");

            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.enabled) scenes.Add(s.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[Vaka Odasi] Build Settings sahne listesi boş. Önce 'Run Stage 1 Setup' çalıştırın.");
                return;
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Vaka Odasi] Android APK derleme sonucu: {report.summary.result} -> {apkPath}");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/_Game",
                "Assets/_Game/Scenes",
                "Assets/_Game/Prefabs",
                "Assets/_Game/Scripts",
                "Assets/_Game/Art",
                "Assets/_Game/Art/Portraits",
                "Assets/_Game/Art/Materials",
                "Assets/_Game/Art/Fonts",
                "Assets/_Game/Audio",
                "Assets/_Game/UI",
                "Assets/_Game/Data",
                "Assets/_Game/Resources",
                "Assets/_Game/Editor",
                "Assets/_Game/Tests"
            };

            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
            }

            AssetDatabase.Refresh();
        }

        private static void EnsureUrpPipelineAsset()
        {
            try
            {
                if (GraphicsSettings.defaultRenderPipeline != null)
                {
                    return;
                }

                string urpPath = $"{DataFolder}/VakaOdasi_URP.asset";
                string rendererPath = $"{DataFolder}/VakaOdasi_URP_Renderer.asset";

                UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
                if (urpAsset == null)
                {
                    UniversalRendererData rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, rendererPath);
                    urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                    if (urpAsset != null)
                    {
                        AssetDatabase.CreateAsset(urpAsset, urpPath);
                    }
                }

                if (urpAsset != null)
                {
                    GraphicsSettings.defaultRenderPipeline = urpAsset;
                    QualitySettings.renderPipeline = urpAsset;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Vaka Odasi] URP asset otomatik kurulumunda uyarı: {ex.Message}");
            }
        }

        private static void EnsureFallbackTmpFontAsset()
        {
            try
            {
                // 1. com.unity.ugui paketindeki TMP SDF shader'larını bul ve Always Included Shaders'a ekle
                Shader mobileSdfShader = FindTmpShader("TMP_SDF-Mobile", "TextMeshPro/Mobile/Distance Field");
                Shader fullSdfShader = FindTmpShader("TMP_SDF", "TextMeshPro/Distance Field");
                Shader chosenShader = mobileSdfShader ?? fullSdfShader;

                AddShaderToAlwaysIncluded(mobileSdfShader);
                AddShaderToAlwaysIncluded(fullSdfShader);

                // 2. Resources/VakaOdasiFallbackFont.asset oluştur (Türkçe dahil dinamik SDF atlası)
                string fontAssetPath = "Assets/_Game/Resources/VakaOdasiFallbackFont.asset";
                TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);

                if (fontAsset == null)
                {
                    Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (builtinFont != null)
                    {
                        fontAsset = TMP_FontAsset.CreateFontAsset(builtinFont);
                        if (fontAsset != null)
                        {
                            fontAsset.name = "VakaOdasiFallbackFont";
                            if (fontAsset.material != null && chosenShader != null && fontAsset.material.shader == null)
                            {
                                fontAsset.material.shader = chosenShader;
                            }
                            AssetDatabase.CreateAsset(fontAsset, fontAssetPath);
                            if (fontAsset.atlasTexture != null)
                            {
                                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                            }
                            if (fontAsset.material != null)
                            {
                                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                            }
                            EditorUtility.SetDirty(fontAsset);
                        }
                    }
                }

                // 3. Resources/TMP Settings.asset oluştur (TMP_Settings null ise WebGL'de ArgumentNullException: collection verir)
                string tmpSettingsPath = "Assets/_Game/Resources/TMP Settings.asset";
                TMP_Settings tmpSettings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(tmpSettingsPath);
                if (tmpSettings == null)
                {
                    tmpSettings = ScriptableObject.CreateInstance<TMP_Settings>();
                    AssetDatabase.CreateAsset(tmpSettings, tmpSettingsPath);
                }

                if (tmpSettings != null)
                {
                    SerializedObject so = new SerializedObject(tmpSettings);
                    SerializedProperty defFontProp = so.FindProperty("m_defaultFontAsset");
                    if (defFontProp != null && fontAsset != null)
                    {
                        defFontProp.objectReferenceValue = fontAsset;
                    }
                    SerializedProperty fallbackListProp = so.FindProperty("m_fallbackFontAssets");
                    if (fallbackListProp != null && fontAsset != null && fallbackListProp.arraySize == 0)
                    {
                        fallbackListProp.arraySize = 1;
                        fallbackListProp.GetArrayElementAtIndex(0).objectReferenceValue = fontAsset;
                    }
                    SerializedProperty dynamicProp = so.FindProperty("m_EnableWordWrapping");
                    if (dynamicProp != null) dynamicProp.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(tmpSettings);
                }

                Debug.Log($"[Vaka Odasi] TMP ayarları ve fallback font hazırlandı. Shader={(chosenShader != null ? chosenShader.name : "NULL")}, Font={(fontAsset != null ? fontAsset.name : "NULL")}");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Vaka Odasi] Fallback TMP font üretiminde uyarı: {ex}");
            }
        }

        private static Shader FindTmpShader(string fileNameHint, string shaderName)
        {
            Shader s = Shader.Find(shaderName);
            if (s != null) return s;

            string[] guids = AssetDatabase.FindAssets($"{fileNameHint} t:Shader");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Shader loaded = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (loaded != null && (loaded.name == shaderName || Path.GetFileNameWithoutExtension(path) == fileNameHint))
                {
                    return loaded;
                }
            }
            return null;
        }

        private static void AddShaderToAlwaysIncluded(Shader shader)
        {
            if (shader == null) return;
            Object[] gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gfxAssets == null || gfxAssets.Length == 0 || gfxAssets[0] == null) return;

            SerializedObject so = new SerializedObject(gfxAssets[0]);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;

            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    return;
                }
            }

            int idx = list.arraySize;
            list.InsertArrayElementAtIndex(idx);
            list.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureBothInputHandlersEnabled()
        {
            try
            {
                Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (assets == null || assets.Length == 0 || assets[0] == null)
                {
                    return;
                }

                SerializedObject playerSettingsSo = new SerializedObject(assets[0]);
                SerializedProperty prop = playerSettingsSo.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 2)
                {
                    prop.intValue = 2; // Both (Input Manager + Input System Package)
                    playerSettingsSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Vaka Odasi] activeInputHandler ayarlanamadı: {ex.Message}");
            }
        }

        private static void ConfigurePortraitsAsSprites()
        {
            if (!Directory.Exists(PortraitsFolder)) return;
            string[] pngs = Directory.GetFiles(PortraitsFolder, "portrait_*.png", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < pngs.Length; i++)
            {
                string assetPath = pngs[i].Replace('\\', '/');
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                if (importer.maxTextureSize != 512)
                {
                    importer.maxTextureSize = 512;
                    changed = true;
                }
                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static void BindPortraitSpritesToCatalog(CharacterCatalog catalog)
        {
            if (catalog == null || catalog.Characters == null) return;
            for (int i = 0; i < catalog.Characters.Count; i++)
            {
                DetectiveCharacterDefinition def = catalog.Characters[i];
                string spritePath = $"{PortraitsFolder}/{def.PortraitResourceName}.png";
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sprite != null)
                {
                    def.AssignPortrait(sprite);
                }
            }
        }

        private static void ApplyAndroidAndPlayerSettings(ProjectBrandConfig brand)
        {
            PlayerSettings.productName = brand.GameTitle;
            PlayerSettings.companyName = "VakaOdasiStudio";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, brand.AndroidPackageId);

            // Yatay iki yön (Landscape Left & Landscape Right)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Android ARM64 + IL2CPP
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        }

        private static void BuildBootstrapScene(string scenePath)
        {
            Scene scene = File.Exists(scenePath)
                ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject existing = GameObject.Find(GeneratedRootName);
            if (existing != null) Object.DestroyImmediate(existing);

            GameObject root = new GameObject(GeneratedRootName);
            root.AddComponent<BootstrapLoader>();

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void BuildInvestigationRoomScene(string scenePath, ProjectBrandConfig brand, CharacterCatalog catalog)
        {
            // İdempotent: Var olan sahne açılır, yalnızca __Stage1GeneratedRoot yenilenir; kullanıcının elle eklediği nesnelere dokunulmaz.
            Scene scene = File.Exists(scenePath)
                ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject existing = GameObject.Find(GeneratedRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            GameObject root = new GameObject(GeneratedRootName);

            // Ortam aydınlatması: karanlık gece vardiyası bürosu
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.09f, 0.12f, 0.14f, 1f);
            RenderSettings.fog = false;

            // Materyaller
            Material matWoodDark = LoadOrCreateMaterial("Mat_DarkWood", ColorPalette.Hex("#36261D"), 0.25f);
            Material matFloorWood = LoadOrCreateMaterial("Mat_FloorWood", ColorPalette.Hex("#251B16"), 0.20f);
            Material matWallPlaster = LoadOrCreateMaterial("Mat_WallPlaster", ColorPalette.Hex("#23292C"), 0.10f);
            Material matCeiling = LoadOrCreateMaterial("Mat_Ceiling", ColorPalette.Hex("#1A1F21"), 0.08f);
            Material matMetalMatte = LoadOrCreateMaterial("Mat_MatteMetal", ColorPalette.Hex("#2E3437"), 0.35f, 0.55f);
            Material matBrass = LoadOrCreateMaterial("Mat_Brass", ColorPalette.Brass, 0.65f, 0.75f);
            Material matCork = LoadOrCreateMaterial("Mat_Corkboard", ColorPalette.Hex("#7A593E"), 0.08f);
            Material matPaper = LoadOrCreateMaterial("Mat_PaperBase", ColorPalette.OffWhite, 0.08f);
            Material matTvBody = LoadOrCreateMaterial("Mat_TvBody", ColorPalette.Charcoal, 0.28f, 0.25f);
            Material matTvScreen = LoadOrCreateMaterial("Mat_TvScreen", ColorPalette.Hex("#101416"), 0.55f);
            Material matWindowGlow = LoadOrCreateMaterial("Mat_WindowCityLight", ColorPalette.PalePetrol, 0.1f, 0f, ColorPalette.PalePetrol * 0.65f);

            // 1. Mimari Kabuk (8m x 6m x 2.9m)
            GameObject arch = new GameObject("Architecture");
            arch.transform.SetParent(root.transform, false);
            CreateStaticBox(arch.transform, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(8.2f, 0.1f, 6.2f), matFloorWood);
            CreateStaticBox(arch.transform, "Ceiling", new Vector3(0f, 2.95f, 0f), new Vector3(8.2f, 0.1f, 6.2f), matCeiling);
            CreateStaticBox(arch.transform, "Wall_North_Window", new Vector3(0f, 1.45f, 3.05f), new Vector3(8.2f, 2.9f, 0.12f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_South_Entry", new Vector3(0f, 1.45f, -3.05f), new Vector3(8.2f, 2.9f, 0.12f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_West_Corkboard", new Vector3(-4.05f, 1.45f, 0f), new Vector3(0.12f, 2.9f, 6.2f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_East_Media", new Vector3(4.05f, 1.45f, 0f), new Vector3(0.12f, 2.9f, 6.2f), matWallPlaster);

            // Giriş kapısı (güney duvarı)
            CreateStaticBox(arch.transform, "EntryDoor", new Vector3(0f, 1.05f, -2.96f), new Vector3(1.05f, 2.1f, 0.08f), matWoodDark);

            // Karşıda jaluzili pencere ve soğuk şehir ışığı
            GameObject windowGroup = new GameObject("BlindedWindow");
            windowGroup.transform.SetParent(arch.transform, false);
            windowGroup.transform.localPosition = new Vector3(0f, 1.55f, 2.95f);
            CreateStaticBox(windowGroup.transform, "WindowGlass", Vector3.zero, new Vector3(2.8f, 1.65f, 0.04f), matWindowGlow, false);
            for (int i = 0; i < 11; i++)
            {
                float y = -0.72f + i * 0.145f;
                GameObject slat = CreateStaticBox(windowGroup.transform, $"BlindSlat_{i}", new Vector3(0f, y, -0.05f), new Vector3(2.85f, 0.03f, 0.07f), matMetalMatte, false);
                slat.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
            }

            // Soğuk şehir pencere ışığı
            CreateLight(arch.transform, "WindowCityLight", LightType.Spot, new Vector3(0f, 2.15f, 2.7f), new Vector3(28f, 180f, 0f), ColorPalette.Hex("#6BA6A8"), 5.5f, 9f, 72f);

            // 2. Merkezde İki Taraftan Erişilebilen Büyük Çalışma Masası (6 kişi dolaşım yolları korunur)
            GameObject desk = new GameObject("CentralInvestigationDesk");
            desk.transform.SetParent(root.transform, false);
            desk.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            CreateStaticBox(desk.transform, "DeskTop", new Vector3(0f, 0.76f, 0f), new Vector3(2.5f, 0.08f, 1.25f), matWoodDark);
            CreateStaticBox(desk.transform, "Leg_FL", new Vector3(-1.12f, 0.36f, -0.52f), new Vector3(0.09f, 0.72f, 0.09f), matMetalMatte);
            CreateStaticBox(desk.transform, "Leg_FR", new Vector3(1.12f, 0.36f, -0.52f), new Vector3(0.09f, 0.72f, 0.09f), matMetalMatte);
            CreateStaticBox(desk.transform, "Leg_BL", new Vector3(-1.12f, 0.36f, 0.52f), new Vector3(0.09f, 0.72f, 0.09f), matMetalMatte);
            CreateStaticBox(desk.transform, "Leg_BR", new Vector3(1.12f, 0.36f, 0.52f), new Vector3(0.09f, 0.72f, 0.09f), matMetalMatte);

            // Masa Lambası ve sıcak ışık
            GameObject lamp = new GameObject("BrassDeskLamp");
            lamp.transform.SetParent(desk.transform, false);
            lamp.transform.localPosition = new Vector3(-0.88f, 0.80f, 0.34f);
            CreateStaticBox(lamp.transform, "LampBase", new Vector3(0f, 0.02f, 0f), new Vector3(0.18f, 0.04f, 0.18f), matBrass, false);
            CreateStaticBox(lamp.transform, "LampStem", new Vector3(0f, 0.22f, 0f), new Vector3(0.03f, 0.38f, 0.03f), matBrass, false);
            CreateStaticBox(lamp.transform, "LampShade", new Vector3(0.08f, 0.40f, -0.05f), new Vector3(0.24f, 0.10f, 0.16f), matMetalMatte, false);
            CreateLight(lamp.transform, "WarmLampLight", LightType.Point, new Vector3(0.12f, 0.30f, -0.08f), Vector3.zero, ColorPalette.Hex("#FFD194"), 3.4f, 5.5f, 0f);

            // Dekoratif kâğıt yığınları (etkileşimli belgelerden görsel ve konumsal olarak ayrılır)
            CreateStaticBox(desk.transform, "DecorPaperStack_Left", new Vector3(-0.78f, 0.815f, -0.25f), new Vector3(0.26f, 0.03f, 0.34f), matPaper, false);
            CreateStaticBox(desk.transform, "DecorPaperStack_Right", new Vector3(0.86f, 0.82f, 0.28f), new Vector3(0.24f, 0.04f, 0.32f), matPaper, false);

            // Açılıp kapanan çekmece
            GameObject drawerRoot = new GameObject("DeskDrawer");
            drawerRoot.transform.SetParent(desk.transform, false);
            drawerRoot.transform.localPosition = new Vector3(0.74f, 0.56f, -0.45f);
            GameObject drawerTray = CreateStaticBox(drawerRoot.transform, "DrawerTray", Vector3.zero, new Vector3(0.56f, 0.22f, 0.52f), matWoodDark, true);
            CreateStaticBox(drawerTray.transform, "DrawerHandle", new Vector3(0f, 0f, -0.28f), new Vector3(0.16f, 0.03f, 0.04f), matBrass, false);
            HighlightableSurface drawerHl = drawerRoot.AddComponent<HighlightableSurface>();
            DeskDrawerInteractable drawerInteractable = drawerRoot.AddComponent<DeskDrawerInteractable>();
            drawerInteractable.Configure(drawerTray.transform, new Vector3(0f, 0f, -0.38f), drawerHl);

            // 3 Ayrı Etkileşimli Boş Test Belgesi (TEST BELGESİ A / B / C)
            InspectableDocument docA = CreateDocument(desk.transform, "test_doc_a", "TEST BELGESİ A", "DOC-TEST-001", "A", new Vector3(-0.32f, 0.805f, -0.14f), 8f, matPaper);
            InspectableDocument docB = CreateDocument(desk.transform, "test_doc_b", "TEST BELGESİ B", "DOC-TEST-002", "B", new Vector3(0.10f, 0.805f, 0.08f), -11f, matPaper);
            InspectableDocument docC = CreateDocument(desk.transform, "test_doc_c", "TEST BELGESİ C", "DOC-TEST-003", "C", new Vector3(0.46f, 0.805f, -0.18f), 4f, matPaper);

            // 3. Solda Mantar Pano ve Eski Dosya Dolapları
            GameObject westZone = new GameObject("WestCorkboardAndArchive");
            westZone.transform.SetParent(root.transform, false);
            GameObject corkGo = CreateStaticBox(westZone.transform, "Corkboard", new Vector3(-3.92f, 1.58f, 0.4f), new Vector3(0.08f, 1.35f, 2.2f), matCork, true);
            HighlightableSurface corkHl = corkGo.AddComponent<HighlightableSurface>();
            CorkboardInteractable corkInteractable = corkGo.AddComponent<CorkboardInteractable>();
            corkInteractable.Configure(corkHl);

            CreateStaticBox(westZone.transform, "FilingCabinet_1", new Vector3(-3.65f, 0.72f, -1.65f), new Vector3(0.62f, 1.44f, 0.56f), matMetalMatte, true);
            CreateStaticBox(westZone.transform, "FilingCabinet_2", new Vector3(-3.65f, 0.72f, -2.28f), new Vector3(0.62f, 1.44f, 0.56f), matMetalMatte, true);

            // 4. Sağda Televizyon ve Medya Ünitesi
            GameObject eastZone = new GameObject("EastMediaUnit");
            eastZone.transform.SetParent(root.transform, false);
            CreateStaticBox(eastZone.transform, "MediaConsole", new Vector3(3.55f, 0.38f, 0.35f), new Vector3(0.68f, 0.76f, 1.85f), matWoodDark, true);

            GameObject tvRoot = new GameObject("OfficeTV");
            tvRoot.transform.SetParent(eastZone.transform, false);
            tvRoot.transform.localPosition = new Vector3(3.60f, 1.24f, 0.35f);
            CreateStaticBox(tvRoot.transform, "TvBezel", Vector3.zero, new Vector3(0.10f, 0.84f, 1.42f), matTvBody, true);
            GameObject tvScreenGo = CreateStaticBox(tvRoot.transform, "TvScreen", new Vector3(-0.055f, 0f, 0f), new Vector3(0.01f, 0.74f, 1.30f), matTvScreen, false);
            HighlightableSurface tvHl = tvRoot.AddComponent<HighlightableSurface>();
            OfficeTvInteractable tvInteractable = tvRoot.AddComponent<OfficeTvInteractable>();
            tvInteractable.Configure(tvScreenGo.GetComponent<Renderer>(), tvHl);

            // Genel yumuşak dolgu ışığı
            CreateLight(arch.transform, "OfficeFillLight", LightType.Point, new Vector3(0f, 2.65f, -0.3f), Vector3.zero, ColorPalette.Hex("#8FA4A8"), 0.85f, 10f, 0f);

            // 5. Kamera Çapaları ve Birinci Şahıs Oyuncu
            Transform menuCamAnchor = CreateAnchor(root.transform, "MenuCameraAnchor", new Vector3(-0.65f, 1.18f, -1.65f), new Vector3(11f, 18f, 0f));
            Transform corkCamAnchor = CreateAnchor(root.transform, "CorkboardCameraAnchor", new Vector3(-2.45f, 1.58f, 0.4f), new Vector3(0f, -90f, 0f));
            Transform tvCamAnchor = CreateAnchor(root.transform, "TvCameraAnchor", new Vector3(2.05f, 1.28f, 0.35f), new Vector3(0f, 90f, 0f));

            GameObject playerGo = new GameObject("FirstPersonPlayer");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.localPosition = new Vector3(0f, 0f, -2.05f);
            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.stepOffset = 0.25f;

            GameObject camPivot = new GameObject("CameraPivot");
            camPivot.transform.SetParent(playerGo.transform, false);
            camPivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);

            Transform docHoldAnchor = CreateAnchor(camPivot.transform, "DocumentHoldAnchor", new Vector3(0f, -0.12f, 0.52f), new Vector3(78f, 180f, 0f));

            GameObject mainCamGo = new GameObject("MainCamera");
            mainCamGo.tag = "MainCamera";
            mainCamGo.transform.SetParent(root.transform, false);
            Camera mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.nearClipPlane = 0.08f;
            mainCam.farClipPlane = 60f;
            mainCam.fieldOfView = 58f;
            mainCam.backgroundColor = ColorPalette.Charcoal;
            mainCamGo.AddComponent<AudioListener>();

            // 6. 3D Karakter Önizleme Sahnesi (uzak koordinatta izole)
            GameObject previewStage = new GameObject("CharacterPreviewStage");
            previewStage.transform.SetParent(root.transform, false);
            previewStage.transform.position = new Vector3(60f, 0f, 0f);

            Transform turntable = CreateAnchor(previewStage.transform, "TurntablePivot", Vector3.zero, Vector3.zero);
            GameObject prevCamGo = new GameObject("PreviewCamera");
            prevCamGo.transform.SetParent(previewStage.transform, false);
            prevCamGo.transform.localPosition = new Vector3(0f, 1.12f, -2.35f);
            prevCamGo.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            Camera prevCam = prevCamGo.AddComponent<Camera>();
            prevCam.clearFlags = CameraClearFlags.SolidColor;
            prevCam.backgroundColor = ColorPalette.Charcoal;
            prevCam.fieldOfView = 38f;

            CreateLight(previewStage.transform, "PreviewKeyLight", LightType.Point, new Vector3(1.5f, 2.2f, -1.5f), Vector3.zero, ColorPalette.Hex("#FFD6A1"), 3.2f, 8f, 0f);
            CreateLight(previewStage.transform, "PreviewRimLight", LightType.Point, new Vector3(-1.5f, 1.8f, 1.2f), Vector3.zero, ColorPalette.Hex("#73B0B2"), 2.4f, 8f, 0f);

            CharacterPreviewRig previewRig = previewStage.AddComponent<CharacterPreviewRig>();
            previewRig.Configure(turntable, prevCam, null);

            // 7. Servisler, Ses ve Keşif Orkestratörü
            GameObject systemsGo = new GameObject("AppSystems");
            systemsGo.transform.SetParent(root.transform, false);

            AppCompositionRoot compRoot = systemsGo.AddComponent<AppCompositionRoot>();
            SerializedObject compSo = new SerializedObject(compRoot);
            SerializedProperty brandProp = compSo.FindProperty("brandConfig");
            if (brandProp != null) brandProp.objectReferenceValue = brand;
            SerializedProperty catalogProp = compSo.FindProperty("characterCatalog");
            if (catalogProp != null) catalogProp.objectReferenceValue = catalog;
            compSo.ApplyModifiedPropertiesWithoutUndo();

            RoomAudioController audioController = systemsGo.AddComponent<RoomAudioController>();
            RoomCameraDirector camDirector = systemsGo.AddComponent<RoomCameraDirector>();
            camDirector.ConfigureAnchors(mainCam, menuCamAnchor, camPivot.transform, corkCamAnchor, tvCamAnchor);

            FirstPersonMotor fpMotor = playerGo.AddComponent<FirstPersonMotor>();
            InteractionScanner scanner = systemsGo.AddComponent<InteractionScanner>();
            scanner.ConfigureCamera(mainCam);

            RoomExplorationController exploration = systemsGo.AddComponent<RoomExplorationController>();
            exploration.BindReferences(
                compRoot,
                fpMotor,
                camDirector,
                scanner,
                audioController,
                docHoldAnchor,
                new[] { docA, docB, docC },
                drawerInteractable,
                corkInteractable,
                tvInteractable);

            // 8. Canvas, SafeArea ve EventSystem
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            esGo.transform.SetParent(root.transform, false);

            GameObject canvasGo = new GameObject("Stage1Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform safeRt = safeGo.GetComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;

            Stage1ScreenFlowController uiController = canvasGo.AddComponent<Stage1ScreenFlowController>();
            uiController.BindReferences(compRoot, exploration, previewRig, safeRt);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static InspectableDocument CreateDocument(Transform parent, string id, string title, string number, string code, Vector3 localPos, float yaw, Material paperMat)
        {
            GameObject docGo = CreateStaticBox(parent, $"Interactable_{id}", localPos, new Vector3(0.24f, 0.008f, 0.32f), paperMat, true);
            docGo.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // Küçük belge için makul dokunma toleransı
            BoxCollider col = docGo.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.size = new Vector3(1.25f, 5.5f, 1.25f);
            }

            HighlightableSurface hl = docGo.AddComponent<HighlightableSurface>();
            InspectableDocument doc = docGo.AddComponent<InspectableDocument>();
            doc.Configure(id, title, number, code, docGo.GetComponent<Renderer>(), hl);
            return doc;
        }

        private static GameObject CreateStaticBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!withCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Transform CreateAnchor(Transform parent, string name, Vector3 localPos, Vector3 localEuler)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            return go.transform;
        }

        private static void CreateLight(Transform parent, string name, LightType type, Vector3 pos, Vector3 euler, Color color, float intensity, float range, float spotAngle)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            if (type == LightType.Spot) l.spotAngle = spotAngle;
            l.shadows = LightShadows.Soft;
        }

        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;

            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static Material LoadOrCreateMaterial(string name, Color color, float smoothness, float metallic = 0f, Color emission = default)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning($"[Vaka Odasi] Uygun shader bulunamadı ({name}); varsayılan materyal kullanılacak.");
                return null;
            }

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (emission != default && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void ConfigureBuildScenes(string bootstrapPath, string roomPath)
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(bootstrapPath, true),
                new EditorBuildSettingsScene(roomPath, true)
            };
        }
    }
}
