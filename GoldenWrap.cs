using UnityEngine;
using UnityEngine.Rendering;

namespace CookiesGift
{
    // Keep the game's HDRP shader, lighting, and UVs. Share one foil map
    // between all golden boxes. No extra colliders, lights, network objects, or particle RNG.
    internal sealed class GoldenWrap : MonoBehaviour
    {
        private Vector3[] normals;
        private Vector3 lastNormal;
        private int layer = -1;
        private static Texture2D foil;
        private Mesh stars;
        private MeshRenderer starRenderer;
        private Vector3[] vertices;
        // Local mesh bounds are Z-up. Put highlights on the lid, bow and paper edges.
        private static readonly Vector3[] Anchors =
        {
            new Vector3(-1, -1, .61f), new Vector3(1, -1, .61f),
            new Vector3(1, 1, .61f), new Vector3(-1, 1, .61f),
            new Vector3(-.3f, -.95f, -.4f), new Vector3(.95f, .4f, -.16f),
            new Vector3(.24f, .95f, -.62f), new Vector3(-.95f, -.38f, -.48f),
            new Vector3(-.31f, .12f, .93f), new Vector3(.36f, -.07f, .92f),
            new Vector3(-.57f, -.57f, .62f), new Vector3(.53f, .48f, .62f),
            new Vector3(-1.02f, .52f, .22f), new Vector3(1.02f, -.62f, .36f),
            new Vector3(.61f, 1.02f, .13f), new Vector3(-.47f, -1.02f, .4f)
        };
        private static MaterialPropertyBlock glint;
        private MeshRenderer target;
        private bool wrapped;
        private Color baseColor, emission;
        private float metallic, smoothness, albedoEmission;

        private void Awake() => CookiesGiftBase.Glitter.SettingChanged += SyncGlitter;

        private void SyncGlitter(object sender, System.EventArgs args)
        {
            if (!this) return;
            enabled = wrapped && CookiesGiftBase.Glitter.Value > 0;
            if (enabled && target && !stars)
            {
                CreateGlints();
                starRenderer.enabled = false;
            }
        }

        internal void Apply(MeshRenderer renderer, MaterialPropertyBlock block)
        {
            target = renderer;
            if (!wrapped)
            {
                // Preserve material overrides already applied by other cosmetics.
                var material = renderer.sharedMaterial;
                baseColor = block.HasColor("_BaseColor") ? block.GetColor("_BaseColor") : material.GetColor("_BaseColor");
                emission = block.HasColor("_EmissiveColor") ? block.GetColor("_EmissiveColor") : material.GetColor("_EmissiveColor");
                metallic = block.HasFloat("_Metallic") ? block.GetFloat("_Metallic") : material.GetFloat("_Metallic");
                smoothness = block.HasFloat("_Smoothness") ? block.GetFloat("_Smoothness") : material.GetFloat("_Smoothness");
                albedoEmission = block.HasFloat("_AlbedoAffectEmissive") ? block.GetFloat("_AlbedoAffectEmissive") : material.GetFloat("_AlbedoAffectEmissive");
                wrapped = true;
                SyncGlitter(null, null);
            }
            Texture2D map = foil ? foil : Texture2D.whiteTexture;
            block.SetTexture("_BaseColorMap", map);
            block.SetTexture("_MainTex", map);
            block.SetColor("_BaseColor", foil ? Color.white : new Color(1f, .58f, .08f));
            block.SetFloat("_Metallic", .65f);
            block.SetFloat("_Smoothness", .82f);
            block.SetFloat("_AlbedoAffectEmissive", 1f);
            block.SetColor("_EmissiveColor", new Color(1.16f, 1f, .76f));
        }

        internal void Restore(MaterialPropertyBlock block)
        {
            if (!wrapped)
                return;
            wrapped = false;
            enabled = false;
            block.SetColor("_BaseColor", baseColor);
            block.SetFloat("_Metallic", metallic);
            block.SetFloat("_Smoothness", smoothness);
            block.SetFloat("_AlbedoAffectEmissive", albedoEmission);
            block.SetColor("_EmissiveColor", emission);
        }

        // Pre-baked from the original gold shader input, including the ribbon.
        // No GPU readback or CPU pixel loop on the first golden spawn.
        internal static void LoadFoil()
        {
            if (foil || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;
            try
            {
                using (var stream = typeof(GoldenWrap).Assembly.GetManifestResourceStream("gold-foil.png"))
                using (var reader = new System.IO.BinaryReader(stream))
                {
                    var bytes = reader.ReadBytes((int)stream.Length);
                    foil = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Cookies gold foil" };
                    if (!foil.LoadImage(bytes, true))
                        throw new System.IO.InvalidDataException("Invalid foil image.");
                    CookiesShared.VariantHotbar.Register(foil, "GiftBox", 0);
                }
            }
            catch (System.Exception ex)
            {
                if (foil) Destroy(foil);
                foil = null;
                Debug.LogWarning("[CookiesPresents] Using solid gold: " + ex.Message);
            }
        }

        private void CreateGlints()
        {
            var child = new GameObject("Golden gift glints");
            child.transform.SetParent(target.transform, false);
            stars = new Mesh { name = "Golden gift glints" };
            stars.MarkDynamic();
            vertices = new Vector3[Anchors.Length * 9];
            normals = new Vector3[vertices.Length];
            var bounds = target.localBounds;
            var indices = new int[Anchors.Length * 24];
            for (int i = 0; i < Anchors.Length; i++)
            {
                Vector3 center = bounds.center + Vector3.Scale(bounds.extents, Anchors[i]);
                for (int j = 0; j < 9; j++)
                    vertices[i * 9 + j] = center;
                for (int k = 0; k < 8; k++)
                {
                    int p = i * 24 + k * 3;
                    indices[p] = i * 9;
                    indices[p + 1] = i * 9 + 1 + k;
                    indices[p + 2] = i * 9 + 1 + (k + 1) % 8;
                }
            }
            stars.vertices = vertices;
            stars.triangles = indices;
            // Include the entire pulse at double intensity, even for scaled boxes.
            Vector3 scale = target.transform.lossyScale;
            float minScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            bounds.Expand(.16f / Mathf.Max(.001f, minScale) + .04f * bounds.size.magnitude);
            stars.bounds = bounds;
            child.AddComponent<MeshFilter>().sharedMesh = stars;
            starRenderer = child.AddComponent<MeshRenderer>();
            starRenderer.sharedMaterial = target.sharedMaterial;
            starRenderer.shadowCastingMode = ShadowCastingMode.Off;
            starRenderer.receiveShadows = false;
            if (glint == null)
            {
                glint = new MaterialPropertyBlock();
                glint.SetTexture("_BaseColorMap", Texture2D.whiteTexture);
                glint.SetColor("_EmissiveColor", new Color(4.5f, 3.7f, 2.7f));
            }
            starRenderer.SetPropertyBlock(glint);
        }

        private static readonly Plane[] Frustum = new Plane[6];
        private static int viewFrame = -1;
        private static Camera lastCamera;
        private static Quaternion lastRotation;
        private static Vector3 lastPosition;

        private bool InView(Camera camera)
        {
            if (!camera || !target || !target.enabled || !target.gameObject.activeInHierarchy)
                return false;
            Bounds bounds = target.bounds;
            Transform view = camera.transform;
            Vector3 position = view.position;
            if ((bounds.center - position).sqrMagnitude > 400f)
                return false;

            // One non-allocating frustum calculation shared by all gold boxes in this view.
            Quaternion rotation = view.rotation;
            if (viewFrame != Time.frameCount || lastCamera != camera ||
                rotation != lastRotation || position != lastPosition)
            {
                GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
                viewFrame = Time.frameCount;
                lastCamera = camera;
                lastRotation = rotation;
                lastPosition = position;
            }
            bounds.Expand(.16f);
            return GeometryUtility.TestPlanesAABB(Frustum, bounds);
        }

        private void LateUpdate()
        {
            float intensity = CookiesGiftBase.Glitter.Value;
            var round = StartOfRound.Instance;
            Camera camera = round ? round.activeCamera : null;
            if (!stars || !starRenderer || !(intensity > 0) || !InView(camera))
            {
                if (starRenderer && starRenderer.enabled)
                    starRenderer.enabled = false;
                return;
            }
            if (!starRenderer.enabled)
                starRenderer.enabled = true;
            int currentLayer = target.gameObject.layer;
            if (layer != currentLayer)
                starRenderer.gameObject.layer = layer = currentLayer;

            var network = Unity.Netcode.NetworkManager.Singleton;
            double now = network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
            Transform meshTransform = target.transform, view = camera.transform;
            Vector3 right = meshTransform.InverseTransformVector(view.right);
            Vector3 up = meshTransform.InverseTransformVector(view.up);

            // All sixteen billboards share the same normal. Avoid rebuilding mesh topology.
            Vector3 normal = Vector3.Cross(up, right).normalized;
            if (lastNormal != normal)
            {
                lastNormal = normal;
                for (int i = 0; i < normals.Length; i++)
                    normals[i] = normal;
                stars.normals = normals;
            }
            for (int i = 0; i < Anchors.Length; i++)
            {
                float phase = (float)((now * (2.7 + i * .13) + i * 2.4) % (Mathf.PI * 2));
                float pulse = Mathf.Sin(phase);
                int start = i * 9;
                Vector3 center = vertices[start];
                if (pulse <= 0)
                {
                    for (int k = 1; k <= 8; k++)
                        vertices[start + k] = center;
                    continue;
                }
                float size = (.023f + .008f * (i % 3)) * intensity * pulse * pulse;
                float angle = .25f * Mathf.Cos(phase);
                float sin = Mathf.Sin(angle) * size, cos = Mathf.Cos(angle) * size;
                Vector3 top = .8f * sin * right + cos * up;
                Vector3 side = .8f * cos * right - sin * up;
                const float diagonal = .13435029f; // .19 / sqrt(2)
                Vector3 a = diagonal * (top + side), b = diagonal * (side - top);
                vertices[start + 1] = center + top;
                vertices[start + 2] = center + a;
                vertices[start + 3] = center + side;
                vertices[start + 4] = center + b;
                vertices[start + 5] = center - top;
                vertices[start + 6] = center - a;
                vertices[start + 7] = center - side;
                vertices[start + 8] = center - b;
            }
            stars.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
        }

        private void OnDisable()
        {
            if (starRenderer)
                starRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            CookiesGiftBase.Glitter.SettingChanged -= SyncGlitter;
            if (stars)
                Destroy(stars);
            if (starRenderer)
                Destroy(starRenderer.gameObject);
        }

        internal static void ResetView()
        {
            viewFrame = -1;
            lastCamera = null;
        }

        internal static void Release()
        {
            if (foil) Destroy(foil);
            foil = null;
            lastCamera = null;
            glint = null;
        }
    }
}
