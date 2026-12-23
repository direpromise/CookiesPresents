using HarmonyLib;
using UnityEngine.Rendering.HighDefinition;

namespace CookiesGift
{
    // HDRP rebuilds the blended stack for each camera. Override only this frame's
    // gameplay view, leaving shared volume profiles and other cameras untouched.
    [HarmonyPatch(typeof(HDCamera), "UpdateVolumeAndPhysicalParameters")]
    internal static class NoirVision
    {
        private static AccessTools.FieldRef<GiftBoxItem, bool> hasOpened;

        internal static void Install(Harmony harmony)
        {
            // v81 sets this before the opening RPC, including for empty gifts.
            hasOpened = AccessTools.FieldRefAccess<GiftBoxItem, bool>("hasUsedGift");
            harmony.PatchAll(typeof(NoirVision));
        }

        [HarmonyPostfix]
        private static void AfterVolumeUpdate(HDCamera __instance)
        {
            if (!CookiesGiftBase.NoirEnabled.Value)
                return;

            var round = StartOfRound.Instance;
            var player = round ? round.localPlayerController : null;
            if (!player || !player.isHoldingObject || player.isPlayerDead ||
                __instance.camera != player.gameplayCamera ||
                !(player.currentlyHeldObjectServer is GiftBoxItem gift) || !gift ||
                !gift.IsSpawned || !gift.isHeld || gift.isPocketed || gift.playerHeldBy != player ||
                hasOpened(gift) || !gift.TryGetComponent<GiftAppearance>(out var appearance) || !appearance.IsNoir)
                return;

            var colors = __instance.volumeStack.GetComponent<ColorAdjustments>();
            if (colors)
                colors.saturation.Override(-100f);
        }
    }
}
