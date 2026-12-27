using System.Collections;
using System.Collections.Generic;
using CookiesShared;
using HarmonyLib;
using UnityEngine;

namespace CookiesGift
{
    internal static class GiftPatch
    {
        private static readonly Dictionary<GrabbableObject, GiftAppearance> views =
            new Dictionary<GrabbableObject, GiftAppearance>();
        private static readonly ulong GoldKey = VariantRoll.Hash("GoldenGift");

        internal static void Install(Harmony harmony, BepInEx.Logging.ManualLogSource logger)
        {
            ClientRuntime.Hook(harmony, logger, typeof(GrabbableObject), "Start", typeof(GiftPatch),
                nameof(AfterStart), signature: System.Type.EmptyTypes);
            ClientRuntime.Hook(harmony, logger, typeof(GrabbableObject), "SetScrapValue", typeof(GiftPatch),
                nameof(AfterValueSync), signature: new[] { typeof(int) });
            ClientRuntime.Hook(harmony, logger, typeof(GrabbableObject), "EquipItem", typeof(GiftPatch),
                nameof(AfterValueSync), signature: System.Type.EmptyTypes);
        }


        internal static void Clear()
        {
            foreach (var label in views.Values)
                if (label) label.Detach();
            views.Clear();
            GoldenLoot.Clear();
            GoldenWrap.ResetView();
            NoirVision.Reset();
        }

        internal static void Forget(GrabbableObject item)
        {
            if (!ReferenceEquals(item, null)) views.Remove(item);
        }

        internal static bool Noir(GrabbableObject item) =>
            views.TryGetValue(item, out var view) && view && view.IsNoir;
        internal static GiftEffects Signal(GrabbableObject item) =>
            views.TryGetValue(item, out var view) && view ? view.Signal : null;
        internal static Texture Icon(GrabbableObject item) =>
            views.TryGetValue(item, out var view) && view ? view.IconMap : null;
        internal static Mesh Model(GrabbableObject item) =>
            views.TryGetValue(item, out var view) && view ? view.Model : null;
        internal static void Refresh(GrabbableObject item)
        {
            if (views.TryGetValue(item, out var view) && view) view.UpdateWrap();
        }

        private static void AfterStart(GrabbableObject __instance)
        {
            if (!(__instance is GiftBoxItem gift) || !gift || views.ContainsKey(gift)) return;
            try
            {
                var renderer = gift.GetComponentInChildren<MeshRenderer>(true);
                if (!renderer || !renderer.sharedMaterial) return;
                var label = gift.gameObject.AddComponent<GiftAppearance>();
                views.Add(gift, label);
                label.Init(gift, renderer);
            }
            catch (System.Exception e) { ClientRuntime.WarnOnce("Using original gift wrap.", e); }
        }

        private static void AfterValueSync(GrabbableObject __instance)
        {
            if (__instance is GiftBoxItem && __instance && __instance.IsSpawned &&
                views.TryGetValue(__instance, out var view) && view) view.Reconcile();
        }

        // Gold takes endings 00. Reserve a single non-gold result without shifting a single golden roll.
        internal static bool IsDiamond(GiftBoxItem gift) => gift && gift.itemProperties &&
            VariantRoll.Pick(VariantMemory.RollValue(gift), VariantMemory.Get(gift), GoldKey, 0, 1000) == 777;

        internal static bool IsGolden(GiftBoxItem gift) => gift && gift.itemProperties &&
            VariantRoll.Pick(VariantMemory.RollValue(gift), VariantMemory.Get(gift), GoldKey, 0, 100) == 0;
    }

    internal sealed class GiftAppearance : MonoBehaviour
    {
        private GiftBoxItem gift;
        private MaterialPropertyBlock originalBlock;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseColorMap");
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private MeshRenderer target;
        private ScanNodeProperties node;
        private GoldenWrap sparkle;
        private MaterialPropertyBlock block;
        private string original, custom, appliedName;
        private bool applied, gold, diamond;
        private GiftEffects effects;
        internal Texture IconMap { get; private set; }
        internal Mesh Model { get; private set; }
        private bool ready;
        internal GiftEffects Signal { get; private set; }
        internal bool IsNoir { get; private set; }
        private int value;
        private ulong id;

        internal void Init(GiftBoxItem item, MeshRenderer renderer)
        {
            gift = item;
            target = renderer;
            if (renderer.TryGetComponent<MeshFilter>(out var filter)) Model = filter.sharedMesh;
            block = new MaterialPropertyBlock();
            originalBlock = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(originalBlock);
            CookiesGiftBase.Preset.SettingChanged += OnPreset;
            node = gift.GetComponentInChildren<ScanNodeProperties>(true);
            if (node)
            {
                original = node.headerText;
                CookiesGiftBase.ShowNames.SettingChanged += Refresh;
                CookiesGiftBase.ShowPrice.SettingChanged += Refresh;
                CookiesGiftBase.HostBonus.SettingChanged += Refresh;
                CookiesGiftBase.Multiplier.SettingChanged += Refresh;
                CookiesGiftBase.DiamondBonus.SettingChanged += Refresh;
                CookiesGiftBase.DiamondMultiplier.SettingChanged += Refresh;
            }
            OnEnable();
        }

        private void OnEnable()
        {
            if (!gift || ready || block == null) return;
            if (!Reconcile() && isActiveAndEnabled) StartCoroutine(WaitForSpawn());
        }

        internal bool Reconcile()
        {
            if (!gift || !gift.IsSpawned || block == null ||
                VariantHotbar.TakingPhoto(gift.itemProperties)) return false;
            ready = true;
            UpdateWrap();
            return true;
        }

        private IEnumerator WaitForSpawn()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (gift && (!gift.IsSpawned || VariantHotbar.TakingPhoto(gift.itemProperties)) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            if (!gift || !gift.IsSpawned || block == null) yield break;
            ready = true;
            UpdateWrap();
        }

        private void OnPreset(object sender, System.EventArgs args)
        {
            if (!this || !gift || !gift.IsSpawned || gold || diamond) return;
            applied = false;
            UpdateWrap();
        }

        internal void UpdateWrap()
        {
            if (!ready || block == null || !gift || !gift.IsSpawned || !gift.itemProperties || !target || !target.sharedMaterial)
                return;
            try { ApplyWrap(); }
            catch (System.Exception e)
            {
                applied = false;
                if (effects) effects.StopEffect();
                ClientRuntime.WarnOnce("Skipping gift appearance.", e);
            }
        }

        private void ApplyWrap()
        {
            // Moving an item never changes its vanilla network ID.
            ulong nextId = VariantMemory.Get(gift);
            int nextValue = VariantMemory.RollValue(gift);
            if (applied && id == nextId && value == nextValue)
                return;
            id = nextId;
            value = nextValue;
            gold = GiftPatch.IsGolden(gift);
            diamond = GiftPatch.IsDiamond(gift);
            if (effects) effects.StopEffect();
            target.GetPropertyBlock(block);
            bool glitch = false, krampus = false;
            if (gold || diamond)
            {
                if (!sparkle)
                    sparkle = gameObject.AddComponent<GoldenWrap>();
                sparkle.Apply(target, block);
                IsNoir = false;
                custom = diamond ? "Diamond Gift Box" : "Golden Gift Box";
                if (diamond)
                {
                    var crystal = GiftEffects.Diamond;
                    block.SetTexture(BaseMap, crystal);
                    block.SetTexture(MainTex, crystal);
                    block.SetFloat("_Metallic", .51f);
                    block.SetFloat("_Smoothness", .79f);
                    block.SetColor("_BaseColor", Color.white);
                    block.SetColor("_EmissiveColor", new Color(1.36f,1.45f,1.66f));
                }
                sparkle.Diamond(diamond);
            }
            else
            {
                if (sparkle)
                    sparkle.Restore(block);
                var wraps = CookiesGiftBase.CurrentWraps;
                if (wraps.Count == 0) return;
                var wrap = wraps[VariantRoll.Pick(value, id, "GiftWrap", 0, wraps.Count)];
                block.SetTexture(BaseMap, wrap.Map);
                block.SetTexture(MainTex, wrap.Map);
                // Use the selected design, independent of localized or disabled scanner text.
                IsNoir = string.Equals(wrap.texture, "Gift11.png", System.StringComparison.OrdinalIgnoreCase);
                custom = wrap.name;
                glitch = CookiesGiftBase.Preset.Value == "Only Glitch Box" ||
                    (CookiesGiftBase.Preset.Value == "All wraps" && VariantRoll.Pick(value,id,"GlitchGift",0,wraps.Count+1)==0);
                if (glitch)
                {
                    custom = "Glitch Box";
                    IsNoir = false;
                    block.SetTexture(BaseMap, GiftEffects.Glitch);
                    block.SetTexture(MainTex, GiftEffects.Glitch);
                }
                else krampus = string.Equals(wrap.texture, "Gift4.png", System.StringComparison.OrdinalIgnoreCase);
            }
            IconMap = block.GetTexture(BaseMap);
            target.SetPropertyBlock(block);
            if (diamond || glitch || krampus)
            {
                if (!effects) effects = gameObject.AddComponent<GiftEffects>();
                effects.Begin(this, target, diamond, glitch, id);
            }
            Signal = glitch ? effects : null;
            applied = true;
            VariantHotbar.Refresh(gift);
            Refresh(null, null);
        }

        private void Refresh(object sender, System.EventArgs args)
        {
            if (!this || !node || !gift || !applied)
                return;
            if (!CookiesGiftBase.ShowNames.Value)
            {
                if (appliedName != null && node.headerText == appliedName)
                    node.headerText = original;
                appliedName = null;
                return;
            }
            if (node.headerText != appliedName)
                original = node.headerText;
            appliedName = custom;
            if (((gold && CookiesGiftBase.HostBonus.Value) || (diamond && CookiesGiftBase.DiamondBonus.Value)) &&
                gift.IsServer && GoldenSale.Active && CookiesGiftBase.NormalHost &&
                CookiesGiftBase.ShowPrice.Value && value > 0)
                appliedName += $" (${GoldenSale.SaleValue(gift)} unopened)";
            node.headerText = appliedName;
        }

        internal void Retire()
        {
            if (sparkle) Destroy(sparkle);
            Destroy(this);
        }

        private void OnDestroy()
        {
            GiftPatch.Forget(gift);
            Detach();
        }

        internal void Detach()
        {
            if (block == null) return;
            ready = false;
            StopAllCoroutines();
            if (effects) effects.StopEffect();
            if (node && appliedName != null && node.headerText == appliedName) node.headerText = original;
            if (target && IconMap)
            {
                target.GetPropertyBlock(block);
                if (block.GetTexture(BaseMap) == IconMap)
                    target.SetPropertyBlock(originalBlock.isEmpty ? null : originalBlock);
            }
            if (sparkle) sparkle.enabled = false;
            block = originalBlock = null;
            CookiesGiftBase.Preset.SettingChanged -= OnPreset;
            CookiesGiftBase.ShowNames.SettingChanged -= Refresh;
            CookiesGiftBase.ShowPrice.SettingChanged -= Refresh;
            CookiesGiftBase.HostBonus.SettingChanged -= Refresh;
            CookiesGiftBase.Multiplier.SettingChanged -= Refresh;
            CookiesGiftBase.DiamondBonus.SettingChanged -= Refresh;
            CookiesGiftBase.DiamondMultiplier.SettingChanged -= Refresh;
        }
    }

    [HarmonyPatch(typeof(DepositItemsDesk), nameof(DepositItemsDesk.SellItemsOnServer))]
    internal static class GoldenSale
    {
        internal static bool Active;

        // Substitute only the sale calculation's reads. Never rewrite the item, save data,
        // spawned loot or credits. Vanilla applies its buying rate and distributes the total.
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return SalePatch.Apply(instructions, AccessTools.Method(typeof(GoldenSale), nameof(SaleValue)), false, out Active);
        }

        internal static int SaleValue(GrabbableObject item)
        {
            if (!item) return 0;
            int value = item.scrapValue;
            try
            {
                if (item is GiftBoxItem gift && gift.IsServer && CookiesGiftBase.NormalHost && value > 0)
                {
                    if (CookiesGiftBase.HostBonus.Value && GiftPatch.IsGolden(gift))
                        return VariantRoll.SaleAmount(value, CookiesGiftBase.Multiplier.Value);
                    if (CookiesGiftBase.DiamondBonus.Value && GiftPatch.IsDiamond(gift))
                        return VariantRoll.SaleAmount(value, CookiesGiftBase.DiamondMultiplier.Value);
                }
            }
            catch (System.Exception e) { ClientRuntime.WarnOnce("Keeping original gift price.", e); }

            return value;
        }
    }
}
