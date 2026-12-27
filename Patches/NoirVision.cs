using HarmonyLib;
using CookiesShared;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CookiesGift
{
    // HDRP rebuilds the blended stack for each camera. Override only this frame's
    // gameplay view, leaving shared volume profiles and other cameras untouched.
    internal static class NoirVision
    {
        private static AccessTools.FieldRef<GiftBoxItem, bool> hasOpened;

        private static VolumeStack lastStack;
        private static ColorAdjustments lastColors;

        internal static void Reset()
        {
            lastStack = null;
            lastColors = null;
        }

        internal static void Install(Harmony harmony, BepInEx.Logging.ManualLogSource logger)
        {
            // v81 sets this before the opening RPC, including for empty gifts.
            hasOpened = AccessTools.FieldRefAccess<GiftBoxItem, bool>("hasUsedGift");
            ClientRuntime.Hook(harmony, logger, typeof(HDCamera), "UpdateVolumeAndPhysicalParameters",
                typeof(NoirVision), nameof(AfterVolumeUpdate));
        }

        // HDRP stores volume overrides in a per-stack dictionary.
        private static ColorAdjustments ResolveColors(VolumeStack stack) => stack.GetComponent<ColorAdjustments>();

        private static void AfterVolumeUpdate(HDCamera __instance)
        {
            if (__instance == null || !CookiesGiftBase.NoirEnabled.Value)
                return;

            var player = ClientRuntime.Local;
            if (!player || !player.isHoldingObject || !player.gameplayCamera ||
                __instance.camera != player.gameplayCamera ||
                !(player.currentlyHeldObjectServer is GiftBoxItem gift) || !gift ||
                !gift.IsSpawned || !gift.isHeld || gift.isPocketed || gift.playerHeldBy != player ||
                hasOpened(gift) || !GiftPatch.Noir(gift))
                return;

            var stack = __instance.volumeStack;
            if (stack == null) return;
            if (lastStack != stack || !lastColors)
            {
                lastColors = ResolveColors(stack);
                lastStack = stack;
            }
            if (lastColors) lastColors.saturation.Override(-100f);
        }
    }
}
