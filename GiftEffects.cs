using System;
using System.Collections.Generic;
using CookiesShared;
using Unity.Netcode;
using UnityEngine;

namespace CookiesGift
{
    // ServerTime is buffered for remote transforms. These gift effects
    // have no movement to interpolate. Undo the guest's playback buffer and
    // allow one tick for the discrete host timestamp to reach the renderer.
    // LocalTime can jump after loading or a stall, so don't use it to predict
    // the phase. The correction is read-only and applies to gift effects only.
    internal static class GiftClock
    {
        private static int frame = -1;
        private static double current;

        internal static double Now
        {
            get
            {
                int f = Time.frameCount;
                if (frame == f) return current;
                frame = f;
                var net = NetworkManager.Singleton;
                if (!net || !net.IsListening) return current = Time.timeAsDouble;
                double server = net.ServerTime.Time;
                var clock = net.NetworkTimeSystem;
                if (net.IsServer || !net.IsConnectedClient || clock == null) return current = server;
                return current = server + clock.ServerBufferSec + net.ServerTime.FixedDeltaTime;
            }
        }
    }

    internal sealed class GiftEffects : MonoBehaviour
    {
        private static Texture2D diamond, glitch, caustic;
        private static Material crystal;
        private static AudioClip scratches, breath;
        internal static Texture2D Diamond => diamond ? diamond : diamond = LoadWrap(true);
        internal static Texture2D Glitch => glitch ? glitch : glitch = LoadWrap(false);

        private MeshRenderer target;
        private GiftAppearance owner;
        private Material old;
        private MaterialPropertyBlock beforeEffect;
        private SignalTears tears;
        private DiamondCut gem;
        private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");
        private static readonly int Offset = Shader.PropertyToID("_EmissiveColorMap_ST");
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private AudioSource speaker;
        private bool prism, digital, displaying;
        private int shown = -1;
        private ulong key;
        private double next;
        internal float SignalStrength
        {
            get
            {
                if (!digital || shown < 0 || !isActiveAndEnabled) return 0;
                int step = shown % SignalTears.Steps;
                return step == 0 || step == 5 ? .45f : 1f;
            }
        }
        private const double KrampusPeriod = 9.0;
        private const double KrampusLead = .6;
        private const double KrampusGrace = .5;
        private long lastBeat = -1;
        private double krampusStart = -1;

        // The atlas islands match v81's PresentTex. Bake-Wraps.ps1 generates
        // both maps offline. Gameplay and inventory use the same immutable copy.
        private static Texture2D LoadWrap(bool ice)
        {
            string asset = ice ? "diamond.png" : "glitch.png";
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            {
                name = ice ? "Cookies silver and diamond" : "Cookies signal wrap",
                filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp
            };
            try
            {
                using (var stream = typeof(GiftEffects).Assembly.GetManifestResourceStream(asset))
                using (var reader = new System.IO.BinaryReader(stream))
                    if (!map.LoadImage(reader.ReadBytes((int)stream.Length), true))
                        throw new System.IO.InvalidDataException(asset);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CookiesPresents] Cannot load " + asset + ". " + e.Message);
                var color = ice ? new Color(.42f,.87f,1f) : new Color(.5f,.18f,.89f);
                Destroy(map);
                map = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                map.SetPixels(new[] { color,color,color,color });
                map.Apply(false,true);
            }
            return map;
        }

        // A soft two-stripe reflection. Scroll it in UV space instead of
        // rebuilding pixels, adding lights or animating the entire albedo.
        private static Material Crystal(Material source)
        {
            if (crystal) return crystal;
            const int n = 128;
            var pixels = new Color32[n*n];
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                float t = Mathf.Repeat((x + y*.5f) / n, 1);
                float band = Mathf.Max(0, 1 - Mathf.Abs(t - .38f) * 10);
                float line = Mathf.Max(0, 1 - Mathf.Abs(t - .51f) * 38);
                float a = .62f + .34f * band * band + .32f * line;
                pixels[y*n+x] = new Color(a, a, a);
            }
            caustic = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
                { name = "Pavé reflection", wrapMode = TextureWrapMode.Repeat };
            caustic.SetPixels32(pixels);
            caustic.Apply(true,true);
            crystal = new Material(source) { name = "Cookies cut crystal" };
            crystal.SetTexture("_EmissiveColorMap", caustic);
            crystal.EnableKeyword("_EMISSIVE_COLOR_MAP");
            return crystal;
        }

        internal static void Gallery()
        {
            var cards=new List<CollectionPanel.Entry>();
            var gift=VariantHotbar.Prefab("GiftBox");
            var body=gift ? gift.GetComponentInChildren<MeshFilter>(true) : null;
            cards.Add(VariantHotbar.Preview("Golden Gift Box","Rare",GoldenWrap.Foil,0));
            cards.Add(VariantHotbar.ModelCard("Diamond Gift Box","Rare","GiftBox",Diamond,body));
            cards.Add(VariantHotbar.ModelCard("Glitch Box","Special","GiftBox",Glitch,body));
            foreach (var w in CookiesGiftBase.Wraps)
            {
                bool special=string.Equals(w.texture,"Gift4.png",StringComparison.OrdinalIgnoreCase)
                    || string.Equals(w.texture,"Gift11.png",StringComparison.OrdinalIgnoreCase);
                cards.Add(VariantHotbar.ModelCard(w.name,special?"Special":"Classic","GiftBox",w.Map,body));
            }
            CollectionPanel.Open("GIFT BOXES",cards);
        }

        internal void Begin(GiftAppearance appearance, MeshRenderer renderer, bool diamondBox, bool glitchBox, ulong id)
        {
            if (owner != appearance || key != id) lastBeat = -1;
            owner = appearance;
            target=renderer; key=id; prism=diamondBox; digital=glitchBox;
            if (prism || digital)
            {
                if (beforeEffect == null) beforeEffect = new MaterialPropertyBlock();
                target.GetPropertyBlock(beforeEffect);
            }
            if (prism)
            {
                old = target.sharedMaterial;
                if (gem == null) gem = new DiamondCut(target);
                target.sharedMaterial = Crystal(old);
            }
            if (digital)
            {
                target.GetPropertyBlock(block);
                block.SetFloat("_AlbedoAffectEmissive", 1f);
                block.SetColor(Emission, new Color(1.84f,1.88f,2.35f));
                block.SetFloat("_Smoothness", .58f);
                target.SetPropertyBlock(block);
            }
            next=0; shown=-1;
            enabled=true;
        }

        internal void StopEffect()
        {
            if (target && old && target.sharedMaterial==crystal) target.sharedMaterial=old;
            if (target && (digital || prism) && beforeEffect != null)
                target.SetPropertyBlock(beforeEffect);
            old = null; target = null; enabled = false;
        }

        private void OnDisable()
        {
            StopKrampus();
            if (tears != null) tears.Hide();
            if (gem != null) gem.Hide();
            shown = -1;
            displaying = false;
            next = 0;
        }
        private void OnDestroy()
        {
            StopEffect();
            if (tears != null) tears.Dispose();
            if (gem != null) gem.Dispose();
            if (speaker) Destroy(speaker.gameObject);
        }

        private void Update()
        {
            // Opening a gift can remove only the renderer, leaving its
            // network object alive. Retire our own visual components once.
            if (!target)
            {
                StopEffect();
                if (owner) owner.Retire();
                Destroy(this);
                return;
            }
            // A pocketed gift still has a renderer. Keep it ready to re-equip.
            if (displaying && (!target.enabled || target.forceRenderingOff))
            {
                if (tears != null) tears.Hide();
                if (gem != null) gem.Hide();
                displaying = false;
                shown = -1;
                next = 0;
            }
            // A guest's local timer can drift past a cue when netcode corrects
            // its clock. Schedule and sample every effect on the same timeline.
            double now = GiftClock.Now + (key % 1237) * .13;
            if (now < next && next - now <= 1.0) return;
            if (!digital && !prism)
            {
                UpdateKrampus(now);
                return;
            }

            double phase = digital ? now % SignalTears.Period : 0;
            if (digital && !CookiesGiftBase.Flicker.Value)
            {
                if (tears != null) tears.Hide();
                shown = -1;
                displaying = false;
                next = now + .25;
                return;
            }
            if (digital && phase >= SignalTears.Duration && shown < 0)
            {
                next = now + Math.Min(1.0, SignalTears.Period - phase);
                return;
            }
            bool lite=CookiesGiftBase.Performance.Value;
            var round=StartOfRound.Instance;
            var cam=round ? round.activeCamera : null;
            float distance=cam ? (target.transform.position-cam.transform.position).sqrMagnitude : float.MaxValue;
            bool visible=target.enabled && !target.forceRenderingOff && target.gameObject.activeInHierarchy && distance < (lite ? 121f : 625f);
            if (visible && cam && !target.isVisible &&
                Vector3.Dot(target.bounds.center - cam.transform.position, cam.transform.forward) < -target.bounds.extents.magnitude)
                visible = false;
            if (prism)
            {
                int rate = lite ? 12 : 24;
                double sample = Math.Floor(now * rate);
                next = visible ? (sample + 1) / rate : now + .3;
                displaying = visible;
                if (!visible) { gem.Hide(); return; }
                target.GetPropertyBlock(block);
                // Keep the silver a little cooler than the white highlights.
                float cycle = (float)(sample / rate * .165 % 1);
                block.SetColor(Emission, new Color(1.36f,1.45f,1.66f));
                block.SetVector(Offset, new Vector4(1,1,-cycle,0));
                float shine = Mathf.Max(0, Mathf.Cos(cycle * 4f * Mathf.PI));
                if (distance < (lite ? 9f : 36f))
                    gem.Show(target, new Color(1.25f,1.34f,1.50f) * (1f + .36f * shine * shine));
                else gem.Hide();
                target.SetPropertyBlock(block);
                return;
            }
            int frame = -1;
            var wraps = CookiesGiftBase.Wraps;
            // Six 125 ms slots per pulse. Phase and choice both come from the server clock.
            if (phase < SignalTears.Duration)
            {
                double boundary = Math.Min(SignalTears.Duration, (Math.Floor(phase * 8) + 1) / 8);
                next = now + boundary - phase;
                if (visible && wraps.Count > 0)
                    frame = VariantRoll.Pick(0, key, "Signal", (uint)(now * 8), wraps.Count);
            }
            else next = now + Math.Min(1.0, SignalTears.Period - phase);
            // Keep the icon, label and main wrap steady. A few displaced
            // strips of another gift break through during each transmission.
            int step = (int)(phase * 8);
            int state = frame < 0 ? -1 : frame * SignalTears.Steps + step;
            if (state == shown) return;
            shown = state;
            displaying = frame >= 0;
            if (!displaying)
            {
                if (tears != null) tears.Hide();
                return;
            }
            if (tears == null) tears = new SignalTears(target);
            tears.Show(target, step, wraps[frame].Map);
        }

        private void StopKrampus()
        {
            if (!speaker) return;
            // A hidden or pocketed box may be shown again before its cue.
            if (krampusStart > AudioSettings.dspTime) lastBeat--;
            krampusStart = -1;
            speaker.Stop();
        }

        private void UpdateKrampus(double now)
        {
            // Queue on the mixer ahead of the beat. A main-thread stall can
            // push the guest's network clock past the entire playback window.
            long beat = (long)Math.Floor((now + KrampusLead) / KrampusPeriod);
            double delay = beat * KrampusPeriod - now;
            float volume = CookiesGiftBase.KrampusVolume.Value;
            bool active = speaker && (speaker.isPlaying || krampusStart > AudioSettings.dspTime);
            next = Math.Min(now + (active ? .1 : 1.0), (beat + 1) * KrampusPeriod - KrampusLead);
            if (volume <= 0 || !target.enabled || target.forceRenderingOff || !target.gameObject.activeInHierarchy)
            {
                if (active) StopKrampus();
                return;
            }
            if (active && speaker.volume != volume) speaker.volume = volume;

            // Late spawns can still play the current beat. Discard older cues.
            if (beat <= lastBeat || delay < -KrampusGrace) return;
            if (delay > 0) next = Math.Min(next, beat * KrampusPeriod);
            var round = StartOfRound.Instance;
            var cam = round ? round.activeCamera : null;
            if (!cam || (target.transform.position - cam.transform.position).sqrMagnitude > 64f) return;

            if (!speaker)
            {
                var audio = new GameObject("Krampus inside");
                audio.transform.SetParent(transform, false);
                speaker = audio.AddComponent<AudioSource>();
                speaker.playOnAwake = false;
                speaker.spatialBlend = 1;
                speaker.dopplerLevel = 0;
                speaker.minDistance = .75f;
                speaker.maxDistance = 8;
                speaker.rolloffMode = AudioRolloffMode.Linear;
            }
            speaker.volume = volume;
            speaker.clip = Noise(VariantRoll.Pick(0, key, "Krampus", (uint)beat, 2) == 0);
            krampusStart = AudioSettings.dspTime + Math.Max(.01, delay);
            speaker.PlayScheduled(krampusStart);
            lastBeat = beat;
            next = now + .1;
        }

        // A rustling envelope over two bands of noise. Both clips are shared,
        // deterministic, and built only if someone is close enough to hear one.
        private static AudioClip Noise(bool scrape)
        {
            var clip=scrape?scratches:breath;
            if (clip) return clip;
            const int rate=22050;
            int size=scrape?23300:34000;
            float[] data=new float[size];
            var rng=new System.Random(12781);
            float low=0,high=0,muffle=0;
            for (int i=0;i<size;i++)
            {
                float t=(float)i/rate, noise=(float)rng.NextDouble()*2-1;
                low+=.058f*(noise-low);
                high+=(scrape?.48f:.18f)*(noise-high);
                float amp;
                if (scrape)
                {
                    float x=t% .34f;
                    amp=t>=1.02f?0:Mathf.Clamp01(x*120)*Mathf.Clamp01(1-x*4.1f)*
                        (.42f+.58f*Mathf.Abs(Mathf.Sin(x*127+t*37)))*(.8f+.2f*Mathf.Sin(t*9));
                }
                else amp=Mathf.Pow(Mathf.Sin(i*Mathf.PI/size),1.7f)*(.68f+.19f*Mathf.Sin(t*16));
                muffle+=.4f*((high-low)*amp-muffle);
                data[i]=muffle*1.85f;
            }
            clip=AudioClip.Create(scrape?"Krampus scratches":"Krampus breath",size,1,rate,false);
            clip.SetData(data,0);
            if (scrape) scratches=clip; else breath=clip;
            return clip;
        }

        internal static void Release()
        {
            SignalTears.Release();
            DiamondCut.Release();
            if (caustic) Destroy(caustic);
            if (crystal) Destroy(crystal);
            if (diamond) Destroy(diamond);
            if (glitch) Destroy(glitch);
            if (breath) Destroy(breath);
            if (scratches) Destroy(scratches);
        }
    }
}
