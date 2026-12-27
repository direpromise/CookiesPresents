using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CookiesGift
{
    internal sealed class DiamondCut
    {
        private static Mesh cut;
        private readonly GameObject root;
        private readonly MeshRenderer jewels;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private static readonly int Emission = Shader.PropertyToID("_EmissiveColor");

        internal DiamondCut(MeshRenderer body)
        {
            if (!cut) cut = Build(body.localBounds);
            root = new GameObject("Cut stones");
            root.SetActive(false);
            root.transform.SetParent(body.transform, false);
            root.AddComponent<MeshFilter>().sharedMesh = cut;
            jewels = root.AddComponent<MeshRenderer>();
            jewels.sharedMaterial = body.sharedMaterial;
            jewels.shadowCastingMode = ShadowCastingMode.Off;
            jewels.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            jewels.receiveShadows = false;
            properties.SetTexture("_BaseColorMap", GiftEffects.Diamond);
            properties.SetFloat("_Metallic", .62f);
            properties.SetFloat("_Smoothness", .905f);
            properties.SetFloat("_AlbedoAffectEmissive", 1f);
        }

        internal void Show(MeshRenderer body, Color light)
        {
            if (!root || !jewels) return;
            if (root.layer != body.gameObject.layer) root.layer = body.gameObject.layer;
            properties.SetColor(Emission, light);
            jewels.SetPropertyBlock(properties);
            if (!jewels.enabled) jewels.enabled = true;
            if (!root.activeSelf) root.SetActive(true);
        }

        internal void Hide() { if (root && root.activeSelf) root.SetActive(false); }
        internal void Dispose() { if (root) Object.Destroy(root); }
        internal static void Release() { if (cut) Object.Destroy(cut); }

        // One shared, shallow crown mesh for the close-up reflections.
        // The same pavé texture remains underneath at any distance.
        private static Mesh Build(Bounds box)
        {
            // Only alternate stones get a raised crown. The others use the
            // baked facets. One shared mesh, with no extra objects per stone.
            const int count = 4 * 2 * 20 * 5 * 4 * 3;
            var vertices = new List<Vector3>(count);
            var uv = new List<Vector2>(count);
            var tris = new List<int>(count);
            for (int face = 0; face < 4; face++)
            {
                Vector3 n = face == 0 ? Vector3.up : face == 1 ? Vector3.down :
                    face == 2 ? Vector3.right : Vector3.left;
                Vector3 right = Vector3.Cross(n, Vector3.forward);
                float middle = face == 0 ? 116 : face == 1 ? 346 : face == 2 ? 574 : 801;
                float direction = face == 0 ? -1 : 1;
                float side = box.size.x * .915f;
                Vector3 basePoint = box.center + n * (side * .5f + .01f);
                basePoint.z = box.min.z + box.size.z * .612f;
                var down = Vector3.back * (box.size.z * .612f);
                void Point(float u, float v, float height)
                {
                    tris.Add(vertices.Count);
                    vertices.Add(basePoint + right * ((u-.5f)*side) + down*v + n*(height*side));
                    uv.Add(new Vector2((middle + direction*228f*(u-.5f))/1024f,
                        .24707f + direction*.49414f*(.5f-v)));
                }
                for (int row=0; row<20; row++)
                for (int col=(face+row/2)&1; col<10; col+=2)
                for (int half=0; half<2; half++)
                {
                    float u=.059f+.034f*(col+.5f*(row&1));
                    if (u>.37f) continue;
                    if (half>0) u=1f-u;
                    float v=.072f+.045f*row;
                    float phase=(col*7 + half*13 + face*17 + row*3)*.37f;
                    for (int i=0; i<4; i++)
                    {
                        float a=phase+i*(Mathf.PI/2);
                        float b=phase+(i+1)*(Mathf.PI/2);
                        Point(u,v,.005f);
                        Point(u+.0155f*Mathf.Cos(a),v+.020f*Mathf.Sin(a),0);
                        Point(u+.0155f*Mathf.Cos(b),v+.020f*Mathf.Sin(b),0);
                    }
                }
            }
            var mesh = new Mesh { name = "Diamond pavé" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
