using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CookiesGift
{
    // Six small meshes are shared across all signal boxes. No geometry is
    // regenerated as the pulse plays. Between pulses the renderer is inactive.
    internal sealed class SignalTears
    {
        internal const int Steps = 6;
        internal const double Period = 4.25, Duration = Steps / 8.0;
        private static readonly Mesh[] frames = new Mesh[Steps];
        private static Texture2D channels;
        private readonly GameObject root;
        private readonly MeshFilter filter;
        private readonly MeshRenderer draw;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

        internal SignalTears(MeshRenderer body)
        {
            root = new GameObject("Cookies signal strips");
            root.SetActive(false);
            root.transform.SetParent(body.transform, false);
            filter = root.AddComponent<MeshFilter>();
            draw = root.AddComponent<MeshRenderer>();
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            draw.sharedMaterials = new[] { body.sharedMaterial, body.sharedMaterial, body.sharedMaterial };
            if (!channels)
            {
                channels = new Texture2D(2, 1, TextureFormat.RGBA32, false)
                    { name = "Glitch channels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                channels.SetPixels32(new[] { new Color32(8, 225, 255, 255), new Color32(255, 8, 105, 255) });
                channels.Apply(false, true);
            }
            properties.SetFloat("_AlbedoAffectEmissive", 1);
            properties.SetColor("_EmissiveColor", new Color(2.10f,2.18f,2.63f));
            properties.SetTexture("_BaseColorMap", channels);
            draw.SetPropertyBlock(properties, 2);
            properties.SetTexture("_BaseColorMap", GiftEffects.Glitch);
            draw.SetPropertyBlock(properties, 0);
            properties.SetColor("_EmissiveColor", new Color(1.15f,1.08f,1.28f));
        }

        internal void Show(MeshRenderer body, int step, Texture wrap)
        {
            if (!root || !body.enabled || !wrap) { Hide(); return; }
            if (!frames[step]) frames[step] = Build(body.localBounds, step);
            root.layer = body.gameObject.layer;
            filter.sharedMesh = frames[step];
            properties.SetTexture("_BaseColorMap", wrap);
            properties.SetTexture("_MainTex", wrap);
            draw.SetPropertyBlock(properties, 1);
            draw.enabled = true;
            if (!root.activeSelf) root.SetActive(true);
        }

        internal void Hide() { if (root && root.activeSelf) root.SetActive(false); }
        internal void Dispose() { if (root) Object.Destroy(root); }
        internal static void Release()
        {
            if (channels) Object.Destroy(channels);
            foreach (var mesh in frames) if (mesh) Object.Destroy(mesh);
        }

        // Only the lower four faces. The lid and bow stay recognizable.
        // Distances and texture islands are fractions of the original gift.
        private static Mesh Build(Bounds bounds, int step)
        {
            var points = new List<Vector3>(144);
            var coords = new List<Vector2>(144);
            var echoes = new List<int>(48);
            var edges = new List<int>(144);
            var transmissions = new List<int>(24);
            for (int side = 0; side < 4; side++)
            {
                var face = side == 0 ? Vector3.up : side == 1 ? Vector3.down :
                    side == 2 ? Vector3.right : Vector3.left;
                var right = Vector3.Cross(face, Vector3.forward);
                float width = Mathf.Abs(face.x) > 0 ? bounds.size.y : bounds.size.x;
                float depth = Mathf.Abs(face.x) > 0 ? bounds.extents.x : bounds.extents.y;
                Vector3 center = bounds.center + face * (depth * .921f);
                center.z = bounds.min.z;
                float middle = side == 0 ? 116 : side == 1 ? 346 : side == 2 ? 574 : 801;
                float direction = side == 0 ? -1 : 1;
                void Band(float y, float h, float x, float end, float shift, bool signal = false, int channel = -1)
                {
                    int i = points.Count;
                    var indices = channel >= 0 ? edges : signal ? transmissions : echoes;
                    var along = right * (width * .91f);
                    var top = Vector3.forward * (bounds.size.z * .612f);
                    float left = x - .5f + shift, last = end - .5f + shift;
                    points.Add(center + along * left + top * y);
                    points.Add(center + along * left + top * (y + h));
                    points.Add(center + along * last + top * (y + h));
                    points.Add(center + along * last + top * y);
                    float u = (middle + direction * 225 * (x - .5f)) / 1024;
                    float u2 = (middle + direction * 225 * (end - .5f)) / 1024;
                    float v = .247f + direction * .49f * (y - .5f);
                    float v2 = v + direction * .49f * h;
                    if (channel >= 0) u = u2 = channel == 0 ? .25f : .75f;
                    coords.Add(new Vector2(u, v));
                    coords.Add(new Vector2(u, v2));
                    coords.Add(new Vector2(u2, v2));
                    coords.Add(new Vector2(u2, v));
                    indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                    indices.Add(i); indices.Add(i+2); indices.Add(i+3);
                }
                // Split the printed question mark itself. Opposite offsets and
                // colored seams make the break readable across the ship.
                void Slice(float y, float height, float dx, bool bleed = false)
                {
                    Band(y, height, 0, 1, dx, bleed);
                    int color = dx < 0 ? 0 : 1;
                    Band(y + height, .011f, 0, .81f, dx * 1.18f, false, color);
                    Band(y - .009f, .009f, .32f, 1, dx * .60f, false, 1 - color);
                }
                switch (step)
                {
                    case 0:
                        Slice(.71f,.082f,-.085f);
                        Slice(.35f,.061f,.06f,true);
                        break;
                    case 1:
                        Slice(.48f,.18f,.145f);
                        Slice(.71f,.07f,-.10f,true);
                        Slice(.13f,.085f,-.065f);
                        break;
                    case 2:
                        Slice(.67f,.16f,-.105f);
                        Slice(.44f,.105f,.17f,true);
                        Slice(.28f,.087f,-.13f);
                        break;
                    case 3:
                        Slice(.39f,.23f,-.16f);
                        Slice(.22f,.067f,.09f,true);
                        Slice(.78f,.085f,.125f);
                        break;
                    case 4:
                        Slice(.58f,.09f,.095f,true);
                        Slice(.26f,.135f,.12f);
                        break;
                    default:
                        Slice(.17f,.046f,-.06f,true);
                        Slice(.62f,.05f,.046f);
                        break;
                }
            }
            var mesh = new Mesh { name = "Signal " + step };
            mesh.SetVertices(points);
            mesh.SetUVs(0, coords);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(echoes, 0);
            mesh.SetTriangles(transmissions, 1);
            mesh.SetTriangles(edges, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
