using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>Clothes / looks of a low-poly humanoid (player, survivors, the five zombie types).</summary>
    public class Outfit
    {
        public Color skin = N.Hex("#e0b597"), shirt = N.Hex("#7d9ad6"), pants = N.Hex("#4a3d35"), shoeL = N.Hex("#26262a"), shoeR = N.Hex("#26262a"), hair = N.Hex("#5a4434");
        public bool longSleeves, glasses, zombie, blood, tie, toolBelt, hood, torn, beard;
        public int hairStyle;            // 0 short, 1 long, 2 thin white (old), 3 none
        public int hat;                  // 0 none, 1 hard hat, 2 cap, 3 army helmet
        public Color hatColor = N.Hex("#e8b923"), sleeve, jacket, vest = Color.clear, tieColor = N.Hex("#2b4f8a"), inner;
        public bool openJacket;
        /// <summary>Skinned model from Assets/Resources/Characters (Floreswa male01_1..male03_3, Zombie_SuitMan); null = procedural body.</summary>
        public string model;
        public int glassesModel;          // 0 none, 1 glasses01, 2 glasses02
        public Color eyes = N.Hex("#2b2420"), eyeWhite = N.Hex("#efece4"), mouth = N.Hex("#7a3b36");

        public static readonly string[] Males = { "male01_1", "male01_2", "male01_3", "male02_1", "male02_2", "male02_3", "male03_1", "male03_2", "male03_3" };

        public static Outfit Player()
        {
            // main character: Floreswa male with glasses, light-blue tee, dark-brown trousers (Main character.png)
            return new Outfit { glasses = true, model = "male01_1", glassesModel = 1, shoeL = N.Hex("#3a332e"), shoeR = N.Hex("#3a332e") };
        }

        /// <summary>The five zombie looks from the reference sheets: 0 office worker (suit), 1 construction worker, 2 hoodie teen, 3 nurse, 4 old man.</summary>
        public static Outfit Zombie(int type, System.Random r = null)
        {
            float v = r != null ? (float)r.NextDouble() : Random.value;
            var o = new Outfit { zombie = true, blood = true, torn = true };
            o.skin = Color.Lerp(N.Hex("#9fae8e"), N.Hex("#b4b8a4"), v);
            o.eyes = N.Hex("#e8d36a"); o.eyeWhite = N.Hex("#c9c08e"); o.mouth = N.Hex("#2a0c0a");
            int pick = r != null ? r.Next(Males.Length) : Random.Range(0, Males.Length);
            o.model = type == 0 ? "Zombie_SuitMan" : Males[pick];
            o.beard = (pick % 3) != 0;
            switch (type)
            {
                case 0: // businessman: dark plum suit, white shirt, blue tie, mismatched shoes
                    o.shirt = N.Hex("#3b2733"); o.inner = N.Hex("#e9e6df"); o.openJacket = true; o.longSleeves = true; o.tie = true;
                    o.pants = N.Hex("#33222c"); o.shoeL = N.Hex("#e8e8e6"); o.shoeR = N.Hex("#1d1d20"); o.hair = N.Hex("#1e1c1c"); break;
                case 1: // construction worker: hi-vis vest, hard hat, tool belt, jeans, boots
                    o.shirt = N.Hex("#3c3a37"); o.vest = N.Hex("#e8742a"); o.hat = 1; o.toolBelt = true;
                    o.pants = N.Hex("#3e4c63"); o.shoeL = o.shoeR = N.Hex("#6b4a2e"); o.hair = N.Hex("#2b2622"); break;
                case 2: // hoodie teen
                    o.shirt = N.Hex("#7a2a35"); o.inner = N.Hex("#5a5a5c"); o.openJacket = true; o.longSleeves = true; o.hood = true;
                    o.pants = N.Hex("#2b2b2e"); o.shoeL = N.Hex("#b8322e"); o.shoeR = N.Hex("#9a9a9a"); o.hair = N.Hex("#1b1a1a"); break;
                case 3: // nurse in scrubs, long hair
                    o.shirt = N.Hex("#4f9f96"); o.pants = N.Hex("#4f9f96"); o.shoeL = o.shoeR = N.Hex("#e8e6e0"); o.hair = N.Hex("#5b3b26"); o.hairStyle = 1;
                    o.skin = Color.Lerp(N.Hex("#a9b2b4"), N.Hex("#bfc3c0"), v); break;
                case 4: // old man: olive field jacket, beige sweater, brown trousers, white hair
                    o.shirt = N.Hex("#5c6b3a"); o.inner = N.Hex("#b9a582"); o.openJacket = true; o.longSleeves = true;
                    o.pants = N.Hex("#5a4632"); o.shoeL = o.shoeR = N.Hex("#4a4038"); o.hair = N.Hex("#d9d6cf"); o.hairStyle = 2; break;
                case 5: // soldier (Fort Ord)
                    o.shirt = N.Hex("#4b5240"); o.pants = N.Hex("#4b5240"); o.longSleeves = true; o.hat = 3; o.hatColor = N.Hex("#3d4234");
                    o.shoeL = o.shoeR = N.Hex("#2a2622"); o.vest = N.Hex("#5a5e48"); break;
                default: // ordinary townsfolk
                    o.shirt = Color.HSVToRGB(v, 0.35f, 0.5f); o.pants = N.Hex("#3c4552"); break;
            }
            return o;
        }
    }

    public enum Act
    {
        Idle, Walk, Sprint, Crouch, CrouchWalk, Jump, Vault, Climb, Limp, Equip, Aim, Fire, Melee, Throw, Use, Eat, Drink, Loot, Build, Reload, Dead, Drive,
        ZIdle, ZWalk, ZRun, ZChase, ZAttack, ZHit, ZKnock, ZBurn
    }

    /// <summary>
    /// Low-poly humanoid (faceted hex-prism parts like the reference renders) with procedural animation for every action
    /// of the design note: walk, crouch, jump, vault, climb, limp, equip, aim, fire, reload, melee, throw, use, eat, drink,
    /// loot, build, sprint; and the zombie states idle, walk, run, chasing, attack, take damage, knocked back, burning.
    /// </summary>
    public partial class Body : MonoBehaviour
    {
        enum J { Spine, Chest, Neck, Head, UArmL, LArmL, HandL, UArmR, LArmR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR, Count }
        readonly Transform[] jt = new Transform[(int)J.Count];
        readonly Vector3[] tgt = new Vector3[(int)J.Count];
        public Transform pelvis, hand, handL, head, chest, pose;
        float pelvisY = 0.95f, pelY, pelTarget, pelMid; Vector3 rootRot, rootTarget, pelRotT, pelRot;
        readonly Quaternion[] mid = new Quaternion[(int)J.Count]; // first smoothing stage (two-stage filter = ease-in / ease-out blends)
        bool midInit; Act lastAct; float actBlend = 1f;
        public Outfit outfit;
        public float swing; // compat: generic attack timer
        static readonly Dictionary<int, Mesh> Prisms = new Dictionary<int, Mesh>();

        // ------------------------------------------------------------ mesh helpers
        static Mesh cubeMesh;
        static Mesh CubeMesh()
        {
            if (cubeMesh != null) return cubeMesh;
            var mb = new MB(); mb.Box(Mat.Get(Color.white), Vector3.zero, Vector3.one);
            Material[] mats; cubeMesh = mb.Build(out mats);
            return cubeMesh;
        }

        /// <summary>Unit hex prism; dir &gt; 0 grows up from the pivot (top radius x taper), dir &lt; 0 hangs down from it (bottom radius x taper).</summary>
        static Mesh Prism(float taper, int sides, int dir)
        {
            int key = (Mathf.RoundToInt(taper * 100) * 10 + sides) * (dir < 0 ? -1 : 1);
            Mesh m;
            if (Prisms.TryGetValue(key, out m) && m != null) return m;
            var mb = new MB();
            if (dir > 0) mb.Cyl(Mat.Get(Color.white), Vector3.zero, 0.5f, 0.5f * taper, 1f, sides, true, Mathf.PI / sides);
            else mb.Cyl(Mat.Get(Color.white), Vector3.down, 0.5f * taper, 0.5f, 1f, sides, true, Mathf.PI / sides);
            Material[] mats; m = mb.Build(out mats);
            Prisms[key] = m;
            return m;
        }

        /// <summary>A faceted part: hex prism from 'pos' going up (dir=+1) or down (dir=-1) along local Y.</summary>
        static bool noMesh; // building only the invisible joint skeleton for a skinned model

        static Transform Part(Transform parent, Vector3 pos, Vector3 size, Color c, float taper = 1f, int dir = -1, float smooth = 0.12f, int sides = 6)
        {
            if (noMesh) return null;
            var go = new GameObject("p");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Prism(taper, sides, dir);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat.Get(c, smooth);
            return go.transform;
        }

        static Transform Cube(Transform parent, Vector3 pos, Vector3 size, Color c, Vector3? euler = null, bool emissive = false)
        {
            if (noMesh) return null;
            var go = new GameObject("c");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = emissive ? Mat.Emissive(c, c * 1.5f) : Mat.Get(c, 0.1f);
            return go.transform;
        }

        static Transform Pivot(Transform parent, Vector3 pos, string name = "j")
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; return g.transform;
        }

        // ------------------------------------------------------------ build
        public static Body Create(Transform parent, Outfit o, float scale = 1f)
        {
            var root = new GameObject("Body");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            var b = root.AddComponent<Body>();
            b.outfit = o;
            GameObject prefab = string.IsNullOrEmpty(o.model) ? null : Resources.Load<GameObject>("Characters/" + o.model);
            noMesh = prefab != null;
            try { b.Build(o); } finally { noMesh = false; }
            if (prefab != null) b.Skin(prefab, o);
            return b;
        }

        void Build(Outfit o)
        {
            Color sleeve = o.longSleeves ? o.shirt : o.skin;
            Color blood = N.Hex("#6e1512");
            pose = Pivot(transform, Vector3.zero, "pose");
            pelvis = Pivot(pose, new Vector3(0, pelvisY, 0), "pelvis");
            Part(pelvis, new Vector3(0, -0.12f, 0), new Vector3(0.36f, 0.2f, 0.24f), o.pants, 1.05f, 1);
            // ---- torso
            var spine = jt[(int)J.Spine] = Pivot(pelvis, new Vector3(0, 0.06f, 0), "spine");
            Part(spine, new Vector3(0, 0, 0), new Vector3(0.36f, 0.26f, 0.23f), o.openJacket ? o.inner : o.shirt, 1.08f, 1);
            chest = jt[(int)J.Chest] = Pivot(spine, new Vector3(0, 0.25f, 0), "chest");
            Part(chest, new Vector3(0, 0, 0), new Vector3(0.39f, 0.3f, 0.25f), o.openJacket ? o.inner : o.shirt, 1.22f, 1);
            if (o.openJacket)
            {
                // open jacket / suit / hoodie: two front panels + back
                Cube(chest, new Vector3(-0.15f, 0.13f, 0.11f), new Vector3(0.17f, 0.34f, 0.07f), o.shirt, new Vector3(0, 0, -4));
                Cube(chest, new Vector3(0.15f, 0.13f, 0.11f), new Vector3(0.17f, 0.34f, 0.07f), o.shirt, new Vector3(0, 0, 4));
                Cube(spine, new Vector3(-0.15f, 0.12f, 0.1f), new Vector3(0.15f, 0.3f, 0.07f), o.shirt);
                Cube(spine, new Vector3(0.15f, 0.12f, 0.1f), new Vector3(0.15f, 0.3f, 0.07f), o.shirt);
                Cube(chest, new Vector3(0, 0.12f, -0.12f), new Vector3(0.46f, 0.36f, 0.06f), o.shirt);
                Cube(spine, new Vector3(0, 0.12f, -0.11f), new Vector3(0.38f, 0.3f, 0.06f), o.shirt);
            }
            if (o.tie) Cube(chest, new Vector3(0, 0.1f, 0.135f), new Vector3(0.05f, 0.3f, 0.02f), o.tieColor);
            if (o.vest.a > 0)
            {
                Part(chest, new Vector3(0, -0.02f, 0), new Vector3(0.45f, 0.34f, 0.29f), o.vest, 1.12f, 1);
                Part(spine, new Vector3(0, 0.02f, 0), new Vector3(0.41f, 0.24f, 0.28f), o.vest, 1.05f, 1);
                if (!o.zombie || o.hat == 1)
                {
                    var refl = N.Hex("#d8d8cc");
                    Cube(chest, new Vector3(0, 0.05f, 0.145f), new Vector3(0.42f, 0.035f, 0.01f), refl);
                    Cube(chest, new Vector3(0, 0.05f, -0.145f), new Vector3(0.42f, 0.035f, 0.01f), refl);
                    Cube(spine, new Vector3(0, 0.12f, 0.14f), new Vector3(0.4f, 0.035f, 0.01f), refl);
                }
            }
            if (o.toolBelt)
            {
                Part(pelvis, new Vector3(0, -0.02f, 0), new Vector3(0.39f, 0.06f, 0.27f), N.Hex("#5a3d26"), 1f, 1);
                Cube(pelvis, new Vector3(-0.2f, -0.06f, 0.06f), new Vector3(0.08f, 0.13f, 0.12f), N.Hex("#7a5636"));
                Cube(pelvis, new Vector3(0.2f, -0.06f, 0.0f), new Vector3(0.07f, 0.12f, 0.1f), N.Hex("#7a5636"));
                Cube(pelvis, new Vector3(0.24f, -0.12f, -0.04f), new Vector3(0.03f, 0.22f, 0.03f), N.Hex("#5d5f61"));
            }
            if (o.blood)
            {
                Cube(chest, new Vector3(0.06f, 0.02f, 0.13f), new Vector3(0.09f, 0.12f, 0.01f), blood);
                Cube(spine, new Vector3(-0.07f, 0.1f, 0.125f), new Vector3(0.06f, 0.08f, 0.01f), blood);
            }
            // ---- neck & head
            var neck = jt[(int)J.Neck] = Pivot(chest, new Vector3(0, 0.3f, 0), "neck");
            Part(neck, new Vector3(0, -0.02f, 0), new Vector3(0.11f, 0.1f, 0.11f), o.skin, 1f, 1);
            head = jt[(int)J.Head] = Pivot(neck, new Vector3(0, 0.07f, 0.01f), "head");
            Part(head, new Vector3(0, 0, 0), new Vector3(0.21f, 0.25f, 0.24f), o.skin, 0.86f, 1, 0.12f, 7);
            Cube(head, new Vector3(0, 0.12f, 0.115f), new Vector3(0.04f, 0.05f, 0.04f), o.skin * 0.95f); // nose
            Cube(head, new Vector3(-0.105f, 0.12f, 0), new Vector3(0.03f, 0.06f, 0.05f), o.skin * 0.93f); // ears
            Cube(head, new Vector3(0.105f, 0.12f, 0), new Vector3(0.03f, 0.06f, 0.05f), o.skin * 0.93f);
            if (o.zombie)
            {
                var sock = N.Hex("#2a1e1c");
                Cube(head, new Vector3(-0.05f, 0.155f, 0.105f), new Vector3(0.065f, 0.05f, 0.02f), sock);
                Cube(head, new Vector3(0.05f, 0.155f, 0.105f), new Vector3(0.065f, 0.05f, 0.02f), sock);
                Cube(head, new Vector3(-0.05f, 0.155f, 0.115f), new Vector3(0.025f, 0.025f, 0.01f), N.Hex("#e8d36a"), null, true);
                Cube(head, new Vector3(0.05f, 0.155f, 0.115f), new Vector3(0.025f, 0.025f, 0.01f), N.Hex("#e8d36a"), null, true);
                Cube(head, new Vector3(0, 0.04f, 0.11f), new Vector3(0.1f, 0.08f, 0.03f), N.Hex("#2a0c0a")); // open mouth
                Cube(head, new Vector3(0, 0.075f, 0.122f), new Vector3(0.09f, 0.018f, 0.01f), N.Hex("#d9d1b8")); // teeth
                Cube(head, new Vector3(0, 0.008f, 0.122f), new Vector3(0.08f, 0.016f, 0.01f), N.Hex("#d9d1b8"));
                Cube(head, new Vector3(0.03f, 0.0f, 0.118f), new Vector3(0.05f, 0.05f, 0.01f), blood);
            }
            else
            {
                var eye = N.Hex("#2b2420");
                Cube(head, new Vector3(-0.048f, 0.15f, 0.112f), new Vector3(0.028f, 0.018f, 0.01f), eye);
                Cube(head, new Vector3(0.048f, 0.15f, 0.112f), new Vector3(0.028f, 0.018f, 0.01f), eye);
                Cube(head, new Vector3(0, 0.07f, 0.112f), new Vector3(0.05f, 0.012f, 0.01f), o.skin * 0.75f);
                Cube(head, new Vector3(0, 0.185f, 0.112f), new Vector3(0.13f, 0.014f, 0.01f), o.hair * 0.9f); // brows
                if (o.glasses)
                {
                    var fr = N.Hex("#1e1d1c");
                    Cube(head, new Vector3(-0.048f, 0.15f, 0.122f), new Vector3(0.06f, 0.045f, 0.006f), fr);
                    Cube(head, new Vector3(0.048f, 0.15f, 0.122f), new Vector3(0.06f, 0.045f, 0.006f), fr);
                    Cube(head, new Vector3(-0.048f, 0.15f, 0.126f), new Vector3(0.045f, 0.03f, 0.004f), N.Hex("#a9b6bd"));
                    Cube(head, new Vector3(0.048f, 0.15f, 0.126f), new Vector3(0.045f, 0.03f, 0.004f), N.Hex("#a9b6bd"));
                    Cube(head, new Vector3(-0.1f, 0.15f, 0.06f), new Vector3(0.008f, 0.01f, 0.11f), fr);
                    Cube(head, new Vector3(0.1f, 0.15f, 0.06f), new Vector3(0.008f, 0.01f, 0.11f), fr);
                }
                if (o.beard) Cube(head, new Vector3(0, 0.04f, 0.1f), new Vector3(0.17f, 0.08f, 0.05f), o.hair);
            }
            // hair
            if (o.hairStyle == 0) { Part(head, new Vector3(0, 0.2f, -0.01f), new Vector3(0.235f, 0.09f, 0.26f), o.hair, 0.8f, 1, 0.12f, 7); Cube(head, new Vector3(0, 0.14f, -0.11f), new Vector3(0.2f, 0.14f, 0.04f), o.hair); }
            else if (o.hairStyle == 1)
            {
                Part(head, new Vector3(0, 0.2f, -0.01f), new Vector3(0.24f, 0.1f, 0.27f), o.hair, 0.8f, 1, 0.12f, 7);
                Cube(head, new Vector3(0, 0.03f, -0.1f), new Vector3(0.24f, 0.36f, 0.06f), o.hair);
                Cube(head, new Vector3(-0.11f, 0.06f, 0.0f), new Vector3(0.04f, 0.3f, 0.16f), o.hair);
                Cube(head, new Vector3(0.11f, 0.06f, 0.0f), new Vector3(0.04f, 0.3f, 0.16f), o.hair);
            }
            else if (o.hairStyle == 2) { Cube(head, new Vector3(-0.1f, 0.17f, -0.03f), new Vector3(0.04f, 0.1f, 0.17f), o.hair); Cube(head, new Vector3(0.1f, 0.17f, -0.03f), new Vector3(0.04f, 0.1f, 0.17f), o.hair); Cube(head, new Vector3(0, 0.2f, -0.1f), new Vector3(0.18f, 0.1f, 0.05f), o.hair); }
            if (o.hood) Cube(chest, new Vector3(0, 0.3f, -0.15f), new Vector3(0.3f, 0.14f, 0.1f), o.shirt);
            if (o.hat == 1) { Part(head, new Vector3(0, 0.21f, 0), new Vector3(0.29f, 0.13f, 0.31f), o.hatColor, 0.75f, 1, 0.35f, 8); Part(head, new Vector3(0, 0.21f, 0.02f), new Vector3(0.34f, 0.02f, 0.38f), o.hatColor, 1f, 1, 0.35f, 8); }
            else if (o.hat == 2) { Part(head, new Vector3(0, 0.21f, 0), new Vector3(0.25f, 0.08f, 0.27f), o.hatColor, 0.85f, 1); Cube(head, new Vector3(0, 0.22f, 0.15f), new Vector3(0.2f, 0.02f, 0.12f), o.hatColor); }
            else if (o.hat == 3) Part(head, new Vector3(0, 0.19f, 0), new Vector3(0.29f, 0.14f, 0.31f), o.hatColor, 0.7f, 1, 0.2f, 8);
            // ---- arms
            for (int s = -1; s <= 1; s += 2)
            {
                var ua = Pivot(chest, new Vector3(0.235f * s, 0.25f, 0), s < 0 ? "uarmL" : "uarmR");
                Part(ua, new Vector3(0, 0.03f, 0), new Vector3(0.13f, 0.17f, 0.14f), o.openJacket || o.longSleeves ? o.shirt : o.shirt, 0.9f, -1); // sleeve / shoulder
                Part(ua, new Vector3(0, -0.12f, 0), new Vector3(0.1f, 0.18f, 0.105f), sleeve, 0.9f, -1);
                var la = Pivot(ua, new Vector3(0, -0.29f, 0), s < 0 ? "larmL" : "larmR");
                Part(la, Vector3.zero, new Vector3(0.09f, 0.27f, 0.095f), o.longSleeves ? o.shirt : o.skin, 0.78f, -1);
                if (o.longSleeves) Part(la, new Vector3(0, -0.2f, 0), new Vector3(0.075f, 0.07f, 0.08f), o.inner.a > 0 && !o.zombie ? o.inner : o.skin, 1f, -1);
                var hd = Pivot(la, new Vector3(0, -0.27f, 0), s < 0 ? "handL" : "handR");
                Cube(hd, new Vector3(0, -0.05f, 0.005f), new Vector3(0.07f, 0.1f, 0.085f), o.zombie && o.blood && s > 0 ? blood : o.skin);
                Cube(hd, new Vector3(0, -0.02f, 0.05f), new Vector3(0.03f, 0.06f, 0.03f), o.skin); // thumb
                if (s < 0) { jt[(int)J.UArmL] = ua; jt[(int)J.LArmL] = la; jt[(int)J.HandL] = hd; handL = hd; }
                else { jt[(int)J.UArmR] = ua; jt[(int)J.LArmR] = la; jt[(int)J.HandR] = hd; hand = Pivot(hd, new Vector3(0, -0.07f, 0.02f), "grip"); }
            }
            // ---- legs
            for (int s = -1; s <= 1; s += 2)
            {
                var th = Pivot(pelvis, new Vector3(0.1f * s, -0.07f, 0), s < 0 ? "thighL" : "thighR");
                Part(th, Vector3.zero, new Vector3(0.15f, 0.44f, 0.16f), o.pants, 0.78f, -1);
                if (o.torn && s > 0) Cube(th, new Vector3(0.0f, -0.3f, 0.075f), new Vector3(0.07f, 0.09f, 0.01f), o.skin);
                var sh = Pivot(th, new Vector3(0, -0.43f, 0), s < 0 ? "shinL" : "shinR");
                Part(sh, Vector3.zero, new Vector3(0.12f, 0.42f, 0.13f), o.pants, 0.8f, -1);
                if (o.blood && s < 0) Cube(sh, new Vector3(0.02f, -0.1f, 0.06f), new Vector3(0.05f, 0.07f, 0.01f), blood);
                var ft = Pivot(sh, new Vector3(0, -0.42f, 0), s < 0 ? "footL" : "footR");
                Cube(ft, new Vector3(0, -0.04f, 0.05f), new Vector3(0.11f, 0.08f, 0.25f), s < 0 ? o.shoeL : o.shoeR);
                if (s < 0) { jt[(int)J.ThighL] = th; jt[(int)J.ShinL] = sh; jt[(int)J.FootL] = ft; }
                else { jt[(int)J.ThighR] = th; jt[(int)J.ShinR] = sh; jt[(int)J.FootR] = ft; }
            }
            pelY = pelTarget = pelvisY;
            // merge the static pieces of every bone into one mesh (≈17 renderers per character instead of ~55)
            foreach (var t in GetComponentsInChildren<Transform>()) if (t.GetComponent<MeshFilter>() == null) Merge(t);
        }

        static void Merge(Transform joint)
        {
            var parts = new List<MeshFilter>();
            foreach (Transform c in joint) { var mf = c.GetComponent<MeshFilter>(); if (mf != null && c.childCount == 0) parts.Add(mf); }
            if (parts.Count == 0) return;
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var order = new List<Material>();
            Matrix4x4 inv = joint.worldToLocalMatrix;
            foreach (var mf in parts)
            {
                var mat = mf.GetComponent<MeshRenderer>().sharedMaterial;
                List<CombineInstance> l;
                if (!groups.TryGetValue(mat, out l)) { l = new List<CombineInstance>(); groups[mat] = l; order.Add(mat); }
                l.Add(new CombineInstance { mesh = mf.sharedMesh, transform = inv * mf.transform.localToWorldMatrix });
            }
            var subs = new CombineInstance[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                var gm = new Mesh(); gm.CombineMeshes(groups[order[i]].ToArray(), true, true);
                subs[i] = new CombineInstance { mesh = gm, transform = Matrix4x4.identity };
            }
            var mesh = new Mesh(); mesh.CombineMeshes(subs, false, false);
            mesh.RecalculateBounds();
            foreach (var mf in parts) { mf.gameObject.SetActive(false); Object.Destroy(mf.gameObject); }
            var go = new GameObject("mesh");
            go.transform.SetParent(joint, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = order.ToArray();
        }

        public void SetLayer(int layer) { lookLayer = layer; foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
        public const int VisLayer = 31;

        // ------------------------------------------------------------ animation
        void T(J j, float x, float y = 0, float z = 0) { tgt[(int)j] = new Vector3(x, y, z); }
        void Add(J j, float x, float y = 0, float z = 0) { tgt[(int)j] += new Vector3(x, y, z); }

        void Legs(float t, float a, float knee, bool limp = false)
        {
            float s = Mathf.Sin(t), c = Mathf.Cos(t);
            T(J.ThighL, -a * s * (limp ? 0.45f : 1f)); T(J.ThighR, a * s);
            // knee folds while that leg swings forward and is nearly straight while its foot pushes on the ground
            T(J.ShinL, limp ? 4 : knee * Mathf.Max(0, c) + 4); T(J.ShinR, knee * Mathf.Max(0, -c) + 4);
            T(J.FootL, -tgt[(int)J.ThighL].x * 0.3f); T(J.FootR, -tgt[(int)J.ThighR].x * 0.3f);
        }

        void ArmsSwing(float t, float a, float elbow)
        {
            float s = Mathf.Sin(t);
            T(J.UArmL, a * s, 0, -6); T(J.UArmR, -a * s, 0, 6);
            T(J.LArmL, -elbow - Mathf.Max(0, s) * elbow * 0.4f); T(J.LArmR, -elbow - Mathf.Max(0, -s) * elbow * 0.4f);
            T(J.HandL, 0); T(J.HandR, 0);
        }

        /// <param name="a">action / state</param>
        /// <param name="move">0..1 movement speed</param>
        /// <param name="t">gait phase (radians)</param>
        /// <param name="k">0..1 progress of a one-shot action</param>
        /// <param name="weapon">0 none, 1 melee, 2 pistol, 3 rifle / long gun, 4 throwable</param>
        public void Animate(Act a, float move, float t, float k, int weapon, float dt)
        {
            for (int i = 0; i < tgt.Length; i++) tgt[i] = Vector3.zero;
            pelTarget = pelvisY; rootTarget = Vector3.zero; pelRotT = Vector3.zero;
            float breathe = Mathf.Sin(Time.time * 1.6f + GetInstanceIDHash()) * 1.5f;
            float rate = 12f;
            switch (a)
            {
                case Act.Idle:
                    T(J.Spine, 1 + breathe * 0.5f); T(J.Chest, breathe * 0.5f);
                    T(J.UArmL, 2, 0, -5); T(J.UArmR, 2, 0, 5); T(J.LArmL, -10); T(J.LArmR, -10);
                    T(J.ShinL, 3); T(J.ShinR, 3);
                    break;
                case Act.Walk:
                    Legs(t, 28 * move + 6, 45 * move + 8); ArmsSwing(t, 24 * move + 4, 14);
                    T(J.Spine, 3); T(J.Head, -2);
                    pelTarget = pelvisY - 0.02f * Mathf.Abs(Mathf.Cos(t)) * move;
                    break;
                case Act.Sprint:
                    Legs(t, 48, 95); ArmsSwing(t, 50, 85);
                    T(J.Spine, 14); T(J.Head, -10);
                    pelTarget = pelvisY - 0.05f + 0.04f * Mathf.Abs(Mathf.Sin(t));
                    break;
                case Act.Crouch:
                case Act.CrouchWalk:
                    {
                        float m = a == Act.CrouchWalk ? move : 0;
                        float s = Mathf.Sin(t) * 18 * m;
                        T(J.ThighL, -78 + s); T(J.ThighR, -70 - s); T(J.ShinL, 112 - s * 0.5f); T(J.ShinR, 100 + s * 0.5f);
                        T(J.FootL, -32); T(J.FootR, -28);
                        T(J.Spine, 26); T(J.Chest, 8); T(J.Head, -26);
                        T(J.UArmL, -22 + s * 0.4f, 0, -10); T(J.UArmR, -22 - s * 0.4f, 0, 10); T(J.LArmL, -35); T(J.LArmR, -35);
                        pelTarget = pelvisY - 0.4f;
                    }
                    break;
                case Act.Jump:
                    T(J.ThighL, -62); T(J.ShinL, 80); T(J.ThighR, 15); T(J.ShinR, 55); T(J.FootR, 25);
                    T(J.UArmL, -150, 0, -25); T(J.UArmR, -140, 0, 25); T(J.LArmL, -35); T(J.LArmR, -35);
                    T(J.Spine, -4); T(J.Head, -8);
                    rate = 16;
                    break;
                case Act.Vault:
                    T(J.ThighL, -85, 0, -30); T(J.ShinL, 80); T(J.ThighR, -70, 0, -20); T(J.ShinR, 95);
                    T(J.UArmR, -10, 0, 14); T(J.LArmR, 0); T(J.UArmL, -75, 0, -55); T(J.LArmL, -25);
                    T(J.Spine, 20); T(J.Head, -15);
                    rootTarget = new Vector3(0, 0, 35 * Mathf.Sin(k * Mathf.PI));
                    rate = 18;
                    break;
                case Act.Climb:
                    {
                        float s = Mathf.Sin(t * 1.2f);
                        T(J.UArmL, -165 + 18 * s, 0, -8); T(J.UArmR, -165 - 18 * s, 0, 8); T(J.LArmL, -25 + 15 * s); T(J.LArmR, -25 - 15 * s);
                        T(J.ThighL, -55 - 30 * s); T(J.ShinL, 80 + 30 * s); T(J.ThighR, -55 + 30 * s); T(J.ShinR, 80 - 30 * s);
                        T(J.Spine, -6); T(J.Head, -25);
                    }
                    break;
                case Act.Limp:
                    Legs(t, 22 * move + 4, 30 * move, true);
                    T(J.UArmL, -12, 0, -4); T(J.LArmL, -45); T(J.UArmR, -14 * Mathf.Sin(t) * move, 0, 8); T(J.LArmR, -12);
                    T(J.Spine, 10, 0, 6 * Mathf.Sin(t)); T(J.Head, -4, 0, -4);
                    pelTarget = pelvisY - 0.03f - 0.04f * Mathf.Max(0, Mathf.Sin(t));
                    break;
                case Act.Drive:
                    T(J.ThighL, -85); T(J.ThighR, -85); T(J.ShinL, 85); T(J.ShinR, 85);
                    T(J.UArmL, -55, 0, -8); T(J.UArmR, -55, 0, 8); T(J.LArmL, -35); T(J.LArmR, -35);
                    pelTarget = pelvisY - 0.45f;
                    break;
                case Act.Dead:
                    T(J.UArmL, -10, 0, -60); T(J.UArmR, 0, 0, 70); T(J.LArmL, -30); T(J.ShinL, 25);
                    rootTarget = new Vector3(-90, 0, 0); pelTarget = 0.18f;
                    break;

                // ------------------------------------------------ zombies
                case Act.ZIdle:
                    T(J.Spine, 14 + breathe); T(J.Chest, 6); T(J.Neck, 10); T(J.Head, 6, 0, 16);
                    T(J.UArmL, 6 + breathe, 0, -10); T(J.UArmR, 4 - breathe, 0, 12); T(J.LArmL, -20); T(J.LArmR, -14);
                    T(J.ThighL, -6); T(J.ShinL, 12); T(J.ThighR, 4); T(J.ShinR, 8);
                    pelTarget = pelvisY - 0.04f;
                    rate = 6;
                    break;
                case Act.ZWalk:
                    Legs(t, 22 * move + 4, 30 * move + 10);
                    T(J.UArmL, 8 + 10 * Mathf.Sin(t), 0, -12); T(J.UArmR, 6 - 10 * Mathf.Sin(t), 0, 12); T(J.LArmL, -18); T(J.LArmR, -26);
                    T(J.Spine, 16, 6 * Mathf.Sin(t * 0.5f), 4 * Mathf.Sin(t)); T(J.Neck, 12); T(J.Head, 4, 0, 18);
                    pelTarget = pelvisY - 0.05f - 0.03f * Mathf.Abs(Mathf.Sin(t));
                    rate = 8;
                    break;
                case Act.ZRun:
                    Legs(t, 50, 100); ArmsSwing(t, 55, 70);
                    T(J.Spine, 24, 0, 5 * Mathf.Sin(t)); T(J.Head, -10, 0, 10);
                    pelTarget = pelvisY - 0.06f + 0.05f * Mathf.Abs(Mathf.Sin(t));
                    break;
                case Act.ZChase:
                    Legs(t, 34 * move + 8, 60 * move + 10);
                    T(J.UArmL, -82 + 8 * Mathf.Sin(t), -6, -10); T(J.UArmR, -78 - 8 * Mathf.Sin(t), 6, 10); T(J.LArmL, -12); T(J.LArmR, -18);
                    T(J.HandL, -20); T(J.HandR, -20);
                    T(J.Spine, 20, 0, 4 * Mathf.Sin(t)); T(J.Neck, -6); T(J.Head, -8, 0, 8);
                    pelTarget = pelvisY - 0.05f;
                    break;
                case Act.ZAttack:
                    {
                        float up = k < 0.55f ? k / 0.55f : 1 - (k - 0.55f) / 0.45f;
                        float slam = k < 0.55f ? 0 : 1;
                        T(J.UArmL, Mathf.Lerp(-90, -165, up) + slam * 40, 0, -35 * up); T(J.UArmR, Mathf.Lerp(-90, -170, up) + slam * 40, 0, 35 * up);
                        T(J.LArmL, -30); T(J.LArmR, -30); T(J.HandL, -30); T(J.HandR, -30);
                        T(J.Spine, Mathf.Lerp(-6, 28, slam)); T(J.Head, -15);
                        T(J.ThighL, -25); T(J.ShinL, 25); T(J.ThighR, 15); T(J.ShinR, 10);
                        pelTarget = pelvisY - 0.06f;
                        rate = 18;
                    }
                    break;
                case Act.ZHit:
                    T(J.Spine, -18, 10, 0); T(J.Chest, -8); T(J.Head, -30, 0, -12);
                    T(J.UArmL, -40, 0, -65); T(J.UArmR, -50, 0, 60); T(J.LArmL, -40); T(J.LArmR, -50);
                    T(J.ThighL, -15); T(J.ShinL, 25); T(J.ThighR, 10); T(J.ShinR, 8);
                    rate = 20;
                    break;
                case Act.ZKnock:
                    T(J.UArmL, -60, 0, -70); T(J.UArmR, -50, 0, 75); T(J.LArmL, -30); T(J.LArmR, -20);
                    T(J.ThighL, -40); T(J.ShinL, 45); T(J.ThighR, -70); T(J.ShinR, 30);
                    T(J.Head, 25);
                    rootTarget = new Vector3(-88 * Mathf.Clamp01(k * 3), 0, 0); pelTarget = Mathf.Lerp(pelvisY, 0.2f, Mathf.Clamp01(k * 3));
                    rate = 10;
                    break;
                case Act.ZBurn:
                    {
                        float f = Time.time * 14;
                        Legs(t, 30 * move + 8, 50 * move + 10);
                        T(J.UArmL, -140 + 35 * Mathf.Sin(f), 10 * Mathf.Cos(f), -40); T(J.UArmR, -150 + 35 * Mathf.Cos(f * 1.1f), 0, 45);
                        T(J.LArmL, -50 + 30 * Mathf.Sin(f * 1.3f)); T(J.LArmR, -60);
                        T(J.Spine, -10, 15 * Mathf.Sin(f * 0.5f), 0); T(J.Head, -30, 0, 10 * Mathf.Sin(f));
                        rate = 14;
                    }
                    break;
            }

            // ------------------------------------------------ upper-body layer: actions and holding weapons
            bool lowerOnly = a == Act.Idle || a == Act.Walk || a == Act.Crouch || a == Act.CrouchWalk || a == Act.Limp || a == Act.Sprint;
            switch (a)
            {
                case Act.Equip:
                    {
                        // reach to the hip / back, bring the item to the front
                        float r = Mathf.Sin(k * Mathf.PI);
                        Base(t, move);
                        T(J.UArmR, Mathf.Lerp(-30, 30, r), 0, Mathf.Lerp(10, 28, r)); T(J.LArmR, Mathf.Lerp(-80, -30, r));
                        T(J.UArmL, -30, 0, -8); T(J.LArmL, -70); T(J.Spine, 6, -15 * r, 0);
                    }
                    break;
                case Act.Aim:
                case Act.Fire:
                case Act.Reload:
                    Base(t, move);
                    float kick = a == Act.Fire ? Mathf.Max(0, 1 - k * 4) * 12 : 0;
                    if (weapon == 3)
                    {
                        T(J.UArmR, -62 + kick, 25, 28); T(J.LArmR, -92); T(J.HandR, 0);
                        T(J.UArmL, -78 + kick, -30, -8); T(J.LArmL, -28); T(J.Chest, 0, -12, 0); T(J.Head, 6, -8, 4);
                    }
                    else
                    {
                        T(J.UArmR, -86 + kick * 1.5f, -8, 0); T(J.LArmR, -6); T(J.UArmL, -80 + kick, 32, 0); T(J.LArmL, -24);
                        T(J.Head, 2);
                    }
                    if (a == Act.Reload)
                    {
                        float r = Mathf.Sin(k * Mathf.PI * 2);
                        T(J.UArmR, -40, 10, 14); T(J.LArmR, -80);
                        T(J.UArmL, -45 + 15 * r, -10, -10); T(J.LArmL, -95 - 10 * r); T(J.Head, 22);
                    }
                    break;
                case Act.Melee:
                    {
                        Base(t, move);
                        float wind = k < 0.38f ? k / 0.38f : 0, strike = k < 0.38f ? 0 : Mathf.Clamp01((k - 0.38f) / 0.25f), rec = Mathf.Clamp01((k - 0.65f) / 0.35f);
                        float ax = k < 0.38f ? Mathf.Lerp(-40, -160, wind) : Mathf.Lerp(-160, -25, strike);
                        ax = Mathf.Lerp(ax, -30, rec);
                        T(J.UArmR, ax, 0, Mathf.Lerp(15, 8, strike)); T(J.LArmR, Mathf.Lerp(-70, -15, strike));
                        T(J.UArmL, -45, 0, -40); T(J.LArmL, -35);
                        T(J.Spine, Mathf.Lerp(-4, 14, strike), Mathf.Lerp(18, -22, strike), 0);
                        T(J.ThighL, -28); T(J.ShinL, 22); T(J.ThighR, 20); T(J.ShinR, 12);
                        rate = 22;
                    }
                    break;
                case Act.Throw:
                    {
                        Base(t, move);
                        float wind = Mathf.Clamp01(k / 0.5f), rel = Mathf.Clamp01((k - 0.5f) / 0.3f);
                        T(J.UArmR, Mathf.Lerp(Mathf.Lerp(-20, -150, wind), -40, rel), 0, Mathf.Lerp(40, 10, rel)); T(J.LArmR, Mathf.Lerp(-90, -10, rel));
                        T(J.UArmL, -70, 0, -35); T(J.LArmL, -15);
                        T(J.Spine, Mathf.Lerp(-6, 16, rel), Mathf.Lerp(25, -25, rel), 0);
                        T(J.ThighL, -30); T(J.ShinL, 20); T(J.ThighR, 22); T(J.ShinR, 10);
                        rate = 18;
                    }
                    break;
                case Act.Use:
                    Base(t, move);
                    T(J.UArmR, -38, -18, 6); T(J.LArmR, -82); T(J.UArmL, -36, 18, -6); T(J.LArmL, -80);
                    T(J.HandR, 10 * Mathf.Sin(Time.time * 9)); T(J.Head, 28); T(J.Spine, 6);
                    break;
                case Act.Eat:
                    Base(t, move);
                    T(J.UArmR, -48, -22, 10); T(J.LArmR, -128 + 6 * Mathf.Sin(Time.time * 10)); T(J.UArmL, -22, 10, -10); T(J.LArmL, -60);
                    T(J.Head, 6 + 3 * Mathf.Sin(Time.time * 12));
                    break;
                case Act.Drink:
                    Base(t, move);
                    T(J.UArmR, -112, -10, 25); T(J.LArmR, -105); T(J.UArmL, 4, 0, -10); T(J.LArmL, -12);
                    T(J.Head, -28); T(J.Spine, -5);
                    break;
                case Act.Loot:
                    {
                        float r = Mathf.Sin(Time.time * 6);
                        T(J.ThighL, -88); T(J.ShinL, 88); T(J.FootL, 0); T(J.ThighR, 5); T(J.ShinR, 95); T(J.FootR, 40);
                        T(J.Spine, 32); T(J.Chest, 10); T(J.Head, 10);
                        T(J.UArmL, -58 + 10 * r, 0, -8); T(J.LArmL, -40); T(J.UArmR, -55 - 10 * r, 0, 8); T(J.LArmR, -45);
                        pelTarget = pelvisY - 0.45f;
                    }
                    break;
                case Act.Build:
                    {
                        float h = Mathf.Sin(Time.time * 9);
                        T(J.Spine, 32); T(J.Chest, 8); T(J.Head, 10);
                        T(J.ThighL, -30); T(J.ShinL, 30); T(J.ThighR, 15); T(J.ShinR, 25);
                        T(J.UArmR, -65 + 40 * h, 0, 12); T(J.LArmR, -60 - 20 * h); T(J.UArmL, -55, 0, -12); T(J.LArmL, -45);
                        pelTarget = pelvisY - 0.08f;
                    }
                    break;
            }
            // holding a weapon while walking (lower-body states only)
            if (lowerOnly && weapon > 0 && a != Act.Sprint)
            {
                if (weapon == 3) { T(J.UArmR, -30, 10, 18); T(J.LArmR, -85); T(J.UArmL, -55, -25, -6); T(J.LArmL, -40); }
                else if (weapon == 2) { T(J.UArmR, -20, 0, 8); T(J.LArmR, -45); }
                else if (weapon == 1) { Add(J.UArmR, -4); T(J.LArmR, -18); T(J.HandR, 15); } // arm hangs, wrist tips the weapon down (ulnar carry)
            }

            // ------------------------------------------------ secondary motion: hips, shoulders, head, feet, breathing
            Secondary(a, move, t, weapon);

            // ------------------------------------------------ apply (two-stage smoothing: soft ease-in / ease-out between poses)
            bool gait = IsGait(a);
            if (a != lastAct) { actBlend = 0f; lastAct = a; }
            actBlend = Mathf.Min(1f, actBlend + dt * 2.5f);
            float r1 = gait ? Mathf.Max(rate, 18f) : rate;
            float f1 = 1 - Mathf.Exp(-r1 * dt);
            float f2 = 1 - Mathf.Exp(-r1 * 1.8f * dt);
            if (!midInit) { for (int i = 0; i < jt.Length; i++) mid[i] = jt[i] != null ? jt[i].localRotation : Quaternion.identity; pelMid = pelY; midInit = true; }
            for (int i = 0; i < jt.Length; i++)
                if (jt[i] != null)
                {
                    mid[i] = Quaternion.Slerp(mid[i], Quaternion.Euler(tgt[i]), f1);
                    jt[i].localRotation = Quaternion.Slerp(jt[i].localRotation, mid[i], f2);
                }
            pelMid = Mathf.Lerp(pelMid, pelTarget, f1);
            pelY = Mathf.Lerp(pelY, pelMid, f2);
            pelRot = Vector3.Lerp(pelRot, pelRotT, f1);
            pelvis.localRotation = Quaternion.Euler(pelRot);
            pelvis.localPosition = new Vector3(0, pelY, 0);
            rootRot = Vector3.Lerp(rootRot, rootTarget, f2);
            pose.localRotation = Quaternion.Euler(rootRot);
            pose.localPosition = Vector3.up * (Mathf.Abs(rootRot.x) / 90f * 0.13f);
            swing = Mathf.Max(0, swing - dt * 3f);
            float g = a == Act.ZChase || a == Act.ZAttack || a == Act.ZBurn ? 0.55f : a == Act.Climb || a == Act.Vault ? 0.9f : a == Act.Dead || a == Act.ZKnock ? 0.2f : 0.25f;
            float gr = weapon > 0 || a == Act.Eat || a == Act.Drink || a == Act.Use || a == Act.Build ? 1f : g;
            gripR = Mathf.Lerp(gripR, gr, f2); gripL = Mathf.Lerp(gripL, weapon == 3 ? 0.9f : g, f2);
            UpdateHands(a, weapon, k, dt);
            ikMode = weapon != 3 ? 0 : lowerOnly ? 1 : (a == Act.Aim || a == Act.Fire) ? 2 : 0;
            if (skin != null) ClipUpdate(a, move, k, weapon, dt);
            dirty = true;
        }

        static bool IsGait(Act a)
        {
            return a == Act.Walk || a == Act.Sprint || a == Act.CrouchWalk || a == Act.Limp || a == Act.ZWalk || a == Act.ZRun || a == Act.ZChase || a == Act.ZBurn;
        }

        /// <summary>
        /// Layer of small motions on top of the key pose: hip sway and roll, counter-rotating shoulders, head that stays
        /// level, heel-strike / toe-off on the feet, elbows that lag the swing, idle weight shift and breathing.
        /// </summary>
        void Secondary(Act a, float move, float t, int weapon)
        {
            float time = Time.time + GetInstanceIDHash() * 0.37f;
            if (IsGait(a) && move > 0.02f)
            {
                float m = Mathf.Clamp01(move);
                float s = Mathf.Sin(t), c = Mathf.Cos(t), s2 = Mathf.Sin(2 * t);
                float big = a == Act.Sprint || a == Act.ZRun ? 1.4f : a == Act.CrouchWalk ? 0.6f : 1f;
                // hips turn with the leading leg and drop on the swing side; shoulders turn the other way
                pelRotT += new Vector3(0, 9f * s * m * big, 4f * c * m);
                Add(J.Spine, 1.5f * s2 * m, -5f * s * m * big, -2.5f * c * m);
                Add(J.Chest, 0, -7f * s * m * big, -1.5f * c * m);
                Add(J.Neck, -1f * s2 * m, 6f * s * m * big, 1.5f * c * m);   // keeps the head steady
                Add(J.Head, -1.5f * s2 * m, 3f * s * m, 1.5f * c * m);
                // body bob: lowest at each foot contact, two bumps per stride
                pelTarget += -0.022f * m * big * (0.5f + 0.5f * Mathf.Cos(2 * t + 0.6f));
                // feet: heel strike (toe up) in front, toe-off (heel up) behind
                if (a != Act.CrouchWalk)
                {
                    Add(J.FootL, (-12f * Mathf.Max(0, s) * Mathf.Max(0, -c) + 20f * Mathf.Max(0, -s) * Mathf.Max(0, c)) * m);
                    Add(J.FootR, (-12f * Mathf.Max(0, -s) * Mathf.Max(0, c) + 20f * Mathf.Max(0, s) * Mathf.Max(0, -c)) * m);
                }
                // elbows lag the arm swing a little
                if (weapon == 0 && a != Act.ZChase && a != Act.ZBurn)
                {
                    Add(J.LArmL, -6f * Mathf.Max(0, Mathf.Sin(t - 0.8f)) * m * big);
                    Add(J.LArmR, -6f * Mathf.Max(0, -Mathf.Sin(t - 0.8f)) * m * big);
                    Add(J.HandL, -5f * Mathf.Sin(t - 1.2f) * m); Add(J.HandR, 5f * Mathf.Sin(t - 1.2f) * m);
                }
            }
            else if (a == Act.Idle || a == Act.ZIdle || a == Act.Aim || a == Act.Crouch)
            {
                // weight shift from foot to foot, breathing in the chest and shoulders, slow look-around
                float w = Mathf.Sin(time * 0.45f), br = Mathf.Sin(time * 1.7f);
                float lookY = (Mathf.PerlinNoise(time * 0.18f, 3.1f) - 0.5f) * (a == Act.Aim ? 4f : 26f);
                float lookX = (Mathf.PerlinNoise(time * 0.15f, 7.7f) - 0.5f) * 8f;
                pelRotT += new Vector3(0, 2f * w, 2.5f * w);
                Add(J.Spine, 0, -1.5f * w, -2f * w);
                Add(J.Chest, -1.2f * br, 0, 0);
                Add(J.Neck, lookX * 0.4f, lookY * 0.4f, 0);
                Add(J.Head, lookX * 0.6f + 0.8f * br, lookY * 0.6f, 0);
                if (a != Act.Aim) { Add(J.UArmL, 0.8f * br, 0, -0.8f * br); Add(J.UArmR, 0.8f * br, 0, 0.8f * br); }
                if (a == Act.Idle) { Add(J.ShinL, 3f * Mathf.Max(0, w)); Add(J.ShinR, 3f * Mathf.Max(0, -w)); }
                pelTarget += -0.008f * Mathf.Abs(w);
            }
        }

        /// <summary>Legs for actions done standing or walking.</summary>
        void Base(float t, float move)
        {
            if (move > 0.1f) Legs(t, 22 * move, 35 * move);
            else { T(J.ShinL, 4); T(J.ShinR, 4); T(J.ThighL, -3); T(J.ThighR, 3); }
        }

        int hashCache = -1;
        float GetInstanceIDHash() { if (hashCache < 0) hashCache = Mathf.Abs(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this)) % 100; return hashCache; }
    }
}
