using System;
using CookiesShared;
using UnityEngine;

namespace CookiesGift
{
    // Choose at opening time so saved contents and empty gifts are covered too.
    // The game still spawns one normal network item and sends its price to everyone.
    internal static class GoldenLoot
    {
        private static Item cachedBar, cachedRegister;
        internal static void Clear() { cachedBar = cachedRegister = null; }

        internal static void BeforeOpen(GiftBoxItem __instance, ref Item ___objectInPresentItem,
            ref GameObject ___objectInPresent, ref int ___objectInPresentValue)
        {
            try
            {
                Select(__instance, ref ___objectInPresentItem, ref ___objectInPresent, ref ___objectInPresentValue);
            }
            catch (Exception e) { ClientRuntime.WarnOnce("Keeping original gift contents.", e); }
        }

        private static void Select(GiftBoxItem __instance, ref Item ___objectInPresentItem,
            ref GameObject ___objectInPresent, ref int ___objectInPresentValue)
        {
            if (!__instance || !__instance.IsSpawned || !__instance.IsServer || !CookiesGiftBase.NormalHost || !CookiesGiftBase.HostBonus.Value ||
                !CookiesGiftBase.RichContents.Value || !GiftPatch.IsGolden(__instance))
                return;

            var round = StartOfRound.Instance;
            var manager = RoundManager.Instance;
            if (!round || !round.allItemsList || round.allItemsList.itemsList == null || !manager) return;
            int minimum = Math.Max(CookiesGiftBase.MinimumLoot.Value, GoldenSale.SaleValue(__instance));
            if (!cachedBar && !cachedRegister)
            {
                foreach (var item in round.allItemsList.itemsList)
                {
                    if (!item || !item.isScrap || !item.spawnPrefab) continue;
                    if (item.name == "GoldBar") cachedBar = item;
                    else if (item.name == "CashRegister") cachedRegister = item;
                    if (cachedBar && cachedRegister) break;
                }
            }
            var bar = cachedBar;
            var register = cachedRegister;

            // A host can enter the RPC twice, once to send and once to receive.
            // Use stable rolls and an absolute price so the second pass changes nothing.
            int value = __instance.scrapValue;
            ulong id = VariantMemory.Get(__instance);
            bool preferBar = VariantRoll.Pick(value, id, "GoldenLoot", 0, 2) == 0;
            Item prize = bar && (!register || preferBar) ? bar : register;
            if (!prize || !prize.spawnPrefab)
                return;

            float scale = manager.scrapValueMultiplier;
            int low = Math.Max(minimum, Mathf.FloorToInt(prize.minValue * scale));
            int high = Mathf.FloorToInt(prize.maxValue * scale);
            int price = high > low && high < int.MaxValue
                ? low + VariantRoll.Pick(value, id, "GoldenLootValue", 0, high - low + 1) : low;
            var prefab = prize.spawnPrefab;
            price = Math.Max(___objectInPresentValue, price);
            if (!prefab || !CookiesGiftBase.NormalHost) return;
            ___objectInPresentItem = prize;
            ___objectInPresent = prefab;
            ___objectInPresentValue = price;
        }
    }
}
