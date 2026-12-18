using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>Town planning (real-world-like layout of the Monterey peninsula), vehicles, street furniture, port, lighthouse, Fort Ord, farms.</summary>
    public static class Props
    {
        public static List<Rect> Footprints = new List<Rect>();
        public static List<GameObject> Statics = new List<GameObject>();
        public static Vehicle StarterTruck;
        static Transform root;
        static Font font;
        static System.Random R;
        static int mainRoads;

        static Material M(string hex) { return Mat.Get(hex); }
        static float Rf(float a, float b) { return a + (float)R.NextDouble() * (b - a); }
        static T Pick<T>(params T[] a) { return a[R.Next(a.Length)]; }

        public static bool Blocked(float x, float z, float pad)
        {
            foreach (var r in Footprints)
                if (x > r.xMin - pad && x < r.xMax + pad && z > r.yMin - pad && z < r.yMax + pad) return true;
            return false;
        }

        static bool BlockedRect(Rect q)
        {
            foreach (var r in Footprints) if (r.Overlaps(q)) return true;
            return false;
        }

        public static TextMesh Label(Transform parent, string text, Vector3 localPos, float size, Color c)
        {
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Liberation Sans" }, 64);
            var go = new GameObject("Sign");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font; tm.text = text; tm.fontSize = 64; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            go.AddComponent<SignCull>();
            return tm;
        }

        public static Lootable AddLoot(Transform parent, Vector3 worldPos, string kind, string label, bool locked, string flavor = null)
        {
            var go = new GameObject("Loot_" + kind);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var l = go.AddComponent<Lootable>();
            l.lootType = kind; l.label = label ?? Lootable.StorageName(kind); l.locked = locked; l.flavor = flavor;
            return l;
        }

        static GameObject Reg(GameObject g) { Statics.Add(g); return g; }

        /// <summary>Static batching of everything that never moves (buildings, cars, props) → far fewer draw calls.</summary>
        public static void BatchStatics(Transform r)
        {
            try
            {
                var list = new List<GameObject>();
                foreach (var g in Statics) if (g != null && g.GetComponent<MeshFilter>() != null && g.GetComponent<Vehicle>() == null) list.Add(g);
                if (list.Count > 0) StaticBatchingUtility.Combine(list.ToArray(), r.gameObject);
            }
            catch (System.Exception e) { Debug.LogWarning("Static batching skipped: " + e.Message); }
            Statics.Clear();
        }

        // =============================================================== vehicles
        static readonly string[] CarColors = { "#6f2a22", "#4a5459", "#7c7a72", "#2f3a44", "#5b5f4a", "#8a8679", "#3a3533", "#6d5a3c", "#c9c6bd", "#2a4a6a", "#8a2f2a" };

        public static GameObject Car(float x, float z, float rot, string color, bool pickup, string lootType)
        {
            string type = pickup ? "pickup" : Vehicle.RandomType(R, World.Zone(x, z));
            var v = Vehicle.Spawn(type, new Vector3(x, World.H(x, z) + (World.NearRoad(x, z, 0) ? 0.17f : 0), z), rot, color, root, R, false, lootType != null);
            Footprints.Add(new Rect(x - 2.5f, z - 2.5f, 5, 5));
            return v.gameObject;
        }

        /// <summary>Parked vehicle at an exact position (car park decks).</summary>
        public static void CarAt(Vector3 p, float rot, bool pickup)
        {
            string type = pickup ? "pickup" : Vehicle.RandomType(R);
            if (type == "boxtruck") type = "van";
            Vehicle.Spawn(type, p, rot, null, root, R, false, R.NextDouble() < 0.5);
        }

        static void RandomCar(float x, float z, float rot)
        {
            Car(x, z, rot + Rf(-12, 12), null, false, "car");
        }

        // =============================================================== street furniture
        static void StreetLight(float x, float z, float rot)
        {
            var mb = new MB();
            var pole = M("#3c3f42");
            mb.Cyl(pole, Vector3.zero, 0.14f, 0.09f, 6.5f, 6);
            mb.Box(pole, new Vector3(0.8f, 6.5f, 0), new Vector3(1.7f, 0.12f, 0.12f));
            mb.Box(M("#cfd2c8"), new Vector3(1.55f, 6.4f, 0), new Vector3(0.55f, 0.15f, 0.3f));
            var go = mb.Make("StreetLight", root);
            go.transform.position = new Vector3(x, World.H(x, z), z);
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.15f; c.height = 6; c.center = new Vector3(0, 3, 0);
            Reg(go);
        }

        static Material lampOff, lampAmber, lampRed, lampGreen, lampWalk;
        static void Lamps()
        {
            if (lampOff != null) return;
            lampOff = M("#202224"); lampAmber = Mat.Emissive(N.Hex("#c98a12"), new Color(1.8f, 1.0f, 0.1f));
            lampRed = Mat.Emissive(N.Hex("#5a1210"), new Color(0.35f, 0.02f, 0f)); lampGreen = M("#14301c"); lampWalk = M("#183a20");
        }

        static void Lamp(Transform parent, Vector3 lp, float rot, Material m, bool blink)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localRotation = Quaternion.Euler(0, rot, 0);
            g.transform.localScale = new Vector3(0.22f, 0.22f, 0.05f);
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (blink) { var b = g.AddComponent<TrafficBlink>(); b.on = lampAmber; b.off = lampOff; }
        }

        /// <summary>Traffic light 1 (reference): straight grey pole, 3-lamp head, pedestrian head, small camera on top.</summary>
        static void TrafficLight1(float x, float z, float rot)
        {
            Lamps();
            var mb = new MB(); var grey = M("#a3a6a8"); var blk = M("#1c1d1e");
            mb.Box(grey, new Vector3(0, 2.1f, 0), new Vector3(0.16f, 4.2f, 0.16f));
            mb.Box(blk, new Vector3(0, 3.55f, -0.22f), new Vector3(0.42f, 1.15f, 0.3f));
            for (int i = 0; i < 3; i++) mb.Box(blk, new Vector3(0, 3.92f - i * 0.37f, -0.4f), new Vector3(0.34f, 0.08f, 0.14f));
            mb.Box(blk, new Vector3(0.24f, 2.3f, -0.1f), new Vector3(0.34f, 0.72f, 0.26f));
            mb.Box(blk, new Vector3(-0.1f, 4.28f, -0.08f), new Vector3(0.32f, 0.12f, 0.14f));
            var go = mb.Make("TrafficLight1", root);
            go.transform.position = new Vector3(x, World.H(x, z), z); go.transform.rotation = Quaternion.Euler(0, rot, 0);
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.12f; c.height = 4.2f; c.center = new Vector3(0, 2.1f, 0);
            Lamp(go.transform, new Vector3(0, 3.92f, -0.38f), 0, lampRed, false);
            Lamp(go.transform, new Vector3(0, 3.55f, -0.38f), 0, lampOff, true);
            Lamp(go.transform, new Vector3(0, 3.18f, -0.38f), 0, lampGreen, false);
            Lamp(go.transform, new Vector3(0.24f, 2.12f, -0.24f), 0, lampWalk, false);
            Reg(go);
        }

        /// <summary>Traffic light 2 (reference): yellow pole, curved mast arm over the road, solar panel, second head on the pole.</summary>
        static void TrafficLight2(float x, float z, float rot)
        {
            Lamps();
            var mb = new MB(); var yel = M("#d6b21e"); var blk = M("#1c1d1e");
            mb.Cyl(blk, Vector3.zero, 0.28f, 0.22f, 0.6f, 8);
            mb.Cyl(yel, new Vector3(0, 0.6f, 0), 0.12f, 0.1f, 5.6f, 8);
            Vector3 prev = new Vector3(0, 4.4f, 0);
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f;
                Vector3 p = new Vector3(0, 4.4f + Mathf.Sin(t * Mathf.PI * 0.5f) * 1.0f - t * t * 0.2f, -Mathf.Pow(t, 1.3f) * 6.0f);
                mb.Seg(yel, prev, p, 0.12f); prev = p;
            }
            mb.Box(blk, prev + new Vector3(0, -0.6f, 0), new Vector3(0.38f, 1.15f, 0.32f));
            mb.Box(blk, new Vector3(0, 2.6f, -0.24f), new Vector3(0.34f, 0.95f, 0.28f));
            mb.Box(M("#c9c9c4"), new Vector3(0.22f, 2.6f, 0), new Vector3(0.18f, 0.34f, 0.2f));
            mb.Box(M("#5f8bb0"), Matrix4x4.TRS(new Vector3(0, 6.35f, 0.2f), Quaternion.Euler(25, 0, 0), new Vector3(1.6f, 0.05f, 0.9f)));
            mb.Box(M("#7a7d80"), new Vector3(0, 6.2f, 0.1f), new Vector3(0.1f, 0.3f, 0.1f));
            var go = mb.Make("TrafficLight2", root);
            go.transform.position = new Vector3(x, World.H(x, z), z); go.transform.rotation = Quaternion.Euler(0, rot, 0);
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.25f; c.height = 6f; c.center = new Vector3(0, 3f, 0);
            Vector3 head = prev + new Vector3(0, -0.6f, -0.17f);
            Lamp(go.transform, head + new Vector3(0, 0.36f, 0), 0, lampRed, false);
            Lamp(go.transform, head, 0, lampOff, true);
            Lamp(go.transform, head + new Vector3(0, -0.36f, 0), 0, lampGreen, false);
            Lamp(go.transform, new Vector3(0, 2.6f, -0.39f), 0, lampOff, true);
            Reg(go);
        }

        static void FenceLine(Vector2 a, Vector2 b, bool wooden, bool collide)
        {
            var mb = new MB();
            var post = M(wooden ? "#6a5440" : "#55595c"); var rail = M(wooden ? "#7a6450" : "#6a6e71");
            float len = (b - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / (wooden ? 2.8f : 3.5f)));
            Vector2 dir = (b - a) / len; float ang = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                float y = World.H(p.x, p.y);
                float ph = wooden ? 1.3f : 2.6f;
                mb.Box(post, new Vector3(p.x, y + ph / 2 - 0.2f, p.y), new Vector3(0.18f, ph, 0.18f), ang);
                if (i < n)
                {
                    var q = Vector2.Lerp(a, b, (i + 1) / (float)n);
                    float y2 = World.H(q.x, q.y);
                    var m = (p + q) / 2; float ym = (y + y2) / 2;
                    float seg = (q - p).magnitude;
                    float pitch = Mathf.Atan2(y2 - y, seg) * Mathf.Rad2Deg;
                    var rotq = Quaternion.Euler(-pitch, ang, 0);
                    float[] hs = wooden ? new[] { 0.45f, 0.95f } : new[] { 0.3f, 1.2f, 2.1f, 2.45f };
                    foreach (var hh in hs)
                        mb.Box(rail, Matrix4x4.TRS(new Vector3(m.x, ym + hh, m.y), rotq, new Vector3(wooden ? 0.08f : 0.05f, wooden ? 0.14f : 0.05f, seg)));
                    if (!wooden) mb.Box(Mat.Transparent(new Color(0.3f, 0.32f, 0.33f, 0.35f), 0.1f), Matrix4x4.TRS(new Vector3(m.x, ym + 1.25f, m.y), rotq, new Vector3(0.02f, 2.3f, seg)));
                }
            }
            var go = mb.Make("Fence", root);
            if (collide)
            {
                var mid = (a + b) / 2;
                var col = new GameObject("FenceCol").AddComponent<BoxCollider>();
                col.transform.SetParent(go.transform, false);
                col.transform.position = new Vector3(mid.x, World.H(mid.x, mid.y) + 1.5f, mid.y);
                col.transform.rotation = Quaternion.Euler(0, ang, 0);
                col.size = new Vector3(0.3f, 4f, len);
            }
            Reg(go);
        }

        static void FallenTree(float x, float z)
        {
            var mb = new MB();
            float ang = Rf(0, 360), len = Rf(5, 8);
            float y = World.H(x, z) + 0.35f;
            mb.Box(M("#4e3e30"), Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, ang, 0), new Vector3(0.6f, 0.6f, len)));
            mb.Box(M("#4e3e30"), Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, ang, 0) * Quaternion.Euler(0, 0, 45), new Vector3(0.6f, 0.6f, len)));
            mb.Box(M("#4f6a3a"), Matrix4x4.TRS(new Vector3(x, y + 0.2f, z) + Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, len * 0.4f), Quaternion.Euler(0, ang + 20, 0), new Vector3(0.3f, 0.5f, 1.4f)));
            var go = mb.Make("FallenTree", root);
            var c = new GameObject("col").AddComponent<BoxCollider>();
            c.transform.SetParent(go.transform, false);
            c.transform.position = new Vector3(x, y, z); c.transform.rotation = Quaternion.Euler(0, ang, 0);
            c.size = new Vector3(0.7f, 0.7f, len);
            var ws = new GameObject("WoodSource").AddComponent<WoodSource>();
            ws.transform.SetParent(go.transform, false);
            ws.transform.position = new Vector3(x, y, z);
            ws.wood = R.Next(3, 7);
            Footprints.Add(new Rect(x - 1, z - 1, 2, 2));
            Reg(go);
        }

        /// <summary>Outdoor storage container (crate, cardboard box, sack, ammo box, tool box...).</summary>
        public static void Container(string kind, float x, float z, string flavor, bool locked = false, float rot = -1)
        {
            var b = new BB(R, new Vector3(x, 0, z), 0);
            b.Furn(kind, Vector3.zero, 0);
            var go = b.I.Make(kind, root);
            go.transform.position = new Vector3(x, World.H(x, z), z);
            go.transform.rotation = Quaternion.Euler(0, rot < 0 ? Rf(0, 360) : rot, 0);
            var f = BB.Fp(kind);
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(f.x, 0.8f, f.y); bc.center = new Vector3(0, 0.4f, 0);
            AddLoot(go.transform, go.transform.position + Vector3.up * 0.5f, kind, null, locked, flavor).radius = 1.6f;
            Reg(go);
        }

        /// <summary>Rain-water tank (clean water, limited) on a small stand.</summary>
        static void WaterTank(float x, float z)
        {
            var mb = new MB(); var blue = M("#3f6f8f"); var steel = M("#6d7276");
            for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) mb.Box(steel, new Vector3(i * 0.7f, 0.6f, j * 0.7f), new Vector3(0.12f, 1.2f, 0.12f));
            mb.Box(steel, new Vector3(0, 1.22f, 0), new Vector3(1.8f, 0.08f, 1.8f));
            mb.Cyl(blue, new Vector3(0, 1.26f, 0), 0.85f, 0.85f, 1.7f, 10);
            mb.Box(steel, new Vector3(0.88f, 1.2f, 0), new Vector3(0.12f, 0.12f, 0.12f));
            var go = mb.Make("WaterTank", root);
            go.transform.position = new Vector3(x, World.H(x, z), z);
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.9f; c.height = 3; c.center = new Vector3(0, 1.5f, 0);
            var t = new GameObject("Tap").AddComponent<WaterTap>(); t.transform.SetParent(go.transform, false); t.transform.localPosition = new Vector3(1.4f, 0.8f, 0);
            t.kind = "tank"; t.left = R.Next(6, 20); t.radius = 1.6f;
            Footprints.Add(new Rect(x - 1.5f, z - 1.5f, 3, 3));
            Reg(go);
        }

        /// <summary>Stone well (unlimited water; clean enough, boiling is safer).</summary>
        static void Well(float x, float z)
        {
            var mb = new MB(); var st = M("#8a857c"); var wd = M("#6a5440");
            mb.Cyl(st, Vector3.zero, 1.0f, 1.0f, 0.9f, 10);
            mb.Cyl(M("#1f2a30"), new Vector3(0, 0.9f, 0), 0.75f, 0.75f, 0.02f, 10);
            for (int s = -1; s <= 1; s += 2) mb.Box(wd, new Vector3(s * 0.9f, 1.4f, 0), new Vector3(0.12f, 1.9f, 0.12f));
            mb.Box(wd, new Vector3(0, 2.3f, 0), new Vector3(2.0f, 0.1f, 0.1f));
            mb.Prism(M("#5a4436"), new Vector3(0, 2.35f, 0), 2.4f, 1.4f, 0.6f);
            var go = mb.Make("Well", root);
            go.transform.position = new Vector3(x, World.H(x, z), z);
            var c = go.AddComponent<CapsuleCollider>(); c.radius = 1.0f; c.height = 2.5f; c.center = new Vector3(0, 1.2f, 0);
            var t = new GameObject("Well").AddComponent<WaterTap>(); t.transform.SetParent(go.transform, false); t.transform.localPosition = new Vector3(0, 0.9f, -1.3f);
            t.kind = "well"; t.left = 9999; t.radius = 1.8f;
            Footprints.Add(new Rect(x - 1.5f, z - 1.5f, 3, 3));
            Reg(go);
        }

        /// <summary>Dead survivor lying on the ground (Storage: human corpse).</summary>
        public static void Corpse(Vector3 p, float rot)
        {
            var go = new GameObject("HumanCorpse");
            go.transform.SetParent(root, true);
            go.transform.position = p; go.transform.rotation = Quaternion.Euler(0, rot, 0);
            Color[] shirts = { N.Hex("#4e5a63"), N.Hex("#6b4b3e"), N.Hex("#5d5d58"), N.Hex("#3f4a3c"), N.Hex("#7a6b55") };
            var o = new Outfit { skin = N.Hex("#c9a189"), shirt = shirts[R.Next(shirts.Length)], pants = N.Hex("#33383f"), blood = true, hairStyle = R.Next(3), hair = N.Hex("#3a2c22"), model = Outfit.Males[R.Next(Outfit.Males.Length)], beard = R.Next(2) == 0, mouth = N.Hex("#4a2420") };
            var rig = Body.Create(go.transform, o);
            rig.Animate(Act.Dead, 0, 0, 1, 0, 10f);
            var blood = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(blood.GetComponent<Collider>());
            blood.transform.SetParent(go.transform, false); blood.transform.localPosition = new Vector3(0, 0.02f, 0.6f); blood.transform.localScale = new Vector3(1.4f, 0.005f, 1.1f);
            blood.GetComponent<MeshRenderer>().sharedMaterial = M("#4a1512");
            var l = go.AddComponent<Lootable>(); l.lootType = "human"; l.label = "Xác người sống sót"; l.radius = 1.6f;
        }

        // =============================================================== towns
        static readonly string[] HouseTypes = { "house1", "house1", "house2", "house3", "house3", "house4" , "cottage" };

        /// <summary>Street grid; each block holds either one landmark building or a row of houses (lots facing the streets).</summary>
        static void GridTown(Vector2 origin, int nx, int nz, float step, List<string> landmarks, string[] fillers, bool city, string[] houses = null)
        {
            houses = houses ?? HouseTypes;
            var valid = new bool[nx + 1, nz + 1];
            System.Func<int, int, Vector2> P = (i, j) => origin + new Vector2((i - nx / 2f) * step, (j - nz / 2f) * step);
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
                {
                    var p = P(i, j);
                    valid[i, j] = p.x > World.CoastX(p.y) + 18 && !World.InLake(p.x, p.y, 10) && Mathf.Abs(p.x) < World.Half - 20 && Mathf.Abs(p.y) < World.Half - 20 && !Blocked(p.x, p.y, 4);
                }
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
                {
                    if (!valid[i, j]) continue;
                    var p = P(i, j);
                    if (i < nx && valid[i + 1, j]) World.Roads.Add(new World.Road { pts = new List<Vector2> { p, P(i + 1, j) }, w = 7 });
                    if (j < nz && valid[i, j + 1]) World.Roads.Add(new World.Road { pts = new List<Vector2> { p, P(i, j + 1) }, w = 7 });
                    int links = (i > 0 && valid[i - 1, j] ? 1 : 0) + (i < nx && valid[i + 1, j] ? 1 : 0) + (j > 0 && valid[i, j - 1] ? 1 : 0) + (j < nz && valid[i, j + 1] ? 1 : 0);
                    if (links >= 3)
                    {
                        if (i > 0 && valid[i - 1, j]) World.Crossings.Add(new Vector4(p.x - 6.2f, p.y, 1, 0));
                        if (i < nx && valid[i + 1, j]) World.Crossings.Add(new Vector4(p.x + 6.2f, p.y, 1, 0));
                        if (j > 0 && valid[i, j - 1]) World.Crossings.Add(new Vector4(p.x, p.y - 6.2f, 0, 1));
                        if (j < nz && valid[i, j + 1]) World.Crossings.Add(new Vector4(p.x, p.y + 6.2f, 0, 1));
                    }
                    if (links >= 3 && (city || (i + j) % 2 == 0))
                    {
                        if ((i + j) % 2 == 0) TrafficLight2(p.x + 5.2f, p.y - 5.2f, 270);
                        else TrafficLight1(p.x - 5.0f, p.y + 5.0f, 90);
                    }
                    else if ((i + j) % 2 == 0) StreetLight(p.x + 5.2f, p.y + 5.2f, 45);
                }
            float s = step - 9f;
            int li = 0;
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    if (!(valid[i, j] && valid[i + 1, j] && valid[i, j + 1] && valid[i + 1, j + 1])) continue;
                    var c = P(i, j) + new Vector2(step / 2, step / 2);
                    float mw; float md = World.DistToRoad(c.x, c.y, out mw, mainRoads);
                    if (md < mw * 0.5f + s * 0.5f + 1) continue;
                    if (BlockedRect(new Rect(c.x - s / 2, c.y - s / 2, s, s))) continue;
                    if (R.NextDouble() < 0.06) { Park(c, s); continue; }
                    string type = li < landmarks.Count ? landmarks[li] : fillers[R.Next(fillers.Length)];
                    if (li < landmarks.Count) li++;
                    if (type != "houses")
                    {
                        var lot = Arch.Lot(type);
                        if (lot.x <= s + 1 && lot.y <= s + 1)
                        {
                            int rot = R.NextDouble() < 0.5 ? 0 : 180;
                            float off = rot == 0 ? -(s - lot.y) * 0.35f : (s - lot.y) * 0.35f;
                            Arch.Place(type, c.x, c.y + off, rot, root, R);
                            if (s - lot.y > 12) Yard(c + new Vector2(0, -off * 1.6f), s, lot.y);
                            continue;
                        }
                    }
                    // houses: 2 x 2 lots, each facing its street
                    for (int a = 0; a < 2; a++)
                        for (int bq = 0; bq < 2; bq++)
                        {
                            if (R.NextDouble() < 0.08) continue;
                            string h = houses[R.Next(houses.Length)];
                            var lot = Arch.Lot(h);
                            float lx = c.x + (a == 0 ? -1 : 1) * s * 0.25f, lz = c.y + (bq == 0 ? -1 : 1) * (s * 0.25f + (s * 0.5f - lot.y) * 0.25f);
                            int rot = bq == 0 ? 0 : 180;
                            Arch.Place(h, lx, lz + (rot == 0 ? 1.0f : -1.0f), rot, root, R);
                        }
                    if (R.NextDouble() < 0.35) RandomCar(c.x + Rf(-4, 4), c.y + Rf(-2, 2), Rf(0, 360));
                    if (R.NextDouble() < 0.12) WaterTank(c.x + Rf(-3, 3), c.y + Rf(-2, 2));
                }
            // parked / wrecked cars and dead survivors along the streets
            for (int k = 0; k < nx * nz; k++)
            {
                int i = R.Next(nx), j = R.Next(nz + 1);
                if (!valid[i, j] || !valid[i + 1, j]) continue;
                var p = Vector2.Lerp(P(i, j), P(i + 1, j), Rf(0.25f, 0.75f));
                float side = R.NextDouble() < 0.5 ? -2.2f : 2.2f;
                if (!Blocked(p.x, p.y + side, 2)) RandomCar(p.x, p.y + side, 90 + (side > 0 ? 180 : 0));
                if (R.NextDouble() < 0.35) Corpse(new Vector3(p.x + Rf(-6, 6), World.H(p.x, p.y) + 0.35f, p.y + Rf(-3, 3)), Rf(0, 360));
            }
        }

        static void Park(Vector2 c, float s)
        {
            for (int i = 0; i < 7; i++)
            {
                float x = c.x + Rf(-s / 2.5f, s / 2.5f), z = c.y + Rf(-s / 2.5f, s / 2.5f);
                if (!Blocked(x, z, 3)) Bench(x, z, Rf(0, 360));
            }
            if (R.NextDouble() < 0.5) Container("cardboard", c.x, c.y, "house");
            Footprints.Add(new Rect(c.x - 2, c.y - 2, 4, 4));
        }

        static void Bench(float x, float z, float rot)
        {
            var b = new BB(R, Vector3.zero, 0); b.Furn("bench", Vector3.zero, 0);
            var go = b.I.Make("Bench", root);
            go.transform.position = new Vector3(x, World.H(x, z), z); go.transform.rotation = Quaternion.Euler(0, rot, 0);
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(1.6f, 0.5f, 0.5f); bc.center = new Vector3(0, 0.25f, 0);
            Reg(go);
        }

        /// <summary>Front yard / plaza props for big buildings (parked cars, bench, corpse).</summary>
        static void Yard(Vector2 c, float s, float used)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = c.x + Rf(-s / 2.6f, s / 2.6f), z = c.y + Rf(-3, 3);
                if (!Blocked(x, z, 2)) RandomCar(x, z, R.NextDouble() < 0.5 ? 0 : 90);
            }
        }

        // =============================================================== coast: Cannery Row & lighthouse
        static float CoastZAt(float x, float zLo, float zHi)
        {
            // shoreline latitude near x (bisection on IsSea), searching from the sea side zHi toward land zLo
            for (int it = 0; it < 30; it++) { float m = (zLo + zHi) / 2; if (World.IsSea(x, m)) zHi = m; else zLo = m; }
            return (zLo + zHi) / 2;
        }

        static void BuildPort()
        {
            var pp = World.Port;
            float sz = CoastZAt(pp.x, -360, -200);
            var mb = new MB();
            var plank = M("#6b5a48"); var post = M("#3a312b");
            float zs = sz - 6, ze = sz + 48;
            for (float z = zs; z < ze; z += 2f)
            {
                mb.Box(plank, new Vector3(pp.x, 1.3f, z), new Vector3(7f, 0.25f, 1.9f));
                if (((int)z) % 4 == 0) for (int s = -1; s <= 1; s += 2) mb.Box(post, new Vector3(pp.x + s * 3.4f, -1.5f, z), new Vector3(0.35f, 6f, 0.35f));
            }
            var pier = mb.Make("Pier", root);
            var bc = pier.AddComponent<BoxCollider>();
            bc.center = new Vector3(pp.x, 1.3f, (zs + ze) / 2); bc.size = new Vector3(7, 0.3f, ze - zs);
            Reg(pier);
            for (int i = 0; i < 4; i++)
            {
                var b = new MB();
                b.Box(M(i == 0 ? "#7a2d25" : i == 1 ? "#d0cbc0" : i == 2 ? "#2f4a5a" : "#e0d9c8"), new Vector3(0, 0.4f, 0), new Vector3(2.6f, 1.2f, 7f));
                b.Box(M("#d8d4cb"), new Vector3(0, 1.5f, -0.8f), new Vector3(2f, 1.2f, 2.4f));
                b.Box(M("#3a3c3e"), new Vector3(0, 2.6f, -0.8f), new Vector3(0.1f, 1.2f, 0.1f));
                var bg = b.Make("Boat", root);
                bg.transform.position = new Vector3(pp.x + (i % 2 == 0 ? 6.4f : -6.4f), 0f, sz + 12 + i * 9);
                bg.transform.rotation = Quaternion.Euler(0, Rf(-8, 8), 0);
                Reg(bg);
            }
            // Cannery Row warehouses on the land side of Lighthouse Avenue, facing the water
            Arch.Place("warehouse", pp.x + 30, sz - 48, 180, root, R);
            Arch.Place("warehouse", pp.x - 8, sz - 58, 180, root, R);
            Arch.Place("restaurant", pp.x + 64, sz - 38, 180, root, R);
            string[] cc = { "#7c3b2b", "#2f4f5f", "#5e6b3a", "#8a6f2f" };
            for (int i = 0; i < 5; i++)
            {
                float x = pp.x - 16 - (i % 3) * 3.4f, z = sz - 10 - (i / 3) * 8f;
                if (World.IsSea(x, z)) continue;
                var c = new MB();
                c.Box(M(cc[i % 4]), new Vector3(0, 1.3f, 0), new Vector3(2.5f, 2.6f, 6.5f));
                var cg = c.Make("Container", root);
                cg.transform.position = new Vector3(x, World.H(x, z), z);
                var cb = cg.AddComponent<BoxCollider>(); cb.center = new Vector3(0, 1.3f, 0); cb.size = new Vector3(2.5f, 2.6f, 6.5f);
                Footprints.Add(new Rect(x - 1.5f, z - 3.5f, 3, 7));
                Reg(cg);
            }
            for (int i = 0; i < 5; i++) { float x = pp.x + Rf(5, 14), z = sz - Rf(3, 12); if (!World.IsSea(x, z)) Container(i % 2 == 0 ? "crate" : "sack", x, z, "port"); }
        }

        static void BuildLighthouse()
        {
            var p = World.LighthousePos; float y = World.H(p.x, p.y);
            var mb = new MB();
            var white = M("#e6e3db"); var red = M("#8e2a22");
            mb.Cyl(M("#8a8781"), Vector3.zero, 3.2f, 3.2f, 1f, 10);
            mb.Cyl(white, new Vector3(0, 1, 0), 2.3f, 1.7f, 9f, 10);
            mb.Cyl(red, new Vector3(0, 10, 0), 1.7f, 1.6f, 2f, 10);
            mb.Cyl(white, new Vector3(0, 12, 0), 1.6f, 1.5f, 3f, 10);
            mb.Cyl(M("#3a3c3e"), new Vector3(0, 15, 0), 2.1f, 2.1f, 0.3f, 10);
            mb.Cyl(Mat.Emissive(N.Hex("#d9d2a6"), new Color(0.5f, 0.45f, 0.25f)), new Vector3(0, 15.3f, 0), 1.2f, 1.2f, 1.6f, 10);
            mb.Cyl(red, new Vector3(0, 16.9f, 0), 1.5f, 0.1f, 1.4f, 10);
            var go = mb.Make("Lighthouse", root);
            go.transform.position = new Vector3(p.x, y, p.y);
            var cc = go.AddComponent<CapsuleCollider>(); cc.radius = 2.4f; cc.height = 18; cc.center = new Vector3(0, 9, 0);
            Footprints.Add(new Rect(p.x - 4, p.y - 4, 8, 8));
            var lg = new GameObject("Beacon"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0, 16.1f, 0);
            var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 30; l.range = 160; l.intensity = 0; l.color = new Color(1f, 0.93f, 0.75f);
            lg.AddComponent<Beacon>();
            Reg(go);
            Arch.Place("keeper", p.x + 16, p.y - 4, 270, root, R);
            WaterTank(p.x + 10, p.y + 9);
        }

        // =============================================================== Fort Ord
        static void BuildMilitary()
        {
            var r = World.FortRect;
            float gz = 200, gx = 45;
            FenceLine(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, gz - 7), false, true);
            FenceLine(new Vector2(r.xMin, gz + 7), new Vector2(r.xMin, r.yMax), false, true);
            FenceLine(new Vector2(r.xMin, r.yMax), new Vector2(gx - 6, r.yMax), false, true);
            FenceLine(new Vector2(gx + 6, r.yMax), new Vector2(r.xMax, r.yMax), false, true);
            FenceLine(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, gz + 7), false, true);
            FenceLine(new Vector2(r.xMax, gz - 7), new Vector2(r.xMax, r.yMin), false, true);
            FenceLine(new Vector2(r.xMax, r.yMin), new Vector2(gx + 6, r.yMin), false, true);
            FenceLine(new Vector2(gx - 6, r.yMin), new Vector2(r.xMin, r.yMin), false, true);
            // checkpoint at the west gate
            var mb = new MB();
            var conc = M("#9a978f"); var sand = M("#8b7d62");
            float cx = r.xMin, cy = World.H(cx, gz);
            mb.Box(M("#c7c2b4"), new Vector3(cx + 9, cy + 1.4f, gz + 10), new Vector3(3, 2.8f, 3));
            mb.Box(M("#b8322a"), new Vector3(cx + 4, cy + 1.1f, gz), new Vector3(0.15f, 0.15f, 9));
            for (int i = 0; i < 5; i++) mb.Box(conc, new Vector3(cx - 14 + (i % 2) * 3, cy + 0.5f, gz - 5 + i * 2.4f), new Vector3(0.8f, 1f, 2.6f));
            for (int i = 0; i < 14; i++)
            {
                float a = i * 0.45f;
                mb.Box(sand, new Vector3(cx + 14 + Mathf.Cos(a) * 3, cy + 0.3f + (i % 2) * 0.35f, gz - 12 + Mathf.Sin(a) * 3), new Vector3(1f, 0.35f, 0.55f), a * Mathf.Rad2Deg);
            }
            var gate = mb.Make("Checkpoint", root);
            Label(gate.transform, "FORT ORD", new Vector3(cx + 9, cy + 3.6f, gz + 8.4f), 0.14f, new Color(0.9f, 0.85f, 0.6f)).transform.rotation = Quaternion.Euler(0, 90, 0);
            Reg(gate);
            Vector2[] corners = { new Vector2(r.xMin + 3, r.yMin + 3), new Vector2(r.xMax - 3, r.yMin + 3), new Vector2(r.xMin + 3, r.yMax - 3), new Vector2(r.xMax - 3, r.yMax - 3) };
            foreach (var c in corners)
            {
                var t = new MB();
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) t.Box(M("#4a3e33"), new Vector3(i * 1.3f, 3, j * 1.3f), new Vector3(0.25f, 6, 0.25f));
                t.Box(M("#5a4b3d"), new Vector3(0, 6.1f, 0), new Vector3(3.4f, 0.25f, 3.4f));
                t.Box(M("#5a4b3d"), new Vector3(0, 6.8f, -1.6f), new Vector3(3.4f, 1.2f, 0.15f));
                t.Box(M("#5a4b3d"), new Vector3(0, 6.8f, 1.6f), new Vector3(3.4f, 1.2f, 0.15f));
                t.Prism(M("#3d3a38"), new Vector3(0, 8.4f, 0), 3.8f, 3.8f, 1.2f);
                var tg = t.Make("Watchtower", root);
                tg.transform.position = new Vector3(c.x, World.H(c.x, c.y), c.y);
                var tb = tg.AddComponent<BoxCollider>(); tb.size = new Vector3(3, 6, 3); tb.center = new Vector3(0, 3, 0);
                Footprints.Add(new Rect(c.x - 2, c.y - 2, 4, 4));
                Reg(tg);
            }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) Arch.Place("barracks", -95 + i * 26, 250 + j * 16, j == 0 ? 0 : 180, root, R);
            Arch.Place("armory", 105, 245, 270, root, R);
            Arch.Place("depot", 125, 290, 270, root, R);
            Arch.Place("depot", 125, 160, 270, root, R);
            Arch.Place("canteen", -10, 160, 0, root, R);
            Arch.Place("office", -80, 160, 0, root, R);
            Tent(90, 330, 16, 9, true);
            for (int i = 0; i < 6; i++) Tent(150 + (i % 3) * 11, 320 - (i / 3) * 10, 6, 5, false);
            var hp = new MB();
            hp.Cyl(M("#4c4f52"), Vector3.zero, 9, 9, 0.25f, 16);
            hp.Box(M("#d8d6cf"), new Vector3(-2, 0.27f, 0), new Vector3(0.9f, 0.05f, 6));
            hp.Box(M("#d8d6cf"), new Vector3(2, 0.27f, 0), new Vector3(0.9f, 0.05f, 6));
            hp.Box(M("#d8d6cf"), new Vector3(0, 0.27f, 0), new Vector3(4, 0.05f, 0.9f));
            var hpg = hp.Make("Helipad", root, false);
            hpg.transform.position = new Vector3(180, World.H(180, 140), 140);
            Footprints.Add(new Rect(171, 131, 18, 18)); Reg(hpg);
            for (int i = 0; i < 5; i++)
            {
                var tg = new MB();
                tg.Box(M("#4a3e33"), new Vector3(0, 0.8f, 0), new Vector3(0.12f, 1.6f, 0.12f));
                tg.Box(M("#d2cbb8"), new Vector3(0, 1.8f, 0), new Vector3(0.9f, 1.2f, 0.06f));
                tg.Box(M("#8e2a22"), new Vector3(0, 1.9f, -0.04f), new Vector3(0.3f, 0.3f, 0.02f));
                var tgo = tg.Make("Target", root);
                float tx = 215, tz = 320 + i * 5;
                tgo.transform.position = new Vector3(tx, World.H(tx, tz), tz);
                tgo.transform.rotation = Quaternion.Euler(0, 90, 0);
                Reg(tgo);
            }
            for (int i = 0; i < 5; i++) { float vx = 20 + i * 6.5f; Vehicle.Spawn(i % 2 == 0 ? "armored" : i == 3 ? "boxtruck" : "pickup", new Vector3(vx, World.H(vx, 135), 135), 0, "#4b5240", root, R, false, i % 2 == 0); Footprints.Add(new Rect(vx - 3, 132, 6, 6)); }
            for (int i = 0; i < 8; i++) Container(i % 3 == 0 ? "ammo_box" : "crate", Rf(-120, 210), Rf(110, 360), i % 3 == 0 ? "ammo" : "tent");
            WaterTank(-20, 300);
            for (int i = 0; i < 6; i++) { float x = Rf(-100, 200), z = Rf(120, 360); if (!Blocked(x, z, 1)) Corpse(new Vector3(x, World.H(x, z) + 0.35f, z), Rf(0, 360)); }
        }

        static void Tent(float x, float z, float w, float d, bool hospital)
        {
            var mb = new MB();
            mb.Prism(M(hospital ? "#5e6450" : "#525a43"), Vector3.zero, w, d, d * 0.5f);
            if (hospital) { mb.Box(M("#e6e3da"), new Vector3(0, d * 0.25f, -d / 4 - 0.02f), new Vector3(2.2f, 2.2f, 0.05f)); mb.Box(M("#b22a2a"), new Vector3(0, d * 0.25f, -d / 4 - 0.06f), new Vector3(1.6f, 0.45f, 0.05f)); mb.Box(M("#b22a2a"), new Vector3(0, d * 0.25f, -d / 4 - 0.06f), new Vector3(0.45f, 1.6f, 0.05f)); }
            var go = mb.Make(hospital ? "FieldHospital" : "Tent", root);
            go.transform.position = new Vector3(x, World.H(x, z), z);
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(w, d * 0.45f, d * 0.8f); bc.center = new Vector3(0, d * 0.22f, 0);
            Footprints.Add(new Rect(x - w / 2, z - d / 2, w, d));
            AddLoot(go.transform, new Vector3(x, go.transform.position.y + 0.5f, z - d / 2 - 1f), hospital ? "medical_bag" : "tactical_backpack", hospital ? "Bệnh viện dã chiến (Medical bag)" : "Lều quân đội (Tactical backpack)", false, hospital ? "fieldhospital" : "tent");
            Reg(go);
        }

        // =============================================================== countryside
        static void FarmSite(Vector2 f, bool big)
        {
            Arch.Place("barn", f.x + 14, f.y - 4, 270, root, R);
            Arch.Place("farmhouse", f.x - 18, f.y + 10, 0, root, R);
            if (big) Arch.Place("shack", f.x - 6, f.y - 26, 0, root, R);
            // silo
            var s = new MB(); s.Cyl(M("#b9bcbf"), Vector3.zero, 2.4f, 2.4f, 10, 12); s.Cyl(M("#8a8d90"), new Vector3(0, 10, 0), 2.5f, 0.2f, 1.6f, 12);
            var sg = s.Make("Silo", root); float sx = f.x + 26, sz = f.y + 10; sg.transform.position = new Vector3(sx, World.H(sx, sz), sz);
            var cc = sg.AddComponent<CapsuleCollider>(); cc.radius = 2.4f; cc.height = 11; cc.center = new Vector3(0, 5.5f, 0); Footprints.Add(new Rect(sx - 3, sz - 3, 6, 6)); Reg(sg);
            WaterTank(f.x - 2, f.y + 18);
            Well(f.x - 30, f.y - 6);
            FenceLine(new Vector2(f.x + 24, f.y + 22), new Vector2(f.x + 60, f.y + 22), true, true);
            FenceLine(new Vector2(f.x + 60, f.y + 22), new Vector2(f.x + 60, f.y + 56), true, true);
            FenceLine(new Vector2(f.x + 60, f.y + 56), new Vector2(f.x + 24, f.y + 56), true, true);
            FenceLine(new Vector2(f.x + 24, f.y + 56), new Vector2(f.x + 24, f.y + 42), true, true);
            for (int i = 0; i < 6; i++)
            {
                var hb = new MB(); hb.Cyl(M("#c9ae5f"), Vector3.zero, 0.8f, 0.8f, 1.2f, 8);
                var g = hb.Make("HayBale", root); float x = f.x + Rf(-25, 0), z = f.y + Rf(-14, -2); g.transform.position = new Vector3(x, World.H(x, z), z); Reg(g);
            }
            Container("sack", f.x + 4, f.y - 12, "farm"); Container("crate", f.x + 6, f.y - 14, "farm");
            Car(f.x - 8, f.y + 4, 30, "#6f2a22", true, "car");
        }

        static void BuildStartArea()
        {
            var s = World.Start;
            // the rusty red pickup on the forest road (reference shot)
            StarterTruck = Vehicle.Spawn("pickup", new Vector3(s.x + 2.5f, World.H(s.x + 2.5f, s.y + 6), s.y + 6), 172, "#7e2e25", root, R, true, false);
            Vehicle.Spawn("bicycle", new Vector3(s.x + 14, World.H(s.x + 14, s.y - 1), s.y - 1), 80, "#2f6a8a", root, R, true, false);
            var cabin = Arch.Place("cabin", s.x + 18, s.y - 6, 270, root, R);
            cabin.GetComponent<Bld>().SetStarter(new List<ItemStack> { ItemStack.New("key"), ItemStack.New("rucksack"), ItemStack.New("axe"), ItemStack.New("can_opener"), ItemStack.New("canned_beans", 2), ItemStack.New("map"), ItemStack.New("matches"), ItemStack.New("canteen"), ItemStack.New("jacket"), ItemStack.New("wood", 2), ItemStack.New("plastic_sheeting") });
            FenceLine(new Vector2(s.x - 6, s.y - 30), new Vector2(s.x - 9, s.y + 20), true, false);
            Well(s.x + 26, s.y + 6);
            for (int i = 0; i < 4; i++) FallenTree(s.x + Rf(-35, -12), s.y + Rf(-30, 30));
        }

        static void BuildCountryside()
        {
            // Del Monte forest: large houses along 17-Mile Drive, cabins and shacks in the forests, fallen trees, camps
            int placed = 0, guard = 0;
            while (placed < 7 && guard++ < 400)
            {
                float x = Rf(-660, -440), z = Rf(-680, -520);
                if (World.Zone(x, z) != "forest" || Blocked(x, z, 16) || World.NearRoad(x, z, 8) || !World.NearRoad(x, z, 30) || World.InLake(x, z, 12)) continue;
                Arch.Place(Pick("house2", "house2", "house4"), x, z, R.Next(4) * 90, root, R); placed++;
            }
            placed = 0; guard = 0;
            while (placed < 26 && guard++ < 2000)
            {
                float x = Rf(-700, 700), z = Rf(-740, 700);
                if (World.Zone(x, z) != "forest" || Blocked(x, z, 14) || World.NearRoad(x, z, 6) || World.InLake(x, z, 10)) continue;
                var p = new Vector2(x, z);
                Arch.Place(R.NextDouble() < 0.6 ? "cabin" : "shack", x, z, R.Next(4) * 90, root, R);
                if (R.NextDouble() < 0.3) Well(x + 8, z + 6);
                placed++;
            }
            for (int i = 0; i < 160; i++)
            {
                float x = Rf(-700, 700), z = Rf(-740, 740);
                if (World.Zone(x, z) != "forest" || Blocked(x, z, 4) || World.NearRoad(x, z, 3) || World.IsSea(x - 15, z)) continue;
                FallenTree(x, z);
            }
            for (int i = 0; i < 8; i++)
            {
                float x = Rf(-650, 600), z = Rf(-720, -300);
                if (World.Zone(x, z) != "forest" || Blocked(x, z, 10) || World.NearRoad(x, z, 5)) continue;
                Tent(x, z, 4, 3.5f, false); Container("hiking_backpack", x + 3, z + 2, "cabin"); Corpse(new Vector3(x - 3, World.H(x - 3, z) + 0.35f, z + 1), Rf(0, 360));
            }
            // grassland shacks around Fort Ord
            for (int i = 0; i < 8; i++)
            {
                float x = Rf(-150, 300), z = Rf(-80, 700);
                if (World.Zone(x, z) != "grass" || Blocked(x, z, 12) || World.NearRoad(x, z, 6)) continue;
                Arch.Place("shack", x, z, R.Next(4) * 90, root, R);
            }
            // beach: lifeguard towers and driftwood
            for (int z = -120; z < 720; z += 140)
            {
                float x = World.CoastX(z) + 22;
                var t = new MB(); var w = M("#d9d2c0");
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) t.Box(M("#8a7a62"), new Vector3(i * 1.0f, 1.2f, j * 1.0f), new Vector3(0.15f, 2.4f, 0.15f));
                t.Box(w, new Vector3(0, 2.5f, 0), new Vector3(2.6f, 0.2f, 2.6f)); t.Box(w, new Vector3(0, 3.4f, 0.9f), new Vector3(2.6f, 1.6f, 0.1f)); t.Box(M("#b8322a"), new Vector3(0, 4.3f, 0), new Vector3(2.9f, 0.2f, 2.9f));
                var tg = t.Make("LifeguardTower", root); tg.transform.position = new Vector3(x, World.H(x, z), z); tg.transform.rotation = Quaternion.Euler(0, 270, 0);
                var bc = tg.AddComponent<BoxCollider>(); bc.size = new Vector3(2.6f, 2.6f, 2.6f); bc.center = new Vector3(0, 1.3f, 0); Reg(tg);
                if (R.NextDouble() < 0.5) Corpse(new Vector3(x + 4, World.H(x + 4, z + 3) + 0.35f, z + 3), Rf(0, 360));
            }
            // farms in the Salinas valley
            FarmSite(World.Farm, true);
            FarmSite(World.Farm2, false);
            for (int i = 0; i < 5; i++)
            {
                float x = Rf(320, 720), z = Rf(-300, 650);
                if (World.Zone(x, z) != "farm" || Blocked(x, z, 20) || World.NearRoad(x, z, 8)) continue;
                Arch.Place(R.NextDouble() < 0.5 ? "farmhouse" : "barn", x, z, R.Next(4) * 90, root, R);
                if (R.NextDouble() < 0.5) WaterTank(x + 12, z);
            }
        }

        // =============================================================== test map
        /// <summary>Small test map: start area + character showcase, a 3 x 2 block town, every vehicle type, storage of each kind, beach, pond, forest.</summary>
        public static void BuildTest(Transform r)
        {
            root = r;
            R = new System.Random(777);
            Footprints.Clear(); Statics.Clear();
            mainRoads = World.Roads.Count;
            var s = World.Start;
            Showcase(new Vector2(s.x + 2, s.y + 17));
            BuildStartArea();
            GridTown(World.TestTown, 3, 2, 60, new List<string> { "gas", "cottage", "gstore", "church", "houses", "burger" }, new[] { "houses" }, false);
            // car park with one vehicle of every type (to test driving and repairs)
            string[] types = { "pickup", "motorcycle", "bicycle", "suv", "sedan", "hatchback", "coupe", "armored", "boxtruck", "van" };
            for (int i = 0; i < types.Length; i++)
            {
                float x = 34 + i * 8.5f, z = -96;
                Vehicle.Spawn(types[i], new Vector3(x, World.H(x, z), z), 0, null, root, R, i % 2 == 0, true);
                Footprints.Add(new Rect(x - 2.5f, z - 3, 5, 6));
            }
            Label(root, "BÃI XE THỬ NGHIỆM", new Vector3(72, World.H(72, -104) + 2.5f, -104), 0.06f, new Color(0.95f, 0.9f, 0.7f));
            // storage of each kind next to the start
            string[] boxes = { "crate", "ammo_box", "toolbox", "chest", "cardboard", "sack", "fridge", "wardrobe" };
            for (int i = 0; i < boxes.Length; i++) Container(boxes[i], s.x + 30 + (i % 4) * 2.6f, s.y - 14 - (i / 4) * 3, i == 1 ? "mil" : "town", false, 180);
            Campfire.Create(new Vector3(s.x + 8, World.H(s.x + 8, s.y - 12), s.y - 12));
            Footprints.Add(new Rect(s.x + 6.5f, s.y - 13.5f, 3, 3));
            // camp in the forest, tents, corpses, fallen trees
            Tent(-60, 118, 4, 3.5f, false); Container("hiking_backpack", -57, 120, "cabin"); Corpse(new Vector3(-63, World.H(-63, 121) + 0.35f, 121), Rf(0, 360));
            Tent(60, -125, 5, 4, true);
            for (int i = 0; i < 10; i++)
            {
                float x = Rf(-120, 140), z = Rf(95, 140);
                if (Blocked(x, z, 4) || World.NearRoad(x, z, 3)) continue;
                FallenTree(x, z);
            }
            Arch.Place("cabin", 60, 120, 180, root, R);
            Arch.Place("shack", 128, -60, 90, root, R);
            Well(118, -40); WaterTank(135, -45);
            FenceLine(new Vector2(110, -32), new Vector2(145, -32), true, false);
            // beach: lifeguard tower
            {
                float x = World.CoastX(-40) + 14, z = -40;
                var t = new MB(); var w = M("#d9d2c0");
                for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) t.Box(M("#8a7a62"), new Vector3(i * 1.0f, 1.2f, j * 1.0f), new Vector3(0.15f, 2.4f, 0.15f));
                t.Box(w, new Vector3(0, 2.5f, 0), new Vector3(2.6f, 0.2f, 2.6f)); t.Box(w, new Vector3(0, 3.4f, 0.9f), new Vector3(2.6f, 1.6f, 0.1f)); t.Box(M("#b8322a"), new Vector3(0, 4.3f, 0), new Vector3(2.9f, 0.2f, 2.9f));
                var tg = t.Make("LifeguardTower", root); tg.transform.position = new Vector3(x, World.H(x, z), z); tg.transform.rotation = Quaternion.Euler(0, 270, 0);
                var bc = tg.AddComponent<BoxCollider>(); bc.size = new Vector3(2.6f, 2.6f, 2.6f); bc.center = new Vector3(0, 1.3f, 0); Reg(tg);
                Footprints.Add(new Rect(x - 2, z - 2, 4, 4));
            }
            foreach (var b in Bld.All)
                if (b != null && b.transform.IsChildOf(root))
                    foreach (var sp in b.spawns)
                        if (R.NextDouble() < 0.06) Corpse(sp + Vector3.up * 0.3f, Rf(0, 360));
        }

        /// <summary>Row of characters looping through every animation, each with a label: the player model and the zombie looks.</summary>
        static void Showcase(Vector2 c)
        {
            var go = new GameObject("CharacterShowcase");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(c.x, World.H(c.x, c.y), c.y);
            // a low stage
            var mb = new MB();
            mb.Box(M("#6d6a64"), new Vector3(16, 0.1f, 0), new Vector3(42, 0.25f, 4.2f));
            mb.Box(M("#4a3d35"), new Vector3(16, 1.5f, 1.9f), new Vector3(42, 3f, 0.15f));
            var st = mb.Make("Stage", go.transform); st.transform.localPosition = Vector3.zero;
            var bc = st.AddComponent<BoxCollider>(); bc.center = new Vector3(16, 0.1f, 0); bc.size = new Vector3(42, 0.25f, 4.2f);
            var wc = st.AddComponent<BoxCollider>(); wc.center = new Vector3(16, 1.5f, 1.9f); wc.size = new Vector3(42, 3f, 0.15f);
            Footprints.Add(new Rect(c.x - 6, c.y - 2.5f, 44, 5));
            Label(go.transform, "SÂN TRƯNG BÀY NHÂN VẬT & HOẠT ẢNH", new Vector3(16, 3.6f, 1.8f), 0.07f, new Color(0.95f, 0.9f, 0.7f));
            var looks = new List<KeyValuePair<string, Outfit>>
            {
                new KeyValuePair<string, Outfit>("Nhân vật chính", Outfit.Player()),
                new KeyValuePair<string, Outfit>("Zombie công sở", Outfit.Zombie(0, R)),
                new KeyValuePair<string, Outfit>("Zombie công nhân", Outfit.Zombie(1, R)),
                new KeyValuePair<string, Outfit>("Zombie áo hoodie", Outfit.Zombie(2, R)),
                new KeyValuePair<string, Outfit>("Zombie y tá", Outfit.Zombie(3, R)),
                new KeyValuePair<string, Outfit>("Zombie ông già", Outfit.Zombie(4, R)),
                new KeyValuePair<string, Outfit>("Zombie lính", Outfit.Zombie(5, R)),
            };
            for (int i = 0; i < looks.Count; i++)
            {
                var m = new GameObject("Mannequin_" + i).AddComponent<Mannequin>();
                m.transform.SetParent(go.transform, false);
                m.transform.localPosition = new Vector3(-3 + i * 3.6f, 0.23f, 0);
                m.transform.localRotation = Quaternion.Euler(0, 180, 0);
                m.Init(looks[i].Value, looks[i].Key, i == 0);
            }
            // the same character dressed from different equipment (clothes change with what is worn)
            var dressed = new[]
            {
                new KeyValuePair<string, Look>("Áo khoác + ba lô leo núi + mũ lưỡi trai", new Look { top = 4, topC = N.Hex("#2f4a6a"), innerC = N.Hex("#e8e4da"), bottom = 1, bottomC = N.Hex("#3e4c63"), feet = 3, feetC = N.Hex("#6b4a2e"), headId = "cap", headC = N.Hex("#b8322a"), backId = "hiking_backpack", backC = N.Hex("#d9772a"), glasses = true, watch = true }),
                new KeyValuePair<string, Look>("Áo mưa + ủng + găng tay", new Look { top = 5, topC = N.Hex("#e8b923"), bottom = 1, bottomC = N.Hex("#2b2b2e"), feet = 3, feetC = N.Hex("#2a2622"), gloves = N.Hex("#2b2b2e"), glasses = true, backId = "rucksack", backC = N.Hex("#5a4632") }),
                new KeyValuePair<string, Look>("Áo giáp + mũ lính + ba lô chiến thuật", new Look { top = 7, topC = N.Hex("#4b5240"), innerC = N.Hex("#5a5e48"), bottom = 1, bottomC = N.Hex("#5a5e48"), feet = 3, feetC = N.Hex("#2a2622"), headId = "army_helmet", headC = N.Hex("#4b5240"), backId = "tactical_backpack", backC = N.Hex("#4b5240"), gloves = N.Hex("#3a332e"), hip = true }),
                new KeyValuePair<string, Look>("Áo ba lỗ + quần đùi + đi chân trần", new Look { top = 2, topC = N.Hex("#e8e4da"), bottom = 2, bottomC = N.Hex("#8a2f2a"), feet = 0, glasses = true }),
                new KeyValuePair<string, Look>("Sơ mi dài tay + mũ cao bồi + túi đeo chéo", new Look { top = 3, topC = N.Hex("#8a5a3c"), bottom = 1, bottomC = N.Hex("#3e4c63"), feet = 3, feetC = N.Hex("#4a3626"), headId = "cowboy_hat", headC = N.Hex("#8a6a42"), backId = "shoulder_strap", backC = N.Hex("#4a3d35"), glasses = true }),
            };
            for (int i = 0; i < dressed.Length; i++)
            {
                var m = new GameObject("Dressed_" + i).AddComponent<Mannequin>();
                m.transform.SetParent(go.transform, false);
                m.transform.localPosition = new Vector3(-3 + (looks.Count + i) * 3.6f, 0.23f, 0);
                m.transform.localRotation = Quaternion.Euler(0, 180, 0);
                m.Init(Outfit.Player(), dressed[i].Key, true, dressed[i].Value);
            }
        }

        // =============================================================== build
        public static void Build(Transform r)
        {
            root = r;
            R = new System.Random(4242);
            Footprints.Clear(); Statics.Clear();
            mainRoads = World.Roads.Count;
            BuildStartArea();
            BuildPort();
            BuildLighthouse();
            // hospital (CHOMP) between Pacific Grove and Monterey, facing Lighthouse Avenue; access road + parking
            var hpos = World.HospitalPos;
            Arch.Place("hospital", hpos.x, hpos.y, 180, root, R);
            World.Roads.Add(new World.Road { pts = new List<Vector2> { new Vector2(hpos.x + 25, hpos.y + 22), new Vector2(hpos.x + 25, hpos.y + 75) }, w = 7 });
            for (int i = 0; i < 6; i++) RandomCar(hpos.x - 12 + i * 4.5f, hpos.y + 26 + (i % 2) * 6, 0);
            mainRoads = World.Roads.Count;
            // downtown Monterey (city): hotels, apartments, offices, bank, school
            GridTown(World.Monterey, 4, 3, 66, new List<string> { "hotel", "apt4", "office", "bank", "school", "burger", "gstore", "carpark", "apt1", "church", "gas", "library", "apt3", "restaurant" },
                new[] { "houses", "houses", "apt1", "apt2", "store", "restaurant", "office" }, true);
            // Pacific Grove (town): mostly houses
            GridTown(World.PacificGrove, 3, 3, 56, new List<string> { "gstore", "restaurant", "houses", "gas", "church", "library" }, new[] { "houses", "houses", "houses", "houses", "restaurant" }, false);
            // Carmel-by-the-Sea: cottages in the pines
            GridTown(World.Carmel, 3, 2, 56, new List<string> { "burger", "houses", "store" }, new[] { "houses" }, false, new[] { "house3", "house3", "house1", "house4" });
            // Seaside (city)
            GridTown(World.Seaside, 4, 3, 64, new List<string> { "school", "apt2", "apt3", "office", "bank", "gstore", "gas", "burger", "carpark", "apt1", "apt4" },
                new[] { "houses", "houses", "houses", "apt1", "apt2", "store" }, true);
            // Sand City: warehouses & factories
            GridTown(World.SandCity, 2, 2, 66, new List<string> { "factory", "warehouse", "store", "warehouse" }, new[] { "warehouse", "factory" }, false);
            // Marina (town)
            GridTown(World.Marina, 3, 3, 56, new List<string> { "store", "gas", "restaurant", "apt2", "houses", "apt1" }, new[] { "houses", "houses", "houses", "store" }, false);
            BuildMilitary();
            BuildCountryside();
            // wrecks along Highway 1 and Highway 68
            for (int ri = 0; ri < 2; ri++)
            {
                var hw = World.Roads[ri].pts;
                for (int i = 0; i < hw.Count - 1; i++)
                {
                    var a = hw[i]; var b = hw[i + 1]; var p = Vector2.Lerp(a, b, Rf(0.2f, 0.8f));
                    var dir = (b - a).normalized;
                    if (Blocked(p.x, p.y, 3) || (p - World.Start).magnitude < 30) continue;
                    RandomCar(p.x + dir.y * 2.5f, p.y - dir.x * 2.5f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg);
                    if (R.NextDouble() < 0.25) Corpse(new Vector3(p.x - dir.y * 2f, World.H(p.x, p.y) + 0.35f, p.y + dir.x * 2f), Rf(0, 360));
                }
            }
            // survivors who died inside buildings
            foreach (var b in Bld.All)
                if (b != null && b.transform.IsChildOf(root))
                foreach (var sp in b.spawns)
                    if (R.NextDouble() < 0.06) Corpse(sp + Vector3.up * 0.3f, Rf(0, 360));
        }
    }

    /// <summary>3D text ignores depth, so hide signs that are far away or behind walls.</summary>
    public class SignCull : MonoBehaviour
    {
        MeshRenderer mr; float t;
        void Start() { mr = GetComponent<MeshRenderer>(); t = Random.value * 0.3f; }
        void Update()
        {
            t -= Time.deltaTime;
            if (t > 0) return;
            t = 0.25f;
            var cam = Camera.main;
            if (cam == null || mr == null) return;
            Vector3 c = cam.transform.position, p = transform.position;
            float d = (p - c).magnitude;
            bool vis = d < 90f && Vector3.Dot(transform.forward, p - c) > 0;
            if (vis)
            {
                Vector3 end = p + (c - p).normalized * 0.6f;
                vis = !Physics.Linecast(c, end, ~(1 << 2), QueryTriggerInteraction.Ignore);
            }
            mr.enabled = vis;
        }
    }

    /// <summary>Power is out: traffic lights blink amber.</summary>
    public class TrafficBlink : MonoBehaviour
    {
        public Material on, off; MeshRenderer mr; bool state;
        void Start() { mr = GetComponent<MeshRenderer>(); }
        void Update()
        {
            bool s = Mathf.Repeat(Time.time, 1.2f) < 0.6f;
            if (s != state && mr != null) { state = s; mr.sharedMaterial = s ? on : off; }
        }
    }

    /// <summary>Rotating lighthouse beam, only lit at night.</summary>
    public class Beacon : MonoBehaviour
    {
        Light l;
        void Start() { l = GetComponent<Light>(); }
        void Update()
        {
            transform.Rotate(0, 40 * Time.deltaTime, 0, Space.World);
            if (transform.localEulerAngles.x < 5) transform.localRotation = Quaternion.Euler(8, transform.localEulerAngles.y, 0);
            if (l != null && DayNight.I != null) l.intensity = DayNight.I.Night01 * 6f;
        }
    }
}
