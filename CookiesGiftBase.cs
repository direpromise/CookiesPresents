using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using CookiesShared;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace CookiesGift
{
    [BepInPlugin(Guid, "CookiesPresents", modVersion)]
    [BepInDependency(ModMenu.Id, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(VariantHotbar.RuntimeIconsId, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class CookiesGiftBase : BaseUnityPlugin
    {
        private const string Guid = "ChocolateCookies.CookiesPresents";
        internal const string modVersion = "1.6.8";
        internal static readonly List<GiftBoxConfig> Wraps = new List<GiftBoxConfig>();
        private const string All = "All wraps";
        private static readonly Dictionary<string, List<GiftBoxConfig>> Presets =
            new Dictionary<string, List<GiftBoxConfig>>(StringComparer.Ordinal);
        internal static ConfigEntry<string> Preset;
        internal static List<GiftBoxConfig> CurrentWraps =>
            Presets.TryGetValue(Preset.Value, out var options) ? options : Wraps;

        private static readonly Harmony harmony = new Harmony(Guid);

        internal static ConfigEntry<bool> ShowNames, ShowPrice, NoirEnabled, HostBonus, RichContents;
        internal static ConfigEntry<int> Multiplier, MinimumLoot;
        internal static ConfigEntry<float> Glitter;

        // Cosmetics still work on vanilla hosts and weekly challenge moons.
        internal static bool NormalHost
        {
            get
            {
                var round = StartOfRound.Instance;
                return round && round.IsServer && !round.isChallengeFile;
            }
        }

        private void Awake()
        {
            // Unity raises Application.quitting before the game's final ship save.
            // Keep the variant hooks and their cached identities alive through Disconnect.
            var quit = AccessTools.Method(typeof(GameNetworkManager), "OnApplicationQuit");
            if (quit != null)
                harmony.Patch(quit, postfix: new HarmonyMethod(typeof(CookiesGiftBase), nameof(Shutdown)));
            var icons = Config.Bind("Wrapping", "Variant hotbar icons", true,
                "Show each gift design in the hotbar. Turn off to use the base game or RuntimeIcons sprite.");
            var stable = Config.Bind("Wrapping", "Stable on vanilla hosts", false,
                "Use matching designs for gifts of the same value across moves and reloads. Friends must use the same setting. Only applies if the host lacks this mod.");
            ShowNames = Config.Bind("Wrapping", "Show gift names", true,
                "Show the wrapping name on the scanner. The displayed scrap value stays at face value.");
            NoirEnabled = Config.Bind("Wrapping", "Noir vision", true,
                "See the world in black and white while holding the Noir Box. Crimson Noir stays in color.");
            ShowPrice = Config.Bind("Wrapping", "Show unopened price", false,
                "Hosting only. Add the unopened gold sale value before the Company rate to the scanner name.");
            Glitter = Config.Bind("Wrapping", "Glitter intensity", 1f, new ConfigDescription(
                "Size of the golden glints. Set to zero to disable glitter.", new AcceptableValueRange<float>(0f, 2f)));
            HostBonus = Config.Bind("Host sales", "Golden gift bonus", true,
                "Enable golden sales and rewards while hosting a regular save. Weekly challenges stay cosmetic. Turn off for purely cosmetic gifts.");
            Multiplier = Config.Bind("Host sales", "Sale multiplier", 5, new ConfigDescription(
                "Unopened price and minimum reward relative to face value. 5 pays 400% extra before the Company rate.",
                new AcceptableValueRange<int>(1, 20)));
            RichContents = Config.Bind("Host sales", "Rich contents", true,
                "With Golden gift bonus enabled, opening a golden gift yields a gold bar or cash register.");
            MinimumLoot = Config.Bind("Host sales", "Minimum loot value", 150, new ConfigDescription(
                "Minimum value of the item inside a golden gift, before the Company buying rate. The unopened price also applies as a minimum.",
                new AcceptableValueRange<int>(1, 1000)));
            string folder = Path.GetDirectoryName(Info.Location);
            string bundleName = Config.Bind("General", "AssetBundleName", "giftbundle",
                "Gift texture bundle next to the plugin.").Value;
            string jsonName = Config.Bind("General", "JsonFileName", "giftboxes.json",
                "List of gift names and textures next to the plugin.").Value;

            AssetBundle bundle = null;
            try
            {
                var entries = JsonConvert.DeserializeObject<List<GiftBoxConfig>>(
                    File.ReadAllText(Path.Combine(folder, jsonName)));
                if (entries == null || entries.Count == 0)
                    throw new InvalidDataException("Empty gift list.");

                bundle = AssetBundle.LoadFromFile(Path.Combine(folder, bundleName));
                if (!bundle)
                    throw new InvalidDataException("Cannot load " + bundleName);

                foreach (var entry in entries)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.name) &&
                        !string.IsNullOrWhiteSpace(entry.texture))
                    {
                        entry.Map = bundle.LoadAsset<Texture2D>("assets/modeltextures/" + entry.texture.ToLowerInvariant());
                        if (entry.Map)
                        {
                            Wraps.Add(entry);
                            continue;
                        }
                    }
                    Logger.LogWarning("Skipping invalid wrap or missing texture: " + entry?.texture);
                }
                if (Wraps.Count == 0)
                    throw new InvalidDataException("No usable gift textures.");

                RegisterStockIcons(Path.Combine(folder, bundleName));
                RegisterPresets();
                ModMenu.Register(Logger, "Choose ordinary gift designs. Golden gifts stay at 1% in every preset.",
                    Preset, icons, stable, ShowNames, ShowPrice, NoirEnabled, Glitter, HostBonus, Multiplier, RichContents, MinimumLoot);
                GoldenWrap.LoadFoil();
                VariantMemory.Install(harmony, Guid, Logger, stable, item => item is GiftBoxItem, item =>
                {
                    if (item.TryGetComponent<GiftAppearance>(out var appearance)) appearance.UpdateWrap();
                });
                harmony.PatchAll(typeof(GiftPatch));
                VariantHotbar.Install(harmony, Logger, icons, item =>
                    item is GiftBoxItem && item.TryGetComponent<GiftAppearance>(out var appearance)
                        ? appearance.IconMap : null);
                try
                {
                    NoirVision.Install(harmony);
                }
                catch (Exception ex)
                {
                    Logger.LogWarning("Noir vision unavailable. Gift wraps remain active. " + ex.Message);
                }
                try
                {
                    harmony.PatchAll(typeof(GoldenLoot));
                }
                catch (Exception ex)
                {
                    Logger.LogWarning("Golden loot unavailable. Gifts keep their original contents. " + ex);
                }
                Logger.LogInfo($"Loaded {Wraps.Count} wraps plus 1% golden gifts.");
                try
                {
                    harmony.PatchAll(typeof(GoldenSale));
                    GoldenSale.Active = true;
                }
                catch (Exception ex)
                {
                    Logger.LogWarning("Unopened sale bonus unavailable. Cosmetics remain active. " + ex);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("Unable to initialize gift wraps. Leaving vanilla gifts unchanged. " + ex);
            }
            finally
            {
                if (bundle)
                    bundle.Unload(false);
            }
        }

        private static void RegisterStockIcons(string path)
        {
            const string stock = "EAEB8374D17AD73AAA7D52D00663FC15672808E6C7B47BFA542A959AB8D87B4D";
            try
            {
                using (var stream = File.OpenRead(path))
                    if (VariantHotbar.Fingerprint(stream) != stock) return;
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }

            // Index zero in hotbar.png is reserved for gold.
            string[] maps = { "", "Gift11", "Gift4", "Gift2", "Gift5", "Gift13", "Gift9", "Gift1",
                "Gift16", "Gift12", "Gift7", "Gift10", "Gift3", "Gift15", "Gift8", "Gift14", "Gift6" };
            foreach (var wrap in Wraps)
                VariantHotbar.Register(wrap.Map, "GiftBox", Array.IndexOf(maps, wrap.Map.name));
        }

        private void RegisterPresets()
        {
            // Keep bundle order within a theme so identical packs roll the same wrap.
            var labels = new List<string> { All };
            Presets.Add(All, Wraps);
            void Theme(string label, params string[] textures)
            {
                var matches = Wraps.FindAll(w => Array.Exists(textures,
                    path => string.Equals(path, w.texture, StringComparison.OrdinalIgnoreCase)));
                if (matches.Count == 0) return;
                labels.Add(label);
                Presets.Add(label, matches);
            }
            Theme("Midnight", "Gift4.png", "Gift10.png", "Gift11.png", "Gift12.png");
            Theme("Festive", "Gift1.png", "Gift4.png", "Gift6.png", "Gift16.png");
            Theme("Bright", "Gift2.png", "Gift5.png", "Gift9.png", "Gift14.png");
            foreach (var wrap in Wraps)
            {
                string label = "Only " + wrap.name;
                if (Presets.ContainsKey(label)) continue;
                labels.Add(label);
                Presets.Add(label, new List<GiftBoxConfig> { wrap });
            }
            Preset = Config.Bind("Wrapping", "Gift preset", All, new ConfigDescription(
                "All wraps uses the original mix. Select a theme or a single design. Match this choice with friends.",
                new AcceptableValueList<string>(labels.ToArray())));
        }

        private static void Shutdown()
        {
            harmony.UnpatchSelf();
            VariantHotbar.Uninstall();
            VariantMemory.Uninstall();
            GoldenSale.Active = false;
            GoldenWrap.Release();
            Presets.Clear();
            Wraps.Clear();
        }
    }

    internal sealed class GiftBoxConfig
    {
        public string name { get; set; }
        public string texture { get; set; }
        [JsonIgnore] internal Texture2D Map;
    }
}
