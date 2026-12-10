namespace Game50033
{
    using UnityEngine;

    internal static class GameplaySettings
    {
        private const string SkipIntroKey = "Crescendo.Gameplay.SkipIntro";
        private const string SkipTutorialKey = "Crescendo.Gameplay.SkipTutorialPrompt";

        internal static bool SkipIntro
        {
            get => PlayerPrefs.GetInt(SkipIntroKey, 0) != 0;
            set => Save(SkipIntroKey, value);
        }

        internal static bool SkipTutorialPrompt
        {
            get => PlayerPrefs.GetInt(SkipTutorialKey, 0) != 0;
            set => Save(SkipTutorialKey, value);
        }

        private static void Save(string key, bool enabled)
        {
            PlayerPrefs.SetInt(key, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
