// ============================================================================
// BlueSkyConfigValues.cs — Pure-C# Modifiable Gameplay Config & Wire Codec
// ============================================================================
// Kept free of Unity/MelonLoader dependencies so `Tests/BlueSkySaveCleaner.Tests`
// can verify clamping, price math, and multiplayer Steam Lobby serialization.
// ============================================================================

using System;
using System.Globalization;

namespace BlueSkyMod
{
    public struct BlueSkyConfigValues : IEquatable<BlueSkyConfigValues>
    {
        public const string WireVersion = "v2";

        // Default values matching vanilla Blue Sky Mod balance.
        public const float DefaultBlueSkyBasePrice          = 450f;
        public const float DefaultBlueSkyPriceMultiplier    = 1.0f;
        public const float DefaultBlueSkyMixBasePrice       = 340f;
        public const float DefaultPureEphedrinePrice        = 150f;
        public const float DefaultPurityValueBonus          = 0.35f;
        public const int   DefaultPureEphedrineStackLimit   = 50;
        public const int   DefaultLabOvenYield              = 10;
        public const int   DefaultCookTimeMinutes           = 300;
        public const float DefaultBlueSkyAddictiveness      = 1.0f;
        public const float DefaultPlayerSpeedMultiplier     = 1.35f;
        public const float DefaultPlayerFovBoost            = 10.0f;
        public const float DefaultPlayerCameraShake         = 0.28f;
        public const float DefaultPlayerVisualIntensity     = 1.0f;
        public const float DefaultNpcSpeedMultiplier        = 1.85f;
        public const float NpcMaxSpeedCap                   = 3.0f;

        // Allowed min/max ranges (also used for MelonPreferences ValueRange sliders).
        public const float MinBasePrice = 50f,       MaxBasePrice = 5000f;
        public const float MinPriceMult = 0.1f,      MaxPriceMult = 10.0f;
        public const float MinEphedrinePrice = 10f,  MaxEphedrinePrice = 2000f;
        public const float MinPurityBonus = 0.0f,    MaxPurityBonus = 5.0f;
        public const int   MinStackLimit = 1,        MaxStackLimit = 200;
        public const int   MinLabOvenYield = 1,      MaxLabOvenYield = 20; // one output slot holds a single 20-stack; more locks the oven
        public const int   MinCookTimeMins = 10,     MaxCookTimeMins = 1440;
        public const float MinAddictiveness = 0.0f,  MaxAddictiveness = 1.0f;
        public const float MinPlayerSpeed = 1.0f,    MaxPlayerSpeed = 3.0f;
        public const float MinFovBoost = 0.0f,       MaxFovBoost = 35.0f;
        public const float MinCameraShake = 0.0f,    MaxCameraShake = 1.0f;
        public const float MinVisualIntensity = 0f,  MaxVisualIntensity = 2.0f;
        public const float MinNpcSpeed = 1.0f,       MaxNpcSpeed = 3.0f;

        public const float MaxAskingPrice = 999f; // the game's own cap in ProductManager.SetPrice

        public float BlueSkyBasePrice;
        public float BlueSkyPriceMultiplier;
        public float BlueSkyMixBasePrice;
        public float PureEphedrinePrice;
        public float PurityValueBonus;
        public int   PureEphedrineStackLimit;
        public int   LabOvenYield;
        public int   CookTimeMinutes;
        public float BlueSkyAddictiveness;
        public float PlayerSpeedMultiplier;
        public float PlayerFovBoost;
        public float PlayerCameraShake;
        public float PlayerVisualIntensity;
        public float NpcSpeedMultiplier;
        public bool  InstantUnlock; // build variant, not a preference

        public static BlueSkyConfigValues Defaults => new BlueSkyConfigValues
        {
            BlueSkyBasePrice        = DefaultBlueSkyBasePrice,
            BlueSkyPriceMultiplier  = DefaultBlueSkyPriceMultiplier,
            BlueSkyMixBasePrice     = DefaultBlueSkyMixBasePrice,
            PureEphedrinePrice      = DefaultPureEphedrinePrice,
            PurityValueBonus        = DefaultPurityValueBonus,
            PureEphedrineStackLimit = DefaultPureEphedrineStackLimit,
            LabOvenYield            = DefaultLabOvenYield,
            CookTimeMinutes         = DefaultCookTimeMinutes,
            BlueSkyAddictiveness    = DefaultBlueSkyAddictiveness,
            PlayerSpeedMultiplier   = DefaultPlayerSpeedMultiplier,
            PlayerFovBoost          = DefaultPlayerFovBoost,
            PlayerCameraShake       = DefaultPlayerCameraShake,
            PlayerVisualIntensity   = DefaultPlayerVisualIntensity,
            NpcSpeedMultiplier      = DefaultNpcSpeedMultiplier
        };

        public float EffectiveBlueSkyPrice => MathF.Max(1f, MathF.Round(BlueSkyBasePrice * BlueSkyPriceMultiplier));
        public float EffectiveMixBasePrice => MathF.Max(1f, MathF.Round(BlueSkyMixBasePrice * BlueSkyPriceMultiplier));

        // True when an asking price still sits at the old market value (not set by hand) and has to move to the new one.
        public static bool FollowsMarket(float asking, float oldMarket, float newMarket, out float newAsking)
        {
            newAsking = MathF.Min(newMarket, MaxAskingPrice);
            bool untouched = MathF.Abs(asking - oldMarket) < 0.5f ||
                             MathF.Abs(asking - MathF.Min(oldMarket, MaxAskingPrice)) < 0.5f;
            return untouched && MathF.Abs(asking - newAsking) >= 0.5f;
        }

        public BlueSkyConfigValues Clamped()
        {
            return new BlueSkyConfigValues
            {
                BlueSkyBasePrice        = ClampF(BlueSkyBasePrice,        MinBasePrice,       MaxBasePrice,       DefaultBlueSkyBasePrice),
                BlueSkyPriceMultiplier  = ClampF(BlueSkyPriceMultiplier,  MinPriceMult,       MaxPriceMult,       DefaultBlueSkyPriceMultiplier),
                BlueSkyMixBasePrice     = ClampF(BlueSkyMixBasePrice,     MinBasePrice,       MaxBasePrice,       DefaultBlueSkyMixBasePrice),
                PureEphedrinePrice      = ClampF(PureEphedrinePrice,      MinEphedrinePrice,  MaxEphedrinePrice,  DefaultPureEphedrinePrice),
                PurityValueBonus        = ClampF(PurityValueBonus,        MinPurityBonus,     MaxPurityBonus,     DefaultPurityValueBonus),
                PureEphedrineStackLimit = ClampI(PureEphedrineStackLimit, MinStackLimit,      MaxStackLimit),
                LabOvenYield            = ClampI(LabOvenYield,            MinLabOvenYield,    MaxLabOvenYield),
                CookTimeMinutes         = ClampI(CookTimeMinutes,         MinCookTimeMins,    MaxCookTimeMins),
                BlueSkyAddictiveness    = ClampF(BlueSkyAddictiveness,    MinAddictiveness,   MaxAddictiveness,   DefaultBlueSkyAddictiveness),
                PlayerSpeedMultiplier   = ClampF(PlayerSpeedMultiplier,   MinPlayerSpeed,     MaxPlayerSpeed,     DefaultPlayerSpeedMultiplier),
                PlayerFovBoost          = ClampF(PlayerFovBoost,          MinFovBoost,        MaxFovBoost,        DefaultPlayerFovBoost),
                PlayerCameraShake       = ClampF(PlayerCameraShake,       MinCameraShake,     MaxCameraShake,     DefaultPlayerCameraShake),
                PlayerVisualIntensity   = ClampF(PlayerVisualIntensity,   MinVisualIntensity, MaxVisualIntensity, DefaultPlayerVisualIntensity),
                NpcSpeedMultiplier      = ClampF(NpcSpeedMultiplier,      MinNpcSpeed,        MaxNpcSpeed,        DefaultNpcSpeedMultiplier),
                InstantUnlock           = InstantUnlock
            };
        }

        public string Serialize()
        {
            var c = Clamped();
            var inv = CultureInfo.InvariantCulture;
            return string.Join("|",
                WireVersion,
                c.BlueSkyBasePrice.ToString("G9", inv),
                c.BlueSkyPriceMultiplier.ToString("G9", inv),
                c.BlueSkyMixBasePrice.ToString("G9", inv),
                c.PureEphedrinePrice.ToString("G9", inv),
                c.PurityValueBonus.ToString("G9", inv),
                c.PureEphedrineStackLimit.ToString(inv),
                c.LabOvenYield.ToString(inv),
                c.CookTimeMinutes.ToString(inv),
                c.BlueSkyAddictiveness.ToString("G9", inv),
                c.PlayerSpeedMultiplier.ToString("G9", inv),
                c.PlayerFovBoost.ToString("G9", inv),
                c.PlayerCameraShake.ToString("G9", inv),
                c.PlayerVisualIntensity.ToString("G9", inv),
                c.NpcSpeedMultiplier.ToString("G9", inv),
                c.InstantUnlock ? "1" : "0");
        }

        public static bool TryParse(string payload, out BlueSkyConfigValues values)
        {
            values = Defaults;
            if (string.IsNullOrWhiteSpace(payload)) return false;

            string[] parts = payload.Split('|');
            if (parts.Length != 16 || !string.Equals(parts[0], WireVersion, StringComparison.Ordinal))
                return false;

            var inv = CultureInfo.InvariantCulture;
            if (!TryParseFiniteFloat(parts[1], inv, out float basePrice))       return false;
            if (!TryParseFiniteFloat(parts[2], inv, out float priceMult))       return false;
            if (!TryParseFiniteFloat(parts[3], inv, out float mixBasePrice))    return false;
            if (!TryParseFiniteFloat(parts[4], inv, out float ephedrinePrice))  return false;
            if (!TryParseFiniteFloat(parts[5], inv, out float purityBonus))     return false;
            if (!int.TryParse(parts[6], NumberStyles.Integer, inv, out int stackLimit))    return false;
            if (!int.TryParse(parts[7], NumberStyles.Integer, inv, out int ovenYield))     return false;
            if (!int.TryParse(parts[8], NumberStyles.Integer, inv, out int cookMins))      return false;
            if (!TryParseFiniteFloat(parts[9],  inv, out float addictiveness))  return false;
            if (!TryParseFiniteFloat(parts[10], inv, out float playerSpeed))    return false;
            if (!TryParseFiniteFloat(parts[11], inv, out float fovBoost))       return false;
            if (!TryParseFiniteFloat(parts[12], inv, out float cameraShake))    return false;
            if (!TryParseFiniteFloat(parts[13], inv, out float visualInt))      return false;
            if (!TryParseFiniteFloat(parts[14], inv, out float npcSpeed))       return false;
            if (parts[15] != "0" && parts[15] != "1")                         return false;

            values = new BlueSkyConfigValues
            {
                BlueSkyBasePrice        = basePrice,
                BlueSkyPriceMultiplier  = priceMult,
                BlueSkyMixBasePrice     = mixBasePrice,
                PureEphedrinePrice      = ephedrinePrice,
                PurityValueBonus        = purityBonus,
                PureEphedrineStackLimit = stackLimit,
                LabOvenYield            = ovenYield,
                CookTimeMinutes         = cookMins,
                BlueSkyAddictiveness    = addictiveness,
                PlayerSpeedMultiplier   = playerSpeed,
                PlayerFovBoost          = fovBoost,
                PlayerCameraShake       = cameraShake,
                PlayerVisualIntensity   = visualInt,
                NpcSpeedMultiplier      = npcSpeed,
                InstantUnlock           = parts[15] == "1"
            }.Clamped();

            return true;
        }

        public bool Equals(BlueSkyConfigValues other)
        {
            return BlueSkyBasePrice.Equals(other.BlueSkyBasePrice)
                && BlueSkyPriceMultiplier.Equals(other.BlueSkyPriceMultiplier)
                && BlueSkyMixBasePrice.Equals(other.BlueSkyMixBasePrice)
                && PureEphedrinePrice.Equals(other.PureEphedrinePrice)
                && PurityValueBonus.Equals(other.PurityValueBonus)
                && PureEphedrineStackLimit == other.PureEphedrineStackLimit
                && LabOvenYield == other.LabOvenYield
                && CookTimeMinutes == other.CookTimeMinutes
                && BlueSkyAddictiveness.Equals(other.BlueSkyAddictiveness)
                && PlayerSpeedMultiplier.Equals(other.PlayerSpeedMultiplier)
                && PlayerFovBoost.Equals(other.PlayerFovBoost)
                && PlayerCameraShake.Equals(other.PlayerCameraShake)
                && PlayerVisualIntensity.Equals(other.PlayerVisualIntensity)
                && NpcSpeedMultiplier.Equals(other.NpcSpeedMultiplier)
                && InstantUnlock == other.InstantUnlock;
        }

        public override bool Equals(object obj) => obj is BlueSkyConfigValues other && Equals(other);

        public override int GetHashCode()
        {
            var hc = new HashCode();
            hc.Add(BlueSkyBasePrice);
            hc.Add(BlueSkyPriceMultiplier);
            hc.Add(BlueSkyMixBasePrice);
            hc.Add(PureEphedrinePrice);
            hc.Add(PurityValueBonus);
            hc.Add(PureEphedrineStackLimit);
            hc.Add(LabOvenYield);
            hc.Add(CookTimeMinutes);
            hc.Add(BlueSkyAddictiveness);
            hc.Add(PlayerSpeedMultiplier);
            hc.Add(PlayerFovBoost);
            hc.Add(PlayerCameraShake);
            hc.Add(PlayerVisualIntensity);
            hc.Add(NpcSpeedMultiplier);
            hc.Add(InstantUnlock);
            return hc.ToHashCode();
        }

        public static bool operator ==(BlueSkyConfigValues a, BlueSkyConfigValues b) => a.Equals(b);
        public static bool operator !=(BlueSkyConfigValues a, BlueSkyConfigValues b) => !a.Equals(b);

        private static bool TryParseFiniteFloat(string s, CultureInfo inv, out float value)
        {
            return float.TryParse(s, NumberStyles.Float, inv, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float ClampF(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static int ClampI(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
