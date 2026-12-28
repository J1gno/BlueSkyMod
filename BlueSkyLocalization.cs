// ============================================================================
// BlueSkyLocalization.cs — Multi-Language Display Strings (Schedule I 0.4.8+)
// ============================================================================
// Pure-C# (Unity/IL2CPP-free) localization table covering all 8 official
// Schedule I 0.4.8 languages so it can be unit-tested standalone under .NET 8:
//   en, es, fr, de, it, pt-BR, ja, zh-Hans
//
// Internal IDs (`BlueSkyIds`) are NEVER localized, so saves and multiplayer
// remain 100% compatible even when host and clients play in different languages.
// ============================================================================

using System;

namespace BlueSkyMod
{
    internal sealed class BlueSkyStrings
    {
        public string Code { get; }
        public string PristinePseudoName { get; }
        public string PristinePseudoDescription { get; }
        public string LiquidBlueName { get; }
        public string BlueSkyName { get; }
        public string BlueSkyEffectName { get; }
        public string BlueSkyEffectDescription { get; }
        public string LabRecipeTitle { get; }
        public string UninstallPopupTitle { get; }
        public string UninstallPopupBodyTemplate { get; }
        public string UninstallSkippedBodyTemplate { get; }
        public string MissingModTemplate { get; }

        public BlueSkyStrings(
            string code,
            string pristinePseudoName,
            string pristinePseudoDescription,
            string liquidBlueName,
            string blueSkyName,
            string blueSkyEffectName,
            string blueSkyEffectDescription,
            string labRecipeTitle,
            string uninstallPopupTitle,
            string uninstallPopupBodyTemplate,
            string uninstallSkippedBodyTemplate,
            string missingModTemplate)
        {
            Code                       = code;
            PristinePseudoName         = pristinePseudoName;
            PristinePseudoDescription  = pristinePseudoDescription;
            LiquidBlueName             = liquidBlueName;
            BlueSkyName                = blueSkyName;
            BlueSkyEffectName          = blueSkyEffectName;
            BlueSkyEffectDescription   = blueSkyEffectDescription;
            LabRecipeTitle             = labRecipeTitle;
            UninstallPopupTitle        = uninstallPopupTitle;
            UninstallPopupBodyTemplate = uninstallPopupBodyTemplate;
            UninstallSkippedBodyTemplate = uninstallSkippedBodyTemplate;
            MissingModTemplate         = missingModTemplate;
        }
    }

    internal static class BlueSkyLocalization
    {
        public static readonly BlueSkyStrings English = new BlueSkyStrings(
            code: "en",
            pristinePseudoName: "Pure Ephedrine",
            pristinePseudoDescription: "Heavenly quality precursor. Yields Blue Sky Meth.",
            liquidBlueName: "Liquid Meth (Blue)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "99.1% Pure",
            blueSkyEffectDescription: "Walter's signature 99.1% chemically pure formula. Triggers an intense euphoric rush, hyper-focus, blazing speed, and glowing blue eyes.",
            labRecipeTitle: "Blue Meth",
            uninstallPopupTitle: "Blue Sky Mod Cleaned",
            uninstallPopupBodyTemplate: "Save cleaned & backed up!\nClose game & remove {0}.\nBackup: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} save file(s) could not be cleaned!\nKeep the mod and check MelonLoader\\Latest.log.\nBackup: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} needs Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings Spanish = new BlueSkyStrings(
            code: "es",
            pristinePseudoName: "Efedrina pura",
            pristinePseudoDescription: "Precursor de calidad celestial. Produce metanfetamina Blue Sky.",
            liquidBlueName: "Metanfetamina líquida (Azul)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "99,1 % pura",
            blueSkyEffectDescription: "La fórmula química característica de Walter con 99,1 % de pureza. Provoca una euforia intensa, hiperconcentración, velocidad vertiginosa y ojos azul brillante.",
            labRecipeTitle: "Meta azul",
            uninstallPopupTitle: "Blue Sky Mod limpiado",
            uninstallPopupBodyTemplate: "¡Partida limpiada y respaldada!\nCierra el juego y elimina {0}.\nCopia: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "¡{0} archivo(s) no se pudieron limpiar!\nConserva el mod y revisa MelonLoader\\Latest.log.\nCopia: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} necesita Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings French = new BlueSkyStrings(
            code: "fr",
            pristinePseudoName: "Éphédrine pure",
            pristinePseudoDescription: "Précurseur de qualité céleste. Permet de cuisiner la meth Blue Sky.",
            liquidBlueName: "Meth liquide (Bleue)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "Pure à 99,1 %",
            blueSkyEffectDescription: "La formule chimique emblématique de Walter pure à 99,1 %. Déclenche une euphorie intense, une hyper-concentration, une vitesse fulgurante et des yeux bleu lumineux.",
            labRecipeTitle: "Meth bleue",
            uninstallPopupTitle: "Blue Sky Mod nettoyé",
            uninstallPopupBodyTemplate: "Sauvegarde nettoyée et sauvegardée !\nFermez le jeu et supprimez {0}.\nSauvegarde : UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} fichier(s) n'ont pas pu être nettoyés !\nGardez le mod et consultez MelonLoader\\Latest.log.\nSauvegarde : UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} a besoin de Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings German = new BlueSkyStrings(
            code: "de",
            pristinePseudoName: "Reines Ephedrin",
            pristinePseudoDescription: "Himmlischer Vorläuferstoff. Ergibt Blue Sky Meth.",
            liquidBlueName: "Flüssiges Meth (Blau)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "99,1 % rein",
            blueSkyEffectDescription: "Walters legendäre, zu 99,1 % chemisch reine Formel. Löst einen intensiven Rausch, Hyperfokus, rasende Geschwindigkeit und leuchtend blaue Augen aus.",
            labRecipeTitle: "Blaues Meth",
            uninstallPopupTitle: "Blue Sky Mod bereinigt",
            uninstallPopupBodyTemplate: "Spielstand bereinigt & gesichert!\nSpiel schließen und {0} entfernen.\nBackup: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} Datei(en) konnten nicht bereinigt werden!\nMod behalten und MelonLoader\\Latest.log prüfen.\nBackup: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} braucht Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings Italian = new BlueSkyStrings(
            code: "it",
            pristinePseudoName: "Efedrina pura",
            pristinePseudoDescription: "Precursore di qualità celestiale. Produce metanfetamina Blue Sky.",
            liquidBlueName: "Metanfetamina liquida (Blu)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "Pura al 99,1%",
            blueSkyEffectDescription: "L'iconica formula chimica di Walter pura al 99,1%. Scatena un'intensa euforia, iper-concentrazione, velocità fulminea e occhi blu luminescenti.",
            labRecipeTitle: "Meta blu",
            uninstallPopupTitle: "Blue Sky Mod rimosso",
            uninstallPopupBodyTemplate: "Salvataggio pulito e salvato!\nChiudi il gioco ed elimina {0}.\nBackup: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "Impossibile pulire {0} file!\nTieni la mod e controlla MelonLoader\\Latest.log.\nBackup: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} ha bisogno di Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings PortugueseBrazil = new BlueSkyStrings(
            code: "pt-BR",
            pristinePseudoName: "Efedrina pura",
            pristinePseudoDescription: "Precursor de qualidade celestial. Produz metanfetamina Blue Sky.",
            liquidBlueName: "Metanfetamina líquida (Azul)",
            blueSkyName: "Blue Sky",
            blueSkyEffectName: "99,1% pura",
            blueSkyEffectDescription: "A fórmula química icônica de Walter com 99,1% de pureza. Causa euforia intensa, hiperfoco, velocidade extrema e olhos azul-brilhantes.",
            labRecipeTitle: "Meta azul",
            uninstallPopupTitle: "Blue Sky Mod limpo",
            uninstallPopupBodyTemplate: "Save limpo e com backup!\nFeche o jogo e remova {0}.\nBackup: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} arquivo(s) não puderam ser limpos!\nMantenha o mod e veja MelonLoader\\Latest.log.\nBackup: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} precisa do Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings Japanese = new BlueSkyStrings(
            code: "ja",
            pristinePseudoName: "純粋エフェドリン",
            pristinePseudoDescription: "最高品質の原料。ブルースカイ・メスを生成します。",
            liquidBlueName: "液体メス（ブルー）",
            blueSkyName: "ブルースカイ",
            blueSkyEffectName: "純度99.1%",
            blueSkyEffectDescription: "ウォルター自慢の純度99.1%の化学純粋処方。強烈な多幸感、超集中、圧倒的なスピード、そして青く光る瞳をもたらします。",
            labRecipeTitle: "ブルーメス",
            uninstallPopupTitle: "Blue Sky Mod 削除完了",
            uninstallPopupBodyTemplate: "セーブのクリーンアップとバックアップが完了しました！\nゲームを閉じて {0} を削除してください。\nバックアップ: UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} 個のファイルを処理できませんでした！\nModを残して MelonLoader\\Latest.log を確認してください。\nバックアップ: UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} には Blue Sky Mod v{1} が必要です");

        public static readonly BlueSkyStrings ChineseSimplified = new BlueSkyStrings(
            code: "zh-Hans",
            pristinePseudoName: "纯麻黄碱",
            pristinePseudoDescription: "极品前体原料，可制得蓝天冰毒。",
            liquidBlueName: "液态冰毒（蓝色）",
            blueSkyName: "蓝天",
            blueSkyEffectName: "99.1%纯度",
            blueSkyEffectDescription: "沃尔特标志性的99.1%高纯度配方。触发强烈亢奋、高度专注、极速移动与发光的蓝眼。",
            labRecipeTitle: "蓝冰",
            uninstallPopupTitle: "Blue Sky Mod 已清理",
            uninstallPopupBodyTemplate: "存档已清理并备份！\n请关闭游戏并删除 {0}。\n备份位置：UserData\\BlueSkyMod_Backups",
            uninstallSkippedBodyTemplate: "{0} 个存档文件无法清理！\n请保留模组并查看 MelonLoader\\Latest.log。\n备份位置：UserData\\BlueSkyMod_Backups",
            missingModTemplate: "{0} 需要 Blue Sky Mod v{1}");

        public static readonly BlueSkyStrings[] AllLanguages =
        {
            English,
            Spanish,
            French,
            German,
            Italian,
            PortugueseBrazil,
            Japanese,
            ChineseSimplified
        };

        // Resolves a Unity LocaleIdentifier.Code or LocaleName (e.g. "es", "pt-BR", "zh-Hans", "Français")
        // to the matching translation table, falling back cleanly to English.
        public static BlueSkyStrings Resolve(string localeCodeOrName)
        {
            if (string.IsNullOrWhiteSpace(localeCodeOrName))
                return English;

            string norm = localeCodeOrName.Trim().Replace('_', '-');

            if (StartsWithLang(norm, "en") || norm.IndexOf("english", StringComparison.OrdinalIgnoreCase) >= 0)
                return English;
            if (StartsWithLang(norm, "es") || norm.IndexOf("español", StringComparison.OrdinalIgnoreCase) >= 0 || norm.IndexOf("spanish", StringComparison.OrdinalIgnoreCase) >= 0)
                return Spanish;
            if (StartsWithLang(norm, "fr") || norm.IndexOf("français", StringComparison.OrdinalIgnoreCase) >= 0 || norm.IndexOf("french", StringComparison.OrdinalIgnoreCase) >= 0)
                return French;
            if (StartsWithLang(norm, "de") || norm.IndexOf("deutsch", StringComparison.OrdinalIgnoreCase) >= 0 || norm.IndexOf("german", StringComparison.OrdinalIgnoreCase) >= 0)
                return German;
            if (StartsWithLang(norm, "it") || norm.IndexOf("italiano", StringComparison.OrdinalIgnoreCase) >= 0 || norm.IndexOf("italian", StringComparison.OrdinalIgnoreCase) >= 0)
                return Italian;
            if (StartsWithLang(norm, "pt") || norm.IndexOf("português", StringComparison.OrdinalIgnoreCase) >= 0 || norm.IndexOf("portuguese", StringComparison.OrdinalIgnoreCase) >= 0)
                return PortugueseBrazil;
            if (StartsWithLang(norm, "ja") || norm.IndexOf("日本語", StringComparison.Ordinal) >= 0 || norm.IndexOf("japanese", StringComparison.OrdinalIgnoreCase) >= 0)
                return Japanese;
            if (StartsWithLang(norm, "zh") || norm.IndexOf("中文", StringComparison.Ordinal) >= 0 || norm.IndexOf("chinese", StringComparison.OrdinalIgnoreCase) >= 0)
                return ChineseSimplified;

            return English;
        }

        private static bool StartsWithLang(string normalized, string twoLetter)
        {
            if (normalized.Length < twoLetter.Length) return false;
            if (!normalized.StartsWith(twoLetter, StringComparison.OrdinalIgnoreCase)) return false;
            return normalized.Length == twoLetter.Length || normalized[twoLetter.Length] == '-';
        }
    }
}
