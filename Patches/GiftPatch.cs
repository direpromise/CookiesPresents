using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using CookiesShared;
using HarmonyLib;
using UnityEngine;

namespace CookiesGift
{
    [HarmonyPatch(typeof(GrabbableObject))]
    internal static class GiftPatch
    {
        [HarmonyPostfix, HarmonyPatch(nameof(GrabbableObject.Start))]
        private static void AfterStart(GrabbableObject __instance)
        {
            if (__instance is GiftBoxItem gift)
            {
                if (gift.IsSpawned)
                    Apply(gift);
                else
                    gift.StartCoroutine(WaitForSpawn(gift));
            }
        }

        private static IEnumerator WaitForSpawn(GiftBoxItem gift)
        {
            // Modded preview objects may be kept alive without ever spawning.
            for (int i = 0; i < 8 && gift && !gift.IsSpawned; i++)
                yield return null;
            if (gift && !gift.IsSpawned)
            {
                var delay = new WaitForSecondsRealtime(.25f);
                while (gift && !gift.IsSpawned)
                    yield return delay;
            }

            if (gift)
                Apply(gift);
        }

        // v81 can deliver the host's scrap values after Start, including on late joins.
        [HarmonyPostfix, HarmonyPatch(nameof(GrabbableObject.SetScrapValue))]
        private static void AfterValueSync(GrabbableObject __instance)
        {
            VariantMemory.ObserveValue(__instance);
            if (__instance is GiftBoxItem gift && gift.IsSpawned)
                Apply(gift);
        }

        internal static bool IsGolden(GiftBoxItem gift) =>
            VariantRoll.Pick(VariantMemory.RollValue(gift), VariantMemory.Get(gift), "GoldenGift", 0, 100) == 0;

        private static void Apply(GiftBoxItem gift)
        {
            if (!gift.TryGetComponent<GiftAppearance>(out var label))
            {
                var renderer = gift.GetComponent<MeshRenderer>() ?? gift.GetComponentInChildren<MeshRenderer>(true);
                if (!renderer || !renderer.sharedMaterial)
                    return;
                label = gift.gameObject.AddComponent<GiftAppearance>();
                label.Init(gift, renderer);
            }
            label.UpdateWrap();
        }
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
        internal Texture IconMap => block?.GetTexture("_BaseColorMap");
        internal bool IsNoir { get; private set; }
        private int value;
        private ulong id;

        internal void Init(GiftBoxItem item, MeshRenderer renderer)
        {
            gift = item;
            target = renderer;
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
        }

        private void OnPreset(object sender, System.EventArgs args)
        {
            if (!gift || !gift.IsSpawned || gold) return;
            applied = false;
            UpdateWrap();
        }

        internal void UpdateWrap()
        {
            if (!target)
                return;
            // A saved seed follows the item through ship reordering and reloads.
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
            target.SetPropertyBlock(block);
            applied = true;
            VariantHotbar.Refresh(gift);
            Refresh(null, null);
        }

        private void Refresh(object sender, System.EventArgs args)
        {
            if (!node || !gift)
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
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldfld && instruction.LoadsField(value))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = price;
                }
                yield return instruction;
            }
        }

        internal static int SaleValue(GrabbableObject item)
        {
            int value = item.scrapValue;
            if (item is GiftBoxItem gift && gift.IsServer && CookiesGiftBase.NormalHost && CookiesGiftBase.HostBonus.Value &&
                value > 0 && GiftPatch.IsGolden(gift))
                return (int)System.Math.Min(int.MaxValue, (long)value * CookiesGiftBase.Multiplier.Value);

            return value;
        }
    }
}
