using System;
using CookiesShared;
using HarmonyLib;
using UnityEngine;

namespace CookiesGift
{
    // Choose at opening time so saved contents and empty gifts are covered too.
    // The game still spawns one normal network item and sends its price to everyone.
    [HarmonyPatch(typeof(GiftBoxItem), "OpenGiftBoxServerRpc")]
    internal static class GoldenLoot
    {
        [HarmonyPrefix]
        private static void BeforeOpen(GiftBoxItem __instance, ref Item ___objectInPresentItem,
            ref GameObject ___objectInPresent, ref int ___objectInPresentValue)
        {
            if (!__instance.IsServer || !CookiesGiftBase.NormalHost || !CookiesGiftBase.HostBonus.Value ||
                !CookiesGiftBase.RichContents.Value || !GiftPatch.IsGolden(__instance))
                return;

            int minimum = Math.Max(CookiesGiftBase.MinimumLoot.Value, GoldenSale.SaleValue(__instance));
            ___objectInPresentValue = Math.Max(___objectInPresentValue, minimum);

            var items = StartOfRound.Instance?.allItemsList?.itemsList;
            if (items == null)
                return;

            // Internal asset names are independent of the translated scanner labels.
            // Keep the other prize available if a content mod removes one of them.
            Item bar = null, register = null;
            foreach (var item in items)
            {
                if (!item || !item.isScrap || !item.spawnPrefab)
                    continue;
                if (item.name == "GoldBar")
                    bar = item;
                else if (item.name == "CashRegister")
                    register = item;
                if (bar && register)
                    break;
            }

            // A host can enter the RPC twice, once to send and once to receive.
            // Use stable rolls and an absolute price so the second pass changes nothing.
            int value = __instance.scrapValue;
            ulong id = VariantMemory.Get(__instance);
            bool preferBar = VariantRoll.Pick(value, id, "GoldenLoot", 0, 2) == 0;
            Item prize = bar && (!register || preferBar) ? bar : register;
            if (!prize)
                return;

            ___objectInPresentItem = prize;
            ___objectInPresent = prize.spawnPrefab;
            float scale = RoundManager.Instance.scrapValueMultiplier;
            int low = Math.Max(minimum, Mathf.FloorToInt(prize.minValue * scale));
            int high = Mathf.FloorToInt(prize.maxValue * scale);
            int price = high > low ? low + VariantRoll.Pick(value, id, "GoldenLootValue", 0, high - low + 1) : low;
            ___objectInPresentValue = Math.Max(___objectInPresentValue, price);
        }
    }
}
