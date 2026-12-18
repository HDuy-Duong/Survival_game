using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Models from the asset packs the designer added, loaded from Assets/Resources/Models:
    /// weapons / tools held in the hand (ithappy Weapons, LowPoly Tools, Low Poly Weapon Series), Imersa Small Town
    /// buildings + furniture (converted from the .blend), the BurgerPiz restaurant, and LPEnviroment trees.
    /// Every loader returns null when a file is missing so the procedural fallback is used instead.
    /// </summary>
    public static class AssetLib
    {
        // ------------------------------------------------------------ materials
        static readonly Dictionary<string, Material> texMats = new Dictionary<string, Material>();

        public static Material TexMat(string res, bool point, float smooth = 0.12f)
        {
            Material m;
            if (texMats.TryGetValue(res, out m) && m != null) return m;
            var tex = Resources.Load<Texture2D>(res);
            if (tex == null) return null;
            if (point) tex.filterMode = FilterMode.Point;
            m = new Material(Mat.Get(Color.white, smooth, tex));
            texMats[res] = m;
            return m;
        }

        /// <summary>Pixel-art textures (Imersa / BurgerPiz) point-filtered, glass see-through, glows emissive.</summary>
        public static void FixMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null) continue;
                    if (m.mainTexture != null) { m.mainTexture.filterMode = FilterMode.Point; m.mainTexture.anisoLevel = 0; }
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("glass"))
                    {
                        if (glassMat == null) glassMat = Mat.Transparent(new Color(0.55f, 0.68f, 0.75f, 0.35f), 0.85f);
                        mats[i] = glassMat; changed = true; continue;
                    }
                    else if (n.Contains("glow") || n.Contains("emissor"))
                    {
                        if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.6f) * 0.6f); }
                    }
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    fixedMats.Add(m);
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
        static readonly HashSet<Material> fixedMats = new HashSet<Material>();
        static Material glassMat;

        static Bounds LocalBounds(GameObject go)
        {
            var root = go.transform;
            bool any = false; var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sm.sharedMesh == null) continue;
                var mb = sm.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(sm.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static void StripPhysicsAndAnim(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var a in go.GetComponentsInChildren<Animation>(true)) a.enabled = false;
        }

        // ------------------------------------------------------------ weapons
        /// <summary>
        /// How each model sits in the hand. fwd = direction (model space) from the handle to the head / muzzle,
        /// up = side that faces up in the grip (for melee: the opposite of the striking edge; for guns: the top),
        /// grip = point (model space, as measured offline) the fist closes around; refLen = model length along 'axis'
        /// as measured offline (to rescale grip if Unity imports the file at another unit scale); len = real length (m).
        /// </summary>
        class WFit
        {
            public string file, tex; public bool point; public Vector3 fwd, up, grip; public float refLen, len; public int axis;
            public WFit(string f, string t, bool pt, Vector3 fw, Vector3 u, Vector3 g, float rl, int ax, float l)
            { file = f; tex = t; point = pt; fwd = fw; up = u; grip = g; refLen = rl; axis = ax; len = l; }
        }

        static readonly Dictionary<string, WFit> Weapons = new Dictionary<string, WFit>
        {
            // grip / extents measured on the meshes exactly as Unity imports them (Monterey > Debug > Dump weapon meshes)
            // ithappy Weapons FREE
            { "axe", new WFit("axe_001", "Tex_ithappy", false, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0.05f, 0), 1.1492f, 1, 0.8f) },
            { "baseball_bat", new WFit("baseball_bat_001", "Tex_ithappy", false, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, -0.15f, 0), 1.1151f, 1, 0.86f) },
            { "hockey_stick", new WFit("hockey_stick_001", "Tex_ithappy", false, new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0f, 0), 1.2623f, 1, 1.25f) },
            { "knife", new WFit("knife_001", "Tex_ithappy", false, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0.02f, 0), 0.553f, 1, 0.3f) },
            { "revolver", new WFit("pistol_001", "Tex_ithappy", false, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.03f, 0.02f), 0.5751f, 2, 0.27f) },
            { "sniper_rifle", new WFit("sniper_rifle_001", "Tex_ithappy", false, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.02f, -0.01f), 1.8132f, 2, 1.15f) },
            // LowPoly - Free Tools Pack (centred on the handle axis; head / tip toward +Y)
            { "hammer", new WFit("ClawHammer", "Tex_tools", true, new Vector3(0, 1, 0), new Vector3(0, 0, -1), new Vector3(0, -0.12f, 0), 0.3784f, 1, 0.33f) },
            { "hatchet", new WFit("CompactAxe", "Tex_tools", true, new Vector3(0, 1, 0), new Vector3(0, 0, -1), new Vector3(0, -0.2f, 0.004f), 0.55f, 1, 0.45f) },
            { "shovel", new WFit("Shovel", "Tex_tools", true, new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, -0.03f, 0), 0.9301f, 1, 0.95f) },
            { "wrench", new WFit("Wrench", "Tex_tools", true, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, -0.08f, 0), 0.2856f, 1, 0.3f) },
            { "screwdriver", new WFit("Screwdriver", "Tex_tools", true, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, -0.01f, 0), 0.312f, 1, 0.22f) },
            // Low Poly Weapon Series (muzzle +Z, top +Y; grip = top of the pistol grip)
            { "assault_rifle", new WFit("AR_X", "Tex_lpw", true, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.0004f, -0.0008f), 0.0123f, 2, 0.92f) },
            { "carbine", new WFit("AR_W", "Tex_lpw", true, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.0004f, -0.0008f), 0.0113f, 2, 0.85f) },
            { "smg", new WFit("AR_W", "Tex_lpw", true, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.0004f, -0.0008f), 0.0113f, 2, 0.62f) },
            { "pistol", new WFit("Pistol_R", "Tex_lpw", true, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.0003f, -0.0005f), 0.0038f, 2, 0.2f) },
            { "shotgun", new WFit("ShotGun_P", "Tex_lpw", true, new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(0, -0.0003f, -0.0012f), 0.0116f, 2, 1.0f) },
            { "grenade", new WFit("Frag_Grenade_A", "Tex_lpw", true, new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(0, 0.0001f, 0), 0.0012f, 1, 0.11f) },
        };

        public static IEnumerable<string> WeaponIds { get { return Weapons.Keys; } }
        public static string WeaponFile(string id) { WFit f; return Weapons.TryGetValue(id, out f) ? f.file : null; }
        public static bool HasWeapon(string id) { return id != null && Weapons.ContainsKey(id); }

        /// <summary>
        /// Instantiates the model of a held item under 'parent' (the hand's grip frame): handle / grip at the origin,
        /// head / muzzle along +Z, striking edge toward -Y (melee) or the top of the gun along +Y. Null if no model.
        /// </summary>
        public static Transform Weapon(string id, Transform parent)
        {
            WFit f;
            if (id == null || !Weapons.TryGetValue(id, out f)) return null;
            var prefab = Resources.Load<GameObject>("Models/Weapons/" + f.file);
            if (prefab == null) return null;
            var holder = new GameObject("Model_" + id).transform;
            holder.SetParent(parent, false);
            var inst = Object.Instantiate(prefab);
            inst.name = f.file;
            StripPhysicsAndAnim(inst);
            inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            var b = LocalBounds(inst);
            float ext = Mathf.Max(1e-5f, b.size[f.axis]);
            float k = ext / f.refLen;                 // Unity units per offline-measured unit
            Vector3 grip = f.grip * k;
            float s = f.len / ext;
            var R = Quaternion.Inverse(Quaternion.LookRotation(f.fwd, f.up));
            inst.transform.SetParent(holder, false);
            inst.transform.localRotation = R;
            inst.transform.localScale = Vector3.one * s;
            inst.transform.localPosition = -(R * grip) * s;
            var mat = TexMat("Models/Weapons/" + f.tex, f.point, 0.25f);
            if (mat != null)
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                    r.sharedMaterials = ms;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            return holder;
        }

        // ------------------------------------------------------------ furniture (Imersa)
        static readonly Dictionary<string, string> Furniture = new Dictionary<string, string>
        {
            { "bed", "F_Bed" }, { "sbed", "F_Bed" }, { "sofa", "F_Sofa" }, { "chair", "F_Chair" }, { "table", "F_Table" },
            { "stove", "F_Stove" }, { "oven", "F_Stove" }, { "fridge", "F_Fridge" }, { "toilet", "F_Toilet" },
            { "desk", "F_OfficeDesk" }, { "tdesk", "F_OfficeDesk" }, { "sdesk", "F_OfficeDesk" }, { "shelf", "F_GrocerShelf" },
            { "regcounter", "F_Checkout" }, { "locker", "F_FileCabinet" }, { "dresser", "F_Nightstand" }, { "trash", "F_TrashCan" },
            { "mailbox1", "F_Mailbox" },
        };
        static readonly Dictionary<string, GameObject> furnCache = new Dictionary<string, GameObject>();

        public static bool HasFurniture(string kind)
        {
            string f;
            if (!Furniture.TryGetValue(kind, out f)) return false;
            return Prefab("Models/Imersa/" + f) != null;
        }

        static GameObject Prefab(string path)
        {
            GameObject g;
            if (furnCache.TryGetValue(path, out g)) return g;
            g = Resources.Load<GameObject>(path);
            furnCache[path] = g;
            return g;
        }

        /// <summary>
        /// Furniture model under 'parent' at local position p (floor height), yaw rot (front = local -Z), stretched to
        /// the footprint (w along X, d along Z) of the procedural piece it replaces. 'counter' undoes the building's
        /// non-uniform scale. Gets a box collider.
        /// </summary>
        public static GameObject PlaceFurniture(string kind, Transform parent, Vector3 p, float rot, Vector2 fp, Vector3 counter)
        {
            string f;
            if (!Furniture.TryGetValue(kind, out f)) return null;
            var prefab = Prefab("Models/Imersa/" + f);
            if (prefab == null) return null;
            var root = new GameObject("F_" + kind).transform;
            root.SetParent(parent, false);
            root.localPosition = p; root.localRotation = Quaternion.Euler(0, rot, 0); root.localScale = counter;
            var inst = Object.Instantiate(prefab);
            StripPhysicsAndAnim(inst);
            inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            var b = LocalBounds(inst);
            float sx = fp.x / Mathf.Max(0.05f, b.size.x), sz = fp.y / Mathf.Max(0.05f, b.size.z);
            float sy = Mathf.Clamp((sx + sz) * 0.5f, 0.75f, 1.3f);
            if (kind == "sbed") sy = 1f;
            inst.transform.SetParent(root, false);
            inst.transform.localScale = new Vector3(sx, sy, sz);
            inst.transform.localPosition = new Vector3(-b.center.x * sx, -b.min.y * sy, -b.center.z * sz);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, b.size.y * sy * 0.5f, 0); bc.size = new Vector3(fp.x, b.size.y * sy, fp.y);
            FixMaterials(inst);
            return root.gameObject;
        }

        // ------------------------------------------------------------ landmark buildings
        class LDef { public string file, fallback, flavor; public float yaw; public Vector2 size; public string[] storage; }
        static readonly Dictionary<string, LDef> Landmarks = new Dictionary<string, LDef>
        {
            { "cottage", new LDef { file = "Models/Imersa/Cottage", fallback = "house1", flavor = "house", yaw = 180, size = new Vector2(9.5f, 15.2f), storage = new[] { "fridge", "wardrobe", "dresser", "medcab", "cardboard" } } },
            { "gstore", new LDef { file = "Models/Imersa/GeneralStore", fallback = "store", flavor = "store", yaw = 180, size = new Vector2(25.2f, 17.3f), storage = new[] { "shelf", "shelf", "shelf", "fridge", "cardboard", "toolbox", "crate", "locker" } } },
            { "church", new LDef { file = "Models/Imersa/Church", fallback = "library", flavor = "library", yaw = 180, size = new Vector2(13.9f, 25.4f), storage = new[] { "chest", "cardboard", "dresser", "medcab", "crate" } } },
            { "burger", new LDef { file = "Models/BurgerPiz/BurgerPiz", fallback = "restaurant", flavor = "restaurant", yaw = 270, size = new Vector2(33.6f, 23.3f), storage = new[] { "fridge", "fridge", "shelf", "cardboard", "sack", "locker", "medcab" } } },
        };

        public static bool IsLandmark(string type) { return type != null && Landmarks.ContainsKey(type); }

        /// <summary>Lot (incl. yard) of a landmark in world metres (after its yaw).</summary>
        public static Vector2 LandmarkLot(string type)
        {
            var d = Landmarks[type];
            return d.size + new Vector2(4.5f, 5f);
        }

        public static string LandmarkFallback(string type) { return Landmarks[type].fallback; }

        public static GameObject PlaceLandmark(string type, float x, float z, int rot, Transform parent)
        {
            var d = Landmarks[type];
            var prefab = Prefab(d.file);
            if (prefab == null) return null;
            float yaw = rot + d.yaw;
            var q = Quaternion.Euler(0, yaw, 0);
            // the model's own (unrotated) half extents, before its fixed yaw
            Vector2 half = (Mathf.Abs(Mathf.DeltaAngle(d.yaw, 90)) < 1 || Mathf.Abs(Mathf.DeltaAngle(d.yaw, 270)) < 1) ? new Vector2(d.size.y, d.size.x) * 0.5f : d.size * 0.5f;
            float y = -999;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
                {
                    var c = new Vector3(x, 0, z) + q * new Vector3(i * half.x * 0.9f, 0, j * half.y * 0.9f);
                    y = Mathf.Max(y, World.H(c.x, c.z));
                }
            var go = new GameObject("Landmark_" + type);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y - 0.05f, z);
            go.transform.rotation = q;
            var inst = Object.Instantiate(prefab, go.transform, false);
            inst.name = "model";
            StripPhysicsAndAnim(inst);
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (!mf.name.StartsWith("Deco")) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
                else { var r = mf.GetComponent<MeshRenderer>(); if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                mf.gameObject.isStatic = true;
            }
            FixMaterials(inst);
            // foundation under the floor so a slope never shows a gap
            var b = LocalBounds(inst);
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(plinth.GetComponent<Collider>());
            plinth.name = "foundation";
            plinth.transform.SetParent(go.transform, false);
            plinth.transform.localPosition = new Vector3(b.center.x, -1.5f, b.center.z);
            plinth.transform.localScale = new Vector3(b.size.x - 0.1f, 3.05f, b.size.z - 0.1f);
            plinth.GetComponent<Renderer>().sharedMaterial = Mat.Get("#77736b");

            var lm = go.AddComponent<LandmarkLoot>();
            lm.flavor = d.flavor; lm.storage = d.storage; lm.local = b;
            var rr = new Rect(0, 0, 0, 0);
            var c0 = go.transform.TransformPoint(new Vector3(b.min.x - 2, 0, b.min.z - 2)); var c1 = go.transform.TransformPoint(new Vector3(b.max.x + 2, 0, b.max.z + 2));
            rr = Rect.MinMaxRect(Mathf.Min(c0.x, c1.x), Mathf.Min(c0.z, c1.z), Mathf.Max(c0.x, c1.x), Mathf.Max(c0.z, c1.z));
            Props.Footprints.Add(rr);
            return go;
        }

        // ------------------------------------------------------------ trees (LPEnviroment)
        public class TreeModel { public Mesh mesh; public Material[] mats; public Quaternion fix; public float scale; public float height; }

        /// <summary>Tree mesh (LOD1 when present) with double-sided cut-out leaves, normalised to 'height' metres.</summary>
        public static TreeModel Tree(string file, string leaves, string bark, float height)
        {
            var prefab = Resources.Load<GameObject>("Models/Trees/" + file);
            if (prefab == null) return null;
            MeshFilter best = null;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.StartsWith("bb")) continue;
                if (best == null || mf.name.Contains("LOD1")) best = mf;
            }
            if (best == null) return null;
            var src = best.sharedMesh;
            var rend = best.GetComponent<MeshRenderer>();
            var srcMats = rend != null ? rend.sharedMaterials : new Material[0];
            Mesh m = src;
            try { m = DoubleSidedLeaves(src, srcMats); } catch (System.Exception) { m = src; }
            var tm = new TreeModel { mesh = m };
            var leafM = LeafMat(leaves); var barkM = TexMat("Models/Trees/" + bark, false, 0.05f) ?? Mat.Get("#4a3d33");
            tm.mats = new Material[m.subMeshCount];
            for (int i = 0; i < tm.mats.Length; i++)
            {
                string n = i < srcMats.Length && srcMats[i] != null ? srcMats[i].name.ToLowerInvariant() : "";
                if (!n.Contains("bark") && !n.Contains("lea")) n = i == 1 ? "bark" : "leaves";   // pack order: leaves, bark
                tm.mats[i] = n.Contains("bark") ? barkM : leafM ?? Mat.Get("#4a6436");
            }
            // Z-up meshes (axis conversion not baked) stand up with -90 on X
            var bs = m.bounds;
            bool zUp = bs.size.z > bs.size.y * 1.15f && bs.min.z > -bs.size.z * 0.2f;
            tm.fix = zUp ? Quaternion.Euler(-90, 0, 0) : Quaternion.identity;
            float h = zUp ? bs.max.z : bs.max.y;
            tm.scale = height / Mathf.Max(0.01f, h);
            tm.height = height;
            return tm;
        }

        static Material LeafMat(string tex)
        {
            Material m;
            string key = "leaf:" + tex;
            if (texMats.TryGetValue(key, out m) && m != null) return m;
            var t = Resources.Load<Texture2D>("Models/Trees/" + tex);
            if (t == null) return null;
            m = new Material(Mat.Get(Color.white, 0.05f, t));
            m.color = new Color(0.82f, 0.9f, 0.78f);
            if (!Mat.URP)
            {
                m.SetFloat("_Mode", 1);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetInt("_ZWrite", 1);
            }
            else { m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); }
            m.SetFloat("_Cutoff", 0.45f);
            m.renderQueue = 2450;
            m.enableInstancing = true;
            texMats[key] = m;
            return m;
        }

        /// <summary>Copies the mesh and adds back faces to the leaf submeshes (the Standard shader culls back faces).</summary>
        static Mesh DoubleSidedLeaves(Mesh src, Material[] mats)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv;
            var verts = new List<Vector3>(v); var norms = new List<Vector3>(n.Length == v.Length ? n : new Vector3[v.Length]); var uvs = new List<Vector2>(uv.Length == v.Length ? uv : new Vector2[v.Length]);
            var subs = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                string name = s < mats.Length && mats[s] != null ? mats[s].name.ToLowerInvariant() : "";
                if (!name.Contains("bark") && !name.Contains("lea")) name = s == 1 ? "bark" : "leaves";
                if (!name.Contains("lea")) { subs.Add(tris); continue; }
                var map = new Dictionary<int, int>();
                var outT = new List<int>(tris);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = Dup(tris[i], map, verts, norms, uvs), b = Dup(tris[i + 1], map, verts, norms, uvs), c = Dup(tris[i + 2], map, verts, norms, uvs);
                    outT.Add(a); outT.Add(c); outT.Add(b);
                }
                subs.Add(outT.ToArray());
            }
            var m = new Mesh { name = src.name + "_2s" };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            return m;
        }

        static int Dup(int i, Dictionary<int, int> map, List<Vector3> v, List<Vector3> n, List<Vector2> uv)
        {
            int j;
            if (map.TryGetValue(i, out j)) return j;
            j = v.Count; v.Add(v[i]); n.Add(-n[i]); uv.Add(uv[i]);
            map[i] = j;
            return j;
        }
    }

    /// <summary>Storage inside a landmark building (searchable crates / fridges / shelves placed on free floor spots when the player comes near).</summary>
    public class LandmarkLoot : MonoBehaviour
    {
        public string flavor; public string[] storage; public Bounds local;
        bool done; float t;

        void Update()
        {
            if (done) return;
            t -= Time.deltaTime; if (t > 0) return; t = 0.5f;
            var p = Player.I; if (p == null) return;
            if ((p.Pos - transform.position).magnitude > 70f) return;
            done = true;
            Physics.SyncTransforms();
            var R = new System.Random(Mathf.Abs((int)(transform.position.x * 31 + transform.position.z * 17)));
            var spots = new List<Vector3>();
            for (int k = 0; k < 160 && spots.Count < storage.Length; k++)
            {
                float lx = Mathf.Lerp(local.min.x + 1.2f, local.max.x - 1.2f, (float)R.NextDouble());
                float lz = Mathf.Lerp(local.min.z + 1.2f, local.max.z - 1.2f, (float)R.NextDouble());
                Vector3 top = transform.TransformPoint(new Vector3(lx, 2.2f, lz));
                RaycastHit hit;
                if (!Physics.Raycast(top, Vector3.down, out hit, 2.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y > transform.position.y + 0.6f) continue;           // on furniture / a counter: skip
                if (Physics.CheckSphere(hit.point + Vector3.up * 0.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool far = true; foreach (var s in spots) if ((s - hit.point).sqrMagnitude < 9f) { far = false; break; }
                if (!far) continue;
                spots.Add(hit.point);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                string kind = storage[i];
                var g = new GameObject("Storage_" + kind);
                g.transform.SetParent(transform, true);
                g.transform.position = spots[i];
                g.transform.rotation = Quaternion.Euler(0, R.Next(4) * 90, 0);
                var model = AssetLib.PlaceFurniture(kind, g.transform, Vector3.zero, 0, BB.Fp(kind), Vector3.one);
                if (model == null)
                {
                    var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.SetParent(g.transform, false);
                    var fp = BB.Fp(kind);
                    float h = kind == "crate" || kind == "chest" ? 0.6f : kind == "cardboard" ? 0.45f : kind == "sack" ? 0.5f : 0.9f;
                    box.transform.localScale = new Vector3(Mathf.Min(fp.x, 1.2f), h, Mathf.Min(fp.y, 0.8f));
                    box.transform.localPosition = new Vector3(0, h / 2, 0);
                    box.GetComponent<Renderer>().sharedMaterial = Mat.Get(kind == "cardboard" ? "#b08a5a" : kind == "crate" ? "#8a6a48" : kind == "medcab" ? "#d8d8d2" : kind == "toolbox" ? "#a33a2e" : kind == "sack" ? "#a89870" : "#6e5038");
                }
                var l = g.AddComponent<Lootable>();
                l.lootType = kind; l.flavor = flavor; l.label = Lootable.StorageName(kind); l.radius = 1.4f;
            }
        }
    }
}
