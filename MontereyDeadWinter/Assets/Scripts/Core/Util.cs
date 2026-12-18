using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MDW
{
    /// <summary>Value noise + helpers (deterministic, no assets needed).</summary>
    public static class N
    {
        static float Hash(int x, int z)
        {
            unchecked
            {
                int h = x * 374761393 + z * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        public static float Value(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float xf = x - xi, zf = z - zi;
            float u = xf * xf * (3 - 2 * xf), v = zf * zf * (3 - 2 * zf);
            float a = Hash(xi, zi), b = Hash(xi + 1, zi), c = Hash(xi, zi + 1), d = Hash(xi + 1, zi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        public static float Fbm(float x, float z)
        {
            return Value(x, z) * 0.5f + Value(x * 2.03f + 17f, z * 2.03f) * 0.25f + Value(x * 4.1f, z * 4.1f + 31f) * 0.125f;
        }

        public static float SStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        public static Color Hex(string h)
        {
            Color c;
            ColorUtility.TryParseHtmlString(h, out c);
            return c;
        }
    }

    /// <summary>Material factory that works in Built-in and URP.</summary>
    public static class Mat
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Shader lit;
        public static bool URP;

        static void Init()
        {
            if (lit != null) return;
            URP = GraphicsSettings.currentRenderPipeline != null;
            if (URP) lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Diffuse");
        }

        public static void Reset() { cache.Clear(); }

        public static Material Get(Color c, float smooth = 0.08f, Texture tex = null)
        {
            Init();
            string key = ColorUtility.ToHtmlStringRGBA(c) + smooth.ToString("0.00") + (tex != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tex).ToString() : "");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(lit);
            m.color = c;
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            cache[key] = m;
            return m;
        }

        public static Material Get(string hex, float smooth = 0.08f) { return Get(N.Hex(hex), smooth); }

        public static Material Emissive(Color c, Color e)
        {
            var m = new Material(Get(c));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", e);
            return m;
        }

        public static Material Transparent(Color c, float smooth)
        {
            Init();
            var m = new Material(lit);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (URP)
            {
                m.SetFloat("_Surface", 1);
                m.SetFloat("_Blend", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                m.SetFloat("_Mode", 3);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
            }
            m.SetInt("_SrcBlend", (int)BlendMode.One);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            return m;
        }

        static Material invisible;
        /// <summary>Fully transparent (hides a submesh of a skinned model, e.g. a beard the outfit doesn't want).</summary>
        public static Material Invisible()
        {
            if (invisible != null) return invisible;
            invisible = Transparent(new Color(0, 0, 0, 0), 0f);
            if (!URP)
            {
                invisible.SetFloat("_Mode", 2);
                invisible.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                invisible.EnableKeyword("_ALPHABLEND_ON");
                invisible.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            }
            if (invisible.HasProperty("_Glossiness")) invisible.SetFloat("_Glossiness", 0);
            if (invisible.HasProperty("_SpecularHighlights")) invisible.SetFloat("_SpecularHighlights", 0);
            invisible.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); invisible.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            return invisible;
        }

        public static Material Unlit(Color c)
        {
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            var m = new Material(sh);
            m.color = c;
            return m;
        }
    }

    /// <summary>Builds flat-shaded low-poly meshes from primitives, one submesh per material.</summary>
    public class MB
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly Dictionary<Material, List<int>> tris = new Dictionary<Material, List<int>>();
        readonly List<Material> order = new List<Material>();
        public float uvScale = 0.25f;

        public int VertexCount { get { return v.Count; } }

        List<int> T(Material m)
        {
            List<int> l;
            if (!tris.TryGetValue(m, out l)) { l = new List<int>(); tris[m] = l; order.Add(m); }
            return l;
        }

        /// <summary>Adds a triangle; winding is fixed so the face points away from 'inside'.</summary>
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 nn = Vector3.Cross(b - a, c - a);
            if (nn.sqrMagnitude < 1e-12f) return;
            Vector3 cen = (a + b + c) / 3f;
            if (Vector3.Dot(nn, cen - inside) < 0) { var t = b; b = c; c = t; nn = -nn; }
            nn.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(nn); n.Add(nn); n.Add(nn);
            // planar uv by dominant axis
            float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
            uv.Add(UV(a, ax, ay, az)); uv.Add(UV(b, ax, ay, az)); uv.Add(UV(c, ax, ay, az));
            var l = T(m); l.Add(i); l.Add(i + 1); l.Add(i + 2);
        }

        public void TriUp(Material m, Vector3 a, Vector3 b, Vector3 c)
        {
            Tri(m, a, b, c, (a + b + c) / 3f - Vector3.up);
        }

        Vector2 UV(Vector3 p, float ax, float ay, float az)
        {
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) * uvScale;
            if (ax >= az) return new Vector2(p.z, p.y) * uvScale;
            return new Vector2(p.x, p.y) * uvScale;
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Tri(m, a, b, c, inside);
            Tri(m, a, c, d, inside);
        }

        /// <summary>Box centred at 'center' (local), size, rotated around Y by rotY degrees.</summary>
        public void Box(Material m, Vector3 center, Vector3 size, float rotY = 0f)
        {
            Box(m, Matrix4x4.TRS(center, Quaternion.Euler(0, rotY, 0), size));
        }

        public void Box(Material m, Matrix4x4 M)
        {
            Vector3[] c = new Vector3[8];
            int k = 0;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        c[k++] = M.MultiplyPoint3x4(new Vector3(x * 0.5f, y * 0.5f, z * 0.5f));
            Vector3 cen = M.MultiplyPoint3x4(Vector3.zero);
            // index = (x?4:0)+(y?2:0)+(z?1:0)
            Quad(m, c[0], c[1], c[3], c[2], cen); // -x
            Quad(m, c[4], c[5], c[7], c[6], cen); // +x
            Quad(m, c[0], c[1], c[5], c[4], cen); // -y
            Quad(m, c[2], c[3], c[7], c[6], cen); // +y
            Quad(m, c[0], c[2], c[6], c[4], cen); // -z
            Quad(m, c[1], c[3], c[7], c[5], cen); // +z
        }

        /// <summary>Cylinder / cone (r1=0) standing on 'b'.</summary>
        public void Cyl(Material m, Vector3 b, float r0, float r1, float h, int seg, bool caps = true, float rot = 0f)
        {
            Vector3 top = b + Vector3.up * h;
            for (int i = 0; i < seg; i++)
            {
                float a0 = rot + i * Mathf.PI * 2 / seg, a1 = rot + (i + 1) * Mathf.PI * 2 / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 p0 = b + d0 * r0, p1 = b + d1 * r0, q0 = top + d0 * r1, q1 = top + d1 * r1;
                Vector3 inside = b + Vector3.up * (h * 0.5f);
                if (r1 > 0.001f) Quad(m, p0, p1, q1, q0, inside); else Tri(m, p0, p1, top, inside);
                if (caps)
                {
                    Tri(m, b, p0, p1, b + Vector3.up);
                    if (r1 > 0.001f) Tri(m, top, q0, q1, top - Vector3.up);
                }
            }
        }

        /// <summary>Gable roof prism: ridge along local X.</summary>
        public void Prism(Material m, Vector3 baseCenter, float w, float d, float h, float rotY = 0f)
        {
            var R = Matrix4x4.TRS(baseCenter, Quaternion.Euler(0, rotY, 0), Vector3.one);
            Vector3 a = R.MultiplyPoint3x4(new Vector3(-w / 2, 0, -d / 2));
            Vector3 b = R.MultiplyPoint3x4(new Vector3(w / 2, 0, -d / 2));
            Vector3 c = R.MultiplyPoint3x4(new Vector3(w / 2, 0, d / 2));
            Vector3 e = R.MultiplyPoint3x4(new Vector3(-w / 2, 0, d / 2));
            Vector3 t0 = R.MultiplyPoint3x4(new Vector3(-w / 2, h, 0));
            Vector3 t1 = R.MultiplyPoint3x4(new Vector3(w / 2, h, 0));
            Vector3 cen = R.MultiplyPoint3x4(new Vector3(0, h * 0.33f, 0));
            Quad(m, a, b, t1, t0, cen);
            Quad(m, e, c, t1, t0, cen);
            Tri(m, a, e, t0, cen);
            Tri(m, b, c, t1, cen);
            Quad(m, a, b, c, e, cen);
        }

        /// <summary>Hip roof: four sloped faces, ridge along the longer axis.</summary>
        public void Hip(Material m, Vector3 c, float w, float d, float h)
        {
            Vector3 a = c + new Vector3(-w / 2, 0, -d / 2), b = c + new Vector3(w / 2, 0, -d / 2), e = c + new Vector3(w / 2, 0, d / 2), f = c + new Vector3(-w / 2, 0, d / 2);
            Vector3 t0, t1;
            if (w >= d) { float r = (w - d) / 2; t0 = c + new Vector3(-r, h, 0); t1 = c + new Vector3(r, h, 0); }
            else { float r = (d - w) / 2; t0 = c + new Vector3(0, h, -r); t1 = c + new Vector3(0, h, r); }
            Vector3 cen = c + Vector3.up * h * 0.3f;
            if (w >= d)
            {
                Quad(m, a, b, t1, t0, cen); Quad(m, f, e, t1, t0, cen); Tri(m, a, f, t0, cen); Tri(m, b, e, t1, cen);
            }
            else
            {
                Quad(m, a, f, t1, t0, cen); Quad(m, b, e, t1, t0, cen); Tri(m, a, b, t0, cen); Tri(m, f, e, t1, cen);
            }
            Quad(m, a, b, e, f, cen);
        }

        /// <summary>Thin segment (box) between two points.</summary>
        public void Seg(Material m, Vector3 p0, Vector3 p1, float thick)
        {
            Vector3 d = p1 - p0;
            if (d.sqrMagnitude < 1e-6f) return;
            Box(m, Matrix4x4.TRS((p0 + p1) / 2, Quaternion.LookRotation(d), new Vector3(thick, thick, d.magnitude)));
        }

        public Mesh Build(out Material[] mats)
        {
            var mesh = new Mesh();
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++) mesh.SetTriangles(tris[order[i]], i);
            mesh.RecalculateBounds();
            mats = order.ToArray();
            return mesh;
        }

        public GameObject Make(string name, Transform parent, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Material[] mats;
            var mesh = Build(out mats);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Input shim: legacy Input Manager or new Input System, whichever is active.</summary>
    public static class GIn
    {
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
        public static bool Key(KeyCode k) { return Input.GetKey(k); }
        public static bool Down(KeyCode k) { return Input.GetKeyDown(k); }
        public static bool Mouse(int b) { return Input.GetMouseButton(b); }
        public static bool MouseDown(int b) { return Input.GetMouseButtonDown(b); }
        public static Vector2 MouseDelta() { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f; }
        public static float Scroll() { return Input.mouseScrollDelta.y; }
#else
        static UnityEngine.InputSystem.Key Map(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.W: return UnityEngine.InputSystem.Key.W;
                case KeyCode.UpArrow: return UnityEngine.InputSystem.Key.UpArrow;
                case KeyCode.DownArrow: return UnityEngine.InputSystem.Key.DownArrow;
                case KeyCode.LeftArrow: return UnityEngine.InputSystem.Key.LeftArrow;
                case KeyCode.RightArrow: return UnityEngine.InputSystem.Key.RightArrow;
                case KeyCode.A: return UnityEngine.InputSystem.Key.A;
                case KeyCode.S: return UnityEngine.InputSystem.Key.S;
                case KeyCode.D: return UnityEngine.InputSystem.Key.D;
                case KeyCode.E: return UnityEngine.InputSystem.Key.E;
                case KeyCode.G: return UnityEngine.InputSystem.Key.G;
                case KeyCode.Q: return UnityEngine.InputSystem.Key.Q;
                case KeyCode.R: return UnityEngine.InputSystem.Key.R;
                case KeyCode.F: return UnityEngine.InputSystem.Key.F;
                case KeyCode.I: return UnityEngine.InputSystem.Key.I;
                case KeyCode.V: return UnityEngine.InputSystem.Key.V;
                case KeyCode.M: return UnityEngine.InputSystem.Key.M;
                case KeyCode.Tab: return UnityEngine.InputSystem.Key.Tab;
                case KeyCode.Space: return UnityEngine.InputSystem.Key.Space;
                case KeyCode.LeftShift: return UnityEngine.InputSystem.Key.LeftShift;
                case KeyCode.Escape: return UnityEngine.InputSystem.Key.Escape;
                default: return UnityEngine.InputSystem.Key.None;
            }
        }
        public static bool Key(KeyCode k) { var kb = UnityEngine.InputSystem.Keyboard.current; var m = Map(k); return kb != null && m != UnityEngine.InputSystem.Key.None && kb[m].isPressed; }
        public static bool Down(KeyCode k) { var kb = UnityEngine.InputSystem.Keyboard.current; var m = Map(k); return kb != null && m != UnityEngine.InputSystem.Key.None && kb[m].wasPressedThisFrame; }
        static UnityEngine.InputSystem.Controls.ButtonControl Btn(int b) { var ms = UnityEngine.InputSystem.Mouse.current; if (ms == null) return null; return b == 0 ? ms.leftButton : b == 1 ? ms.rightButton : ms.middleButton; }
        public static bool Mouse(int b) { var c = Btn(b); return c != null && c.isPressed; }
        public static bool MouseDown(int b) { var c = Btn(b); return c != null && c.wasPressedThisFrame; }
        public static Vector2 MouseDelta() { var ms = UnityEngine.InputSystem.Mouse.current; return ms == null ? Vector2.zero : ms.delta.ReadValue() * 0.5f; }
        public static float Scroll() { var ms = UnityEngine.InputSystem.Mouse.current; return ms == null ? 0 : ms.scroll.ReadValue().y / 120f; }
#endif
    }
}
