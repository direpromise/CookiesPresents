using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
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
        }

        internal static void RefreshAll()
        {
            foreach (var label in views.Values) if (label) label.UpdateWrap();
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
            var renderer = gift.GetComponentInChildren<MeshRenderer>(true);
            if (!renderer || !renderer.sharedMaterial) return;
            var label = gift.gameObject.AddComponent<GiftAppearance>();
            views.Add(gift, label);
            label.Init(gift, renderer);
        }

        private static void AfterValueSync(GrabbableObject __instance)
        {
            if (__instance is GiftBoxItem && __instance && __instance.IsSpawned)
                Refresh(__instance);
        }

        internal static bool IsGolden(GiftBoxItem gift) => gift && gift.itemProperties &&
            VariantRoll.Pick(VariantMemory.RollValue(gift), VariantMemory.Get(gift), GoldKey, 0, 100) == 0;
    }

    internal sealed class GiftAppearance : MonoBehaviour
    {
        private GiftBoxItem gift;
        private MeshRenderer target;
        private ScanNodeProperties node;
        private GoldenWrap sparkle;
        private MaterialPropertyBlock block;
        private string original, custom, appliedName;
        private bool applied, gold;
        internal Texture IconMap { get; private set; }
        internal Mesh Model { get; private set; }
        private bool ready;
        internal bool IsNoir { get; private set; }
        private int value;
        private ulong id;

        internal void Init(GiftBoxItem item, MeshRenderer renderer)
        {
            gift = item;
            target = renderer;
            if (renderer.TryGetComponent<MeshFilter>(out var filter)) Model = filter.sharedMesh;
            block = new MaterialPropertyBlock();
            CookiesGiftBase.Preset.SettingChanged += OnPreset;
            node = gift.GetComponentInChildren<ScanNodeProperties>(true);
            if (node)
            {
                original = node.headerText;
                CookiesGiftBase.ShowNames.SettingChanged += Refresh;
                CookiesGiftBase.ShowPrice.SettingChanged += Refresh;
                CookiesGiftBase.HostBonus.SettingChanged += Refresh;
                CookiesGiftBase.Multiplier.SettingChanged += Refresh;
            }
            OnEnable();
        }

        private void OnEnable()
        {
            if (!gift || ready || block == null) return;
            if (gift.IsSpawned && !VariantHotbar.TakingPhoto(gift.itemProperties))
            {
                ready = true;
                UpdateWrap();
            }
            else if (isActiveAndEnabled) StartCoroutine(WaitForSpawn());
        }

        private IEnumerator WaitForSpawn()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (gift && (!gift.IsSpawned || VariantHotbar.TakingPhoto(gift.itemProperties)) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            ready = true;
            UpdateWrap();
        }

        private void OnPreset(object sender, System.EventArgs args)
        {
            if (!this || !gift || !gift.IsSpawned || gold) return;
            applied = false;
            UpdateWrap();
        }

        internal void UpdateWrap()
        {
            if (!ready || !gift || !gift.IsSpawned || !gift.itemProperties || !target || !target.sharedMaterial)
                return;
            // Moving an item never changes its vanilla network ID.
            ulong nextId = VariantMemory.Get(gift);
            int nextValue = VariantMemory.RollValue(gift);
            if (applied && id == nextId && value == nextValue)
                return;
            id = nextId;
            value = nextValue;
            gold = GiftPatch.IsGolden(gift);
            target.GetPropertyBlock(block);
            if (gold)
            {
                if (!sparkle)
                    sparkle = gameObject.AddComponent<GoldenWrap>();
                sparkle.Apply(target, block);
                IsNoir = false;
                custom = "Golden Gift Box";
            }
            else
            {
                if (sparkle)
                    sparkle.Restore(block);
                var wraps = CookiesGiftBase.CurrentWraps;
                if (wraps.Count == 0) return;
                var wrap = wraps[VariantRoll.Pick(value, id, "GiftWrap", 0, wraps.Count)];
                block.SetTexture("_BaseColorMap", wrap.Map);
                block.SetTexture("_MainTex", wrap.Map);
                // Use the selected design, independent of localized or disabled scanner text.
                IsNoir = string.Equals(wrap.texture, "Gift11.png", System.StringComparison.OrdinalIgnoreCase);
                custom = wrap.name;
            }
            IconMap = block.GetTexture("_BaseColorMap");
            target.SetPropertyBlock(block);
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
            if (gold && gift.IsServer && GoldenSale.Active && CookiesGiftBase.NormalHost && CookiesGiftBase.HostBonus.Value &&
                CookiesGiftBase.ShowPrice.Value && value > 0)
                appliedName += $" (${GoldenSale.SaleValue(gift)} unopened)";
            node.headerText = appliedName;
        }

        private void OnDestroy()
        {
            GiftPatch.Forget(gift);
            Detach();
        }

        internal void Detach()
        {
            ready = false;
            block = null;
            StopAllCoroutines();
            CookiesGiftBase.Preset.SettingChanged -= OnPreset;
            CookiesGiftBase.ShowNames.SettingChanged -= Refresh;
            CookiesGiftBase.ShowPrice.SettingChanged -= Refresh;
            CookiesGiftBase.HostBonus.SettingChanged -= Refresh;
            CookiesGiftBase.Multiplier.SettingChanged -= Refresh;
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
            var value = AccessTools.Field(typeof(GrabbableObject), nameof(GrabbableObject.scrapValue));
            var price = AccessTools.Method(typeof(GoldenSale), nameof(SaleValue));
            bool matched = false;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldfld && instruction.LoadsField(value))
                {
                    matched = true;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = price;
                }
                yield return instruction;
            }
            Active = matched;
        }

        internal static int SaleValue(GrabbableObject item)
        {
            if (!item) return 0;
            int value = item.scrapValue;
            if (item is GiftBoxItem gift && gift.IsServer && CookiesGiftBase.NormalHost && CookiesGiftBase.HostBonus.Value &&
                value > 0 && GiftPatch.IsGolden(gift))
                return VariantRoll.SaleAmount(value, CookiesGiftBase.Multiplier.Value);

            return value;
        }
    }
}
