using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Room
{
    /// <summary>
    /// Karakter seçimi ekranında solda döndürülebilen 3D dedektif önizlemesini yönetir.
    /// Aşama 1'de: 12 karakterin ayırt edilebilir geçici 3D siluet varyantları ile
    /// temsili hedef kalite önizlemesini (det_f01) sunar; boş kapsül kullanmaz.
    /// </summary>
    public sealed class CharacterPreviewRig : MonoBehaviour
    {
        [SerializeField] private Transform turntablePivot;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private RenderTexture previewTexture;
        [SerializeField] private float dragRotateSpeed = 0.45f;

        private GameObject currentModelRoot;
        private string currentCharacterId;
        private float currentYaw = 180f;

        public RenderTexture PreviewTexture => previewTexture;
        public string CurrentCharacterId => currentCharacterId;

        public void Configure(Transform pivot, Camera cam, RenderTexture rt)
        {
            turntablePivot = pivot;
            previewCamera = cam;
            previewTexture = rt;
            if (previewCamera != null && previewTexture != null)
            {
                previewCamera.targetTexture = previewTexture;
            }
        }

        private void Awake()
        {
            if (previewTexture == null)
            {
                previewTexture = new RenderTexture(512, 768, 16, RenderTextureFormat.ARGB32);
                previewTexture.name = "RT_CharacterPreview";
            }

            if (previewCamera != null)
            {
                previewCamera.targetTexture = previewTexture;
            }
        }

        public void RotateByDrag(float deltaX)
        {
            currentYaw -= deltaX * dragRotateSpeed;
            if (turntablePivot != null)
            {
                turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
            }
        }

        public void ResetRotation()
        {
            currentYaw = 180f;
            if (turntablePivot != null)
            {
                turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
            }
        }

        public void ShowCharacter(DetectiveCharacterDefinition def)
        {
            if (def == null || turntablePivot == null) return;
            if (currentCharacterId == def.CharacterId && currentModelRoot != null) return;

            currentCharacterId = def.CharacterId;
            if (currentModelRoot != null)
            {
                Destroy(currentModelRoot);
            }

            currentModelRoot = BuildSilhouetteModel(def);
            currentModelRoot.transform.SetParent(turntablePivot, false);
            currentModelRoot.transform.localPosition = Vector3.zero;
            currentModelRoot.transform.localRotation = Quaternion.identity;
            ResetRotation();
        }

        private static GameObject BuildSilhouetteModel(DetectiveCharacterDefinition def)
        {
            GameObject root = new GameObject($"Preview_{def.CharacterId}");
            float h = def.HeightScale;
            float w = def.ShoulderWidthScale;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material MakeMat(Color c, float smoothness = 0.25f)
            {
                Material m = new Material(shader);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                return m;
            }

            Material skinMat = MakeMat(def.SkinTone, 0.28f);
            Material hairMat = MakeMat(def.HairColor, 0.22f);
            Material coatMat = MakeMat(def.PrimaryGarmentColor, def.CoatSilhouette == CoatSilhouetteType.LeatherJacket ? 0.52f : 0.18f);
            Material innerMat = MakeMat(def.SecondaryGarmentColor, 0.2f);
            Material shoeMat = MakeMat(ColorPalette.Charcoal, 0.35f);
            Material brassMat = MakeMat(ColorPalette.Brass, 0.72f);

            void AddPart(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.transform.localRotation = Quaternion.Euler(euler);
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
            }

            // Ayakkabılar ve bacaklar
            AddPart("LeftShoe", PrimitiveType.Cube, new Vector3(-0.11f * w, 0.05f, 0.04f), new Vector3(0.11f, 0.10f, 0.24f), shoeMat);
            AddPart("RightShoe", PrimitiveType.Cube, new Vector3(0.11f * w, 0.05f, 0.04f), new Vector3(0.11f, 0.10f, 0.24f), shoeMat);
            AddPart("LeftLeg", PrimitiveType.Cylinder, new Vector3(-0.11f * w, 0.45f * h, 0f), new Vector3(0.13f, 0.38f * h, 0.14f), innerMat);
            AddPart("RightLeg", PrimitiveType.Cylinder, new Vector3(0.11f * w, 0.45f * h, 0f), new Vector3(0.13f, 0.38f * h, 0.14f), innerMat);

            // Gövde ve palto/ceket silueti
            bool isLongCoat = def.CoatSilhouette == CoatSilhouetteType.TrenchCoat ||
                              def.CoatSilhouette == CoatSilhouetteType.LongOvercoat ||
                              def.CoatSilhouette == CoatSilhouetteType.ClassicOvercoat;

            float coatHeight = isLongCoat ? 0.72f * h : 0.48f * h;
            float coatCenterY = isLongCoat ? 0.96f * h : 1.09f * h;
            AddPart("TorsoCoat", PrimitiveType.Cube, new Vector3(0f, coatCenterY, 0f), new Vector3(0.40f * w, coatHeight, 0.23f), coatMat);
            AddPart("InnerShirt", PrimitiveType.Cube, new Vector3(0f, 1.18f * h, 0.05f), new Vector3(0.16f * w, 0.30f * h, 0.16f), innerMat);

            // Yaka / kemer / askı detayları
            AddPart("CollarLeft", PrimitiveType.Cube, new Vector3(-0.10f * w, 1.31f * h, 0.09f), new Vector3(0.08f, 0.13f, 0.05f), coatMat, new Vector3(0f, 0f, -18f));
            AddPart("CollarRight", PrimitiveType.Cube, new Vector3(0.10f * w, 1.31f * h, 0.09f), new Vector3(0.08f, 0.13f, 0.05f), coatMat, new Vector3(0f, 0f, 18f));

            if (def.CoatSilhouette == CoatSilhouetteType.TrenchCoat)
            {
                AddPart("TrenchBelt", PrimitiveType.Cube, new Vector3(0f, 0.94f * h, 0f), new Vector3(0.42f * w, 0.055f, 0.25f), innerMat);
                AddPart("BeltBuckle", PrimitiveType.Cube, new Vector3(0f, 0.94f * h, 0.13f), new Vector3(0.06f, 0.06f, 0.02f), brassMat);
            }
            else if (def.CoatSilhouette == CoatSilhouetteType.SuspendersShirt)
            {
                AddPart("SuspenderL", PrimitiveType.Cube, new Vector3(-0.09f * w, 1.12f * h, 0.12f), new Vector3(0.03f, 0.42f * h, 0.02f), innerMat);
                AddPart("SuspenderR", PrimitiveType.Cube, new Vector3(0.09f * w, 1.12f * h, 0.12f), new Vector3(0.03f, 0.42f * h, 0.02f), innerMat);
            }

            // Omuzlar ve kollar
            AddPart("LeftArm", PrimitiveType.Cylinder, new Vector3(-0.26f * w, 1.07f * h, 0f), new Vector3(0.11f, 0.28f * h, 0.11f), coatMat, new Vector3(0f, 0f, 7f));
            AddPart("RightArm", PrimitiveType.Cylinder, new Vector3(0.26f * w, 1.07f * h, 0f), new Vector3(0.11f, 0.28f * h, 0.11f), coatMat, new Vector3(0f, 0f, -7f));
            AddPart("LeftHand", PrimitiveType.Sphere, new Vector3(-0.29f * w, 0.78f * h, 0.02f), new Vector3(0.085f, 0.095f, 0.085f), skinMat);
            AddPart("RightHand", PrimitiveType.Sphere, new Vector3(0.29f * w, 0.78f * h, 0.02f), new Vector3(0.085f, 0.095f, 0.085f), skinMat);

            // Boyun ve kafa
            AddPart("Neck", PrimitiveType.Cylinder, new Vector3(0f, 1.38f * h, 0f), new Vector3(0.10f, 0.08f, 0.10f), skinMat);
            AddPart("Head", PrimitiveType.Sphere, new Vector3(0f, 1.53f * h, 0f), new Vector3(0.21f, 0.25f, 0.22f), skinMat);

            // Saç silueti
            if (def.HairSilhouette != HairSilhouetteType.Bald)
            {
                AddPart("HairCrown", PrimitiveType.Sphere, new Vector3(0f, 1.58f * h, -0.02f), new Vector3(0.225f, 0.20f, 0.23f), hairMat);
                if (def.HairSilhouette == HairSilhouetteType.HighBun)
                {
                    AddPart("HairBun", PrimitiveType.Sphere, new Vector3(0f, 1.71f * h, -0.07f), new Vector3(0.10f, 0.10f, 0.10f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.LongStraight || def.HairSilhouette == HairSilhouetteType.Braided)
                {
                    AddPart("HairBack", PrimitiveType.Cube, new Vector3(0f, 1.43f * h, -0.09f), new Vector3(0.19f, 0.26f, 0.08f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.CurlyMedium || def.HairSilhouette == HairSilhouetteType.WavyMedium)
                {
                    AddPart("HairVolume", PrimitiveType.Sphere, new Vector3(0f, 1.56f * h, -0.04f), new Vector3(0.26f, 0.22f, 0.24f), hairMat);
                }
            }

            if (def.WearsGlasses)
            {
                AddPart("GlassesL", PrimitiveType.Cube, new Vector3(-0.045f, 1.54f * h, 0.11f), new Vector3(0.055f, 0.032f, 0.015f), shoeMat);
                AddPart("GlassesR", PrimitiveType.Cube, new Vector3(0.045f, 1.54f * h, 0.11f), new Vector3(0.055f, 0.032f, 0.015f), shoeMat);
                AddPart("GlassesBridge", PrimitiveType.Cube, new Vector3(0f, 1.545f * h, 0.11f), new Vector3(0.035f, 0.01f, 0.015f), brassMat);
            }

            if (def.HasBeard)
            {
                AddPart("Beard", PrimitiveType.Sphere, new Vector3(0f, 1.455f * h, 0.07f), new Vector3(0.14f, 0.11f, 0.12f), hairMat);
            }
            else if (def.HasMustache)
            {
                AddPart("Mustache", PrimitiveType.Cube, new Vector3(0f, 1.485f * h, 0.105f), new Vector3(0.08f, 0.022f, 0.025f), hairMat);
            }

            // Dedektif rozet/kimlik detayı (temsili hedef kalite önizlemesinde ekstra katman)
            if (def.IsStage1TargetPreview)
            {
                AddPart("LapelBadge", PrimitiveType.Cube, new Vector3(-0.11f * w, 1.21f * h, 0.125f), new Vector3(0.045f, 0.055f, 0.012f), brassMat);
                AddPart("NotebookProp", PrimitiveType.Cube, new Vector3(0.29f * w, 0.78f * h, 0.09f), new Vector3(0.11f, 0.15f, 0.02f), innerMat, new Vector3(15f, -20f, 0f));
            }

            return root;
        }
    }
}
