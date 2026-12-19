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
using VakaOdasi.Networking;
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
            Debug.Log("[Vaka Odasi] Unity Build Automation Pre-Export (Stage 1 + Stage 2) başlatıldı...");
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

        [MenuItem("Vaka Odasi/Setup/Run Stage 1 & 2 Setup", priority = 1)]
        public static void RunStage1Setup()
        {
            EnsureFolders();
            EnsureUrpPipelineAsset();
            EnsureFallbackTmpFontAsset();
            EnsureBothInputHandlersEnabled();
            ConfigurePortraitsAsSprites();
            ConfigureHumanoidFbxModelsIfPresent();

            ProjectBrandConfig brand = LoadOrCreateAsset<ProjectBrandConfig>($"{DataFolder}/BrandConfig.asset");
            CharacterCatalog catalog = LoadOrCreateAsset<CharacterCatalog>($"{DataFolder}/CharacterCatalog.asset");
            if (catalog.Characters == null || catalog.Characters.Count != 12)
            {
                catalog.PopulateDefaultRoster();
            }
            BindPortraitSpritesToCatalog(catalog);
            EditorUtility.SetDirty(catalog);

            ApplyAndroidAndPlayerSettings(brand);
            AssetDatabase.SaveAssets();

            string bootstrapScenePath = $"{ScenesFolder}/Bootstrap.unity";
            string roomScenePath = $"{ScenesFolder}/InvestigationRoom.unity";

            BuildBootstrapScene(bootstrapScenePath);
            BuildInvestigationRoomScene(roomScenePath, brand, catalog);
            ConfigureBuildScenes(bootstrapScenePath, roomScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!Application.isBatchMode)
            {
                EditorSceneManager.OpenScene(roomScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[Vaka Odasi] Aşama 1 & 2 kurulumu tamamlandı. Sahne: " + roomScenePath);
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
                Debug.LogWarning($"[Vaka Odasi] {FontsFolder} içinde TTF/OTF font bulunamadı.");
                return;
            }

            foreach (string guid in fontGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (sourceFont == null) continue;

                string outAssetPath = Path.ChangeExtension(path, ".asset");
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outAssetPath) != null) continue;

                TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(sourceFont);
                if (created != null)
                {
                    AssetDatabase.CreateAsset(created, outAssetPath);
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
            string apkPath = Path.Combine(buildDir, "VakaOdasi_Stage2_Dev.apk");

            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.enabled) scenes.Add(s.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[Vaka Odasi] Build Settings sahne listesi boş. Önce Setup çalıştırın.");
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
                "Assets/_Game/Art/Characters",
                "Assets/_Game/Art/Characters/Models",
                "Assets/_Game/Art/Materials",
                "Assets/_Game/Art/Fonts",
                "Assets/_Game/Audio",
                "Assets/_Game/UI",
                "Assets/_Game/Data",
                "Assets/_Game/Resources",
                "Assets/_Game/Resources/Characters",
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
                if (GraphicsSettings.defaultRenderPipeline != null) return;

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
                Debug.LogWarning($"[Vaka Odasi] URP asset uyarısı: {ex.Message}");
            }
        }

        private static void EnsureFallbackTmpFontAsset()
        {
            try
            {
                AddShaderToAlwaysIncluded(Shader.Find("UI/Default"));
                AddShaderToAlwaysIncluded(Shader.Find("Sprites/Default"));
                AddShaderToAlwaysIncluded(Shader.Find("Universal Render Pipeline/Lit"));

                var importerType = typeof(TMP_Settings).Assembly.GetType("TMPro.TMP_PackageResourceImporter");
                if (importerType != null)
                {
                    var importMethod = importerType.GetMethod(
                        "ImportResources",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (importMethod != null && importMethod.GetParameters().Length == 3)
                    {
                        importMethod.Invoke(null, new object[] { true, false, false });
                        AssetDatabase.Refresh();
                    }
                }

                Shader mobileSdfShader = FindTmpShader("TMP_SDF-Mobile", "TextMeshPro/Mobile/Distance Field");
                Shader fullSdfShader = FindTmpShader("TMP_SDF", "TextMeshPro/Distance Field");
                AddShaderToAlwaysIncluded(mobileSdfShader);
                AddShaderToAlwaysIncluded(fullSdfShader);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Vaka Odasi] TMP hazırlık uyarısı: {ex.Message}");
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
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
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
                if (assets == null || assets.Length == 0 || assets[0] == null) return;

                SerializedObject playerSettingsSo = new SerializedObject(assets[0]);
                SerializedProperty prop = playerSettingsSo.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 2)
                {
                    prop.intValue = 2;
                    playerSettingsSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Vaka Odasi] activeInputHandler uyarısı: {ex.Message}");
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
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.maxTextureSize != 512) { importer.maxTextureSize = 512; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
        }

        private static void ConfigureHumanoidFbxModelsIfPresent()
        {
            const string modelsDir = "Assets/_Game/Art/Characters/Models";
            const string outResourcesDir = "Assets/_Game/Resources/Characters";
            if (!Directory.Exists(modelsDir)) return;

            string[] fbxFiles = Directory.GetFiles(modelsDir, "*.fbx", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < fbxFiles.Length; i++)
            {
                string assetPath = fbxFiles[i].Replace('\\', '/');
                ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer != null && importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.SaveAndReimport();
                }

                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (modelAsset == null) continue;

                string baseName = Path.GetFileNameWithoutExtension(assetPath);
                string prefabPath = $"{outResourcesDir}/{baseName}.prefab";
                GameObject tempInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                PrefabUtility.SaveAsPrefabAsset(tempInstance, prefabPath);
                Object.DestroyImmediate(tempInstance);
                Debug.Log($"[Vaka Odasi] Gerçek Humanoid FBX modeli bağlandı: {prefabPath}");
            }
        }

        private static void BindPortraitSpritesToCatalog(CharacterCatalog catalog)
        {
            if (catalog == null || catalog.Characters == null) return;
            for (int i = 0; i < catalog.Characters.Count; i++)
            {
                DetectiveCharacterDefinition def = catalog.Characters[i];
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{PortraitsFolder}/{def.PortraitResourceName}.png");
                if (sprite != null) def.AssignPortrait(sprite);
            }
        }

        private static void ApplyAndroidAndPlayerSettings(ProjectBrandConfig brand)
        {
            PlayerSettings.productName = brand.GameTitle;
            PlayerSettings.companyName = "VakaOdasiStudio";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, brand.AndroidPackageId);

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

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
            Scene scene = File.Exists(scenePath)
                ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject existing = GameObject.Find(GeneratedRootName);
            if (existing != null) Object.DestroyImmediate(existing);

            GameObject root = new GameObject(GeneratedRootName);

            // Daha aydınlık ama gece vardiyası karakterini koruyan üç yönlü (Trilight) ortam ışığı
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ColorPalette.Hex("#50666E");
            RenderSettings.ambientEquatorColor = ColorPalette.Hex("#40494E");
            RenderSettings.ambientGroundColor = ColorPalette.Hex("#362A22");
            RenderSettings.fog = false;

            // Kalıcı Prosedürel PBR Dokular
            Texture2D texParquet = SaveOrLoadGeneratedTexture("Tex_ParquetFloor", () => ProceduralRoomTextures.CreateParquetFloorTexture(512, 512));
            Texture2D texDarkWood = SaveOrLoadGeneratedTexture("Tex_WalnutWood", () => ProceduralRoomTextures.CreateWoodGrainTexture(ColorPalette.Hex("#543B2B"), ColorPalette.Hex("#322117"), 256, 256));
            Texture2D texWallPlaster = SaveOrLoadGeneratedTexture("Tex_WallPlaster", () => ProceduralRoomTextures.CreatePlasterWallTexture(ColorPalette.Hex("#384247"), 256));
            Texture2D texCork = SaveOrLoadGeneratedTexture("Tex_Corkboard", () => ProceduralRoomTextures.CreateCorkTexture(256));
            Texture2D texLeather = SaveOrLoadGeneratedTexture("Tex_ChairLeather", () => ProceduralRoomTextures.CreateLeatherTexture(ColorPalette.Hex("#2B2320"), 256));

            // Materyaller
            Material matFloorWood = LoadOrCreateMaterial("Mat_FloorWood_v2", Color.white, 0.34f, 0f, default, texParquet, new Vector2(4f, 3f));
            Material matWoodDark = LoadOrCreateMaterial("Mat_DarkWood_v2", Color.white, 0.36f, 0f, default, texDarkWood, new Vector2(2f, 2f));
            Material matWallPlaster = LoadOrCreateMaterial("Mat_WallPlaster_v2", Color.white, 0.14f, 0f, default, texWallPlaster, new Vector2(3f, 2f));
            Material matBaseboard = LoadOrCreateMaterial("Mat_Baseboard", ColorPalette.Hex("#2A1D16"), 0.30f);
            Material matCeiling = LoadOrCreateMaterial("Mat_Ceiling_v2", ColorPalette.Hex("#2B3236"), 0.10f);
            Material matMetalMatte = LoadOrCreateMaterial("Mat_MatteMetal_v2", ColorPalette.Hex("#3D4549"), 0.42f, 0.62f);
            Material matBrass = LoadOrCreateMaterial("Mat_Brass_v2", ColorPalette.Brass, 0.70f, 0.80f);
            Material matLampGreen = LoadOrCreateMaterial("Mat_BankerShade", ColorPalette.Hex("#25523B"), 0.58f, 0f, ColorPalette.Hex("#1A3E2C") * 0.45f);
            Material matBulbGlow = LoadOrCreateMaterial("Mat_CeilingDiffuser", ColorPalette.Hex("#F5E8D3"), 0.4f, 0f, ColorPalette.Hex("#E8D2B0") * 0.85f);
            Material matCork = LoadOrCreateMaterial("Mat_Corkboard_v2", Color.white, 0.10f, 0f, default, texCork, new Vector2(2f, 1.5f));
            Material matLeather = LoadOrCreateMaterial("Mat_ChairLeather_v2", Color.white, 0.42f, 0f, default, texLeather, new Vector2(2f, 2f));
            Material matPaper = LoadOrCreateMaterial("Mat_PaperBase_v2", ColorPalette.OffWhite, 0.10f);
            Material matFolder = LoadOrCreateMaterial("Mat_ManilaFolder", ColorPalette.Hex("#C5A97C"), 0.14f);
            Material matBurgundyFolder = LoadOrCreateMaterial("Mat_BinderBurgundy", ColorPalette.Hex("#6B2E2B"), 0.25f);
            Material matTvBody = LoadOrCreateMaterial("Mat_TvBody_v2", ColorPalette.Hex("#1D2225"), 0.34f, 0.28f);
            Material matTvScreen = LoadOrCreateMaterial("Mat_TvScreen_v2", ColorPalette.Hex("#101416"), 0.60f);
            Material matWindowGlow = LoadOrCreateMaterial("Mat_WindowCityLight_v2", ColorPalette.Hex("#4E7F82"), 0.2f, 0f, ColorPalette.Hex("#589194") * 0.75f);
            Material matFrostedGlass = LoadOrCreateMaterial("Mat_FrostedGlass", ColorPalette.Hex("#63757A"), 0.65f, 0f, ColorPalette.Hex("#3E4D52") * 0.25f);

            // 1. MİMARİ KABUK VE DETAYLAR (8m x 6m x 2.95m)
            GameObject arch = new GameObject("Architecture");
            arch.transform.SetParent(root.transform, false);
            CreateStaticBox(arch.transform, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(8.2f, 0.1f, 6.2f), matFloorWood);
            CreateStaticBox(arch.transform, "Ceiling", new Vector3(0f, 2.95f, 0f), new Vector3(8.2f, 0.1f, 6.2f), matCeiling);
            CreateStaticBox(arch.transform, "Wall_North_Window", new Vector3(0f, 1.45f, 3.05f), new Vector3(8.2f, 2.95f, 0.12f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_South_Entry", new Vector3(0f, 1.45f, -3.05f), new Vector3(8.2f, 2.95f, 0.12f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_West_Corkboard", new Vector3(-4.05f, 1.45f, 0f), new Vector3(0.12f, 2.95f, 6.2f), matWallPlaster);
            CreateStaticBox(arch.transform, "Wall_East_Media", new Vector3(4.05f, 1.45f, 0f), new Vector3(0.12f, 2.95f, 6.2f), matWallPlaster);

            // Ahşap süpürgelikler ve tavan kirişleri
            CreateStaticBox(arch.transform, "Baseboard_N", new Vector3(0f, 0.07f, 2.98f), new Vector3(8.0f, 0.14f, 0.03f), matBaseboard, false);
            CreateStaticBox(arch.transform, "Baseboard_S", new Vector3(0f, 0.07f, -2.98f), new Vector3(8.0f, 0.14f, 0.03f), matBaseboard, false);
            CreateStaticBox(arch.transform, "Baseboard_W", new Vector3(-3.98f, 0.07f, 0f), new Vector3(0.03f, 0.14f, 6.0f), matBaseboard, false);
            CreateStaticBox(arch.transform, "Baseboard_E", new Vector3(3.98f, 0.07f, 0f), new Vector3(0.03f, 0.14f, 6.0f), matBaseboard, false);
            CreateStaticBox(arch.transform, "CeilingBeam_1", new Vector3(-1.8f, 2.86f, 0f), new Vector3(0.18f, 0.12f, 6.0f), matBaseboard, false);
            CreateStaticBox(arch.transform, "CeilingBeam_2", new Vector3(1.8f, 2.86f, 0f), new Vector3(0.18f, 0.12f, 6.0f), matBaseboard, false);

            // Detaylı Giriş Kapısı (kasa, buzlu cam üst panel, pirinç kol)
            GameObject doorGroup = new GameObject("EntryDoorAssembly");
            doorGroup.transform.SetParent(arch.transform, false);
            doorGroup.transform.localPosition = new Vector3(0f, 0f, -2.96f);
            CreateStaticBox(doorGroup.transform, "DoorFrameTop", new Vector3(0f, 2.18f, 0f), new Vector3(1.22f, 0.08f, 0.10f), matBaseboard, false);
            CreateStaticBox(doorGroup.transform, "DoorFrameL", new Vector3(-0.57f, 1.08f, 0f), new Vector3(0.08f, 2.16f, 0.10f), matBaseboard, false);
            CreateStaticBox(doorGroup.transform, "DoorFrameR", new Vector3(0.57f, 1.08f, 0f), new Vector3(0.08f, 2.16f, 0.10f), matBaseboard, false);
            CreateStaticBox(doorGroup.transform, "DoorLeafLower", new Vector3(0f, 0.62f, 0f), new Vector3(1.06f, 1.24f, 0.06f), matWoodDark, false);
            CreateStaticBox(doorGroup.transform, "DoorFrostedWindow", new Vector3(0f, 1.62f, 0f), new Vector3(0.82f, 0.72f, 0.04f), matFrostedGlass, false);
            CreateStaticBox(doorGroup.transform, "DoorBrassHandle", new Vector3(0.40f, 1.02f, 0.055f), new Vector3(0.11f, 0.025f, 0.05f), matBrass, false);

            // Karşıda Jaluzili Pencere + Pervaz + Radyatör Peteği
            GameObject windowGroup = new GameObject("BlindedWindowAssembly");
            windowGroup.transform.SetParent(arch.transform, false);
            windowGroup.transform.localPosition = new Vector3(0f, 1.55f, 2.95f);
            CreateStaticBox(windowGroup.transform, "WindowSill", new Vector3(0f, -0.88f, -0.06f), new Vector3(3.10f, 0.06f, 0.18f), matBaseboard, false);
            CreateStaticBox(windowGroup.transform, "WindowFrameTop", new Vector3(0f, 0.88f, -0.03f), new Vector3(3.05f, 0.08f, 0.10f), matBaseboard, false);
            CreateStaticBox(windowGroup.transform, "WindowGlass", Vector3.zero, new Vector3(2.86f, 1.68f, 0.04f), matWindowGlow, false);
            for (int i = 0; i < 12; i++)
            {
                float y = -0.76f + i * 0.138f;
                GameObject slat = CreateStaticBox(windowGroup.transform, $"BlindSlat_{i}", new Vector3(0f, y, -0.05f), new Vector3(2.90f, 0.028f, 0.07f), matMetalMatte, false);
                slat.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            }
            // Pencere altı döküm radyatör
            for (int r = 0; r < 9; r++)
            {
                CreateStaticBox(arch.transform, $"RadiatorFin_{r}", new Vector3(-0.72f + r * 0.18f, 0.34f, 2.86f), new Vector3(0.08f, 0.52f, 0.14f), matMetalMatte, false);
            }

            // 2. DENGELİ VE DAHA AYDINLIK GECE BÜROSU AYDINLATMASI
            // Tavanda 2 adet sıcak-nötr sarkıt armatür (odanın genel görünürlüğünü sağlar)
            BuildCeilingFixture(arch.transform, "CeilingLamp_West", new Vector3(-1.85f, 2.78f, 0.15f), matMetalMatte, matBulbGlow, ColorPalette.Hex("#F3E2C7"), 2.75f, 9.5f);
            BuildCeilingFixture(arch.transform, "CeilingLamp_East", new Vector3(1.85f, 2.78f, 0.15f), matMetalMatte, matBulbGlow, ColorPalette.Hex("#F3E2C7"), 2.75f, 9.5f);
            // Pencereden gelen soğuk şehir ışığı
            CreateLight(arch.transform, "WindowCityLight", LightType.Spot, new Vector3(0f, 2.15f, 2.75f), new Vector3(26f, 180f, 0f), ColorPalette.Hex("#7ABAC0"), 6.0f, 10.5f, 82f);

            // 3. MERKEZ SORUŞTURMA MASASI + AKSESUARLAR
            GameObject desk = new GameObject("CentralInvestigationDesk");
            desk.transform.SetParent(root.transform, false);
            desk.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            CreateStaticBox(desk.transform, "DeskTop", new Vector3(0f, 0.76f, 0f), new Vector3(2.65f, 0.065f, 1.32f), matWoodDark);
            CreateStaticBox(desk.transform, "DeskApron", new Vector3(0f, 0.70f, 0f), new Vector3(2.42f, 0.07f, 1.12f), matBaseboard, false);
            CreateStaticBox(desk.transform, "Leg_FL", new Vector3(-1.20f, 0.36f, -0.56f), new Vector3(0.095f, 0.72f, 0.095f), matBaseboard);
            CreateStaticBox(desk.transform, "Leg_FR", new Vector3(1.20f, 0.36f, -0.56f), new Vector3(0.095f, 0.72f, 0.095f), matBaseboard);
            CreateStaticBox(desk.transform, "Leg_BL", new Vector3(-1.20f, 0.36f, 0.56f), new Vector3(0.095f, 0.72f, 0.095f), matBaseboard);
            CreateStaticBox(desk.transform, "Leg_BR", new Vector3(1.20f, 0.36f, 0.56f), new Vector3(0.095f, 0.72f, 0.095f), matBaseboard);

            // Klasik Pirinç & Yeşil Camlı Bankacı Masa Lambası
            GameObject lamp = new GameObject("BankerDeskLamp");
            lamp.transform.SetParent(desk.transform, false);
            lamp.transform.localPosition = new Vector3(-0.96f, 0.795f, 0.36f);
            CreateStaticBox(lamp.transform, "LampBase", new Vector3(0f, 0.02f, 0f), new Vector3(0.19f, 0.035f, 0.19f), matBrass, false);
            CreateStaticBox(lamp.transform, "LampStem", new Vector3(0f, 0.21f, 0f), new Vector3(0.028f, 0.36f, 0.028f), matBrass, false);
            CreateStaticBox(lamp.transform, "LampArm", new Vector3(0.05f, 0.38f, -0.04f), new Vector3(0.14f, 0.022f, 0.022f), matBrass, false);
            CreateStaticBox(lamp.transform, "GreenGlassShade", new Vector3(0.09f, 0.39f, -0.05f), new Vector3(0.26f, 0.09f, 0.15f), matLampGreen, false);
            CreateLight(lamp.transform, "WarmLampLight", LightType.Point, new Vector3(0.11f, 0.30f, -0.07f), Vector3.zero, ColorPalette.Hex("#FFD296"), 3.8f, 6.2f, 0f);

            // Gerçekçi Masa Üstü Büro Prop'ları (etkileşimli belgelerden net ayrılır)
            CreateStaticBox(desk.transform, "DecorFolderStack_L", new Vector3(-0.88f, 0.81f, -0.26f), new Vector3(0.27f, 0.032f, 0.35f), matFolder, false);
            CreateStaticBox(desk.transform, "DecorBinder_R", new Vector3(1.02f, 0.825f, 0.34f), new Vector3(0.24f, 0.055f, 0.32f), matBurgundyFolder, false);
            CreateStaticBox(desk.transform, "DeskPhoneBase", new Vector3(0.98f, 0.82f, -0.34f), new Vector3(0.20f, 0.06f, 0.22f), matTvBody, false);
            CreateStaticBox(desk.transform, "DeskPhoneHandset", new Vector3(0.98f, 0.865f, -0.34f), new Vector3(0.06f, 0.035f, 0.24f), matTvBody, false);
            CreateStaticCylinder(desk.transform, "CoffeeMug", new Vector3(-0.56f, 0.845f, 0.38f), new Vector3(0.075f, 0.052f, 0.075f), matPaper, false);
            CreateStaticCylinder(desk.transform, "PenHolder", new Vector3(-0.68f, 0.855f, 0.26f), new Vector3(0.065f, 0.062f, 0.065f), matMetalMatte, false);

            // Açılıp kapanan çekmece
            GameObject drawerRoot = new GameObject("DeskDrawer");
            drawerRoot.transform.SetParent(desk.transform, false);
            drawerRoot.transform.localPosition = new Vector3(0.76f, 0.56f, -0.46f);
            GameObject drawerTray = CreateStaticBox(drawerRoot.transform, "DrawerTray", Vector3.zero, new Vector3(0.56f, 0.21f, 0.52f), matWoodDark, true);
            CreateStaticBox(drawerTray.transform, "DrawerHandle", new Vector3(0f, 0f, -0.275f), new Vector3(0.16f, 0.028f, 0.04f), matBrass, false);
            HighlightableSurface drawerHl = drawerRoot.AddComponent<HighlightableSurface>();
            DeskDrawerInteractable drawerInteractable = drawerRoot.AddComponent<DeskDrawerInteractable>();
            drawerInteractable.Configure(drawerTray.transform, new Vector3(0f, 0f, -0.38f), drawerHl);

            // 3 Ayrı Etkileşimli Boş Test Belgesi (TEST BELGESİ A / B / C)
            InspectableDocument docA = CreateDocument(desk.transform, "test_doc_a", "TEST BELGESİ A", "DOC-TEST-001", "A", new Vector3(-0.34f, 0.80f, -0.15f), 7f, matPaper);
            InspectableDocument docB = CreateDocument(desk.transform, "test_doc_b", "TEST BELGESİ B", "DOC-TEST-002", "B", new Vector3(0.08f, 0.80f, 0.08f), -10f, matPaper);
            InspectableDocument docC = CreateDocument(desk.transform, "test_doc_c", "TEST BELGESİ C", "DOC-TEST-003", "C", new Vector3(0.46f, 0.80f, -0.18f), 4f, matPaper);

            // 4. MASANIN ETRAFINDA 6 ADET OTURULABİLİR SANDALYE (3 Güney + 3 Kuzey)
            GameObject chairsRoot = new GameObject("DeskChairs_6Seats");
            chairsRoot.transform.SetParent(root.transform, false);
            float[] chairXs = { -0.82f, 0f, 0.82f };
            var chairsList = new List<OfficeChairInteractable>(6);

            for (int i = 0; i < 3; i++)
            {
                // Güney sırası (masaya kuzeye bakar: yaw = 0)
                chairsList.Add(CreateOfficeChair(
                    chairsRoot.transform,
                    $"office_chair_s{i + 1}",
                    $"Masa Koltuğu {i + 1}",
                    new Vector3(chairXs[i], 0f, -0.88f),
                    0f,
                    matWoodDark,
                    matLeather,
                    matBrass));

                // Kuzey sırası (masaya güneye bakar: yaw = 180)
                chairsList.Add(CreateOfficeChair(
                    chairsRoot.transform,
                    $"office_chair_n{i + 1}",
                    $"Masa Koltuğu {i + 4}",
                    new Vector3(chairXs[i], 0f, 1.38f),
                    180f,
                    matWoodDark,
                    matLeather,
                    matBrass));
            }

            // 5. SOL DUVAR: ÇERÇEVELİ MANTAR PANO, APLİK IŞIK, DETAYLI ARŞİV DOLAPLARI VE ASKILIK
            GameObject westZone = new GameObject("WestCorkboardAndArchive");
            westZone.transform.SetParent(root.transform, false);
            GameObject corkGo = CreateStaticBox(westZone.transform, "Corkboard", new Vector3(-3.92f, 1.58f, 0.40f), new Vector3(0.06f, 1.32f, 2.24f), matCork, true);
            CreateStaticBox(corkGo.transform, "FrameTop", new Vector3(0.35f, 0.52f, 0f), new Vector3(1.4f, 0.05f, 1.04f), matBaseboard, false);
            CreateStaticBox(corkGo.transform, "FrameBot", new Vector3(0.35f, -0.52f, 0f), new Vector3(1.4f, 0.05f, 1.04f), matBaseboard, false);
            // Pano üstünde nötr indeks kartları (gerçek vaka bilgisi yok)
            CreateStaticBox(corkGo.transform, "IndexCard_1", new Vector3(0.65f, 0.18f, -0.26f), new Vector3(0.2f, 0.18f, 0.12f), matPaper, false);
            CreateStaticBox(corkGo.transform, "IndexCard_2", new Vector3(0.65f, -0.10f, 0.04f), new Vector3(0.2f, 0.22f, 0.14f), matFolder, false);
            CreateStaticBox(corkGo.transform, "IndexCard_3", new Vector3(0.65f, 0.20f, 0.28f), new Vector3(0.2f, 0.16f, 0.11f), matPaper, false);
            HighlightableSurface corkHl = corkGo.AddComponent<HighlightableSurface>();
            CorkboardInteractable corkInteractable = corkGo.AddComponent<CorkboardInteractable>();
            corkInteractable.Configure(corkHl);
            CreateLight(westZone.transform, "CorkboardLight", LightType.Point, new Vector3(-3.45f, 2.38f, 0.40f), Vector3.zero, ColorPalette.Hex("#F3DEC0"), 2.1f, 4.8f, 0f);

            BuildDetailedFilingCabinet(westZone.transform, "FilingCabinet_1", new Vector3(-3.62f, 0f, -1.55f), matMetalMatte, matBrass, matFolder);
            BuildDetailedFilingCabinet(westZone.transform, "FilingCabinet_2", new Vector3(-3.62f, 0f, -2.22f), matMetalMatte, matBrass, matFolder);

            // Köşe palto askılığı
            GameObject coatRack = new GameObject("CornerCoatStand");
            coatRack.transform.SetParent(westZone.transform, false);
            coatRack.transform.localPosition = new Vector3(-3.55f, 0f, 2.45f);
            CreateStaticCylinder(coatRack.transform, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.38f, 0.02f, 0.38f), matBaseboard, false);
            CreateStaticCylinder(coatRack.transform, "Pole", new Vector3(0f, 0.92f, 0f), new Vector3(0.055f, 0.92f, 0.055f), matBaseboard, false);
            CreateStaticBox(coatRack.transform, "HooksCross", new Vector3(0f, 1.76f, 0f), new Vector3(0.28f, 0.03f, 0.28f), matBrass, false);

            // 6. SAĞ DUVAR: DETAYLI MEDYA ÜNİTESİ VE TELEVİZYON
            GameObject eastZone = new GameObject("EastMediaUnit");
            eastZone.transform.SetParent(root.transform, false);
            CreateStaticBox(eastZone.transform, "MediaConsoleBody", new Vector3(3.52f, 0.38f, 0.35f), new Vector3(0.66f, 0.76f, 1.92f), matWoodDark, true);
            CreateStaticBox(eastZone.transform, "MediaConsoleTop", new Vector3(3.52f, 0.78f, 0.35f), new Vector3(0.72f, 0.045f, 1.98f), matBaseboard, false);
            CreateStaticBox(eastZone.transform, "VcrDeckProp", new Vector3(3.46f, 0.84f, -0.32f), new Vector3(0.36f, 0.08f, 0.44f), matTvBody, false);
            CreateLight(eastZone.transform, "EastZoneFillLight", LightType.Point, new Vector3(2.85f, 2.35f, 0.35f), Vector3.zero, ColorPalette.Hex("#DCE6E8"), 1.85f, 5.6f, 0f);

            GameObject tvRoot = new GameObject("OfficeTV");
            tvRoot.transform.SetParent(eastZone.transform, false);
            tvRoot.transform.localPosition = new Vector3(3.56f, 1.28f, 0.35f);
            CreateStaticBox(tvRoot.transform, "TvStandBase", new Vector3(0f, -0.46f, 0f), new Vector3(0.26f, 0.03f, 0.52f), matTvBody, false);
            CreateStaticBox(tvRoot.transform, "TvStandNeck", new Vector3(0.02f, -0.38f, 0f), new Vector3(0.06f, 0.16f, 0.14f), matTvBody, false);
            CreateStaticBox(tvRoot.transform, "TvBezel", Vector3.zero, new Vector3(0.08f, 0.84f, 1.44f), matTvBody, true);
            GameObject tvScreenGo = CreateStaticBox(tvRoot.transform, "TvScreen", new Vector3(-0.046f, 0f, 0f), new Vector3(0.01f, 0.75f, 1.34f), matTvScreen, false);
            HighlightableSurface tvHl = tvRoot.AddComponent<HighlightableSurface>();
            OfficeTvInteractable tvInteractable = tvRoot.AddComponent<OfficeTvInteractable>();
            tvInteractable.Configure(tvScreenGo.GetComponent<Renderer>(), tvHl);

            // 7. AŞAMA 2 DIŞ GÖRÜNÜM DOĞRULAMA KARAKTERİ (Yerel Test Dedektifi)
            GameObject testActorGo = new GameObject("RemoteDetectiveTestActor");
            testActorGo.transform.SetParent(root.transform, false);
            testActorGo.transform.localPosition = new Vector3(-2.15f, 0f, 0.25f);
            testActorGo.transform.localRotation = Quaternion.Euler(0f, 95f, 0f);
            CapsuleCollider actorCol = testActorGo.AddComponent<CapsuleCollider>();
            actorCol.center = new Vector3(0f, 0.9f, 0f);
            actorCol.radius = 0.30f;
            actorCol.height = 1.75f;
            RemoteDetectiveTestActor testActor = testActorGo.AddComponent<RemoteDetectiveTestActor>();
            testActor.Configure(catalog, new Vector3(-2.15f, 0f, -1.35f), new Vector3(-2.15f, 0f, 1.55f));

            // 8. KAMERA ÇAPALARI VE OYUNCU
            Transform menuCamAnchor = CreateAnchor(root.transform, "MenuCameraAnchor", new Vector3(-0.72f, 1.24f, -1.78f), new Vector3(12f, 20f, 0f));
            Transform corkCamAnchor = CreateAnchor(root.transform, "CorkboardCameraAnchor", new Vector3(-2.42f, 1.58f, 0.40f), new Vector3(0f, -90f, 0f));
            Transform tvCamAnchor = CreateAnchor(root.transform, "TvCameraAnchor", new Vector3(2.05f, 1.28f, 0.35f), new Vector3(0f, 90f, 0f));

            GameObject playerGo = new GameObject("FirstPersonPlayer");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.localPosition = new Vector3(0f, 0f, -2.15f);
            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.30f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.stepOffset = 0.25f;

            GameObject camPivot = new GameObject("CameraPivot");
            camPivot.transform.SetParent(playerGo.transform, false);
            camPivot.transform.localPosition = new Vector3(0f, 1.64f, 0f);

            Transform docHoldAnchor = CreateAnchor(camPivot.transform, "DocumentHoldAnchor", new Vector3(0f, -0.12f, 0.52f), new Vector3(78f, 180f, 0f));

            GameObject mainCamGo = new GameObject("MainCamera");
            mainCamGo.tag = "MainCamera";
            mainCamGo.transform.SetParent(root.transform, false);
            Camera mainCam = mainCamGo.AddComponent<Camera>();
            mainCam.nearClipPlane = 0.08f;
            mainCam.farClipPlane = 60f;
            mainCam.fieldOfView = 60f;
            mainCam.backgroundColor = ColorPalette.Charcoal;
            mainCamGo.AddComponent<AudioListener>();

            // 9. 3D KARAKTER ÖNİZLEME SAHNESİ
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

            CreateLight(previewStage.transform, "PreviewKeyLight", LightType.Point, new Vector3(1.5f, 2.2f, -1.5f), Vector3.zero, ColorPalette.Hex("#FFD6A1"), 3.6f, 8f, 0f);
            CreateLight(previewStage.transform, "PreviewRimLight", LightType.Point, new Vector3(-1.5f, 1.8f, 1.2f), Vector3.zero, ColorPalette.Hex("#73B0B2"), 2.6f, 8f, 0f);

            CharacterPreviewRig previewRig = previewStage.AddComponent<CharacterPreviewRig>();
            previewRig.Configure(turntable, prevCam, null);

            // 10. SERVİSLER VE ORKESTRASYON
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
            fpMotor.ConfigureCameraPivot(camPivot.transform);
            SerializedObject motorSo = new SerializedObject(fpMotor);
            SerializedProperty pivotProp = motorSo.FindProperty("cameraPivot");
            if (pivotProp != null) pivotProp.objectReferenceValue = camPivot.transform;
            motorSo.ApplyModifiedPropertiesWithoutUndo();
            InteractionScanner scanner = systemsGo.AddComponent<InteractionScanner>();
            scanner.ConfigureCamera(mainCam);

            VakaOdasiNetworkClient netClient = systemsGo.AddComponent<VakaOdasiNetworkClient>();
            RemoteNetworkPlayersPresenter netPlayers = systemsGo.AddComponent<RemoteNetworkPlayersPresenter>();
            netPlayers.Configure(netClient, catalog, new[] { docA, docB, docC }, testActor);

            RoomExplorationController exploration = systemsGo.AddComponent<RoomExplorationController>();
            exploration.BindReferences(
                compRoot,
                fpMotor,
                camDirector,
                scanner,
                audioController,
                docHoldAnchor,
                new[] { docA, docB, docC },
                chairsList.ToArray(),
                drawerInteractable,
                corkInteractable,
                tvInteractable,
                testActor,
                netClient,
                netPlayers);

            // 11. CANVAS VE EVENTSYSTEM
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

        private static OfficeChairInteractable CreateOfficeChair(
            Transform parent,
            string chairId,
            string label,
            Vector3 localPos,
            float yawDegrees,
            Material woodMat,
            Material leatherMat,
            Material brassMat)
        {
            GameObject chairRoot = new GameObject($"Chair_{chairId}");
            chairRoot.transform.SetParent(parent, false);
            chairRoot.transform.localPosition = localPos;
            chairRoot.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);

            BoxCollider interactionCol = chairRoot.AddComponent<BoxCollider>();
            interactionCol.center = new Vector3(0f, 0.56f, -0.02f);
            interactionCol.size = new Vector3(0.66f, 1.12f, 0.66f);

            // Oturma minderi, sırtlık, kolçaklar ve 4 ayak
            CreateStaticBox(chairRoot.transform, "SeatCushion", new Vector3(0f, 0.46f, 0f), new Vector3(0.50f, 0.06f, 0.48f), leatherMat, false);
            CreateStaticBox(chairRoot.transform, "SeatFrame", new Vector3(0f, 0.42f, 0f), new Vector3(0.52f, 0.04f, 0.50f), woodMat, false);
            CreateStaticBox(chairRoot.transform, "BackrestFrame", new Vector3(0f, 0.76f, -0.22f), new Vector3(0.50f, 0.54f, 0.045f), woodMat, false);
            CreateStaticBox(chairRoot.transform, "BackrestPad", new Vector3(0f, 0.78f, -0.195f), new Vector3(0.44f, 0.42f, 0.035f), leatherMat, false);
            CreateStaticBox(chairRoot.transform, "Armrest_L", new Vector3(-0.24f, 0.63f, -0.02f), new Vector3(0.045f, 0.035f, 0.42f), woodMat, false);
            CreateStaticBox(chairRoot.transform, "Armrest_R", new Vector3(0.24f, 0.63f, -0.02f), new Vector3(0.045f, 0.035f, 0.42f), woodMat, false);
            CreateStaticBox(chairRoot.transform, "ArmPost_L", new Vector3(-0.24f, 0.53f, 0.14f), new Vector3(0.04f, 0.18f, 0.04f), woodMat, false);
            CreateStaticBox(chairRoot.transform, "ArmPost_R", new Vector3(0.24f, 0.53f, 0.14f), new Vector3(0.04f, 0.18f, 0.04f), woodMat, false);

            float[] lx = { -0.21f, 0.21f };
            float[] lz = { -0.20f, 0.20f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    CreateStaticBox(chairRoot.transform, $"Leg_{ix}_{iz}", new Vector3(lx[ix], 0.21f, lz[iz]), new Vector3(0.048f, 0.42f, 0.048f), woodMat, false);
                    CreateStaticBox(chairRoot.transform, $"Tip_{ix}_{iz}", new Vector3(lx[ix], 0.015f, lz[iz]), new Vector3(0.052f, 0.03f, 0.052f), brassMat, false);
                }
            }

            // SeatAnchor oyuncuyu oturunca masa kenarına yaklaştırır ki masadaki belgelere rahatça uzanabilsin;
            // FocusAnchor ise sırtlık/üst minder hizasında durur ki masa tablası görüş hattını kapatmasın.
            Transform seatAnchor = CreateAnchor(chairRoot.transform, "SeatAnchor", new Vector3(0f, 0.48f, 0.16f), Vector3.zero);
            Transform focusAnchor = CreateAnchor(chairRoot.transform, "FocusAnchor", new Vector3(0f, 0.78f, -0.10f), Vector3.zero);
            Transform standExit = CreateAnchor(chairRoot.transform, "StandExitAnchor", new Vector3(0f, 0f, -0.74f), Vector3.zero);

            HighlightableSurface hl = chairRoot.AddComponent<HighlightableSurface>();
            OfficeChairInteractable chair = chairRoot.AddComponent<OfficeChairInteractable>();
            chair.Configure(chairId, label, seatAnchor, standExit, hl, focusAnchor);
            return chair;
        }

        private static void BuildDetailedFilingCabinet(Transform parent, string name, Vector3 localPos, Material metalMat, Material brassMat, Material boxMat)
        {
            GameObject cab = new GameObject(name);
            cab.transform.SetParent(parent, false);
            cab.transform.localPosition = localPos;
            CreateStaticBox(cab.transform, "Body", new Vector3(0f, 0.74f, 0f), new Vector3(0.62f, 1.48f, 0.54f), metalMat, true);

            for (int d = 0; d < 4; d++)
            {
                float y = 0.22f + d * 0.34f;
                CreateStaticBox(cab.transform, $"DrawerFace_{d}", new Vector3(0.315f, y, 0f), new Vector3(0.02f, 0.30f, 0.48f), metalMat, false);
                CreateStaticBox(cab.transform, $"LabelCard_{d}", new Vector3(0.33f, y + 0.06f, 0f), new Vector3(0.01f, 0.045f, 0.10f), brassMat, false);
                CreateStaticBox(cab.transform, $"Handle_{d}", new Vector3(0.335f, y - 0.03f, 0f), new Vector3(0.02f, 0.022f, 0.13f), brassMat, false);
            }

            CreateStaticBox(cab.transform, "ArchiveBoxTop", new Vector3(0f, 1.58f, 0f), new Vector3(0.42f, 0.20f, 0.36f), boxMat, false);
        }

        private static void BuildCeilingFixture(Transform parent, string name, Vector3 pos, Material metalMat, Material bulbMat, Color lightCol, float intensity, float range)
        {
            GameObject fix = new GameObject(name);
            fix.transform.SetParent(parent, false);
            fix.transform.localPosition = pos;
            CreateStaticCylinder(fix.transform, "Mount", new Vector3(0f, 0.10f, 0f), new Vector3(0.22f, 0.03f, 0.22f), metalMat, false);
            CreateStaticBox(fix.transform, "Housing", new Vector3(0f, 0.03f, 0f), new Vector3(0.76f, 0.05f, 0.28f), metalMat, false);
            CreateStaticBox(fix.transform, "Diffuser", new Vector3(0f, -0.005f, 0f), new Vector3(0.70f, 0.025f, 0.22f), bulbMat, false);
            CreateLight(fix.transform, "FixturePointLight", LightType.Point, new Vector3(0f, -0.14f, 0f), Vector3.zero, lightCol, intensity, range, 0f);
        }

        private static InspectableDocument CreateDocument(Transform parent, string id, string title, string number, string code, Vector3 localPos, float yaw, Material paperMat)
        {
            GameObject docGo = CreateStaticBox(parent, $"Interactable_{id}", localPos, new Vector3(0.24f, 0.008f, 0.32f), paperMat, true);
            docGo.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            BoxCollider col = docGo.GetComponent<BoxCollider>();
            if (col != null) col.size = new Vector3(1.25f, 5.5f, 1.25f);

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

        private static GameObject CreateStaticCylinder(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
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

        private static Texture2D SaveOrLoadGeneratedTexture(string name, System.Func<Texture2D> generator)
        {
            string pngPath = $"{MaterialsFolder}/{name}.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            if (existing != null) return existing;

            Texture2D temp = generator();
            byte[] png = temp.EncodeToPNG();
            Object.DestroyImmediate(temp);
            File.WriteAllBytes(pngPath, png);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
        }

        private static Material LoadOrCreateMaterial(string name, Color color, float smoothness, float metallic = 0f, Color emission = default, Texture2D albedoTex = null, Vector2 tiling = default)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;

            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (albedoTex != null)
            {
                mat.mainTexture = albedoTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedoTex);
                if (tiling != default)
                {
                    mat.mainTextureScale = tiling;
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling);
                }
            }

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
