using System;
using UnityEngine;

namespace VakaOdasi.Data
{
    public enum DetectiveGender
    {
        Female = 0,
        Male = 1
    }

    public enum HairSilhouetteType
    {
        ShortCrop = 0,
        CurlyMedium = 1,
        Braided = 2,
        SilverLayered = 3,
        LongStraight = 4,
        HighBun = 5,
        SaltPepperSwept = 6,
        BeardedShort = 7,
        YouthfulTextured = 8,
        Bald = 9,
        WavyMedium = 10,
        MustacheCombed = 11
    }

    public enum CoatSilhouetteType
    {
        TrenchCoat = 0,
        Blazer = 1,
        FieldJacket = 2,
        Waistcoat = 3,
        LongOvercoat = 4,
        LeatherJacket = 5,
        ClassicOvercoat = 6,
        SuspendersShirt = 7,
        SuedeJacket = 8,
        TailoredSuit = 9,
        WoolJacket = 10
    }

    [Serializable]
    public sealed class DetectiveCharacterDefinition
    {
        [SerializeField] private string characterId;
        [SerializeField] private string displayName;
        [SerializeField] private string archetypeLabel;
        [SerializeField] private DetectiveGender gender;
        [SerializeField] private int age;
        [SerializeField] private string portraitResourceName;
        [SerializeField] private Sprite portraitSprite;
        [SerializeField] private Color skinTone;
        [SerializeField] private Color hairColor;
        [SerializeField] private Color primaryGarmentColor;
        [SerializeField] private Color secondaryGarmentColor;
        [SerializeField] private float heightScale = 1f;
        [SerializeField] private float shoulderWidthScale = 1f;
        [SerializeField] private HairSilhouetteType hairSilhouette;
        [SerializeField] private CoatSilhouetteType coatSilhouette;
        [SerializeField] private bool wearsGlasses;
        [SerializeField] private bool hasBeard;
        [SerializeField] private bool hasMustache;
        [SerializeField] private bool isStage1TargetPreview;

        public string CharacterId => characterId;
        public string DisplayName => displayName;
        public string ArchetypeLabel => archetypeLabel;
        public DetectiveGender Gender => gender;
        public int Age => age;
        public string PortraitResourceName => portraitResourceName;
        public Sprite PortraitSprite => portraitSprite;
        public Color SkinTone => skinTone;
        public Color HairColor => hairColor;
        public Color PrimaryGarmentColor => primaryGarmentColor;
        public Color SecondaryGarmentColor => secondaryGarmentColor;
        public float HeightScale => heightScale;
        public float ShoulderWidthScale => shoulderWidthScale;
        public HairSilhouetteType HairSilhouette => hairSilhouette;
        public CoatSilhouetteType CoatSilhouette => coatSilhouette;
        public bool WearsGlasses => wearsGlasses;
        public bool HasBeard => hasBeard;
        public bool HasMustache => hasMustache;
        public bool IsStage1TargetPreview => isStage1TargetPreview;

        public void AssignPortrait(Sprite sprite)
        {
            portraitSprite = sprite;
        }

        public static DetectiveCharacterDefinition Create(
            string id,
            string name,
            string archetype,
            DetectiveGender gender,
            int age,
            string portraitName,
            Color skin,
            Color hair,
            Color primaryGarment,
            Color secondaryGarment,
            float heightScale,
            float shoulderWidthScale,
            HairSilhouetteType hairType,
            CoatSilhouetteType coatType,
            bool glasses = false,
            bool beard = false,
            bool mustache = false,
            bool targetPreview = false)
        {
            return new DetectiveCharacterDefinition
            {
                characterId = id,
                displayName = name,
                archetypeLabel = archetype,
                gender = gender,
                age = age,
                portraitResourceName = portraitName,
                skinTone = skin,
                hairColor = hair,
                primaryGarmentColor = primaryGarment,
                secondaryGarmentColor = secondaryGarment,
                heightScale = heightScale,
                shoulderWidthScale = shoulderWidthScale,
                hairSilhouette = hairType,
                coatSilhouette = coatType,
                wearsGlasses = glasses,
                hasBeard = beard,
                hasMustache = mustache,
                isStage1TargetPreview = targetPreview
            };
        }
    }
}
