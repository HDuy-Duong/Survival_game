using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>What a character is wearing, by slot (built from the player's equipment or a zombie's outfit).</summary>
    public class Look
    {
        // top: 0 bare, 1 t-shirt, 2 tank top, 3 long-sleeve shirt, 4 open jacket, 5 raincoat, 6 vest, 7 body armor, 8 hoodie
        public int top; public Color topC = Color.gray, innerC = N.Hex("#cfcac0");
        // bottom: 0 underwear, 1 trousers, 2 shorts, 3 dress
        public int bottom; public Color bottomC = Color.gray;
        // feet: 0 barefoot, 1 shoes, 2 sneakers, 3 boots
        public int feet; public Color feetC = N.Hex("#2a2622");
        public Color gloves = Color.clear;
        public string headId; public Color headC;
        public string backId; public Color backC;
        public bool hip, watch, glasses, blood, toolBelt;
        public int glassesModel = 1;

        public string Sig()
        {
            return top + ColorUtility.ToHtmlStringRGB(topC) + ColorUtility.ToHtmlStringRGB(innerC) + "|" + bottom + ColorUtility.ToHtmlStringRGB(bottomC) + "|" + feet + ColorUtility.ToHtmlStringRGB(feetC)
                + "|" + ColorUtility.ToHtmlStringRGBA(gloves) + "|" + headId + ColorUtility.ToHtmlStringRGB(headC) + "|" + backId + ColorUtility.ToHtmlStringRGB(backC) + hip + watch + glasses + blood + toolBelt;
        }

        static Color C(ItemStack s, string fallback) { return N.Hex(s != null && !string.IsNullOrEmpty(s.col) ? s.col : fallback); }

        /// <summary>The player's visible clothes come from the equipment slots.</summary>
        public static Look FromInventory(Inventory inv, bool glasses)
        {
            var l = new Look { glasses = glasses };
            var b = inv.eq["body"];
            if (b != null)
                switch (b.id)
                {
                    case "tshirt": l.top = 1; break;
                    case "tank_top": l.top = 2; break;
                    case "shirt": l.top = 3; break;
                    case "jacket": l.top = 4; break;
                    case "raincoat": l.top = 5; break;
                    case "vest": l.top = 6; l.innerC = N.Hex("#5d6066"); break;
                    case "body_armor": l.top = 7; l.innerC = N.Hex("#5a5e48"); break;
                    default: l.top = 1; break;
                }
            l.topC = C(b, "#7d9ad6");
            var g = inv.eq["legs"];
            if (g != null) l.bottom = g.id == "shorts" ? 2 : g.id == "dress" ? 3 : 1;
            l.bottomC = C(g, g != null && g.id == "jeans" ? "#3e4c63" : "#4a3d35");
            var f = inv.eq["feet"];
            if (f != null) l.feet = f.id == "sneakers" ? 2 : f.id == "boots" || f.id == "hiking_boots" ? 3 : 1;
            l.feetC = C(f, "#3a332e");
            var h = inv.eq["hands"]; if (h != null) l.gloves = C(h, "#2b2b2e");
            var hd = inv.eq["head"]; if (hd != null) { l.headId = hd.id; l.headC = C(hd, "#3b3f45"); }
            var bk = inv.eq["back"]; if (bk != null) { l.backId = bk.id; l.backC = C(bk, "#5a4632"); }
            var hp = inv.eq["hip"]; if (hp != null) l.hip = true;
            l.watch = inv.eq["wrist"] != null;
            return l;
        }

        /// <summary>Zombies and corpses: the outfit types of the Zomboid sheets turned into clothes.</summary>
        public static Look FromOutfit(Outfit o)
        {
            var l = new Look { topC = o.shirt, bottomC = o.pants, feetC = o.shoeL, blood = o.blood, glasses = o.glasses, glassesModel = o.glassesModel, toolBelt = o.toolBelt };
            l.top = o.hood ? 8 : o.openJacket ? 4 : o.longSleeves ? 3 : 1;
            if (o.inner.a > 0) l.innerC = o.inner;
            if (o.vest.a > 0) { l.top = o.hat == 3 ? 7 : 6; l.topC = o.vest; l.innerC = o.shirt; }
            l.bottom = 1; l.feet = 1;
            if (o.hat == 1) { l.headId = "hard_hat"; l.headC = o.hatColor; }
            else if (o.hat == 2) { l.headId = "cap"; l.headC = o.hatColor; }
            else if (o.hat == 3) { l.headId = "army_helmet"; l.headC = o.hatColor; l.feet = 3; }
            return l;
        }
    }

    public partial class Body
    {
        // ---------------------------------------------------------------- mesh analysis
        Mesh srcMesh; bool readable;
        Vector3[] mv, mn, rp; BoneWeight[] bw; string[] dom; int[][] subTris; Transform[] smrBones; float unit = 1f;
        float chestY = 1.3f, chestFront = 0.12f, chestBack = -0.12f, torsoHalfW = 0.18f, thighY = 0.9f, kneeY = 0.5f, ankleY = 0.1f, footBottom;
        float headBase = 1.55f, headTop = 1.8f, headFront = 0.1f, headBack = -0.1f, headHalfW = 0.1f; Vector3 eyePos = new Vector3(0, 1.66f, 0.1f);
        float handLen = 0.17f;
        readonly List<GameObject> lookObjs = new List<GameObject>();
        public Look look; string lookSig; int lookLayer = -1;
        Transform handRP, handLP;
        Color skinC;

        static bool Arm(string n) { return n.StartsWith("upper_arm") || n.StartsWith("forearm") || n.StartsWith("shoulder"); }
        static bool Torso(string n) { return n == "spine" || n == "spine.001" || n == "spine.002" || n == "spine.003"; }
        static bool HeadB(string n) { return n == "spine.005" || n == "spine.006" || n == "spine.004"; }
        static bool Leg(string n) { return n.StartsWith("thigh") || n.StartsWith("shin") || n.StartsWith("pelvis."); }

        int Sub(string name) { if (subName != null) for (int i = 0; i < subName.Length; i++) if (subName[i] == name) return i; return -1; }

        /// <summary>Read the model's mesh once: rest position, main bone and smoothed normal of every vertex, plus body measurements.</summary>
        void Analyze(Dictionary<string, Transform> all)
        {
            srcMesh = skinMesh.sharedMesh;
            readable = srcMesh != null && srcMesh.isReadable;
            if (!readable) return;
            mv = srcMesh.vertices; var nrm = srcMesh.normals; bw = srcMesh.boneWeights;
            var bp = srcMesh.bindposes; smrBones = skinMesh.bones;
            if (bw == null || bw.Length != mv.Length || smrBones == null || smrBones.Length == 0) { readable = false; return; }
            int n = mv.Length;
            rp = new Vector3[n]; dom = new string[n]; mn = new Vector3[n];
            var sz = srcMesh.bounds.size; unit = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)) / 1.8f;
            if (unit <= 0) unit = 1;
            float q = 2000f / Mathf.Max(0.0001f, unit * 1.8f);
            var sum = new Dictionary<Vector3Int, Vector3>();
            for (int v = 0; v < n; v++)
            {
                int bi = bw[v].boneIndex0;
                var b = bi >= 0 && bi < smrBones.Length ? smrBones[bi] : null;
                if (b == null) { rp[v] = Vector3.zero; dom[v] = ""; continue; }
                var w = b.localToWorldMatrix.MultiplyPoint3x4(bp[bi].MultiplyPoint3x4(mv[v]));
                rp[v] = skin.InverseTransformPoint(w); dom[v] = b.name;
                var key = new Vector3Int(Mathf.RoundToInt(mv[v].x * q), Mathf.RoundToInt(mv[v].y * q), Mathf.RoundToInt(mv[v].z * q));
                Vector3 acc0; sum.TryGetValue(key, out acc0); sum[key] = acc0 + (nrm != null && nrm.Length == n ? nrm[v] : Vector3.zero);
            }
            for (int v = 0; v < n; v++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(mv[v].x * q), Mathf.RoundToInt(mv[v].y * q), Mathf.RoundToInt(mv[v].z * q));
                mn[v] = sum[key].normalized;
            }
            subTris = new int[srcMesh.subMeshCount][];
            for (int s = 0; s < subTris.Length; s++) subTris[s] = srcMesh.GetTriangles(s);

            // measurements (skin frame, metres)
            System.Func<string, float> BY = nm => { Transform t; return all.TryGetValue(nm, out t) ? skin.InverseTransformPoint(t.position).y : 0; };
            thighY = BY("thigh.L"); kneeY = BY("shin.L"); ankleY = BY("foot.L"); chestY = BY("spine.003");
            float fb = float.MaxValue, cf = -9, cb = 9, hw = 0, hb = BY("spine.006"), ht = -9, hf = -9, hk = 9, hh = 0, hl = 0;
            Vector3 eye = Vector3.zero; int eyes = 0; int eyeSub = Sub("eyes"); if (eyeSub < 0) eyeSub = Sub("eyes_white");
            var hr = all.ContainsKey("hand.R") ? skin.InverseTransformPoint(all["hand.R"].position) : Vector3.zero;
            for (int v = 0; v < n; v++)
            {
                var p = rp[v]; var d = dom[v];
                fb = Mathf.Min(fb, p.y);
                if (Torso(d) && Mathf.Abs(p.y - chestY) < 0.12f) { cf = Mathf.Max(cf, p.z); cb = Mathf.Min(cb, p.z); hw = Mathf.Max(hw, Mathf.Abs(p.x)); }
                if (d == "spine.006" || d == "spine.005") { ht = Mathf.Max(ht, p.y); hf = Mathf.Max(hf, p.z); hk = Mathf.Min(hk, p.z); if (p.y > hb) hh = Mathf.Max(hh, Mathf.Abs(p.x)); }
                if (d.EndsWith(".R") && IsHandPart(d)) hl = Mathf.Max(hl, (p - hr).magnitude);
            }
            if (eyeSub >= 0) foreach (int i in subTris[eyeSub]) { eye += rp[i]; eyes++; }
            footBottom = fb;
            if (cf > -9) { chestFront = cf; chestBack = cb; torsoHalfW = hw; }
            if (ht > -9) { headBase = hb; headTop = ht; headFront = hf; headBack = hk; headHalfW = Mathf.Max(0.06f, hh); }
            if (eyes > 0) eyePos = eye / eyes; else eyePos = new Vector3(0, Mathf.Lerp(headBase, headTop, 0.55f), headFront);
            if (hl > 0.04f) handLen = hl;

            // remove the model's mitten hands: articulated hands are built instead
            var body = Instantiate(srcMesh); body.name = srcMesh.name + "_body";
            for (int s = 0; s < subTris.Length; s++)
            {
                var keep = new List<int>(subTris[s].Length);
                var t = subTris[s];
                for (int i = 0; i < t.Length; i += 3)
                    if (!(IsHandPart(dom[t[i]]) && IsHandPart(dom[t[i + 1]]) && IsHandPart(dom[t[i + 2]]))) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                body.SetTriangles(keep, s);
            }
            skinMesh.sharedMesh = body;
        }

        // ---------------------------------------------------------------- garments (skinned shells cut from the body itself)
        /// <summary>A piece of clothing: the triangles of the body that match, pushed out along the normals and skinned to the same bones.</summary>
        void Garment(string name, System.Func<int, int, bool> keepVert, int[] subs, float inflate, Color c, float smooth = 0.1f, System.Func<int, int, int, bool> triTest = null)
        {
            if (!readable) return;
            var map = new Dictionary<int, int>(); var tris = new List<int>();
            foreach (int s in subs)
            {
                if (s < 0 || s >= subTris.Length) continue;
                var t = subTris[s];
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], d = t[i + 2];
                    if (!keepVert(s, a) || !keepVert(s, b) || !keepVert(s, d)) continue;
                    if (triTest != null && !triTest(a, b, d)) continue;
                    foreach (int v in new[] { a, b, d }) { int nv; if (!map.TryGetValue(v, out nv)) { nv = map.Count; map[v] = nv; } tris.Add(nv); }
                }
            }
            if (tris.Count == 0) return;
            var verts = new Vector3[map.Count]; var w = new BoneWeight[map.Count];
            foreach (var kv in map) { verts[kv.Value] = mv[kv.Key] + mn[kv.Key] * inflate * unit; w[kv.Value] = bw[kv.Key]; }
            var m = new Mesh { name = name };
            if (verts.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = verts; m.boneWeights = w; m.bindposes = srcMesh.bindposes;
            m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("cloth_" + name);
            go.transform.SetParent(skinMesh.transform.parent, false);
            go.transform.localPosition = skinMesh.transform.localPosition; go.transform.localRotation = skinMesh.transform.localRotation; go.transform.localScale = skinMesh.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = m; r.bones = smrBones; r.rootBone = skinMesh.rootBone; r.localBounds = skinMesh.localBounds;
            r.sharedMaterial = Mat.Get(c, smooth);
            lookObjs.Add(go);
        }

        int[] S(params string[] names) { var l = new List<int>(); foreach (var n in names) { int i = Sub(n); if (i >= 0) l.Add(i); } return l.ToArray(); }

        /// <summary>Dress the model: recolour the base layers and build the clothes, shoes, hat, bag... of the look.</summary>
        public void SetLook(Look l, int layer = -1)
        {
            if (layer >= 0) lookLayer = layer;
            look = l;
            if (skin == null || l == null) return;
            string sig = l.Sig();
            if (sig == lookSig) return;
            lookSig = sig;
            foreach (var g in lookObjs) if (g != null) { g.SetActive(false); Destroy(g); }
            lookObjs.Clear();
            bool suit = outfit != null && outfit.model == "Zombie_SuitMan";
            ColorHands(l.gloves.a > 0 ? l.gloves : suit ? N.Hex("#9aa58c") : skinC);
            if (suit) { AddBlood(l); ApplyLayer(); return; }

            // ---- base layers of the model
            var mats = skinMesh.sharedMaterials;
            int sT = Sub("tshirt"), sP = Sub("pants"), sS = Sub("shoes"), sK = Sub("skin");
            Color topBase = l.top == 0 ? skinC : l.top >= 4 && l.top != 6 && l.top != 7 ? l.innerC : l.top == 6 || l.top == 7 ? l.innerC : l.topC;
            if (sT >= 0) mats[sT] = Mat.Get(topBase, 0.1f);
            if (sP >= 0) mats[sP] = Mat.Get(l.bottom == 1 ? l.bottomC : skinC, 0.1f);
            if (sS >= 0) mats[sS] = Mat.Get(l.feet == 0 ? skinC : l.feetC, l.feet == 2 ? 0.2f : 0.12f);
            skinMesh.sharedMaterials = mats;
            if (!readable) { AddAccessories(l); ApplyLayer(); return; }

            int[] topSubs = S("tshirt", "skin"), legSubs = S("pants", "skin"), all = S("tshirt", "pants", "skin", "shoes");
            float ft = 0.004f;
            // ---- tops
            switch (l.top)
            {
                case 2: // tank top: bare shoulders
                    if (sT >= 0) mats[sT] = Mat.Get(skinC, 0.1f);
                    Garment("tank", (s, v) => Torso(dom[v]) && Mathf.Abs(rp[v].x) < torsoHalfW * 0.78f, S("tshirt"), ft, l.topC);
                    skinMesh.sharedMaterials = mats;
                    break;
                case 3: // long sleeves
                    Garment("sleeves", (s, v) => Arm(dom[v]) || (s == sT && Torso(dom[v])), topSubs, 0.006f, l.topC);
                    Garment("collar", (s, v) => s == sT && dom[v] == "spine.003" && rp[v].y > chestY + 0.08f, S("tshirt"), 0.012f, l.topC * 0.9f);
                    break;
                case 4: case 8: // open jacket / hoodie: shell with a zip gap at the front, long sleeves
                    Garment("jacket", (s, v) => (Torso(dom[v]) && (s == sT || rp[v].y > thighY - 0.02f)) || Arm(dom[v]), all, 0.02f, l.topC, 0.1f,
                        (a, b, c) => !(Front(a) && Front(b) && Front(c)));
                    if (l.top == 8) Hood(l.topC);
                    break;
                case 5: // raincoat: closed, long, glossy, with a hood
                    Garment("coat", (s, v) => Torso(dom[v]) || Arm(dom[v]) || (dom[v].StartsWith("thigh") && rp[v].y > kneeY + 0.12f), all, 0.022f, l.topC, 0.55f);
                    Hood(l.topC);
                    break;
                case 6: // vest: torso only
                    Garment("vest", (s, v) => Torso(dom[v]) && rp[v].y > thighY && Mathf.Abs(rp[v].x) < torsoHalfW * 0.92f, topSubs, 0.022f, l.topC);
                    if (l.topC.r > 0.8f && l.topC.g > 0.35f) // hi-vis stripes
                    {
                        Garment("stripe1", (s, v) => Torso(dom[v]) && Mathf.Abs(rp[v].y - (chestY - 0.06f)) < 0.025f && Mathf.Abs(rp[v].x) < torsoHalfW * 0.92f, topSubs, 0.026f, N.Hex("#d8d8cc"), 0.4f);
                        Garment("stripe2", (s, v) => Torso(dom[v]) && Mathf.Abs(rp[v].y - (chestY - 0.22f)) < 0.025f && Mathf.Abs(rp[v].x) < torsoHalfW * 0.92f, topSubs, 0.026f, N.Hex("#d8d8cc"), 0.4f);
                    }
                    break;
                case 7: // body armor: thick plate carrier + pouches
                    Garment("armor", (s, v) => Torso(dom[v]) && rp[v].y > thighY + 0.04f && Mathf.Abs(rp[v].x) < torsoHalfW * 0.95f, topSubs, 0.045f, l.topC);
                    for (int i = -1; i <= 1; i++) AccCube(chest, new Vector3(i * 0.075f, -0.14f, chestFront - RestOf(chest).z + 0.06f), new Vector3(0.065f, 0.1f, 0.05f), l.topC * 0.85f);
                    break;
            }
            // ---- bottoms
            switch (l.bottom)
            {
                case 0: // underwear
                    Garment("briefs", (s, v) => rp[v].y > thighY - 0.16f && (Leg(dom[v]) || dom[v] == "spine"), legSubs, ft, N.Hex("#d6d3cc"));
                    break;
                case 2: // shorts
                    Garment("shorts", (s, v) => rp[v].y > kneeY + 0.1f && (Leg(dom[v]) || dom[v] == "spine"), legSubs, 0.008f, l.bottomC);
                    break;
                case 3: // dress / skirt
                    Garment("skirt", (s, v) => rp[v].y > kneeY + 0.02f && (Leg(dom[v]) || dom[v] == "spine"), legSubs, 0.04f, l.bottomC);
                    Garment("bodice", (s, v) => Torso(dom[v]) && s == sT, S("tshirt"), 0.006f, l.bottomC);
                    break;
            }
            if (l.toolBelt || l.hip) Garment("belt", (s, v) => (dom[v] == "spine" || Leg(dom[v]) || Torso(dom[v])) && Mathf.Abs(rp[v].y - (thighY + 0.05f)) < 0.035f, all, 0.018f, N.Hex("#4a3626"));
            // ---- shoes
            if (l.feet == 2) Garment("soles", (s, v) => rp[v].y < footBottom + 0.035f, S("shoes"), 0.006f, N.Hex("#efede8"));
            if (l.feet == 3) Garment("bootshaft", (s, v) => (dom[v].StartsWith("shin") || dom[v].StartsWith("foot")) && rp[v].y < ankleY + 0.2f, all, 0.014f, l.feetC);
            AddAccessories(l);
            AddBlood(l);
            ApplyLayer();
        }

        bool Front(int v) { return Torso(dom[v]) && rp[v].z > chestFront - 0.05f && Mathf.Abs(rp[v].x) < torsoHalfW * 0.16f; }

        Vector3 RestOf(Transform proxy)
        {
            // rest position of a proxy (its bone) in the skin frame
            var b = proxy != null ? proxy.parent : null;
            int i = b != null ? System.Array.IndexOf(bones, b) : -1;
            return i >= 0 && restPos != null ? restPos[i] : Vector3.zero;
        }

        void Hood(Color c)
        {
            if (chest == transform) return;
            var o = RestOf(chest);
            AccPart(chest, new Vector3(0, headBase - o.y - 0.08f, chestBack - o.z - 0.02f), new Vector3(torsoHalfW * 1.3f, 0.12f, 0.13f), c * 0.92f, 1.1f, 0.1f).transform.localRotation = Quaternion.Euler(-25, 0, 0);
        }

        void ApplyLayer()
        {
            if (lookLayer < 0) return;
            foreach (var g in lookObjs) if (g != null) foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = lookLayer;
        }

        void AddBlood(Look l)
        {
            if (!l.blood || chest == transform) return;
            var blood = N.Hex("#6e1512"); var o = RestOf(chest);
            AccCube(chest, new Vector3(0.07f, chestY - o.y - 0.05f, chestFront - o.z + 0.02f), new Vector3(0.1f, 0.13f, 0.012f), blood);
            AccCube(chest, new Vector3(-0.08f, chestY - o.y - 0.2f, chestFront - o.z + 0.015f), new Vector3(0.07f, 0.09f, 0.012f), blood);
        }

        /// <summary>Hats, glasses, backpacks, hip bag and watch, sized from the measured head and torso.</summary>
        void AddAccessories(Look l)
        {
            float hw = headHalfW * 2f, hd = headFront - headBack, hzc = (headFront + headBack) * 0.5f;
            var ho = head != transform ? RestOf(head) : Vector3.zero;
            float topY = headTop - ho.y, zc = hzc - ho.z;
            if (head != transform && !string.IsNullOrEmpty(l.headId))
            {
                Color c = l.headC;
                switch (l.headId)
                {
                    case "cap":
                        AccPart(head, new Vector3(0, topY - 0.06f, zc - 0.005f), new Vector3(hw * 1.08f, 0.075f, hd * 1.06f), c, 0.82f, 0.12f);
                        AccCube(head, new Vector3(0, topY - 0.055f, headFront - ho.z + 0.045f), new Vector3(hw * 0.8f, 0.016f, 0.1f), c * 0.9f, new Vector3(-8, 0, 0));
                        break;
                    case "cowboy_hat":
                        AccPart(head, new Vector3(0, topY - 0.05f, zc), new Vector3(hw * 1.1f, 0.12f, hd * 1.1f), c, 0.8f, 0.12f);
                        AccPart(head, new Vector3(0, topY - 0.05f, zc), new Vector3(hw * 2.3f, 0.018f, hd * 2.2f), c * 0.92f, 1f, 0.12f);
                        AccPart(head, new Vector3(0, topY - 0.03f, zc), new Vector3(hw * 1.12f, 0.025f, hd * 1.12f), N.Hex("#2b2422"), 1f, 0.12f);
                        break;
                    case "hard_hat":
                        AccPart(head, new Vector3(0, topY - 0.07f, zc), new Vector3(hw * 1.15f, 0.12f, hd * 1.15f), c, 0.72f, 0.35f);
                        AccPart(head, new Vector3(0, topY - 0.07f, zc + 0.015f), new Vector3(hw * 1.32f, 0.018f, hd * 1.38f), c, 1f, 0.35f);
                        break;
                    case "helmet":
                    case "army_helmet":
                        AccPart(head, new Vector3(0, topY - 0.09f, zc - 0.005f), new Vector3(hw * 1.18f, 0.14f, hd * 1.18f), c, 0.68f, 0.18f);
                        AccPart(head, new Vector3(0, topY - 0.1f, zc - 0.005f), new Vector3(hw * 1.24f, 0.03f, hd * 1.24f), c * 0.9f, 1f, 0.18f);
                        break;
                    case "gas_mask":
                        AccCube(head, new Vector3(0, eyePos.y - ho.y - 0.04f, headFront - ho.z + 0.02f), new Vector3(hw * 0.8f, 0.13f, 0.06f), N.Hex("#2b2d2f"));
                        AccPart(head, new Vector3(0, eyePos.y - ho.y - 0.1f, headFront - ho.z + 0.07f), new Vector3(0.06f, 0.05f, 0.06f), N.Hex("#55585b"), 1f, 0.2f).transform.localRotation = Quaternion.Euler(90, 0, 0);
                        AccCube(head, new Vector3(-hw * 0.2f, eyePos.y - ho.y + 0.005f, headFront - ho.z + 0.05f), new Vector3(0.045f, 0.04f, 0.01f), N.Hex("#9fb4bd"));
                        AccCube(head, new Vector3(hw * 0.2f, eyePos.y - ho.y + 0.005f, headFront - ho.z + 0.05f), new Vector3(0.045f, 0.04f, 0.01f), N.Hex("#9fb4bd"));
                        AccCube(head, new Vector3(0, eyePos.y - ho.y, zc), new Vector3(hw * 1.06f, 0.025f, hd * 1.02f), N.Hex("#1e1e20"));
                        break;
                    case "goggles":
                    case "headlamp":
                        AccCube(head, new Vector3(0, eyePos.y - ho.y + (l.headId == "headlamp" ? 0.05f : 0.005f), zc), new Vector3(hw * 1.06f, 0.025f, hd * 1.03f), N.Hex("#1e1e20"));
                        if (l.headId == "goggles")
                        {
                            AccCube(head, new Vector3(-hw * 0.21f, eyePos.y - ho.y, headFront - ho.z + 0.012f), new Vector3(0.06f, 0.045f, 0.025f), N.Hex("#9fb4bd"));
                            AccCube(head, new Vector3(hw * 0.21f, eyePos.y - ho.y, headFront - ho.z + 0.012f), new Vector3(0.06f, 0.045f, 0.025f), N.Hex("#9fb4bd"));
                        }
                        else AccCube(head, new Vector3(0, eyePos.y - ho.y + 0.05f, headFront - ho.z + 0.02f), new Vector3(0.06f, 0.045f, 0.035f), N.Hex("#e8e4b0"));
                        break;
                    case "headset":
                        AccCube(head, new Vector3(0, topY - 0.005f, zc), new Vector3(hw * 1.1f, 0.02f, 0.035f), N.Hex("#2b2d2f"));
                        AccCube(head, new Vector3(-hw * 0.55f, eyePos.y - ho.y - 0.03f, zc), new Vector3(0.035f, 0.07f, 0.07f), N.Hex("#2b2d2f"));
                        AccCube(head, new Vector3(hw * 0.55f, eyePos.y - ho.y - 0.03f, zc), new Vector3(0.035f, 0.07f, 0.07f), N.Hex("#2b2d2f"));
                        break;
                }
            }
            if (l.glasses && head != transform && l.headId != "gas_mask" && l.headId != "goggles") Glasses(l.glassesModel, ho, hw);

            // ---- bags on the back (sized to the torso)
            if (!string.IsNullOrEmpty(l.backId) && chest != transform)
            {
                var o = RestOf(chest);
                float back = chestBack - o.z, w = torsoHalfW * 2f, y0 = chestY - o.y;
                Color c = l.backC, strap = N.Hex("#2b2622");
                switch (l.backId)
                {
                    case "shoulder_strap":
                        // small bag on the left hip, strap across the chest from the right shoulder
                        AccCube(chest, new Vector3(0, y0 - 0.12f, chestFront - o.z + 0.012f), new Vector3(0.035f, 0.62f, 0.012f), strap, new Vector3(0, 0, -38));
                        AccCube(chest, new Vector3(0, y0 - 0.12f, back - 0.012f), new Vector3(0.035f, 0.62f, 0.012f), strap, new Vector3(0, 0, 38));
                        AccCube(chest, new Vector3(-torsoHalfW - 0.04f, y0 - 0.42f, 0.02f), new Vector3(0.07f, 0.2f, 0.24f), c);
                        break;
                    case "school_bag":
                        Pack(chest, o, back, y0 - 0.04f, w * 0.85f, 0.38f, 0.14f, c, strap, false);
                        break;
                    case "medical_bag":
                        Pack(chest, o, back, y0 - 0.06f, w * 0.85f, 0.34f, 0.16f, N.Hex("#e8e6e0"), strap, false);
                        AccCube(chest, new Vector3(0, y0 - 0.06f, back - 0.17f), new Vector3(0.12f, 0.035f, 0.01f), N.Hex("#c0262b"));
                        AccCube(chest, new Vector3(0, y0 - 0.06f, back - 0.17f), new Vector3(0.035f, 0.12f, 0.01f), N.Hex("#c0262b"));
                        break;
                    case "tactical_backpack":
                        Pack(chest, o, back, y0 - 0.06f, w * 0.95f, 0.48f, 0.2f, c, strap, false);
                        for (int i = -1; i <= 1; i += 2) AccCube(chest, new Vector3(i * w * 0.3f, y0 - 0.14f, back - 0.23f), new Vector3(0.11f, 0.13f, 0.07f), c * 0.9f);
                        AccCube(chest, new Vector3(0, y0 + 0.02f, back - 0.215f), new Vector3(w * 0.7f, 0.012f, 0.01f), c * 0.75f);
                        break;
                    case "hiking_backpack":
                        Pack(chest, o, back, y0 + 0.02f, w * 0.95f, 0.62f, 0.22f, c, strap, true);
                        AccPart(chest, new Vector3(-w * 0.55f, y0 + 0.36f, back - 0.12f), new Vector3(0.1f, w * 1.2f, 0.1f), N.Hex("#6b6250"), 1f, 0.1f).transform.localRotation = Quaternion.Euler(0, 0, 90);
                        break;
                    default: // rucksack
                        Pack(chest, o, back, y0 - 0.05f, w * 0.9f, 0.46f, 0.18f, c, strap, true);
                        break;
                }
            }
            if (l.hip && chest != transform)
            {
                var o = RestOf(chest);
                AccCube(chest, new Vector3(torsoHalfW * 0.75f, thighY - o.y + 0.02f, chestFront - o.z - 0.02f), new Vector3(0.12f, 0.09f, 0.07f), N.Hex("#5a4632"));
            }
            if (l.watch && handLP != null)
            {
                float hs = HandScale();
                AccCube(handLP, new Vector3(0, 0.025f * hs, 0), new Vector3(0.07f * hs, 0.025f * hs, 0.07f * hs), N.Hex("#1e1e20"));
                AccCube(handLP, new Vector3(0.036f * hs, 0.025f * hs, 0), new Vector3(0.006f, 0.02f * hs, 0.03f * hs), N.Hex("#c9c6bd"));
            }
        }

        void Pack(Transform at, Vector3 o, float back, float y, float w, float h, float d, Color c, Color strap, bool flap)
        {
            AccCube(at, new Vector3(0, y, back - d * 0.5f - 0.01f), new Vector3(w, h, d), c);
            AccCube(at, new Vector3(0, y - h * 0.18f, back - d - 0.03f), new Vector3(w * 0.7f, h * 0.38f, 0.05f), c * 0.88f);
            if (flap) AccCube(at, new Vector3(0, y + h * 0.42f, back - d * 0.55f), new Vector3(w * 0.96f, 0.05f, d * 1.05f), c * 0.82f, new Vector3(8, 0, 0));
            for (int i = -1; i <= 1; i += 2)
            {
                AccCube(at, new Vector3(i * torsoHalfW * 0.5f, y + 0.02f, chestFront - o.z + 0.01f), new Vector3(0.04f, 0.4f, 0.012f), strap);
                AccCube(at, new Vector3(i * torsoHalfW * 0.5f, y + h * 0.42f, (chestFront + chestBack) * 0.5f - o.z), new Vector3(0.04f, 0.012f, chestFront - chestBack + 0.03f), strap);
            }
        }

        void Glasses(int which, Vector3 ho, float hw)
        {
            var g = Resources.Load<GameObject>("Characters/glasses0" + Mathf.Clamp(which, 1, 2));
            var mf0 = g != null ? g.GetComponentInChildren<MeshFilter>() : null;
            if (mf0 == null || mf0.sharedMesh == null) return;
            var inst = Instantiate(g, head, false);
            inst.name = "glasses"; lookObjs.Add(inst);
            var mf = inst.GetComponentInChildren<MeshFilter>(); var mr = inst.GetComponentInChildren<MeshRenderer>();
            var b = mf.sharedMesh.bounds;
            bool sideways = b.size.z > b.size.x * 1.2f;
            float w = sideways ? b.size.z : b.size.x;
            float s = hw * 1.02f / Mathf.Max(0.0001f, w);
            var rot = sideways ? Quaternion.Euler(0, 90, 0) : Quaternion.identity;
            mf.transform.localRotation = rot; mf.transform.localScale = Vector3.one * s;
            var front = new Vector3(0, eyePos.y - ho.y, Mathf.Max(eyePos.z, headFront - 0.01f) - ho.z + 0.012f);
            var depth = sideways ? b.size.x : b.size.z;
            // the frame's front sits just in front of the eyes, arms going back over the ears
            mf.transform.localPosition = front - rot * (b.center * s) - new Vector3(0, 0, depth * s * 0.5f - 0.01f);
            if (mr != null) mr.sharedMaterial = Mat.Get(N.Hex("#1e1d1c"), 0.5f);
        }

        // ---------------------------------------------------------------- articulated hands
        // per hand: 4 fingers x 3 joints + thumb (base + 2 joints)
        class Hand { public Transform root, palm, thumbBase; public Transform[,] f = new Transform[4, 3]; public Transform[] th = new Transform[2]; public int side; public float[] cur = new float[8]; public List<MeshRenderer> rs = new List<MeshRenderer>(); }
        Hand hR, hL;
        static readonly float[] FingerZ = { 0.031f, 0.011f, -0.009f, -0.028f };
        static readonly float[] FingerLen = { 1f, 1.08f, 1.0f, 0.82f };

        float HandScale() { return Mathf.Clamp(handLen / 0.17f, 0.65f, 1.7f); }

        void BuildHands(Outfit o)
        {
            skinC = o.skin;
            if (!readable) return; // the model keeps its own hands
            float hs = HandScale();
            if (handRP != null) hR = MakeHand(handRP, 1, hs);
            if (handLP != null) hL = MakeHand(handLP, -1, hs);
            // the grip point sits inside the closed fist, on the palm side
            if (hR != null && hand != null) hand.localPosition = new Vector3(-0.03f * hs, -0.085f * hs, 0.0f);
        }

        Hand MakeHand(Transform at, int side, float hs)
        {
            var h = new Hand { side = side };
            h.root = new GameObject("handRig").transform; h.root.SetParent(at, false); h.root.localScale = Vector3.one * hs;
            h.palm = Seg(h.root, Vector3.zero, new Vector3(0.034f, 0.092f, 0.082f), h, 0.9f);
            h.palm.localPosition = new Vector3(0, -0.006f, 0);
            for (int i = 0; i < 4; i++)
            {
                float L = FingerLen[i];
                var j0 = Joint(h.root, new Vector3(0.0f, -0.096f, FingerZ[i]));
                var s0 = Seg(j0, Vector3.zero, new Vector3(0.02f, 0.036f * L, 0.019f), h, 0.9f);
                var j1 = Joint(j0, new Vector3(0, -0.036f * L, 0));
                Seg(j1, Vector3.zero, new Vector3(0.018f, 0.026f * L, 0.017f), h, 0.88f);
                var j2 = Joint(j1, new Vector3(0, -0.026f * L, 0));
                Seg(j2, Vector3.zero, new Vector3(0.016f, 0.021f * L, 0.015f), h, 0.8f);
                h.f[i, 0] = j0; h.f[i, 1] = j1; h.f[i, 2] = j2;
            }
            h.thumbBase = Joint(h.root, new Vector3(-side * 0.008f, -0.022f, 0.036f));
            Seg(h.thumbBase, Vector3.zero, new Vector3(0.024f, 0.04f, 0.024f), h, 0.9f);
            h.th[0] = Joint(h.thumbBase, new Vector3(0, -0.04f, 0));
            Seg(h.th[0], Vector3.zero, new Vector3(0.021f, 0.03f, 0.021f), h, 0.88f);
            h.th[1] = Joint(h.th[0], new Vector3(0, -0.03f, 0));
            Seg(h.th[1], Vector3.zero, new Vector3(0.019f, 0.024f, 0.019f), h, 0.8f);
            return h;
        }

        static Transform Joint(Transform parent, Vector3 pos) { var t = new GameObject("j").transform; t.SetParent(parent, false); t.localPosition = pos; return t; }

        Transform Seg(Transform parent, Vector3 pos, Vector3 size, Hand h, float taper)
        {
            var go = new GameObject("seg"); go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Prism(taper, 6, -1);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat.Get(skinC, 0.12f); h.rs.Add(r);
            return go.transform;
        }

        void ColorHands(Color c)
        {
            var m = Mat.Get(c, 0.12f);
            foreach (var h in new[] { hR, hL }) if (h != null) foreach (var r in h.rs) if (r != null) r.sharedMaterial = m;
        }

        // hand pose: curl of index, middle, ring, pinky (0 open .. 1 fist), spread, thumb opposition, thumb flex, hook (claw)
        struct HP { public float i, m, r, p, spread, opp, flex, hook; public HP(float i, float m, float r, float p, float sp, float op, float fl, float hk) { this.i = i; this.m = m; this.r = r; this.p = p; spread = sp; opp = op; flex = fl; hook = hk; } }
        static readonly HP Relaxed = new HP(0.28f, 0.34f, 0.4f, 0.46f, 4, 0.35f, 0.2f, 0);
        static readonly HP Fist = new HP(1f, 1f, 1f, 1f, 0, 0.95f, 0.85f, 0);
        static readonly HP Handle = new HP(0.92f, 0.95f, 0.97f, 1f, 0, 0.9f, 0.6f, 0);
        static readonly HP Pistol = new HP(0.42f, 0.97f, 1f, 1f, 0, 0.85f, 0.5f, 0);
        static readonly HP Support = new HP(0.72f, 0.78f, 0.82f, 0.86f, 2, 0.75f, 0.35f, 0);
        static readonly HP Pinch = new HP(0.62f, 0.75f, 0.88f, 0.94f, 3, 0.85f, 0.45f, 0);
        static readonly HP Open = new HP(0.06f, 0.06f, 0.08f, 0.1f, 11, 0.12f, 0.05f, 0);
        static readonly HP Claw = new HP(0.6f, 0.62f, 0.64f, 0.66f, 13, 0.35f, 0.5f, 1);
        static readonly HP Limp = new HP(0.42f, 0.48f, 0.52f, 0.58f, 3, 0.3f, 0.3f, 0);

        void HandPoses(Act a, int weapon, float k, out HP r, out HP l)
        {
            r = Relaxed; l = Relaxed;
            switch (a)
            {
                case Act.Walk: case Act.Idle: case Act.Crouch: case Act.CrouchWalk: case Act.Limp:
                    r = weapon == 1 ? Handle : weapon == 2 ? Pistol : weapon == 3 ? Handle : weapon == 4 ? Pinch : Relaxed;
                    l = weapon == 3 ? Support : Relaxed; break;
                case Act.Sprint: r = weapon > 0 ? Handle : Fist; l = Fist; break;
                case Act.Jump: r = weapon > 0 ? Handle : Open; l = Open; break;
                case Act.Vault: r = weapon > 0 ? Handle : Open; l = Open; break;
                case Act.Climb: r = Handle; l = Handle; break;
                case Act.Equip: r = k < 0.35f ? Open : Handle; l = Relaxed; break;
                case Act.Aim: case Act.Fire: r = weapon == 3 ? Handle : Pistol; l = Support; break;
                case Act.Reload: r = weapon == 3 ? Handle : Pistol; l = k > 0.2f && k < 0.8f ? Pinch : Open; break;
                case Act.Melee: r = Fist; l = Relaxed; break;
                case Act.Throw: r = k < 0.55f ? Pinch : Open; l = Open; break;
                case Act.Use: r = Handle; l = Support; break;
                case Act.Build: r = Fist; l = Pinch; break;
                case Act.Eat: r = Pinch; l = Relaxed; break;
                case Act.Drink: r = Handle; l = Relaxed; break;
                case Act.Loot: r = Mathf.Sin(Time.time * 6) > 0 ? Open : Pinch; l = Mathf.Sin(Time.time * 6 + 1.5f) > 0 ? Pinch : Open; break;
                case Act.Drive: r = Handle; l = Handle; break;
                case Act.Dead: case Act.ZKnock: r = Limp; l = Limp; break;
                case Act.ZIdle: case Act.ZWalk: r = Limp; l = Limp; break;
                case Act.ZRun: case Act.ZChase: case Act.ZBurn: r = Claw; l = Claw; break;
                case Act.ZAttack: r = k < 0.55f ? Open : Claw; l = k < 0.55f ? Open : Claw; break;
                case Act.ZHit: r = Open; l = Open; break;
            }
            if (a != Act.Aim && a != Act.Fire && a != Act.Reload && a != Act.Melee && weapon == 0 && (a == Act.Idle || a == Act.Walk))
            {
                // fingers breathe a little at rest
                float w = Mathf.Sin(Time.time * 0.8f + GetInstanceIDHash()) * 0.05f;
                r.i += w; r.p -= w; l.i -= w; l.p += w;
            }
        }

        void UpdateHands(Act a, int weapon, float k, float dt)
        {
            if (hR == null && hL == null) return;
            HP r, l; HandPoses(a, weapon, k, out r, out l);
            float f = 1 - Mathf.Exp(-14f * dt);
            if (hR != null) PoseHand(hR, r, f);
            if (hL != null) PoseHand(hL, l, f);
        }

        void PoseHand(Hand h, HP p, float f)
        {
            float[] tgt = { p.i, p.m, p.r, p.p, p.spread, p.opp, p.flex, p.hook };
            for (int i = 0; i < 8; i++) h.cur[i] = Mathf.Lerp(h.cur[i], tgt[i], f);
            float s = h.side;
            float hook = h.cur[7];
            for (int i = 0; i < 4; i++)
            {
                float c = h.cur[i];
                // knuckle / middle / tip flexion; a claw bends the tips more than the knuckles
                float a0 = c * Mathf.Lerp(72f, 28f, hook), a1 = c * Mathf.Lerp(96f, 100f, hook), a2 = c * Mathf.Lerp(64f, 85f, hook);
                float spread = (FingerZ[i] > 0 ? -1 : 1) * h.cur[4] * (Mathf.Abs(FingerZ[i]) > 0.02f ? 1f : 0.35f);
                h.f[i, 0].localRotation = Quaternion.Euler(spread, 0, -s * a0);
                h.f[i, 1].localRotation = Quaternion.Euler(0, 0, -s * a1);
                h.f[i, 2].localRotation = Quaternion.Euler(0, 0, -s * a2);
            }
            // thumb: points down-forward, swings across the palm (opposition) and bends at its joints
            float opp = h.cur[5], fl = h.cur[6];
            h.thumbBase.localRotation = Quaternion.Euler(-38 + 20 * opp, -s * 55 * opp, -s * 18 * opp);
            h.th[0].localRotation = Quaternion.Euler(0, 0, -s * 40 * fl);
            h.th[1].localRotation = Quaternion.Euler(0, 0, -s * 55 * fl);
        }
    }
}
