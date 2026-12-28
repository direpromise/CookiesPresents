using HarmonyLib;
using CookiesShared;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CookiesGift
{
    // HDRP rebuilds the blended stack for each camera. Only touch the local
    // player's current gameplay view. The HUD and spectator feeds stay clear.
    internal static class NoirVision
    {
        private static AccessTools.FieldRef<GiftBoxItem, bool> hasOpened;
        private static VolumeStack lastStack;
        private static ColorAdjustments lastColors;
        private static ChromaticAberration split;
        private static Vignette rim;
        private static GiftEffects held;
        private static double grabbed;
        private static Camera pending;
        private static float strength;
        private static int tick, frame;
        private static readonly int Strip = Shader.PropertyToID("_CookiesSignalStrip");

        internal static void Reset()
        {
            lastStack = null;
            lastColors = null;
            split = null;
            rim = null;
            held = null;
            pending = null;
        }

        internal static void Uninstall()
        {
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            Reset();
        }

        internal static void Install(Harmony harmony, BepInEx.Logging.ManualLogSource logger)
        {
            hasOpened = AccessTools.FieldRefAccess<GiftBoxItem, bool>("hasUsedGift");
            if (ClientRuntime.Hook(harmony, logger, typeof(HDCamera), "UpdateVolumeAndPhysicalParameters",
                typeof(NoirVision), nameof(AfterVolumeUpdate)))
                RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        private static void AfterVolumeUpdate(HDCamera __instance)
        {
            if (__instance == null || !__instance.camera) return;
            var player = ClientRuntime.Local;
            if (!player) { pending = null; held = null; return; }
            if (__instance.camera != player.gameplayCamera) return;
            pending = null;
            if (!player.isHoldingObject || !(player.currentlyHeldObjectServer is GiftBoxItem gift) ||
                !gift || !gift.IsSpawned || !gift.isHeld || gift.isPocketed || gift.playerHeldBy != player ||
                hasOpened(gift))
            {
                held = null;
                return;
            }

            // Menus suppress the camera without resetting the pickup timer.
            // Dropping, opening, pocketing or changing hands still invalidates it.
            if (!ClientRuntime.InGameplay(player))
            {
                if (held && GiftPatch.Signal(gift) != held) held = null;
                return;
            }
            bool noir = CookiesGiftBase.NoirEnabled.Value && GiftPatch.Noir(gift);
            float amount = CookiesGiftBase.GlitchVision.Value;
            var signal = !noir && amount > 0 && CookiesGiftBase.Flicker.Value ? GiftPatch.Signal(gift) : null;
            if (!signal || !signal.isActiveAndEnabled)
            {
                held = null;
                if (!noir) return;
            }
            var stack = __instance.volumeStack;
            if (stack == null) return;
            if (lastStack != stack || !lastColors)
            {
                lastStack = stack;
                lastColors = stack.GetComponent<ColorAdjustments>();
                split = stack.GetComponent<ChromaticAberration>();
                rim = stack.GetComponent<Vignette>();
            }
            if (noir)
            {
                if (lastColors) lastColors.saturation.Override(-100f);
                return;
            }

            double now = Time.unscaledTimeAsDouble;
            if (held != signal) { held = signal; grabbed = now; }
            float age = (float)(now - grabbed);
            // Show the pulse on the first rendered frame. A hitch before the
            // next frame can outlast the entire fade. Echoes follow the box.
            float intro = 1f - Mathf.SmoothStep(0f, 1f, (age - .16f) / .94f);
            strength = amount * Mathf.Max(intro, .31f * signal.SignalStrength);
            if (strength < .012f) return;
            tick = (int)(age * 13f);
            if (split)
                split.intensity.Override(Mathf.Max(split.intensity.value, Mathf.Clamp01(strength * 1.25f)));
            if (rim && rim.intensity.value < .46f * strength)
            {
                rim.color.Override(Color.Lerp(new Color(.012f,.20f,.36f), new Color(.34f,.01f,.19f),
                    Mathf.SmoothStep(0,1,age * 1.9f)));
                rim.intensity.Override(.46f * strength);
            }
            frame = Time.frameCount;
            pending = player.gameplayCamera;
        }

        // Move a few edge bands of the actual picture. Use a narrow scratch
        // strip, never a full-screen copy or GPU readback. Other renderers can
        // use the color effect alone if their target isn't a simple 2D texture.
        private static void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!pending || !camera || camera != pending || frame != Time.frameCount) return;
            pending = null;
            var player = ClientRuntime.Local;
            if (!ClientRuntime.InGameplay(player) || camera != player.gameplayCamera ||
                !held || !held.isActiveAndEnabled || !player.currentlyHeldObjectServer ||
                GiftPatch.Signal(player.currentlyHeldObjectServer) != held) return;
            var rt = camera.targetTexture;
            if (!rt || !rt.IsCreated() || rt.dimension != TextureDimension.Tex2D || rt.antiAliasing != 1 ||
                rt.useDynamicScale || rt.width < 128 || rt.height < 96 ||
                (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0) return;

            var cmd = CommandBufferPool.Get("Cookies signal");
            try
            {
                int w = rt.width, h = rt.height, maxH = Mathf.CeilToInt(h * .055f);
                var tmp = new RenderTextureDescriptor(w, maxH, rt.graphicsFormat, 0);
                cmd.GetTemporaryRT(Strip, tmp, FilterMode.Point);
                var dst = new RenderTargetIdentifier(rt);
                var row = new RenderTargetIdentifier(Strip);
                int count = CookiesGiftBase.Performance.Value ? 4 : 8;
                for (int i=0; i<count; i++)
                {
                    int code = (tick * 71 + i * 37 + 17 * (tick ^ (i*3))) & 255;
                    int dy = Mathf.RoundToInt((.045f + (i/2)*.083f + (code%21)*.0015f) * h);
                    int size = Mathf.Max(1, Mathf.RoundToInt(maxH * strength * (.26f + (code%9)*.09f)));
                    int y = (i&1) == 0 ? dy : h - dy - size;
                    int dx = Mathf.RoundToInt(w * strength * (.018f + (code%15)*.004f));
                    if (dx == 0) continue;
                    int from = ((tick+i)&1) == 0 ? dx : 0;
                    cmd.CopyTexture(dst,0,0,from,y,w-dx,size,row,0,0,0,0);
                    cmd.CopyTexture(row,0,0,0,0,w-dx,size,dst,0,0,dx-from,y);
                }
                cmd.ReleaseTemporaryRT(Strip);
                Graphics.ExecuteCommandBuffer(cmd);
            }
            catch (System.Exception e)
            {
                ClientRuntime.WarnOnce("Disabling incompatible Glitch strip rendering.", e);
                RenderPipelineManager.endCameraRendering -= AfterCamera;
            }
            finally { CommandBufferPool.Release(cmd); }
        }
    }
}
