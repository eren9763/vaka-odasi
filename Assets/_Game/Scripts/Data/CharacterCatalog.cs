using System.Collections.Generic;
using UnityEngine;

namespace VakaOdasi.Data
{
    [CreateAssetMenu(fileName = "CharacterCatalog", menuName = "Vaka Odasi/Character Catalog")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        [SerializeField] private List<DetectiveCharacterDefinition> characters = new List<DetectiveCharacterDefinition>();

        public IReadOnlyList<DetectiveCharacterDefinition> Characters => characters;

        public DetectiveCharacterDefinition GetById(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
            {
                return characters.Count > 0 ? characters[0] : null;
            }

            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i].CharacterId == characterId)
                {
                    return characters[i];
                }
            }

            return characters.Count > 0 ? characters[0] : null;
        }

        public void PopulateDefaultRoster()
        {
            characters = CreateDefaultRoster();
        }

        public static List<DetectiveCharacterDefinition> CreateDefaultRoster()
        {
            return new List<DetectiveCharacterDefinition>
            {
                // 6 Kadın Dedektif
                DetectiveCharacterDefinition.Create(
                    "det_f01", "Selin Kaya", "Kısa saçlı · Trençkot", DetectiveGender.Female, 34, "portrait_det_f01",
                    ColorPalette.Hex("#D9B296"), ColorPalette.Hex("#241C18"), ColorPalette.Hex("#7D6E59"), ColorPalette.Hex("#282C2E"),
                    0.97f, 0.92f, HairSilhouetteType.ShortCrop, CoatSilhouetteType.TrenchCoat, targetPreview: true),

                DetectiveCharacterDefinition.Create(
                    "det_f02", "Derya Arslan", "Kıvırcık saçlı · Blazer ceket", DetectiveGender.Female, 31, "portrait_det_f02",
                    ColorPalette.Hex("#9F7054"), ColorPalette.Hex("#1E1815"), ColorPalette.Hex("#2E4448"), ColorPalette.Hex("#D6CBB8"),
                    0.95f, 0.90f, HairSilhouetteType.CurlyMedium, CoatSilhouetteType.Blazer),

                DetectiveCharacterDefinition.Create(
                    "det_f03", "Ece Demir", "Örgülü saçlı · Saha montu", DetectiveGender.Female, 28, "portrait_det_f03",
                    ColorPalette.Hex("#CFA282"), ColorPalette.Hex("#3B281E"), ColorPalette.Hex("#475142"), ColorPalette.Hex("#2A2D2B"),
                    0.96f, 0.94f, HairSilhouetteType.Braided, CoatSilhouetteType.FieldJacket),

                DetectiveCharacterDefinition.Create(
                    "det_f04", "Nihal Yılmaz", "Gri saçlı · Yelekli takım", DetectiveGender.Female, 54, "portrait_det_f04",
                    ColorPalette.Hex("#DEC0A8"), ColorPalette.Hex("#9B9C9E"), ColorPalette.Hex("#3C3836"), ColorPalette.Hex("#CFC6B4"),
                    0.94f, 0.91f, HairSilhouetteType.SilverLayered, CoatSilhouetteType.Waistcoat),

                DetectiveCharacterDefinition.Create(
                    "det_f05", "Berrin Aksoy", "Gözlüklü · Uzun palto", DetectiveGender.Female, 41, "portrait_det_f05",
                    ColorPalette.Hex("#C59573"), ColorPalette.Hex("#221A16"), ColorPalette.Hex("#4A3433"), ColorPalette.Hex("#232528"),
                    1.01f, 0.93f, HairSilhouetteType.LongStraight, CoatSilhouetteType.LongOvercoat, glasses: true),

                DetectiveCharacterDefinition.Create(
                    "det_f06", "Zeynep Çetin", "Topuzlu · Deri ceket", DetectiveGender.Female, 36, "portrait_det_f06",
                    ColorPalette.Hex("#E2C2AA"), ColorPalette.Hex("#2E2119"), ColorPalette.Hex("#252220"), ColorPalette.Hex("#5B4C3E"),
                    0.98f, 0.92f, HairSilhouetteType.HighBun, CoatSilhouetteType.LeatherJacket),

                // 6 Erkek Dedektif
                DetectiveCharacterDefinition.Create(
                    "det_m01", "Hakan Öztürk", "Kır saçlı · Pardösü", DetectiveGender.Male, 52, "portrait_det_m01",
                    ColorPalette.Hex("#CCA284"), ColorPalette.Hex("#7B7C7E"), ColorPalette.Hex("#3E4347"), ColorPalette.Hex("#232628"),
                    1.04f, 1.05f, HairSilhouetteType.SaltPepperSwept, CoatSilhouetteType.ClassicOvercoat),

                DetectiveCharacterDefinition.Create(
                    "det_m02", "Kerem Şahin", "Sakallı · Gömlek askısı", DetectiveGender.Male, 37, "portrait_det_m02",
                    ColorPalette.Hex("#AE8060"), ColorPalette.Hex("#221B17"), ColorPalette.Hex("#CFC6B2"), ColorPalette.Hex("#3B312B"),
                    1.02f, 1.07f, HairSilhouetteType.BeardedShort, CoatSilhouetteType.SuspendersShirt, beard: true),

                DetectiveCharacterDefinition.Create(
                    "det_m03", "Emre Karaca", "Genç · Saha ceketi", DetectiveGender.Male, 27, "portrait_det_m03",
                    ColorPalette.Hex("#D8B093"), ColorPalette.Hex("#36261C"), ColorPalette.Hex("#3B4A4A"), ColorPalette.Hex("#272B2D"),
                    1.00f, 0.99f, HairSilhouetteType.YouthfulTextured, CoatSilhouetteType.FieldJacket),

                DetectiveCharacterDefinition.Create(
                    "det_m04", "Tarık Aydın", "Kel & gözlüklü · Takım elbise", DetectiveGender.Male, 46, "portrait_det_m04",
                    ColorPalette.Hex("#8E6147"), ColorPalette.Hex("#201B18"), ColorPalette.Hex("#282F36"), ColorPalette.Hex("#D8CFC0"),
                    1.03f, 1.04f, HairSilhouetteType.Bald, CoatSilhouetteType.TailoredSuit, glasses: true),

                DetectiveCharacterDefinition.Create(
                    "det_m05", "Onur Koç", "Dalgalı saçlı · Süet mont", DetectiveGender.Male, 33, "portrait_det_m05",
                    ColorPalette.Hex("#D3AA8B"), ColorPalette.Hex("#473022"), ColorPalette.Hex("#6A513C"), ColorPalette.Hex("#2A2A2A"),
                    1.01f, 1.02f, HairSilhouetteType.WavyMedium, CoatSilhouetteType.SuedeJacket),

                DetectiveCharacterDefinition.Create(
                    "det_m06", "Murat Güneş", "Bıyıklı · Yün ceket", DetectiveGender.Male, 49, "portrait_det_m06",
                    ColorPalette.Hex("#C29474"), ColorPalette.Hex("#2C2420"), ColorPalette.Hex("#47443F"), ColorPalette.Hex("#2E3B39"),
                    0.99f, 1.06f, HairSilhouetteType.MustacheCombed, CoatSilhouetteType.WoolJacket, mustache: true)
            };
        }
    }
}
