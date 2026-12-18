using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MDW
{
    /// <summary>GPU-instanced Monterey pines, cypresses, coast live oaks, cedars, saplings, bushes, ferns, grass, wild flowers (poppies, lupines, roses, sunflowers), crops and rocks.</summary>
    public class Vegetation : MonoBehaviour
    {
        class Kind
        {
            public Mesh mesh; public Material[] mats; public bool shadows; public float viewDist;
            public Quaternion fix = Quaternion.identity; public float baseScale = 1f;
            public Dictionary<Vector2Int, List<Matrix4x4>> cells = new Dictionary<Vector2Int, List<Matrix4x4>>();
            public Dictionary<Vector2Int, Matrix4x4[][]> baked = new Dictionary<Vector2Int, Matrix4x4[][]>();
        }

        const float Cell = 50f;
        readonly List<Kind> kinds = new List<Kind>();
        Transform colRoot;

        public static float DensityAt(float x, float z)
        {
            string zone = World.Zone(x, z);
            float n = N.Fbm(x * 0.012f + 40, z * 0.012f - 13);
            float baseD = zone == "forest" ? 0.55f : zone == "grass" ? 0.12f : zone == "farm" ? 0.05f : zone == "town" ? 0.12f : zone == "city" ? 0.05f : 0f;
            return baseD + (n - 0.45f) * 0.9f;
        }

        static Mesh PineMesh(out Material[] mats, float widthMul, int layers, string needleHex)
        {
            var mb = new MB();
            var bark = Mat.Get("#4a3a2e"); var needle = Mat.Get(needleHex); var tip = Mat.Get(N.Hex(needleHex) * 1.18f);
            mb.Cyl(bark, Vector3.zero, 0.32f, 0.2f, 3.2f, 6);
            float y = 2.2f, r = 2.5f * widthMul, h = 3.2f;
            for (int i = 0; i < layers; i++)
            {
                mb.Cyl(i % 2 == 0 ? needle : tip, new Vector3(0, y, 0), r, 0f, h, 7, true, i * 0.45f);
                y += h * 0.55f; r *= 0.74f; h *= 0.88f;
            }
            return mb.Build(out mats);
        }

        /// <summary>Monterey cypress: crooked trunk with flat, wind-swept layers of foliage.</summary>
        static Mesh CypressMesh(out Material[] mats)
        {
            var mb = new MB();
            var bark = Mat.Get("#5a4a3e"); var leaf = Mat.Get("#33482f"); var leaf2 = Mat.Get("#3e5636");
            mb.Box(bark, Matrix4x4.TRS(new Vector3(0.3f, 2f, 0), Quaternion.Euler(0, 0, -12), new Vector3(0.5f, 4.2f, 0.5f)));
            mb.Box(bark, Matrix4x4.TRS(new Vector3(-0.8f, 4.2f, 0.3f), Quaternion.Euler(10, 0, 50), new Vector3(0.28f, 2.8f, 0.28f)));
            mb.Box(bark, Matrix4x4.TRS(new Vector3(1.4f, 4.4f, -0.2f), Quaternion.Euler(-6, 0, -55), new Vector3(0.26f, 2.6f, 0.26f)));
            mb.Cyl(leaf, new Vector3(0.6f, 4.6f, 0), 3.6f, 3.0f, 1.0f, 7);
            mb.Cyl(leaf2, new Vector3(-1.6f, 5.0f, 0.6f), 2.4f, 1.9f, 0.9f, 7, false, 0.4f);
            mb.Cyl(leaf2, new Vector3(2.6f, 5.2f, -0.4f), 2.2f, 1.7f, 0.8f, 7, false, 0.9f);
            mb.Cyl(leaf, new Vector3(0.4f, 5.5f, 0.2f), 2.6f, 1.6f, 0.9f, 7, false, 0.2f);
            return mb.Build(out mats);
        }

        /// <summary>Coast live oak: short trunk, broad round leafy crown.</summary>
        static Mesh OakMesh(out Material[] mats, string leafHex)
        {
            var mb = new MB();
            var bark = Mat.Get("#4a3d33"); var leaf = Mat.Get(leafHex); var leaf2 = Mat.Get(N.Hex(leafHex) * 1.15f);
            mb.Cyl(bark, Vector3.zero, 0.4f, 0.25f, 3.6f, 6);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 20f;
                var rot = Quaternion.Euler(0, a, 0) * Quaternion.Euler(0, 0, -45f);
                mb.Box(bark, Matrix4x4.TRS(new Vector3(0, 3.0f, 0) + rot * new Vector3(0, 0.9f, 0), rot, new Vector3(0.18f, 2f, 0.18f)));
            }
            mb.Cyl(leaf, new Vector3(0, 3.6f, 0), 3.4f, 2.6f, 2.0f, 8);
            mb.Cyl(leaf2, new Vector3(0, 5.6f, 0), 2.6f, 0.8f, 1.6f, 8, false, 0.3f);
            mb.Cyl(leaf2, new Vector3(2.2f, 4.0f, 0.8f), 1.6f, 1.0f, 1.6f, 6, false, 0.5f);
            mb.Cyl(leaf, new Vector3(-2.0f, 4.2f, -1.0f), 1.6f, 1.0f, 1.5f, 6, false, 0.1f);
            return mb.Build(out mats);
        }

        static Mesh BushMesh(out Material[] mats, string hex)
        {
            var mb = new MB();
            var m = Mat.Get(hex); var m2 = Mat.Get(N.Hex(hex) * 1.15f);
            mb.Cyl(m, Vector3.zero, 0.9f, 0.6f, 0.9f, 6);
            mb.Cyl(m2, new Vector3(0.4f, 0.4f, 0.2f), 0.6f, 0.2f, 0.7f, 6, false, 0.5f);
            return mb.Build(out mats);
        }

        static Mesh FernMesh(out Material[] mats, string col, int blades, float h)
        {
            var mb = new MB();
            var m = Mat.Get(col);
            for (int i = 0; i < blades; i++)
            {
                float a = i * 360f / blades;
                var rot = Quaternion.Euler(0, a, 0) * Quaternion.Euler(28, 0, 0);
                mb.Box(m, Matrix4x4.TRS(rot * new Vector3(0, h * 0.5f, 0), rot, new Vector3(0.18f, h, 0.05f)));
            }
            return mb.Build(out mats);
        }

        static Mesh FlowerMesh(out Material[] mats, string petal, float h = 0.7f, float size = 0.28f)
        {
            var mb = new MB();
            mb.Box(Mat.Get("#4f6a3a"), new Vector3(0, h / 2, 0), new Vector3(0.05f, h, 0.05f));
            mb.Box(Mat.Get(petal), new Vector3(0, h + 0.05f, 0), new Vector3(size, 0.12f, size), 45);
            return mb.Build(out mats);
        }

        static Mesh CropMesh(out Material[] mats)
        {
            var mb = new MB();
            var stalk = Mat.Get("#7d8f3e"); var leaf = Mat.Get("#5f7a32"); var cob = Mat.Get("#d8b84a");
            mb.Box(stalk, new Vector3(0, 0.9f, 0), new Vector3(0.07f, 1.8f, 0.07f));
            for (int i = 0; i < 4; i++) mb.Box(leaf, Matrix4x4.TRS(new Vector3(0, 0.6f + i * 0.3f, 0), Quaternion.Euler(0, i * 90f, 50f), new Vector3(0.06f, 0.6f, 0.15f)));
            mb.Box(cob, new Vector3(0.08f, 1.2f, 0), new Vector3(0.09f, 0.25f, 0.09f));
            return mb.Build(out mats);
        }

        static Mesh RockMesh(out Material[] mats)
        {
            var mb = new MB();
            mb.Cyl(Mat.Get("#77746c"), Vector3.zero, 1f, 0.55f, 0.9f, 6);
            mb.Cyl(Mat.Get("#6a685f"), new Vector3(0, 0.9f, 0), 0.6f, 0.2f, 0.25f, 6);
            return mb.Build(out mats);
        }

        Kind AddKind(Mesh m, Material[] mats, bool sh, float vd)
        {
            var k = new Kind { mesh = m, mats = mats, shadows = sh, viewDist = vd };
            foreach (var mm in mats) mm.enableInstancing = true;
            kinds.Add(k);
            return k;
        }

        void Put(Kind k, Vector3 p, float rot, float s)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
            List<Matrix4x4> l;
            if (!k.cells.TryGetValue(key, out l)) { l = new List<Matrix4x4>(); k.cells[key] = l; }
            l.Add(Matrix4x4.TRS(p, Quaternion.Euler(0, rot, 0) * k.fix, Vector3.one * s * k.baseScale));
        }

        void Collider(Vector3 p, float r, float h)
        {
            var go = new GameObject("t");
            go.transform.SetParent(colRoot, false);
            go.transform.position = p + Vector3.up * h * 0.5f;
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = r; c.height = h;
            go.isStatic = true;
        }

        public void Build()
        {
            var R = new System.Random(77);
            colRoot = new GameObject("TreeColliders").transform;
            colRoot.SetParent(transform, false);
            Material[] m;
            var pine = AddKind(PineMesh(out m, 1f, 4, "#2f4a33"), m, true, 280);
            var cedar = AddKind(PineMesh(out m, 1.25f, 3, "#2a3f2e"), m, true, 280);
            var cypress = AddKind(CypressMesh(out m), m, true, 280);
            var oak = AddKind(OakMesh(out m, "#4a6436"), m, true, 260);
            var oakDry = AddKind(OakMesh(out m, "#5d6d3a"), m, true, 260);
            // LPEnviroment broad-leaf trees (apple / cherry shapes) replace most procedural oaks when the pack is present
            var lp = new List<Kind>();
            string[][] trees = { new[] { "tree_01a", "T_leaves_apple_01", "T_bark_apple_01b", "7" }, new[] { "tree_01c", "T_leaves_apple_01", "T_bark_apple_01b", "8.5" },
                                 new[] { "tree_02a", "T_leaves_cherry_01", "T_bark_cherry_01b", "6" }, new[] { "tree_02b", "T_leaves_cherry_01", "T_bark_cherry_01b", "6.5" },
                                 new[] { "tree_03b", "T_leaves_apple_01", "T_bark_apple_01b", "11" } };
            foreach (var tr in trees)
            {
                AssetLib.TreeModel tm = null;
                try { tm = AssetLib.Tree(tr[0], tr[1], tr[2], float.Parse(tr[3], System.Globalization.CultureInfo.InvariantCulture)); } catch (System.Exception e) { Debug.LogWarning("Tree " + tr[0] + ": " + e.Message); }
                if (tm == null) continue;
                var kk = AddKind(tm.mesh, tm.mats, true, 300); kk.fix = tm.fix; kk.baseScale = tm.scale;
                lp.Add(kk);
            }
            System.Func<Kind, Kind> Broad = def => lp.Count > 0 && R.NextDouble() < 0.7 ? lp[R.Next(lp.Count)] : def;
            var bush = AddKind(BushMesh(out m, "#4b6237"), m, true, 140);
            var fern = AddKind(FernMesh(out m, "#4f7a3f", 7, 0.9f), m, false, 90);
            var grass = AddKind(FernMesh(out m, "#6f8c45", 9, 0.6f), m, false, 80);
            var dryGrass = AddKind(FernMesh(out m, "#b4a25e", 9, 0.7f), m, false, 80);
            var rose = AddKind(FlowerMesh(out m, "#b8323c"), m, false, 70);
            var sunflower = AddKind(FlowerMesh(out m, "#e0b33a", 1.4f, 0.4f), m, false, 80);
            var poppy = AddKind(FlowerMesh(out m, "#ef7a1f", 0.35f, 0.18f), m, false, 60);
            var lupine = AddKind(FlowerMesh(out m, "#6b5bb8", 0.5f, 0.12f), m, false, 60);
            var crop = AddKind(CropMesh(out m), m, false, 110);
            var rock = AddKind(RockMesh(out m), m, true, 160);
            var algae = AddKind(FernMesh(out m, "#4c5a2c", 5, 0.35f), m, false, 70);

            float H = World.Half - 6;
            int attempts = Mathf.RoundToInt(80000 * (World.Half / 750f) * (World.Half / 750f));
            for (int i = 0; i < attempts; i++)
            {
                float x = (float)(R.NextDouble() * 2 - 1) * H, z = (float)(R.NextDouble() * 2 - 1) * H;
                float dc = x - World.CoastX(z);
                if (dc < 0) continue;
                string zone = World.Zone(x, z);
                if (zone == "sea") continue;
                float dens = DensityAt(x, z);
                double roll = R.NextDouble();
                bool blocked = dc < 10 || World.InLake(x, z, 4) || World.NearRoad(x, z, 2.5f) || Props.Blocked(x, z, 3f) || (new Vector2(x, z) - World.Start).magnitude < 9;
                float y = World.H(x, z);
                var p = new Vector3(x, y - 0.1f, z);
                float rot = (float)R.NextDouble() * 360;
                if (!blocked && roll < dens * 0.45f)
                {
                    float s = 0.75f + (float)R.NextDouble() * 0.7f;
                    double t = R.NextDouble();
                    bool coastal = dc < 70;
                    if (coastal && t < 0.55) { Put(cypress, p, rot, s); Collider(p, 0.35f * s, 4); }
                    else if (zone == "grass" || zone == "farm") { if (t < 0.75) { Put(Broad(t < 0.4 ? oakDry : oak), p, rot, s); Collider(p, 0.4f * s, 4); } else Put(bush, p, rot, s); }
                    else if (zone == "town" || zone == "city") { if (t < 0.45) { Put(Broad(oak), p, rot, s); Collider(p, 0.4f * s, 4); } else if (t < 0.7) { Put(cypress, p, rot, s * 0.8f); Collider(p, 0.3f * s, 4); } else Put(bush, p, rot, s * 0.8f); }
                    else if (t < 0.14) { Put(Broad(oak), p, rot, s); Collider(p, 0.4f * s, 4); }
                    else if (t < 0.32) { Put(cedar, p, rot, s); Collider(p, 0.32f * s, 4); }
                    else if (t < 0.4) Put(pine, p, rot, s * 0.35f); // sapling
                    else if (t < 0.46) Put(bush, p, rot, s);
                    else { Put(pine, p, rot, s * 1.15f); Collider(p, 0.32f * s, 4); }
                }
                else if (!blocked && roll < 0.55)
                {
                    double t = R.NextDouble();
                    float gs = 0.8f + (float)R.NextDouble() * 0.5f;
                    if (zone == "forest") { if (t < 0.45) Put(fern, p, rot, gs); else if (t < 0.5) Put(rock, p, rot, 0.6f + (float)R.NextDouble()); else if (t < 0.56) Put(bush, p, rot, 0.6f); else Put(grass, p, rot, gs); }
                    else if (zone == "grass") { if (t < 0.07) Put(poppy, p, 0, 1); else if (t < 0.11) Put(lupine, p, 0, 1); else if (t < 0.13) Put(rose, p, 0, 1); else if (t < 0.16) Put(sunflower, p, 0, 1); else Put(t < 0.6 ? dryGrass : grass, p, rot, gs); }
                    else if (zone == "farm") { if (t < 0.05) Put(sunflower, p, 0, 1); else if (t < 0.08) Put(poppy, p, 0, 1); else Put(t < 0.5 ? dryGrass : grass, p, rot, gs); }
                    else if (zone == "beach") { if (t < 0.3) Put(dryGrass, p, rot, 0.8f); }
                    else if (t < 0.6) Put(grass, p, rot, 0.9f);
                    else if (t < 0.64) Put(poppy, p, 0, 1);
                }
                else if (dc < 14 && dc > 1 && roll < 0.6)
                {
                    Put(algae, p, rot, 1f);
                }
            }
            // crop rows around the farms
            foreach (var f in new[] { World.Farm, World.Farm2 })
                for (float cx = -60; cx <= 60; cx += 2.2f)
                    for (float cz = -60; cz <= 60; cz += 1.2f)
                    {
                        float x = f.x + cx, z = f.y + cz;
                        if (World.Zone(x, z) != "farm" || ((int)((cx + 60) / 15f)) % 3 == 2) continue;
                        if (World.NearRoad(x, z, 3) || Props.Blocked(x, z, 2.5f) || World.InLake(x, z, 3) || R.NextDouble() < 0.15) continue;
                        Put(crop, new Vector3(x, World.H(x, z) - 0.05f, z), (float)R.NextDouble() * 360, 0.8f + (float)R.NextDouble() * 0.4f);
                    }
            foreach (var k in kinds)
                foreach (var kv in k.cells)
                {
                    var list = kv.Value; int batches = (list.Count + 1022) / 1023;
                    var arr = new Matrix4x4[batches][];
                    for (int b = 0; b < batches; b++) arr[b] = list.GetRange(b * 1023, Mathf.Min(1023, list.Count - b * 1023)).ToArray();
                    k.baked[kv.Key] = arr;
                }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            foreach (var k in kinds)
            {
                int rc = Mathf.CeilToInt(k.viewDist / Cell);
                int cx = Mathf.FloorToInt(c.x / Cell), cz = Mathf.FloorToInt(c.z / Cell);
                for (int i = -rc; i <= rc; i++)
                    for (int j = -rc; j <= rc; j++)
                    {
                        Matrix4x4[][] arr;
                        var key = new Vector2Int(cx + i, cz + j);
                        if (!k.baked.TryGetValue(key, out arr)) continue;
                        Vector2 center = new Vector2((key.x + 0.5f) * Cell, (key.y + 0.5f) * Cell);
                        if ((center - new Vector2(c.x, c.z)).magnitude > k.viewDist + Cell) continue;
                        foreach (var a in arr)
                            for (int s = 0; s < k.mesh.subMeshCount; s++)
                                Graphics.DrawMeshInstanced(k.mesh, s, k.mats[s], a, a.Length, null,
                                    k.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, true);
                    }
            }
        }
    }
}
