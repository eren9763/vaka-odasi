using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Player
{
    public enum DetectiveAnimState
    {
        Idle = 0,
        Walk = 1,
        PickUp = 2,
        Hold = 3,
        Read = 4,
        Release = 5,
        Seated = 6
    }

    /// <summary>
    /// 12 dedektif karakterin tamamı için ortak insansı karakter rig'i:
    /// 1) Eğer Resources/Characters/{characterId} (veya BaseFemale / BaseMale) altında gerçek
    ///    SkinnedMeshRenderer + Humanoid FBX prefabı varsa otomatik olarak gerçek insan modelini yükler
    ///    ve HumanBodyBones eklemlerine bağlanır.
    /// 2) Harici FBX henüz eklenmemişse kutu/blok yerine yumuşak elipsoid/kapsül anatomili,
    ///    gerçek insan oranlı organik prosedürel figür oluşturur.
    /// </summary>
    public sealed class DetectiveHumanoidRig : MonoBehaviour
    {
        private Animator externalHumanoidAnimator;
        private bool usingExternalHumanoidModel;

        private Transform pelvis;
        private Transform spine;
        private Transform chest;
        private Transform neck;
        private Transform head;

        private Transform leftShoulder;
        private Transform leftForearm;
        private Transform leftHand;

        private Transform rightShoulder;
        private Transform rightForearm;
        private Transform rightHand;
        private Transform rightHandPaperSocket;
        private GameObject heldPaperProxy;
        private Renderer heldPaperRenderer;

        private Transform leftHip;
        private Transform leftCalf;
        private Transform rightHip;
        private Transform rightCalf;

        private DetectiveAnimState currentState = DetectiveAnimState.Idle;
        private DetectiveAnimState stateAfterTransition = DetectiveAnimState.Hold;
        private float animClock;
        private float stateTimer;
        private float blendSpeed = 9f;
        private string heldDocumentCode = string.Empty;
        private float heightScale = 1f;

        public DetectiveAnimState CurrentState => currentState;
        public string HeldDocumentCode => heldDocumentCode;
        public bool IsPaperVisible => heldPaperProxy != null && heldPaperProxy.activeSelf;
        public bool IsUsingExternalHumanoidFbx => usingExternalHumanoidModel;
        public string CharacterId { get; private set; }

        public static DetectiveHumanoidRig BuildCharacter(Transform parent, DetectiveCharacterDefinition def)
        {
            GameObject root = new GameObject($"Rig_{def.CharacterId}");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            DetectiveHumanoidRig rig = root.AddComponent<DetectiveHumanoidRig>();
            rig.ConstructHierarchy(def);
            return rig;
        }

        public void RebuildWithDefinition(DetectiveCharacterDefinition def)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }
            externalHumanoidAnimator = null;
            usingExternalHumanoidModel = false;
            ConstructHierarchy(def);
            ApplyHeldPaperState();
        }

        private void ConstructHierarchy(DetectiveCharacterDefinition def)
        {
            CharacterId = def.CharacterId;
            heightScale = def.HeightScale;

            // 1. Önce gerçek Humanoid FBX prefabı var mı kontrol et (Resources/Characters/{characterId} veya BaseFemale/BaseMale)
            if (TryAttachExternalHumanoidPrefab(def))
            {
                return;
            }

            // 2. Harici FBX yoksa organik elipsoid/kapsül anatomili insan figürü inşa et (köşeli kutu gövde kullanmaz)
            BuildOrganicProceduralHuman(def);
        }

        private bool TryAttachExternalHumanoidPrefab(DetectiveCharacterDefinition def)
        {
            GameObject prefab = Resources.Load<GameObject>($"Characters/{def.CharacterId}");
            if (prefab == null)
            {
                string fallbackKey = def.Gender == DetectiveGender.Female ? "Characters/BaseFemale" : "Characters/BaseMale";
                prefab = Resources.Load<GameObject>(fallbackKey);
            }

            if (prefab == null)
            {
                return false;
            }

            GameObject instance = Instantiate(prefab, transform, false);
            instance.name = $"HumanoidModel_{def.CharacterId}";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            Animator anim = instance.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                usingExternalHumanoidModel = true;
                externalHumanoidAnimator = anim;

                pelvis = anim.GetBoneTransform(HumanBodyBones.Hips);
                spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? spine;
                neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                head = anim.GetBoneTransform(HumanBodyBones.Head);

                leftShoulder = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                leftForearm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);

                rightShoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightForearm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);

                leftHip = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                leftCalf = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                rightHip = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rightCalf = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);

                CreateHeldPaperSocketOnHand(rightHand != null ? rightHand : instance.transform);
                return true;
            }

            Destroy(instance);
            return false;
        }

        private void BuildOrganicProceduralHuman(DetectiveCharacterDefinition def)
        {
            float h = def.HeightScale;
            float w = def.ShoulderWidthScale;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");

            Material MakeMat(Color c, float smoothness = 0.20f, float metallic = 0f)
            {
                Material m = new Material(shader);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                return m;
            }

            Material skinMat = MakeMat(def.SkinTone, 0.14f);
            Material lipMat = MakeMat(Color.Lerp(def.SkinTone, ColorPalette.WarningBurgundy, 0.24f), 0.18f);
            Material hairMat = MakeMat(def.HairColor, 0.16f);
            Material coatMat = MakeMat(def.PrimaryGarmentColor, def.CoatSilhouette == CoatSilhouetteType.LeatherJacket ? 0.46f : 0.18f);
            Material innerMat = MakeMat(def.SecondaryGarmentColor, 0.16f);
            Material trouserMat = MakeMat(Color.Lerp(def.SecondaryGarmentColor, ColorPalette.Charcoal, 0.68f), 0.18f);
            Material shoeMat = MakeMat(ColorPalette.Hex("#1A1715"), 0.44f);
            Material brassMat = MakeMat(ColorPalette.Brass, 0.68f, 0.78f);
            Material scleraMat = MakeMat(ColorPalette.Hex("#EAE6DF"), 0.35f);
            Material irisMat = MakeMat(ColorPalette.Hex("#23292C"), 0.55f);

            Transform CreateJoint(Transform jointParent, string name, Vector3 localPos)
            {
                GameObject j = new GameObject(name);
                j.transform.SetParent(jointParent, false);
                j.transform.localPosition = localPos;
                return j.transform;
            }

            GameObject AddShape(Transform meshParent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(meshParent, false);
                go.transform.localPosition = localPos;
                go.transform.localScale = localScale;
                go.transform.localRotation = Quaternion.Euler(localEuler);
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
                return go;
            }

            // İskelet eklem hiyerarşisi (1.72m gerçek insan oranı)
            pelvis = CreateJoint(transform, "Pelvis", new Vector3(0f, 0.92f * h, 0f));
            spine = CreateJoint(pelvis, "Spine", new Vector3(0f, 0.11f * h, 0f));
            chest = CreateJoint(spine, "Chest", new Vector3(0f, 0.21f * h, 0f));
            neck = CreateJoint(chest, "Neck", new Vector3(0f, 0.21f * h, 0f));
            head = CreateJoint(neck, "Head", new Vector3(0f, 0.09f * h, 0f));

            // Organik Kalça ve Bacaklar (Kapsül & Küre eklem geçişli — köşesiz!)
            AddShape(pelvis, "PelvisRounded", PrimitiveType.Sphere, new Vector3(0f, 0.01f, 0f), new Vector3(0.31f * w, 0.20f * h, 0.21f), trouserMat);

            leftHip = CreateJoint(pelvis, "LeftHip", new Vector3(-0.095f * w, -0.02f, 0f));
            AddShape(leftHip, "LeftThigh", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.142f, 0.24f * h, 0.148f), trouserMat);
            leftCalf = CreateJoint(leftHip, "LeftKnee", new Vector3(0f, -0.43f * h, 0f));
            AddShape(leftCalf, "LeftKneeCap", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.118f, 0.118f, 0.118f), trouserMat);
            AddShape(leftCalf, "LeftShin", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.112f, 0.23f * h, 0.118f), trouserMat);
            AddShape(leftCalf, "LeftShoe", PrimitiveType.Capsule, new Vector3(0f, -0.435f * h, 0.045f), new Vector3(0.105f, 0.125f, 0.088f), shoeMat, new Vector3(90f, 0f, 0f));

            rightHip = CreateJoint(pelvis, "RightHip", new Vector3(0.095f * w, -0.02f, 0f));
            AddShape(rightHip, "RightThigh", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.142f, 0.24f * h, 0.148f), trouserMat);
            rightCalf = CreateJoint(rightHip, "RightKnee", new Vector3(0f, -0.43f * h, 0f));
            AddShape(rightCalf, "RightKneeCap", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.118f, 0.118f, 0.118f), trouserMat);
            AddShape(rightCalf, "RightShin", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.112f, 0.23f * h, 0.118f), trouserMat);
            AddShape(rightCalf, "RightShoe", PrimitiveType.Capsule, new Vector3(0f, -0.435f * h, 0.045f), new Vector3(0.105f, 0.125f, 0.088f), shoeMat, new Vector3(90f, 0f, 0f));

            // Organik Bel, Göğüs Kafesi, Omuzlar ve Ceket/Palto Kesimi
            bool isLongCoat = def.CoatSilhouette == CoatSilhouetteType.TrenchCoat ||
                              def.CoatSilhouette == CoatSilhouetteType.LongOvercoat ||
                              def.CoatSilhouette == CoatSilhouetteType.ClassicOvercoat;

            AddShape(spine, "WaistTaper", PrimitiveType.Capsule, new Vector3(0f, 0.09f * h, 0f), new Vector3(0.305f * w, 0.17f * h, 0.205f), coatMat);
            AddShape(chest, "Ribcage", PrimitiveType.Capsule, new Vector3(0f, 0.05f * h, 0f), new Vector3(0.355f * w, 0.19f * h, 0.225f), coatMat);
            // Yatay omuz köprüsü (insan trapez/deltoid hattı)
            AddShape(chest, "ShoulderBridge", PrimitiveType.Capsule, new Vector3(0f, 0.145f * h, -0.005f), new Vector3(0.145f * h, 0.225f * w, 0.185f), coatMat, new Vector3(0f, 0f, 90f));
            AddShape(chest, "InnerCollarShirt", PrimitiveType.Sphere, new Vector3(0f, 0.12f * h, 0.048f), new Vector3(0.16f * w, 0.18f * h, 0.14f), innerMat);

            // Yumuşak kavisli ceket yakaları
            AddShape(chest, "LapelL", PrimitiveType.Capsule, new Vector3(-0.078f * w, 0.10f * h, 0.102f), new Vector3(0.052f, 0.11f * h, 0.028f), coatMat, new Vector3(-6f, 0f, -18f));
            AddShape(chest, "LapelR", PrimitiveType.Capsule, new Vector3(0.078f * w, 0.10f * h, 0.102f), new Vector3(0.052f, 0.11f * h, 0.028f), coatMat, new Vector3(-6f, 0f, 18f));

            if (isLongCoat)
            {
                AddShape(pelvis, "CoatTailRounded", PrimitiveType.Capsule, new Vector3(0f, -0.14f * h, -0.008f), new Vector3(0.35f * w, 0.22f * h, 0.235f), coatMat);
            }

            if (def.CoatSilhouette == CoatSilhouetteType.TrenchCoat)
            {
                AddShape(spine, "TrenchBelt", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.325f * w, 0.024f, 0.225f), innerMat);
                AddShape(spine, "BeltBuckle", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.112f), new Vector3(0.045f, 0.048f, 0.016f), brassMat);
            }

            AddShape(chest, "DetectiveBadge", PrimitiveType.Cylinder, new Vector3(-0.11f * w, 0.08f * h, 0.112f), new Vector3(0.036f, 0.006f, 0.044f), brassMat, new Vector3(90f, 0f, 0f));

            // Kollar, Yuvarlak Dirsekler ve Başparmaklı Eller
            leftShoulder = CreateJoint(chest, "LeftShoulder", new Vector3(-0.215f * w, 0.145f * h, 0f));
            AddShape(leftShoulder, "LeftDeltoid", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.115f, 0.125f, 0.115f), coatMat);
            AddShape(leftShoulder, "LeftUpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.135f * h, 0f), new Vector3(0.102f, 0.155f * h, 0.102f), coatMat);
            leftForearm = CreateJoint(leftShoulder, "LeftElbow", new Vector3(0f, -0.27f * h, 0f));
            AddShape(leftForearm, "LeftLowerArm", PrimitiveType.Capsule, new Vector3(0f, -0.125f * h, 0f), new Vector3(0.088f, 0.14f * h, 0.088f), coatMat);
            leftHand = CreateJoint(leftForearm, "LeftWrist", new Vector3(0f, -0.25f * h, 0f));
            AddShape(leftHand, "LeftPalm", PrimitiveType.Sphere, new Vector3(0f, -0.045f, 0.008f), new Vector3(0.048f, 0.095f, 0.072f), skinMat);
            AddShape(leftHand, "LeftThumb", PrimitiveType.Capsule, new Vector3(0.015f, -0.035f, 0.038f), new Vector3(0.020f, 0.026f, 0.020f), skinMat, new Vector3(-35f, 0f, 0f));

            rightShoulder = CreateJoint(chest, "RightShoulder", new Vector3(0.215f * w, 0.145f * h, 0f));
            AddShape(rightShoulder, "RightDeltoid", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.115f, 0.125f, 0.115f), coatMat);
            AddShape(rightShoulder, "RightUpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.135f * h, 0f), new Vector3(0.102f, 0.155f * h, 0.102f), coatMat);
            rightForearm = CreateJoint(rightShoulder, "RightElbow", new Vector3(0f, -0.27f * h, 0f));
            AddShape(rightForearm, "RightLowerArm", PrimitiveType.Capsule, new Vector3(0f, -0.125f * h, 0f), new Vector3(0.088f, 0.14f * h, 0.088f), coatMat);
            rightHand = CreateJoint(rightForearm, "RightWrist", new Vector3(0f, -0.25f * h, 0f));
            AddShape(rightHand, "RightPalm", PrimitiveType.Sphere, new Vector3(0f, -0.045f, 0.008f), new Vector3(0.048f, 0.095f, 0.072f), skinMat);
            AddShape(rightHand, "RightThumb", PrimitiveType.Capsule, new Vector3(-0.015f, -0.035f, 0.038f), new Vector3(0.020f, 0.026f, 0.020f), skinMat, new Vector3(-35f, 0f, 0f));

            CreateHeldPaperSocketOnHand(rightHand);

            // Doğal Boyun, Anatomik Baş/Çene Ovali, Kulaklar ve Yüz Hatları
            AddShape(neck, "NeckCylinder", PrimitiveType.Capsule, new Vector3(0f, 0.045f * h, -0.005f), new Vector3(0.096f, 0.075f * h, 0.098f), skinMat);
            AddShape(head, "CraniumOval", PrimitiveType.Sphere, new Vector3(0f, 0.092f, -0.005f), new Vector3(0.188f, 0.228f, 0.208f), skinMat);
            AddShape(head, "JawCheekOval", PrimitiveType.Sphere, new Vector3(0f, 0.038f, 0.018f), new Vector3(0.152f, 0.135f, 0.165f), skinMat);
            AddShape(head, "EarL", PrimitiveType.Sphere, new Vector3(-0.094f, 0.078f, -0.005f), new Vector3(0.022f, 0.048f, 0.032f), skinMat);
            AddShape(head, "EarR", PrimitiveType.Sphere, new Vector3(0.094f, 0.078f, -0.005f), new Vector3(0.022f, 0.048f, 0.032f), skinMat);

            AddShape(head, "NoseBridge", PrimitiveType.Capsule, new Vector3(0f, 0.076f, 0.098f), new Vector3(0.022f, 0.026f, 0.028f), skinMat, new Vector3(-18f, 0f, 0f));
            AddShape(head, "Lips", PrimitiveType.Capsule, new Vector3(0f, 0.036f, 0.094f), new Vector3(0.014f, 0.024f, 0.016f), lipMat, new Vector3(0f, 0f, 90f));

            // Göz akı + göz bebeği + kaşlar
            AddShape(head, "ScleraL", PrimitiveType.Sphere, new Vector3(-0.038f, 0.094f, 0.088f), new Vector3(0.026f, 0.018f, 0.016f), scleraMat);
            AddShape(head, "ScleraR", PrimitiveType.Sphere, new Vector3(0.038f, 0.094f, 0.088f), new Vector3(0.026f, 0.018f, 0.016f), scleraMat);
            AddShape(head, "IrisL", PrimitiveType.Sphere, new Vector3(-0.038f, 0.094f, 0.095f), new Vector3(0.013f, 0.013f, 0.008f), irisMat);
            AddShape(head, "IrisR", PrimitiveType.Sphere, new Vector3(0.038f, 0.094f, 0.095f), new Vector3(0.013f, 0.013f, 0.008f), irisMat);
            AddShape(head, "BrowL", PrimitiveType.Capsule, new Vector3(-0.039f, 0.112f, 0.090f), new Vector3(0.010f, 0.020f, 0.012f), hairMat, new Vector3(0f, 0f, 84f));
            AddShape(head, "BrowR", PrimitiveType.Capsule, new Vector3(0.039f, 0.112f, 0.090f), new Vector3(0.010f, 0.020f, 0.012f), hairMat, new Vector3(0f, 0f, 96f));

            // Organik Saç Katmanları
            if (def.HairSilhouette != HairSilhouetteType.Bald)
            {
                AddShape(head, "HairCrown", PrimitiveType.Sphere, new Vector3(0f, 0.122f, -0.016f), new Vector3(0.198f, 0.182f, 0.215f), hairMat);
                AddShape(head, "HairSideL", PrimitiveType.Sphere, new Vector3(-0.078f, 0.105f, 0.005f), new Vector3(0.055f, 0.12f, 0.14f), hairMat);
                AddShape(head, "HairSideR", PrimitiveType.Sphere, new Vector3(0.078f, 0.105f, 0.005f), new Vector3(0.055f, 0.12f, 0.14f), hairMat);

                if (def.HairSilhouette == HairSilhouetteType.HighBun)
                {
                    AddShape(head, "HairBun", PrimitiveType.Sphere, new Vector3(0f, 0.225f, -0.068f), new Vector3(0.092f, 0.092f, 0.092f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.LongStraight || def.HairSilhouette == HairSilhouetteType.Braided)
                {
                    AddShape(head, "LongHairBack", PrimitiveType.Capsule, new Vector3(0f, 0.01f, -0.078f), new Vector3(0.165f, 0.155f, 0.085f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.CurlyMedium || def.HairSilhouette == HairSilhouetteType.WavyMedium)
                {
                    AddShape(head, "HairCurlsL", PrimitiveType.Sphere, new Vector3(-0.092f, 0.088f, -0.015f), new Vector3(0.075f, 0.145f, 0.145f), hairMat);
                    AddShape(head, "HairCurlsR", PrimitiveType.Sphere, new Vector3(0.092f, 0.088f, -0.015f), new Vector3(0.075f, 0.145f, 0.145f), hairMat);
                }
            }

            if (def.WearsGlasses)
            {
                AddShape(head, "FrameL", PrimitiveType.Cylinder, new Vector3(-0.039f, 0.094f, 0.098f), new Vector3(0.038f, 0.004f, 0.032f), shoeMat, new Vector3(90f, 0f, 0f));
                AddShape(head, "FrameR", PrimitiveType.Cylinder, new Vector3(0.039f, 0.094f, 0.098f), new Vector3(0.038f, 0.004f, 0.032f), shoeMat, new Vector3(90f, 0f, 0f));
                AddShape(head, "Bridge", PrimitiveType.Cube, new Vector3(0f, 0.097f, 0.099f), new Vector3(0.024f, 0.006f, 0.008f), brassMat);
            }

            if (def.HasBeard)
            {
                AddShape(head, "RoundedBeard", PrimitiveType.Sphere, new Vector3(0f, 0.024f, 0.044f), new Vector3(0.148f, 0.105f, 0.138f), hairMat);
            }
            else if (def.HasMustache)
            {
                AddShape(head, "Mustache", PrimitiveType.Capsule, new Vector3(0f, 0.050f, 0.096f), new Vector3(0.016f, 0.034f, 0.018f), hairMat, new Vector3(0f, 0f, 90f));
            }
        }

        private void CreateHeldPaperSocketOnHand(Transform handParent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material paperMat = new Material(shader) { color = ColorPalette.OffWhite };
            if (paperMat.HasProperty("_BaseColor")) paperMat.SetColor("_BaseColor", ColorPalette.OffWhite);
            if (paperMat.HasProperty("_Smoothness")) paperMat.SetFloat("_Smoothness", 0.10f);

            Material bandMat = new Material(shader) { color = ColorPalette.PalePetrol };
            if (bandMat.HasProperty("_BaseColor")) bandMat.SetColor("_BaseColor", ColorPalette.PalePetrol);

            GameObject sock = new GameObject("RightHandPaperSocket");
            sock.transform.SetParent(handParent, false);
            sock.transform.localPosition = new Vector3(-0.08f, -0.06f, 0.10f);
            rightHandPaperSocket = sock.transform;

            heldPaperProxy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            heldPaperProxy.name = "HeldDocumentSheet";
            heldPaperProxy.transform.SetParent(rightHandPaperSocket, false);
            heldPaperProxy.transform.localScale = new Vector3(0.21f, 0.006f, 0.29f);
            heldPaperProxy.transform.localRotation = Quaternion.Euler(12f, 0f, 8f);
            Collider c = heldPaperProxy.GetComponent<Collider>();
            if (c != null) Destroy(c);
            heldPaperRenderer = heldPaperProxy.GetComponent<Renderer>();
            if (heldPaperRenderer != null) heldPaperRenderer.sharedMaterial = paperMat;

            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "DocHeaderBand";
            band.transform.SetParent(heldPaperProxy.transform, false);
            band.transform.localPosition = new Vector3(0f, 0.65f, 0.34f);
            band.transform.localScale = new Vector3(0.82f, 0.25f, 0.12f);
            Collider bc = band.GetComponent<Collider>();
            if (bc != null) Destroy(bc);
            Renderer br = band.GetComponent<Renderer>();
            if (br != null) br.sharedMaterial = bandMat;

            heldPaperProxy.SetActive(false);
        }

        public void SetAnimState(DetectiveAnimState newState)
        {
            currentState = newState;
            stateTimer = 0f;
            ApplyHeldPaperState();
        }

        public void PlayPickUp(string documentCode, DetectiveAnimState followUpState = DetectiveAnimState.Read)
        {
            heldDocumentCode = string.IsNullOrWhiteSpace(documentCode) ? "A" : documentCode;
            stateAfterTransition = followUpState;
            currentState = DetectiveAnimState.PickUp;
            stateTimer = 0f;
            UpdatePaperTint();
            ApplyHeldPaperState();
        }

        public void SetHeldDocument(string documentCode, bool reading)
        {
            heldDocumentCode = documentCode ?? string.Empty;
            UpdatePaperTint();
            SetAnimState(string.IsNullOrEmpty(heldDocumentCode)
                ? DetectiveAnimState.Idle
                : (reading ? DetectiveAnimState.Read : DetectiveAnimState.Hold));
        }

        public void PlayRelease()
        {
            currentState = DetectiveAnimState.Release;
            stateTimer = 0f;
        }

        private void UpdatePaperTint()
        {
            if (heldPaperRenderer == null) return;
            Color tint = ColorPalette.OffWhite;
            if (heldDocumentCode.Contains("B")) tint = new Color(0.95f, 0.93f, 0.84f, 1f);
            else if (heldDocumentCode.Contains("C")) tint = new Color(0.90f, 0.93f, 0.92f, 1f);
            heldPaperRenderer.material.color = tint;
        }

        private void ApplyHeldPaperState()
        {
            if (heldPaperProxy == null) return;
            bool showPaper = (currentState == DetectiveAnimState.Hold ||
                              currentState == DetectiveAnimState.Read ||
                              (currentState == DetectiveAnimState.PickUp && stateTimer > 0.20f) ||
                              (currentState == DetectiveAnimState.Release && stateTimer < 0.22f))
                             && !string.IsNullOrEmpty(heldDocumentCode);
            heldPaperProxy.SetActive(showPaper);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            animClock += dt;
            stateTimer += dt;

            if (currentState == DetectiveAnimState.PickUp)
            {
                ApplyHeldPaperState();
                if (stateTimer >= 0.52f)
                {
                    currentState = stateAfterTransition;
                    stateTimer = 0f;
                    ApplyHeldPaperState();
                }
            }
            else if (currentState == DetectiveAnimState.Release)
            {
                ApplyHeldPaperState();
                if (stateTimer >= 0.45f)
                {
                    heldDocumentCode = string.Empty;
                    currentState = DetectiveAnimState.Idle;
                    stateTimer = 0f;
                    ApplyHeldPaperState();
                }
            }

            // Eğer harici FBX kendi RuntimeAnimatorController'ına sahipse parametrelerini sür;
            // AnimatorController atanmamış bir T-pose FBX ise aşağıdaki prosedürel iskelet sürüşü onu da canlı oynatır!
            if (usingExternalHumanoidModel && externalHumanoidAnimator != null && externalHumanoidAnimator.runtimeAnimatorController != null)
            {
                return;
            }

            if (pelvis == null) return;

            Vector3 targetPelvisPos = new Vector3(0f, 0.92f * heightScale, 0f);
            Quaternion targetSpineRot = Quaternion.identity;
            Quaternion targetChestRot = Quaternion.identity;
            Quaternion targetHeadRot = Quaternion.identity;

            Quaternion targetLShoulder = Quaternion.Euler(0f, 0f, 5f);
            Quaternion targetLForearm = Quaternion.Euler(-10f, 0f, 0f);
            Quaternion targetRShoulder = Quaternion.Euler(0f, 0f, -5f);
            Quaternion targetRForearm = Quaternion.Euler(-10f, 0f, 0f);

            Quaternion targetLHip = Quaternion.identity;
            Quaternion targetLCalf = Quaternion.identity;
            Quaternion targetRHip = Quaternion.identity;
            Quaternion targetRCalf = Quaternion.identity;
            Quaternion targetPaperRot = Quaternion.Euler(12f, 0f, 8f);
            Vector3 targetPaperPos = new Vector3(-0.06f, -0.06f, 0.09f);

            switch (currentState)
            {
                case DetectiveAnimState.Idle:
                {
                    float breath = Mathf.Sin(animClock * 1.8f);
                    targetPelvisPos.y += breath * 0.006f;
                    targetChestRot = Quaternion.Euler(breath * 1.4f, Mathf.Sin(animClock * 0.6f) * 2.2f, 0f);
                    targetHeadRot = Quaternion.Euler(Mathf.Sin(animClock * 0.9f) * 2.0f, Mathf.Sin(animClock * 0.45f) * 5.5f, 0f);
                    break;
                }

                case DetectiveAnimState.Walk:
                {
                    float cycle = animClock * 5.8f;
                    float swing = Mathf.Sin(cycle);
                    float opp = -swing;

                    targetPelvisPos.y += Mathf.Abs(Mathf.Cos(cycle)) * 0.022f - 0.01f;
                    targetChestRot = Quaternion.Euler(3f, swing * 4.5f, 0f);

                    targetLHip = Quaternion.Euler(swing * 28f, 0f, 0f);
                    targetLCalf = Quaternion.Euler(Mathf.Max(0f, -swing * 36f), 0f, 0f);
                    targetRHip = Quaternion.Euler(opp * 28f, 0f, 0f);
                    targetRCalf = Quaternion.Euler(Mathf.Max(0f, -opp * 36f), 0f, 0f);

                    targetLShoulder = Quaternion.Euler(opp * 22f, 0f, 5f);
                    targetLForearm = Quaternion.Euler(-14f - Mathf.Max(0f, -opp * 16f), 0f, 0f);
                    targetRShoulder = Quaternion.Euler(swing * 22f, 0f, -5f);
                    targetRForearm = Quaternion.Euler(-14f - Mathf.Max(0f, -swing * 16f), 0f, 0f);
                    break;
                }

                case DetectiveAnimState.PickUp:
                {
                    float reach = Mathf.Sin(Mathf.Clamp01(stateTimer / 0.52f) * Mathf.PI);
                    targetSpineRot = Quaternion.Euler(18f * reach, 0f, 0f);
                    targetHeadRot = Quaternion.Euler(16f * reach, -6f * reach, 0f);
                    targetRShoulder = Quaternion.Euler(-58f * reach, -10f * reach, -5f);
                    targetRForearm = Quaternion.Euler(-24f * reach, 0f, 0f);
                    break;
                }

                case DetectiveAnimState.Hold:
                {
                    float breath = Mathf.Sin(animClock * 1.7f);
                    targetChestRot = Quaternion.Euler(breath * 1.2f, 0f, 0f);
                    targetRShoulder = Quaternion.Euler(-26f, -12f, -6f);
                    targetRForearm = Quaternion.Euler(-58f, -14f, 0f);
                    targetPaperPos = new Vector3(-0.07f, -0.05f, 0.11f);
                    targetPaperRot = Quaternion.Euler(8f, -12f, 10f);
                    break;
                }

                case DetectiveAnimState.Read:
                {
                    float subtle = Mathf.Sin(animClock * 1.4f);
                    targetSpineRot = Quaternion.Euler(4f, 0f, 0f);
                    targetHeadRot = Quaternion.Euler(20f + subtle * 1.2f, Mathf.Sin(animClock * 0.8f) * 3f, 0f);

                    targetRShoulder = Quaternion.Euler(-48f, -22f, -6f);
                    targetRForearm = Quaternion.Euler(-56f, -18f, 12f);
                    targetLShoulder = Quaternion.Euler(-44f, 20f, 6f);
                    targetLForearm = Quaternion.Euler(-52f, 16f, -10f);

                    targetPaperPos = new Vector3(-0.14f, -0.03f, 0.12f);
                    targetPaperRot = Quaternion.Euler(-32f, -14f, 6f);
                    break;
                }

                case DetectiveAnimState.Release:
                {
                    float reach = Mathf.Sin(Mathf.Clamp01(stateTimer / 0.45f) * Mathf.PI);
                    targetSpineRot = Quaternion.Euler(15f * reach, 0f, 0f);
                    targetHeadRot = Quaternion.Euler(14f * reach, 0f, 0f);
                    targetRShoulder = Quaternion.Euler(-52f * reach, -8f * reach, -5f);
                    targetRForearm = Quaternion.Euler(-22f * reach, 0f, 0f);
                    break;
                }

                case DetectiveAnimState.Seated:
                {
                    targetPelvisPos = new Vector3(0f, 0.52f * heightScale, 0f);
                    targetLHip = Quaternion.Euler(-86f, 0f, 0f);
                    targetLCalf = Quaternion.Euler(86f, 0f, 0f);
                    targetRHip = Quaternion.Euler(-86f, 0f, 0f);
                    targetRCalf = Quaternion.Euler(86f, 0f, 0f);
                    targetLShoulder = Quaternion.Euler(-16f, 0f, 6f);
                    targetLForearm = Quaternion.Euler(-48f, 0f, 0f);
                    targetRShoulder = Quaternion.Euler(-16f, 0f, -6f);
                    targetRForearm = Quaternion.Euler(-48f, 0f, 0f);
                    break;
                }
            }

            float k = Mathf.Clamp01(dt * blendSpeed);
            if (!usingExternalHumanoidModel)
            {
                pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, targetPelvisPos, k);
            }
            if (spine != null) spine.localRotation = Quaternion.Slerp(spine.localRotation, targetSpineRot, k);
            if (chest != null && chest != spine) chest.localRotation = Quaternion.Slerp(chest.localRotation, targetChestRot, k);
            if (head != null) head.localRotation = Quaternion.Slerp(head.localRotation, targetHeadRot, k);

            if (leftShoulder != null) leftShoulder.localRotation = Quaternion.Slerp(leftShoulder.localRotation, targetLShoulder, k);
            if (leftForearm != null) leftForearm.localRotation = Quaternion.Slerp(leftForearm.localRotation, targetLForearm, k);
            if (rightShoulder != null) rightShoulder.localRotation = Quaternion.Slerp(rightShoulder.localRotation, targetRShoulder, k);
            if (rightForearm != null) rightForearm.localRotation = Quaternion.Slerp(rightForearm.localRotation, targetRForearm, k);

            if (leftHip != null) leftHip.localRotation = Quaternion.Slerp(leftHip.localRotation, targetLHip, k);
            if (leftCalf != null) leftCalf.localRotation = Quaternion.Slerp(leftCalf.localRotation, targetLCalf, k);
            if (rightHip != null) rightHip.localRotation = Quaternion.Slerp(rightHip.localRotation, targetRHip, k);
            if (rightCalf != null) rightCalf.localRotation = Quaternion.Slerp(rightCalf.localRotation, targetRCalf, k);

            if (rightHandPaperSocket != null)
            {
                rightHandPaperSocket.localPosition = Vector3.Lerp(rightHandPaperSocket.localPosition, targetPaperPos, k);
                rightHandPaperSocket.localRotation = Quaternion.Slerp(rightHandPaperSocket.localRotation, targetPaperRot, k);
            }
        }
    }
}
