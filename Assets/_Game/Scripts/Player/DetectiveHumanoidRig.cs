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
    /// 12 dedektif karakterin tamamı için ortak eklemli insansı rig ve prosedürel animasyon sistemi.
    /// Yürüme, bekleme, belge alma, tutma, okuma, bırakma ve oturma pozlarını ve eldeki belge temsilini yönetir.
    /// </summary>
    public sealed class DetectiveHumanoidRig : MonoBehaviour
    {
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
            ConstructHierarchy(def);
            ApplyHeldPaperState();
        }

        private void ConstructHierarchy(DetectiveCharacterDefinition def)
        {
            CharacterId = def.CharacterId;
            heightScale = def.HeightScale;
            float h = def.HeightScale;
            float w = def.ShoulderWidthScale;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");

            Material MakeMat(Color c, float smoothness = 0.25f, float metallic = 0f)
            {
                Material m = new Material(shader);
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                return m;
            }

            Material skinMat = MakeMat(def.SkinTone, 0.12f);
            Material hairMat = MakeMat(def.HairColor, 0.16f);
            Material coatMat = MakeMat(def.PrimaryGarmentColor, def.CoatSilhouette == CoatSilhouetteType.LeatherJacket ? 0.55f : 0.22f);
            Material innerMat = MakeMat(def.SecondaryGarmentColor, 0.20f);
            Material darkTrouserMat = MakeMat(Color.Lerp(def.SecondaryGarmentColor, ColorPalette.Charcoal, 0.65f), 0.22f);
            Material shoeMat = MakeMat(ColorPalette.Hex("#1A1715"), 0.48f);
            Material brassMat = MakeMat(ColorPalette.Brass, 0.72f, 0.80f);
            Material eyeMat = MakeMat(ColorPalette.Hex("#1C2022"), 0.65f);
            Material paperMat = MakeMat(ColorPalette.OffWhite, 0.12f);

            Transform CreateJoint(Transform jointParent, string name, Vector3 localPos)
            {
                GameObject j = new GameObject(name);
                j.transform.SetParent(jointParent, false);
                j.transform.localPosition = localPos;
                return j.transform;
            }

            GameObject AddMesh(Transform meshParent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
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

            // İskelet kökleri
            pelvis = CreateJoint(transform, "Pelvis", new Vector3(0f, 0.92f * h, 0f));
            spine = CreateJoint(pelvis, "Spine", new Vector3(0f, 0.12f * h, 0f));
            chest = CreateJoint(spine, "Chest", new Vector3(0f, 0.22f * h, 0f));
            neck = CreateJoint(chest, "Neck", new Vector3(0f, 0.20f * h, 0f));
            head = CreateJoint(neck, "Head", new Vector3(0f, 0.10f * h, 0f));

            // Kalça ve bacaklar (eklemli)
            AddMesh(pelvis, "PelvisBlock", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.32f * w, 0.16f * h, 0.20f), darkTrouserMat);

            leftHip = CreateJoint(pelvis, "LeftHip", new Vector3(-0.105f * w, -0.02f, 0f));
            AddMesh(leftHip, "LeftThigh", PrimitiveType.Capsule, new Vector3(0f, -0.22f * h, 0f), new Vector3(0.135f, 0.24f * h, 0.145f), darkTrouserMat);
            leftCalf = CreateJoint(leftHip, "LeftKnee", new Vector3(0f, -0.44f * h, 0f));
            AddMesh(leftCalf, "LeftShin", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.115f, 0.23f * h, 0.12f), darkTrouserMat);
            AddMesh(leftCalf, "LeftShoe", PrimitiveType.Cube, new Vector3(0f, -0.43f * h, 0.045f), new Vector3(0.11f, 0.085f, 0.24f), shoeMat);

            rightHip = CreateJoint(pelvis, "RightHip", new Vector3(0.105f * w, -0.02f, 0f));
            AddMesh(rightHip, "RightThigh", PrimitiveType.Capsule, new Vector3(0f, -0.22f * h, 0f), new Vector3(0.135f, 0.24f * h, 0.145f), darkTrouserMat);
            rightCalf = CreateJoint(rightHip, "RightKnee", new Vector3(0f, -0.44f * h, 0f));
            AddMesh(rightCalf, "RightShin", PrimitiveType.Capsule, new Vector3(0f, -0.21f * h, 0f), new Vector3(0.115f, 0.23f * h, 0.12f), darkTrouserMat);
            AddMesh(rightCalf, "RightShoe", PrimitiveType.Cube, new Vector3(0f, -0.43f * h, 0.045f), new Vector3(0.11f, 0.085f, 0.24f), shoeMat);

            // Gövde ve Ceket/Palto katmanları
            bool isLongCoat = def.CoatSilhouette == CoatSilhouetteType.TrenchCoat ||
                              def.CoatSilhouette == CoatSilhouetteType.LongOvercoat ||
                              def.CoatSilhouette == CoatSilhouetteType.ClassicOvercoat;

            AddMesh(spine, "Abdomen", PrimitiveType.Cube, new Vector3(0f, 0.10f * h, 0f), new Vector3(0.34f * w, 0.24f * h, 0.21f), coatMat);
            AddMesh(chest, "UpperTorso", PrimitiveType.Cube, new Vector3(0f, 0.06f * h, 0f), new Vector3(0.39f * w, 0.28f * h, 0.22f), coatMat);
            AddMesh(chest, "ShirtV", PrimitiveType.Cube, new Vector3(0f, 0.09f * h, 0.045f), new Vector3(0.15f * w, 0.24f * h, 0.15f), innerMat);
            AddMesh(chest, "LapelL", PrimitiveType.Cube, new Vector3(-0.095f * w, 0.11f * h, 0.105f), new Vector3(0.075f, 0.18f * h, 0.03f), coatMat, new Vector3(0f, 0f, -16f));
            AddMesh(chest, "LapelR", PrimitiveType.Cube, new Vector3(0.095f * w, 0.11f * h, 0.105f), new Vector3(0.075f, 0.18f * h, 0.03f), coatMat, new Vector3(0f, 0f, 16f));

            if (isLongCoat)
            {
                AddMesh(pelvis, "CoatSkirt", PrimitiveType.Cube, new Vector3(0f, -0.14f * h, -0.01f), new Vector3(0.38f * w, 0.34f * h, 0.23f), coatMat);
            }

            if (def.CoatSilhouette == CoatSilhouetteType.TrenchCoat)
            {
                AddMesh(spine, "Belt", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(0.37f * w, 0.05f, 0.23f), innerMat);
                AddMesh(spine, "Buckle", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.12f), new Vector3(0.055f, 0.055f, 0.02f), brassMat);
            }
            else if (def.CoatSilhouette == CoatSilhouetteType.SuspendersShirt)
            {
                AddMesh(chest, "SuspL", PrimitiveType.Cube, new Vector3(-0.10f * w, 0.04f, 0.112f), new Vector3(0.028f, 0.28f * h, 0.015f), darkTrouserMat);
                AddMesh(chest, "SuspR", PrimitiveType.Cube, new Vector3(0.10f * w, 0.04f, 0.112f), new Vector3(0.028f, 0.28f * h, 0.015f), darkTrouserMat);
            }

            AddMesh(chest, "DetectiveBadge", PrimitiveType.Cube, new Vector3(-0.12f * w, 0.08f * h, 0.116f), new Vector3(0.04f, 0.05f, 0.01f), brassMat);

            // Kollar ve Eller (Omuz -> Önkol/Dirsek -> El)
            leftShoulder = CreateJoint(chest, "LeftShoulder", new Vector3(-0.24f * w, 0.15f * h, 0f));
            AddMesh(leftShoulder, "LeftUpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.14f * h, 0f), new Vector3(0.105f, 0.16f * h, 0.105f), coatMat);
            leftForearm = CreateJoint(leftShoulder, "LeftElbow", new Vector3(0f, -0.28f * h, 0f));
            AddMesh(leftForearm, "LeftLowerArm", PrimitiveType.Capsule, new Vector3(0f, -0.13f * h, 0f), new Vector3(0.092f, 0.145f * h, 0.092f), coatMat);
            leftHand = CreateJoint(leftForearm, "LeftWrist", new Vector3(0f, -0.26f * h, 0f));
            AddMesh(leftHand, "LeftPalm", PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.01f), new Vector3(0.055f, 0.085f, 0.075f), skinMat);

            rightShoulder = CreateJoint(chest, "RightShoulder", new Vector3(0.24f * w, 0.15f * h, 0f));
            AddMesh(rightShoulder, "RightUpperArm", PrimitiveType.Capsule, new Vector3(0f, -0.14f * h, 0f), new Vector3(0.105f, 0.16f * h, 0.105f), coatMat);
            rightForearm = CreateJoint(rightShoulder, "RightElbow", new Vector3(0f, -0.28f * h, 0f));
            AddMesh(rightForearm, "RightLowerArm", PrimitiveType.Capsule, new Vector3(0f, -0.13f * h, 0f), new Vector3(0.092f, 0.145f * h, 0.092f), coatMat);
            rightHand = CreateJoint(rightForearm, "RightWrist", new Vector3(0f, -0.26f * h, 0f));
            AddMesh(rightHand, "RightPalm", PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.01f), new Vector3(0.055f, 0.085f, 0.075f), skinMat);

            // Sağ elde tutulan belge kâğıdı soketi (diğer oyuncuların dışarıdan doğru el pozunda gördüğü kâğıt)
            rightHandPaperSocket = CreateJoint(rightHand, "RightHandPaperSocket", new Vector3(-0.08f, -0.06f, 0.10f));
            heldPaperProxy = AddMesh(rightHandPaperSocket, "HeldDocumentSheet", PrimitiveType.Cube, Vector3.zero, new Vector3(0.21f, 0.006f, 0.29f), paperMat, new Vector3(12f, 0f, 8f));
            heldPaperRenderer = heldPaperProxy.GetComponent<Renderer>();
            AddMesh(heldPaperProxy.transform, "DocHeaderBand", PrimitiveType.Cube, new Vector3(0f, 0.65f, 0.34f), new Vector3(0.82f, 0.25f, 0.12f), MakeMat(ColorPalette.PalePetrol, 0.1f));
            heldPaperProxy.SetActive(false);

            // Boyun, Kafa, Yüz Hatları ve Saç
            AddMesh(neck, "NeckMesh", PrimitiveType.Cylinder, new Vector3(0f, 0.04f * h, 0f), new Vector3(0.095f, 0.055f * h, 0.095f), skinMat);
            AddMesh(head, "Cranium", PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), new Vector3(0.205f, 0.245f, 0.215f), skinMat);
            AddMesh(head, "Jaw", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.025f), new Vector3(0.135f, 0.10f, 0.13f), skinMat);
            AddMesh(head, "Nose", PrimitiveType.Cube, new Vector3(0f, 0.072f, 0.108f), new Vector3(0.024f, 0.042f, 0.028f), skinMat, new Vector3(-12f, 0f, 0f));
            AddMesh(head, "EyeL", PrimitiveType.Sphere, new Vector3(-0.042f, 0.092f, 0.096f), new Vector3(0.022f, 0.018f, 0.015f), eyeMat);
            AddMesh(head, "EyeR", PrimitiveType.Sphere, new Vector3(0.042f, 0.092f, 0.096f), new Vector3(0.022f, 0.018f, 0.015f), eyeMat);
            AddMesh(head, "BrowL", PrimitiveType.Cube, new Vector3(-0.042f, 0.108f, 0.098f), new Vector3(0.036f, 0.008f, 0.014f), hairMat);
            AddMesh(head, "BrowR", PrimitiveType.Cube, new Vector3(0.042f, 0.108f, 0.098f), new Vector3(0.036f, 0.008f, 0.014f), hairMat);

            if (def.HairSilhouette != HairSilhouetteType.Bald)
            {
                AddMesh(head, "HairCap", PrimitiveType.Sphere, new Vector3(0f, 0.125f, -0.015f), new Vector3(0.218f, 0.185f, 0.225f), hairMat);
                if (def.HairSilhouette == HairSilhouetteType.HighBun)
                {
                    AddMesh(head, "Bun", PrimitiveType.Sphere, new Vector3(0f, 0.23f, -0.065f), new Vector3(0.095f, 0.095f, 0.095f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.LongStraight || def.HairSilhouette == HairSilhouetteType.Braided)
                {
                    AddMesh(head, "LongHairBack", PrimitiveType.Cube, new Vector3(0f, 0.00f, -0.085f), new Vector3(0.185f, 0.25f, 0.075f), hairMat);
                }
                else if (def.HairSilhouette == HairSilhouetteType.CurlyMedium || def.HairSilhouette == HairSilhouetteType.WavyMedium)
                {
                    AddMesh(head, "HairSides", PrimitiveType.Sphere, new Vector3(0f, 0.105f, -0.03f), new Vector3(0.25f, 0.21f, 0.235f), hairMat);
                }
            }

            if (def.WearsGlasses)
            {
                AddMesh(head, "FrameL", PrimitiveType.Cube, new Vector3(-0.044f, 0.092f, 0.106f), new Vector3(0.052f, 0.030f, 0.012f), shoeMat);
                AddMesh(head, "FrameR", PrimitiveType.Cube, new Vector3(0.044f, 0.092f, 0.106f), new Vector3(0.052f, 0.030f, 0.012f), shoeMat);
                AddMesh(head, "Bridge", PrimitiveType.Cube, new Vector3(0f, 0.096f, 0.107f), new Vector3(0.032f, 0.008f, 0.012f), brassMat);
            }

            if (def.HasBeard)
            {
                AddMesh(head, "Beard", PrimitiveType.Cube, new Vector3(0f, 0.008f, 0.058f), new Vector3(0.138f, 0.092f, 0.115f), hairMat);
            }
            else if (def.HasMustache)
            {
                AddMesh(head, "Mustache", PrimitiveType.Cube, new Vector3(0f, 0.042f, 0.104f), new Vector3(0.075f, 0.020f, 0.022f), hairMat);
            }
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
            if (pelvis == null) return;

            float dt = Time.deltaTime;
            animClock += dt;
            stateTimer += dt;

            // Geçiş durumlarını otomatik tamamla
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

            // Hedef eklem açıları
            Vector3 targetPelvisPos = new Vector3(0f, 0.92f * heightScale, 0f);
            Quaternion targetSpineRot = Quaternion.identity;
            Quaternion targetChestRot = Quaternion.identity;
            Quaternion targetHeadRot = Quaternion.identity;

            Quaternion targetLShoulder = Quaternion.Euler(0f, 0f, 4f);
            Quaternion targetLForearm = Quaternion.Euler(-8f, 0f, 0f);
            Quaternion targetRShoulder = Quaternion.Euler(0f, 0f, -4f);
            Quaternion targetRForearm = Quaternion.Euler(-8f, 0f, 0f);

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

                    targetLShoulder = Quaternion.Euler(opp * 22f, 0f, 4f);
                    targetLForearm = Quaternion.Euler(-14f - Mathf.Max(0f, -opp * 16f), 0f, 0f);
                    targetRShoulder = Quaternion.Euler(swing * 22f, 0f, -4f);
                    targetRForearm = Quaternion.Euler(-14f - Mathf.Max(0f, -swing * 16f), 0f, 0f);
                    break;
                }

                case DetectiveAnimState.PickUp:
                {
                    float reach = Mathf.Sin(Mathf.Clamp01(stateTimer / 0.52f) * Mathf.PI);
                    targetSpineRot = Quaternion.Euler(18f * reach, 0f, 0f);
                    targetHeadRot = Quaternion.Euler(16f * reach, -6f * reach, 0f);
                    targetRShoulder = Quaternion.Euler(-58f * reach, -10f * reach, -4f);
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

                    // İki el göğüs/yüz hizasında belgeyi okuma açısında tutar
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
                    targetRShoulder = Quaternion.Euler(-52f * reach, -8f * reach, -4f);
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
            pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, targetPelvisPos, k);
            spine.localRotation = Quaternion.Slerp(spine.localRotation, targetSpineRot, k);
            chest.localRotation = Quaternion.Slerp(chest.localRotation, targetChestRot, k);
            head.localRotation = Quaternion.Slerp(head.localRotation, targetHeadRot, k);

            leftShoulder.localRotation = Quaternion.Slerp(leftShoulder.localRotation, targetLShoulder, k);
            leftForearm.localRotation = Quaternion.Slerp(leftForearm.localRotation, targetLForearm, k);
            rightShoulder.localRotation = Quaternion.Slerp(rightShoulder.localRotation, targetRShoulder, k);
            rightForearm.localRotation = Quaternion.Slerp(rightForearm.localRotation, targetRForearm, k);

            leftHip.localRotation = Quaternion.Slerp(leftHip.localRotation, targetLHip, k);
            leftCalf.localRotation = Quaternion.Slerp(leftCalf.localRotation, targetLCalf, k);
            rightHip.localRotation = Quaternion.Slerp(rightHip.localRotation, targetRHip, k);
            rightCalf.localRotation = Quaternion.Slerp(rightCalf.localRotation, targetRCalf, k);

            if (rightHandPaperSocket != null)
            {
                rightHandPaperSocket.localPosition = Vector3.Lerp(rightHandPaperSocket.localPosition, targetPaperPos, k);
                rightHandPaperSocket.localRotation = Quaternion.Slerp(rightHandPaperSocket.localRotation, targetPaperRot, k);
            }
        }
    }
}
