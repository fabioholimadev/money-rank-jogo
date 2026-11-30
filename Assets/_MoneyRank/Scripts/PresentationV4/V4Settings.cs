using UnityEngine;

namespace MoneyRank.V4.Presentation
{
    /// <summary>Device preferences (never gameplay rules: difficulty and battery are chosen per match).</summary>
    public static class V4Settings
    {
        public const string CofferAuto = "auto";
        public const string CofferNone = "none";

        public static bool ReducedAnimations
        {
            get => PlayerPrefs.GetInt("MoneyRank.ReducedAnimations", 0) == 1;
            set { PlayerPrefs.SetInt("MoneyRank.ReducedAnimations", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static string Nickname
        {
            get => PlayerPrefs.GetString("MoneyRank.PlayerNickname", string.Empty);
            set { PlayerPrefs.SetString("MoneyRank.PlayerNickname", (value ?? string.Empty).Trim()); PlayerPrefs.Save(); }
        }

        /// <summary><see cref="CofferAuto"/>, <see cref="CofferNone"/> or a COM port name (local table only).</summary>
        public static string CofferPort
        {
            get => PlayerPrefs.GetString("MoneyRank.CofferPort", CofferAuto);
            set { PlayerPrefs.SetString("MoneyRank.CofferPort", value); PlayerPrefs.Save(); }
        }
    }
}
