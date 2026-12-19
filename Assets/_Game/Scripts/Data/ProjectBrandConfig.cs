using UnityEngine;

namespace VakaOdasi.Data
{
    [CreateAssetMenu(fileName = "BrandConfig", menuName = "Vaka Odasi/Brand Config")]
    public sealed class ProjectBrandConfig : ScriptableObject
    {
        public const string DefaultWorkingTitle = "Vaka Odası";
        public const string DefaultSubtitle = "Gece Vardiyası Soruşturma Bürosu";

        [SerializeField] private string gameTitle = DefaultWorkingTitle;
        [SerializeField] private string subtitle = DefaultSubtitle;
        [SerializeField] private string androidPackageId = "com.vakaodasi.prototype";
        [SerializeField] private string stageLabel = "Aşama 2 — Karakterler ve Ortak Not Modeli";

        public string GameTitle => string.IsNullOrWhiteSpace(gameTitle) ? DefaultWorkingTitle : gameTitle.Trim();
        public string Subtitle => string.IsNullOrWhiteSpace(subtitle) ? DefaultSubtitle : subtitle.Trim();
        public string AndroidPackageId => string.IsNullOrWhiteSpace(androidPackageId) ? "com.vakaodasi.prototype" : androidPackageId.Trim();
        public string StageLabel => string.IsNullOrWhiteSpace(stageLabel) ? "Aşama 2 — Karakterler ve Ortak Not Modeli" : stageLabel.Trim();

        public void SetGameTitle(string newTitle)
        {
            if (!string.IsNullOrWhiteSpace(newTitle))
            {
                gameTitle = newTitle.Trim();
            }
        }
    }
}
