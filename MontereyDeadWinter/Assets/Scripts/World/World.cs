using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MDW
{
    /// <summary>
    /// Procedural, approximate Monterey Peninsula &amp; Bay (1.5 x 1.5 km, +x = East, +z = North), laid out like the real map:
    /// the bay to the west and north-west, Pacific Grove + Point Pinos lighthouse on the peninsula tip, Monterey downtown and
    /// Cannery Row along its north shore, Carmel and the Del Monte forest to the south, Seaside / Sand City along the bay,
    /// Fort Ord (army base) and Marina further north, the Salinas valley farmland to the east, oak/pine hills to the south-east.
    /// Normal (temperate coastal) climate.
    /// </summary>
    public static class World
    {
        /// <summary>Small 300 x 300 m test map (menu "Monterey > Play Test Map" or the start screen) instead of the 1.5 km bay.</summary>
        public static bool TestMap;
        public static float Half { get { return TestMap ? 150f : 750f; } }
        public static System.Random R;

        public struct Circ { public float x, z, r; public Circ(float x, float z, float r) { this.x = x; this.z = z; this.r = r; } }
        public class Lake { public float x, z, r, level; public string name; public bool gators; }
        public class Road { public List<Vector2> pts; public float w; public string kind; }
        /// <summary>Zebra crossings at town intersections: position + direction of the road arm.</summary>
        public static List<Vector4> Crossings = new List<Vector4>();

        // ---- real-world-like places (x East, z North)
        public static readonly Vector2 Monterey = new Vector2(-300, -375), PacificGrove = new Vector2(-555, -470), Carmel = new Vector2(-470, -700),
            Seaside = new Vector2(-125, -160), SandCity = new Vector2(-175, -15), Marina = new Vector2(-105, 565), FortOrd = new Vector2(45, 230),
            Farm = new Vector2(480, 230), Farm2 = new Vector2(520, -130), LighthousePos = new Vector2(-668, -438), Port = new Vector2(-420, -310),
            HospitalPos = new Vector2(-430, -455), DelMonte = new Vector2(-575, -610), StartMain = new Vector2(-100, -545), StartTest = new Vector2(-12, -95);
        public static Vector2 Start = StartMain;
        public static readonly Vector2 TestTown = new Vector2(10, 10);
        public static readonly Rect FortRect = new Rect(-140, 90, 370, 290);

        static readonly Circ[] Flats =
        {
            new Circ(-300, -375, 120), new Circ(-555, -470, 110), new Circ(-470, -700, 75), new Circ(-125, -160, 125), new Circ(-175, -15, 70),
            new Circ(-105, 565, 110), new Circ(45, 230, 190), new Circ(480, 230, 140), new Circ(520, -130, 120), new Circ(-668, -438, 30),
            new Circ(-420, -310, 40), new Circ(-430, -455, 45), new Circ(-100, -545, 32)
        };

        public static List<Lake> Lakes = new List<Lake>();
        public static List<Road> Roads = new List<Road>();
        public static Texture2D ColorTex, MapTex;
        public static Transform Root;

        static float Rf(float a, float b) { return a + (float)R.NextDouble() * (b - a); }

        // ---------------- Shape of the land ----------------
        /// <summary>X of the shoreline at latitude z (sea is to the west of it).</summary>
        public static float CoastX(float z)
        {
            if (TestMap) return -125f + 4f * Mathf.Sin(z * 0.05f);
            float x = -250f + 14f * Mathf.Sin(z * 0.011f) - 25f * N.SStep(300, 700, z);
            x -= 440f * N.SStep(-230, -420, z);          // Monterey peninsula (north shore: Monterey, Cannery Row, Pacific Grove)
            x += 115f * N.SStep(-590, -720, z);          // Carmel bay
            x += 6f * Mathf.Sin(z * 0.045f + 1.3f);
            return x;
        }

        public static bool IsSea(float x, float z) { return x < CoastX(z); }

        static float HBase(float x, float z)
        {
            float d = x - CoastX(z);
            if (TestMap)
            {
                float hl = N.Fbm(x * 0.012f + 5f, z * 0.012f) * 7f;
                hl *= 0.08f + 0.92f * N.SStep(70, 125, (new Vector2(x, z) - TestTown).magnitude) * N.SStep(14, 40, (new Vector2(x, z) - StartTest).magnitude);
                if (d < 0) return Mathf.Max(-6f, d * 0.25f);
                return Mathf.Lerp(0.4f + d * 0.02f, 1.2f + hl, N.SStep(0, 30, d));
            }
            float hills = N.Fbm(x * 0.0045f + 5f, z * 0.0045f) * 18f;
            hills += Mathf.Max(0, -(z + 300f)) * 0.03f * N.SStep(-420, -200, x);   // Jacks Peak / Monterey hills (south-east)
            hills += Mathf.Max(0, x + 150) * 0.012f;
            hills *= 1f - 0.75f * N.SStep(260, 380, x) * N.SStep(-330, -230, z); // flat Salinas valley floor
            float f = 1f;
            for (int i = 0; i < Flats.Length; i++)
            {
                var c = Flats[i];
                float dd = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z));
                f = Mathf.Min(f, N.SStep(c.r * 0.7f, c.r * 2.0f, dd));
            }
            hills *= 0.15f + 0.85f * f;
            float land = 1.2f + hills;
            if (d < 0) return Mathf.Max(-14f, d * 0.25f);
            float t = N.SStep(0, 55, d);
            return Mathf.Lerp(0.4f + d * 0.02f, land, t);
        }

        public static float H(float x, float z)
        {
            float h = HBase(x, z);
            for (int i = 0; i < Lakes.Count; i++)
            {
                var l = Lakes[i];
                float dx = x - l.x, dz = z - l.z;
                float dsq = dx * dx + dz * dz;
                if (dsq > l.r * l.r * 2f) continue;
                float d = Mathf.Sqrt(dsq);
                h = Mathf.Lerp(l.level - 2.5f, h, N.SStep(l.r * 0.7f, l.r * 1.3f, d));
            }
            return h;
        }

        public static bool InLake(float x, float z, float pad = 0)
        {
            foreach (var l in Lakes) if ((new Vector2(x - l.x, z - l.z)).magnitude < l.r + pad) return true;
            return false;
        }

        public static Lake NearLake(Vector3 p, float pad)
        {
            foreach (var l in Lakes) if ((new Vector2(p.x - l.x, p.z - l.z)).magnitude < l.r + pad) return l;
            return null;
        }

        /// <summary>sea, beach, mil, city, town, farm, grass, forest.</summary>
        public static string Zone(float x, float z)
        {
            if (IsSea(x, z)) return "sea";
            var p = new Vector2(x, z);
            if (TestMap)
            {
                if (x - CoastX(z) < 25) return "beach";
                if (x > -88 && x < 108 && z > -58 && z < 78) return "town";
                if (z > 92 || (x < -60 && z > 40)) return "forest";
                if (x > 108 && z < -30) return "farm";
                return "grass";
            }
            if (FortRect.Contains(p)) return "mil";
            if ((p - Monterey).magnitude < 125 || (p - Seaside).magnitude < 125 || (p - SandCity).magnitude < 65) return "city";
            if ((p - PacificGrove).magnitude < 115 || (p - Carmel).magnitude < 80 || (p - Marina).magnitude < 110 || (p - HospitalPos).magnitude < 40 || (p - Port).magnitude < 45) return "town";
            if (x - CoastX(z) < 70 && z > -240) return "beach";
            if (x > 300 && z > -330) return "farm";
            if ((p - Farm).magnitude < 90 || (p - Farm2).magnitude < 80) return "farm";
            if (z > -300 && z < 700 && x > -200) return "grass";
            return "forest";
        }

        public static string AreaName(float x, float z)
        {
            var p = new Vector2(x, z);
            if (IsSea(x, z)) return TestMap ? "Biển (map thử nghiệm)" : "Vịnh Monterey";
            if (TestMap)
            {
                if ((p - StartTest).magnitude < 30) return "Map thử nghiệm · Điểm xuất phát & sân trưng bày nhân vật";
                foreach (var l in Lakes) if ((p - new Vector2(l.x, l.z)).magnitude < l.r + 15) return "Map thử nghiệm · " + l.name;
                switch (Zone(x, z))
                {
                    case "town": return "Map thử nghiệm · Thị trấn nhỏ";
                    case "beach": return "Map thử nghiệm · Bãi biển";
                    case "forest": return "Map thử nghiệm · Rừng thông";
                    case "farm": return "Map thử nghiệm · Trang trại";
                    default: return "Map thử nghiệm · Đồng cỏ";
                }
            }
            if ((p - LighthousePos).magnitude < 60) return "Pacific Grove - Hải đăng Point Pinos";
            if ((p - Port).magnitude < 50) return "Cannery Row - Cảng cá";
            if ((p - HospitalPos).magnitude < 45) return "Bệnh viện Cộng đồng Monterey";
            foreach (var l in Lakes) if ((p - new Vector2(l.x, l.z)).magnitude < l.r + 25) return l.name;
            if ((p - Monterey).magnitude < 125) return "Trung tâm Monterey";
            if ((p - PacificGrove).magnitude < 115) return "Thị trấn Pacific Grove";
            if ((p - Carmel).magnitude < 80) return "Carmel-by-the-Sea";
            if ((p - Seaside).magnitude < 125) return "Thành phố Seaside";
            if ((p - SandCity).magnitude < 65) return "Sand City - Khu kho xưởng";
            if ((p - Marina).magnitude < 110) return "Thị trấn Marina";
            switch (Zone(x, z))
            {
                case "mil": return "Fort Ord - Căn cứ quân sự bỏ hoang";
                case "farm": return "Thung lũng Salinas - Nông trại";
                case "grass": return "Đồng cỏ Fort Ord";
                case "beach": return "Đồi cát bờ vịnh";
            }
            if ((p - DelMonte).magnitude < 160) return "Rừng Del Monte";
            if (x > -250 && z < -350) return "Đồi Jacks Peak";
            if (x - CoastX(z) < 30) return "Bờ biển Monterey";
            return "Rừng thông Monterey";
        }

        /// <summary>Map labels (position, text).</summary>
        static readonly KeyValuePair<Vector2, string>[] TestLabels =
        {
            new KeyValuePair<Vector2, string>(new Vector2(10, 10), "THỊ TRẤN"), new KeyValuePair<Vector2, string>(new Vector2(-12, -108), "Xuất phát"),
            new KeyValuePair<Vector2, string>(new Vector2(-30, 118), "Rừng thông"), new KeyValuePair<Vector2, string>(new Vector2(-134, 0), "Biển"),
            new KeyValuePair<Vector2, string>(new Vector2(125, 60), "Ao"), new KeyValuePair<Vector2, string>(new Vector2(75, -100), "Bãi xe"),
        };
        public static KeyValuePair<Vector2, string>[] Labels { get { return TestMap ? TestLabels : MainLabels; } }
        static readonly KeyValuePair<Vector2, string>[] MainLabels =
        {
            new KeyValuePair<Vector2, string>(new Vector2(-300, -390), "MONTEREY"),
            new KeyValuePair<Vector2, string>(new Vector2(-555, -500), "PACIFIC GROVE"),
            new KeyValuePair<Vector2, string>(new Vector2(-470, -725), "CARMEL"),
            new KeyValuePair<Vector2, string>(new Vector2(-125, -165), "SEASIDE"),
            new KeyValuePair<Vector2, string>(new Vector2(-175, -10), "SAND CITY"),
            new KeyValuePair<Vector2, string>(new Vector2(45, 240), "FORT ORD"),
            new KeyValuePair<Vector2, string>(new Vector2(-105, 580), "MARINA"),
            new KeyValuePair<Vector2, string>(new Vector2(500, 80), "THUNG LŨNG SALINAS"),
            new KeyValuePair<Vector2, string>(new Vector2(-640, -405), "Hải đăng"),
            new KeyValuePair<Vector2, string>(new Vector2(-425, -285), "Cannery Row"),
            new KeyValuePair<Vector2, string>(new Vector2(-430, -440), "Bệnh viện"),
            new KeyValuePair<Vector2, string>(new Vector2(-590, -600), "Rừng Del Monte"),
            new KeyValuePair<Vector2, string>(new Vector2(60, -560), "Jacks Peak"),
            new KeyValuePair<Vector2, string>(new Vector2(-520, 120), "VỊNH MONTEREY"),
        };

        // ---------------- Build everything ----------------
        public static void Build(Transform root)
        {
            Root = root;
            R = new System.Random(20261218);
            Lakes.Clear(); Roads.Clear(); Crossings.Clear(); roadIndex = null;
            Start = TestMap ? StartTest : StartMain;
            if (TestMap)
            {
                Lakes.Add(new Lake { x = 125, z = 60, r = 10, name = "Ao nhỏ" });
                foreach (var l in Lakes) l.level = HBase(l.x, l.z);
                // dirt road from the start to the town, gravel east, forest track north, cobbled lane to the beach
                AddRoad(6, new Vector2(-12, -140), new Vector2(-14, -80), new Vector2(-20, -50));
                AddRoad(6, new Vector2(100, 10), new Vector2(145, 18));
                AddRoad(6, new Vector2(-20, 70), new Vector2(-40, 110), new Vector2(-25, 145));
                Roads.Add(new Road { pts = new List<Vector2> { new Vector2(-80, 10), new Vector2(-118, 12) }, w = 6, kind = "cobble" });
                BuildColorTexture(); BuildTerrain(); BuildWater();
                Props.BuildTest(root);
                ClassifyRoads(); BuildRoadMesh(); BuildCrosswalks(); BuildMapTexture(); BuildBounds();
                Props.BatchStatics(root);
                return;
            }
            Lakes.Add(new Lake { x = -232, z = -332, r = 13, name = "Hồ El Estero" });
            Lakes.Add(new Lake { x = -178, z = -228, r = 14, name = "Hồ Laguna Grande" });
            Lakes.Add(new Lake { x = -520, z = -585, r = 17, name = "Hồ trong rừng Del Monte" });
            Lakes.Add(new Lake { x = 250, z = -560, r = 32, name = "Hồ Laguna Seca (cá sấu!)", gators = true });
            Lakes.Add(new Lake { x = 575, z = 330, r = 15, name = "Ao nông trại" });
            foreach (var l in Lakes) l.level = HBase(l.x, l.z);

            DefineRoads();
            BuildColorTexture();
            BuildTerrain();
            BuildWater();
            Props.Build(root);
            ClassifyRoads();
            BuildRoadMesh();
            BuildCrosswalks();
            BuildMapTexture();
            BuildBounds();
            Props.BatchStatics(root);
        }

        // ---------------- Roads ----------------
        static void AddRoad(float w, params Vector2[] p) { Roads.Add(new Road { pts = new List<Vector2>(p), w = w }); }

        static void DefineRoads()
        {
            // Highway 1: Marina -> along the dunes -> Seaside -> east of downtown Monterey -> Carmel
            var hw = new List<Vector2>();
            for (float z = 745; z >= -200; z -= 35) hw.Add(new Vector2(CoastX(z) + 85, z));
            hw.Add(new Vector2(-185, -265)); hw.Add(new Vector2(-200, -360)); hw.Add(new Vector2(-250, -470)); hw.Add(new Vector2(-330, -565));
            hw.Add(new Vector2(-400, -640)); hw.Add(new Vector2(-440, -745));
            Roads.Add(new Road { pts = hw, w = 10 });
            // Highway 68: Monterey -> Salinas valley
            AddRoad(8, new Vector2(-200, -400), new Vector2(-80, -470), new Vector2(150, -425), new Vector2(400, -385), new Vector2(745, -345));
            // Lighthouse Avenue: Monterey -> Cannery Row -> Pacific Grove -> Point Pinos
            AddRoad(7, new Vector2(-195, -300), new Vector2(-300, -292), new Vector2(-420, -340), new Vector2(-560, -398), new Vector2(-650, -432));
            // forest road to the start area (Jacks Peak) and on to the south edge
            AddRoad(6, new Vector2(-80, -470), new Vector2(-95, -520), new Vector2(-108, -560), new Vector2(-70, -680), new Vector2(-20, -745));
            // 17-Mile Drive through the Del Monte forest
            AddRoad(6, new Vector2(-560, -398), new Vector2(-610, -520), new Vector2(-560, -640), new Vector2(-470, -690), new Vector2(-400, -640));
            // Fort Ord: main gate road east across the base to the farms
            AddRoad(8, new Vector2(CoastX(200) + 85, 200), new Vector2(-140, 200), new Vector2(230, 200), new Vector2(480, 215));
            AddRoad(6, new Vector2(45, 90), new Vector2(45, 380));
            // Seaside -> Salinas (Reservation road)
            AddRoad(8, new Vector2(-50, -150), new Vector2(150, -120), new Vector2(350, -130), new Vector2(745, -115));
            // Marina -> valley
            AddRoad(7, new Vector2(-40, 560), new Vector2(250, 560), new Vector2(480, 420), new Vector2(480, 215), new Vector2(520, -130), new Vector2(520, -360));
            // Sand City connector
            AddRoad(7, new Vector2(-130, -15), new Vector2(-60, -15), new Vector2(-30, 90));
        }

        // spatial index for road segments (cell 40 m)
        static Dictionary<Vector2Int, List<Vector4>> roadIndex; static Dictionary<Vector2Int, List<float>> roadIndexW; static Dictionary<Vector2Int, List<Road>> roadIndexR; static int indexedCount;
        const float RC = 40f;
        static void BuildIndex()
        {
            roadIndex = new Dictionary<Vector2Int, List<Vector4>>(); roadIndexW = new Dictionary<Vector2Int, List<float>>(); roadIndexR = new Dictionary<Vector2Int, List<Road>>();
            foreach (var r in Roads)
                for (int i = 0; i < r.pts.Count - 1; i++)
                {
                    Vector2 a = r.pts[i], b = r.pts[i + 1];
                    int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - 12) / RC), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + 12) / RC);
                    int z0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - 12) / RC), z1 = Mathf.FloorToInt((Mathf.Max(a.y, b.y) + 12) / RC);
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                        {
                            var k = new Vector2Int(x, z);
                            List<Vector4> l; if (!roadIndex.TryGetValue(k, out l)) { l = new List<Vector4>(); roadIndex[k] = l; roadIndexW[k] = new List<float>(); roadIndexR[k] = new List<Road>(); }
                            l.Add(new Vector4(a.x, a.y, b.x, b.y)); roadIndexW[k].Add(r.w); roadIndexR[k].Add(r);
                        }
                }
            indexedCount = Roads.Count;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }

        public static float DistToRoad(float x, float z, out float width, int maxRoads = int.MaxValue)
        {
            float best = 1e9f; width = 0;
            var p = new Vector2(x, z);
            if (maxRoads != int.MaxValue)
            {
                for (int ri = 0; ri < Roads.Count && ri < maxRoads; ri++)
                    for (int i = 0; i < Roads[ri].pts.Count - 1; i++)
                    {
                        float d = SegDist(p, Roads[ri].pts[i], Roads[ri].pts[i + 1]);
                        if (d < best) { best = d; width = Roads[ri].w; }
                    }
                return best;
            }
            if (roadIndex == null || indexedCount != Roads.Count) BuildIndex();
            List<Vector4> l;
            var k = new Vector2Int(Mathf.FloorToInt(x / RC), Mathf.FloorToInt(z / RC));
            if (!roadIndex.TryGetValue(k, out l)) return best;
            var wl = roadIndexW[k];
            for (int i = 0; i < l.Count; i++)
            {
                float d = SegDist(p, new Vector2(l[i].x, l[i].y), new Vector2(l[i].z, l[i].w));
                if (d < best) { best = d; width = wl[i]; }
            }
            return best;
        }

        static Road NearestRoad(float x, float z, out float dist)
        {
            dist = 1e9f; Road best = null;
            if (roadIndex == null || indexedCount != Roads.Count) BuildIndex();
            List<Vector4> l;
            var k = new Vector2Int(Mathf.FloorToInt(x / RC), Mathf.FloorToInt(z / RC));
            if (!roadIndex.TryGetValue(k, out l)) return null;
            var rl = roadIndexR[k]; var p = new Vector2(x, z);
            for (int i = 0; i < l.Count; i++)
            {
                float d = SegDist(p, new Vector2(l[i].x, l[i].y), new Vector2(l[i].z, l[i].w));
                if (d < dist) { dist = d; best = rl[i]; }
            }
            return best;
        }

        static string KindVN(string k)
        {
            switch (k) { case "dirt": return "Đường đất"; case "gravel": return "Đường sỏi"; case "cobble": return "Đường lát đá"; default: return "Đường nhựa"; }
        }

        /// <summary>Surface name when standing on the road mesh: road kind, sidewalk or zebra crossing.</summary>
        public static string RoadSurface(float x, float z)
        {
            float d; var r = NearestRoad(x, z, out d);
            if (r == null) return GroundSurface(x, z);
            foreach (var c in Crossings) { var q = new Vector2(x - c.x, z - c.y); if (Mathf.Abs(Vector2.Dot(q, new Vector2(c.z, c.w))) < 1.4f && q.magnitude < 3.6f) return "Vạch qua đường"; }
            bool walk = r.kind == "asphalt" || r.kind == "cobble";
            if (walk && d > r.w * 0.5f * 0.86f) return "Vỉa hè";
            return KindVN(r.kind);
        }

        /// <summary>Natural ground: sand, meadow, brush...</summary>
        public static string GroundSurface(float x, float z)
        {
            string zn = Zone(x, z);
            if (zn == "beach" || x - CoastX(z) < 30) return "Cát";
            if (zn == "forest") return "Bụi rậm (Brush)";
            if (zn == "farm" && N.Value(x * 0.05f, z * 0.05f) > 0.6f) return "Đường đất";
            return "Bãi cỏ (Meadow)";
        }

        static void ClassifyRoads()
        {
            foreach (var r in Roads)
            {
                if (r.kind != null) continue;
                var m = r.pts[r.pts.Count / 2]; if (r.pts.Count == 2) m = (r.pts[0] + r.pts[1]) / 2;
                string zn = Zone(m.x, m.y);
                if (r.w <= 7 && (m - Carmel).magnitude < 100) r.kind = "cobble";
                else if (r.w <= 6 && zn == "forest") r.kind = "dirt";
                else if (r.w <= 6 && (zn == "farm" || zn == "grass")) r.kind = "gravel";
                else r.kind = "asphalt";
            }
            roadIndex = null;
        }

        static void BuildCrosswalks()
        {
            if (Crossings.Count == 0) return;
            var mb = new MB(); var white = Mat.Get(N.Hex("#e4e2da"), 0.2f);
            foreach (var c in Crossings)
            {
                Vector2 d = new Vector2(c.z, c.w), n = new Vector2(-d.y, d.x);
                float y = H(c.x, c.y);
                for (int i = -3; i <= 3; i++)
                {
                    var q = new Vector2(c.x, c.y) + n * (i * 0.85f);
                    float hy = Mathf.Max(H(q.x, q.y), y - 0.3f) + 0.19f;
                    mb.Box(white, Matrix4x4.TRS(new Vector3(q.x, hy, q.y), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)), new Vector3(0.45f, 0.02f, 2.4f)));
                }
            }
            var go = mb.Make("Crosswalks", Root, false);
        }

        public static bool NearRoad(float x, float z, float pad)
        {
            float w; float d = DistToRoad(x, z, out w);
            return d < w * 0.5f + pad;
        }

        static Texture2D RoadTex(string kind)
        {
            if (kind == "dirt" || kind == "gravel")
            {
                var g = new Texture2D(64, 32, TextureFormat.RGBA32, true);
                g.wrapMode = TextureWrapMode.Repeat;
                for (int x = 0; x < 64; x++)
                    for (int y = 0; y < 32; y++)
                    {
                        float u = x / 63f, e = Mathf.Min(u, 1 - u);
                        float nz = N.Value(x * 0.9f, y * 1.1f);
                        Color col = kind == "dirt" ? Color.Lerp(N.Hex("#7a6248"), N.Hex("#8f7556"), nz) : Color.Lerp(N.Hex("#8d877b"), N.Hex("#a9a294"), nz);
                        if (kind == "gravel" && ((x * 7 + y * 13) % 11 == 0)) col *= 0.75f;
                        if (kind == "dirt" && Mathf.Abs(u - 0.3f) < 0.05f || kind == "dirt" && Mathf.Abs(u - 0.7f) < 0.05f) col *= 0.88f; // wheel ruts
                        if (e < 0.13f) col = Color.Lerp(col, N.Hex("#6f7a4a"), 0.55f); // grassy verge
                        col.a = 1; g.SetPixel(x, y, col);
                    }
                g.Apply();
                return g;
            }
            if (kind == "cobble")
            {
                var c = new Texture2D(64, 32, TextureFormat.RGBA32, true);
                c.wrapMode = TextureWrapMode.Repeat;
                for (int x = 0; x < 64; x++)
                    for (int y = 0; y < 32; y++)
                    {
                        float u = x / 63f, e = Mathf.Min(u, 1 - u);
                        int row = y / 4; int off = row % 2 == 0 ? 0 : 3;
                        bool joint = y % 4 == 0 || (x + off) % 6 == 0;
                        float nz = N.Value((x + off) / 6 * 3.1f, row * 2.3f);
                        Color col = joint ? N.Hex("#5a554d") : Color.Lerp(N.Hex("#8a8173"), N.Hex("#a39a8a"), nz);
                        if (e < 0.13f) col = new Color(0.66f, 0.65f, 0.62f, 1);
                        else if (e < 0.15f) col = new Color(0.5f, 0.48f, 0.45f, 1);
                        col.a = 1; c.SetPixel(x, y, col);
                    }
                c.Apply();
                return c;
            }
            var t = new Texture2D(64, 32, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            for (int x = 0; x < 64; x++)
                for (int y = 0; y < 32; y++)
                {
                    float u = x / 63f;
                    float c = 0.36f + 0.05f * N.Value(x * 0.7f, y * 0.9f);
                    float edge = Mathf.Min(u, 1 - u);
                    Color col = new Color(c, c, c * 1.02f, 1);
                    if (edge < 0.13f) col = new Color(0.66f, 0.65f, 0.62f, 1);                  // sidewalk / curb
                    else if (edge < 0.15f) col = new Color(0.82f, 0.8f, 0.74f, 1);              // edge line
                    else if (Mathf.Abs(u - 0.5f) < 0.012f && (y / 8) % 2 == 0) col = new Color(0.85f, 0.72f, 0.25f, 1); // centre dashes
                    t.SetPixel(x, y, col);
                }
            t.Apply();
            return t;
        }

        static void BuildRoadMesh()
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float[] across = { -1.25f, -1.05f, -0.86f, 0.86f, 1.05f, 1.25f };
            float[] us = { 0f, 0.07f, 0.13f, 0.87f, 0.93f, 1f };
            float[] liftCity = { 0.05f, 0.3f, 0.17f, 0.17f, 0.3f, 0.05f }, liftRural = { 0.03f, 0.12f, 0.12f, 0.12f, 0.12f, 0.03f };
            foreach (var kind in new[] { "asphalt", "cobble", "dirt", "gravel" })
            {
            verts.Clear(); uvs.Clear(); tris.Clear();
            float[] lift = kind == "dirt" || kind == "gravel" ? liftRural : liftCity;
            foreach (var r in Roads)
            {
                if (r.kind != kind) continue;
                var P = new List<Vector2>();
                for (int i = 0; i < r.pts.Count - 1; i++)
                {
                    float len = (r.pts[i + 1] - r.pts[i]).magnitude;
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / 4f));
                    for (int k = 0; k < n; k++) P.Add(Vector2.Lerp(r.pts[i], r.pts[i + 1], k / (float)n));
                }
                P.Add(r.pts[r.pts.Count - 1]);
                float v = 0;
                for (int i = 0; i < P.Count; i++)
                {
                    Vector2 dir = (P[Mathf.Min(i + 1, P.Count - 1)] - P[Mathf.Max(i - 1, 0)]).normalized;
                    Vector2 nrm = new Vector2(-dir.y, dir.x);
                    if (i > 0) v += (P[i] - P[i - 1]).magnitude / 8f;
                    int baseIdx = verts.Count;
                    for (int k = 0; k < across.Length; k++)
                    {
                        Vector2 q = P[i] + nrm * across[k] * r.w * 0.5f;
                        float h = Mathf.Max(H(q.x, q.y), H(P[i].x, P[i].y) - 0.3f);
                        if (IsSea(q.x, q.y)) h = Mathf.Max(h, 0.3f);
                        verts.Add(new Vector3(q.x, h + lift[k], q.y));
                        uvs.Add(new Vector2(us[k], v));
                    }
                    if (i > 0)
                    {
                        int pb = baseIdx - across.Length;
                        for (int k = 0; k < across.Length - 1; k++)
                        {
                            tris.Add(pb + k); tris.Add(baseIdx + k); tris.Add(pb + k + 1);
                            tris.Add(pb + k + 1); tris.Add(baseIdx + k); tris.Add(baseIdx + k + 1);
                        }
                    }
                }
            }
            if (verts.Count == 0) continue;
            var mesh = new Mesh();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var nr = mesh.normals; bool flip = false;
            if (nr.Length > 0) { float s = 0; for (int i = 0; i < nr.Length; i += 7) s += nr[i].y; flip = s < 0; }
            if (flip) { for (int i = 0; i < tris.Count; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; } mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            var go = new GameObject("Roads");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat.Get(Color.white, 0.12f, RoadTex(kind));
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        // ---------------- Terrain (normal climate colours) ----------------
        static Color GroundColor(float x, float z)
        {
            float d = x - CoastX(z);
            float n = N.Fbm(x * 0.05f, z * 0.05f), n2 = N.Fbm(x * 0.011f + 50, z * 0.011f - 20);
            if (d < 0) return Color.Lerp(new Color(0.18f, 0.3f, 0.33f), new Color(0.62f, 0.58f, 0.46f), N.SStep(-30, 0, d));
            string zone = Zone(x, z);
            Color sand = new Color(0.8f, 0.74f, 0.58f) * (0.95f + 0.08f * n);
            Color green = Color.Lerp(new Color(0.33f, 0.43f, 0.22f), new Color(0.45f, 0.52f, 0.27f), n2) * (0.92f + 0.14f * n);
            Color golden = Color.Lerp(new Color(0.66f, 0.58f, 0.33f), new Color(0.52f, 0.52f, 0.28f), n2) * (0.92f + 0.12f * n);
            Color forestFloor = Color.Lerp(new Color(0.3f, 0.32f, 0.2f), new Color(0.38f, 0.33f, 0.22f), n2) * (0.9f + 0.15f * n);
            Color c;
            switch (zone)
            {
                case "beach": c = Color.Lerp(sand, golden, N.SStep(40, 70, d) * 0.7f); break;
                case "grass": c = Color.Lerp(golden, green, N.SStep(0.45f, 0.7f, n2)); break;
                case "mil": c = Color.Lerp(golden, new Color(0.55f, 0.5f, 0.38f), 0.4f); break;
                case "farm":
                    {
                        // fields: alternating crop strips and soil
                        float fx = Mathf.Floor(x / 60f), fz = Mathf.Floor(z / 45f);
                        float kind = N.Value(fx * 3.1f, fz * 2.7f);
                        float rows = Mathf.Repeat(kind > 0.5f ? x : z, 3f) < 1.4f ? 1f : 0f;
                        Color soil = new Color(0.45f, 0.35f, 0.24f) * (0.92f + 0.1f * n);
                        Color crop = kind < 0.3f ? new Color(0.36f, 0.52f, 0.22f) : kind < 0.55f ? new Color(0.5f, 0.6f, 0.25f) : kind < 0.8f ? new Color(0.68f, 0.6f, 0.3f) : green;
                        c = Color.Lerp(soil, crop, rows * 0.85f + 0.1f);
                        break;
                    }
                case "city": case "town": c = Color.Lerp(green, new Color(0.5f, 0.5f, 0.45f), 0.25f); break;
                default: c = Color.Lerp(forestFloor, green, 0.35f * n2); break;
            }
            c = Color.Lerp(sand, c, N.SStep(4, 18, d));
            float hx = H(x + 2, z) - H(x - 2, z), hz = H(x, z + 2) - H(x, z - 2);
            float slope = Mathf.Sqrt(hx * hx + hz * hz) / 4f;
            c = Color.Lerp(c, new Color(0.47f, 0.45f, 0.41f), N.SStep(0.5f, 0.85f, slope));
            foreach (var l in Lakes)
            {
                float dl = new Vector2(x - l.x, z - l.z).magnitude;
                if (dl < l.r * 1.3f) c = Color.Lerp(new Color(0.36f, 0.34f, 0.26f), c, N.SStep(l.r * 0.95f, l.r * 1.3f, dl));
            }
            c.a = 1; return c;
        }

        const int TexS = 768;
        static void BuildColorTexture()
        {
            ColorTex = new Texture2D(TexS, TexS, TextureFormat.RGBA32, true);
            ColorTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[TexS * TexS];
            for (int j = 0; j < TexS; j++)
                for (int i = 0; i < TexS; i++)
                {
                    float x = -Half + (i + 0.5f) / TexS * Half * 2, z = -Half + (j + 0.5f) / TexS * Half * 2;
                    px[j * TexS + i] = GroundColor(x, z);
                }
            ColorTex.SetPixels(px);
            ColorTex.Apply();
        }

        static void BuildTerrain()
        {
            const int cells = 30; const float cs = 5f;
            int chunks = Mathf.CeilToInt(Half * 2 / (cells * cs));
            var mat = Mat.Get(Color.white, 0.08f, ColorTex);
            for (int cx = 0; cx < chunks; cx++)
                for (int cz = 0; cz < chunks; cz++)
                {
                    var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
                    float ox = -Half + cx * cells * cs, oz = -Half + cz * cells * cs;
                    var hgt = new float[cells + 1, cells + 1];
                    for (int i = 0; i <= cells; i++) for (int j = 0; j <= cells; j++) hgt[i, j] = H(ox + i * cs, oz + j * cs);
                    for (int i = 0; i < cells; i++)
                        for (int j = 0; j < cells; j++)
                        {
                            Vector3 a = new Vector3(ox + i * cs, hgt[i, j], oz + j * cs);
                            Vector3 b = new Vector3(ox + (i + 1) * cs, hgt[i + 1, j], oz + j * cs);
                            Vector3 c = new Vector3(ox + (i + 1) * cs, hgt[i + 1, j + 1], oz + (j + 1) * cs);
                            Vector3 d = new Vector3(ox + i * cs, hgt[i, j + 1], oz + (j + 1) * cs);
                            AddTri(verts, uvs, tris, a, d, c);
                            AddTri(verts, uvs, tris, a, c, b);
                        }
                    var mesh = new Mesh();
                    mesh.indexFormat = IndexFormat.UInt32;
                    mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
                    mesh.RecalculateNormals(); mesh.RecalculateBounds();
                    var go = new GameObject("Terrain_" + cx + "_" + cz);
                    go.transform.SetParent(Root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
        }

        static void AddTri(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var tmp = b; b = c; c = tmp; }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(new Vector2((a.x + Half) / (2 * Half), (a.z + Half) / (2 * Half)));
            uv.Add(new Vector2((b.x + Half) / (2 * Half), (b.z + Half) / (2 * Half)));
            uv.Add(new Vector2((c.x + Half) / (2 * Half), (c.z + Half) / (2 * Half)));
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        static void BuildWater()
        {
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            Object.Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(Root, false);
            sea.transform.position = new Vector3(-900, 0f, 0);
            sea.transform.localScale = new Vector3(260, 1, 260);
            var sm = sea.GetComponent<MeshRenderer>();
            sm.sharedMaterial = Mat.Transparent(new Color(0.14f, 0.32f, 0.4f, 0.88f), 0.9f);
            sm.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var l in Lakes)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = "Lake";
                Object.Destroy(w.GetComponent<Collider>());
                w.transform.SetParent(Root, false);
                w.transform.position = new Vector3(l.x, l.level - 0.6f, l.z);
                w.transform.localScale = new Vector3(l.r * 2.4f, 0.02f, l.r * 2.4f);
                w.GetComponent<MeshRenderer>().sharedMaterial = Mat.Transparent(new Color(0.2f, 0.36f, 0.38f, 0.85f), 0.9f);
                var src = new GameObject("WaterSource").AddComponent<WaterSource>();
                src.transform.SetParent(Root, false);
                src.transform.position = new Vector3(l.x, l.level, l.z);
                src.radius = l.r * 1.2f + 2.5f;
            }
        }

        static void BuildBounds()
        {
            for (int i = 0; i < 4; i++)
            {
                var b = new GameObject("Bound").AddComponent<BoxCollider>();
                b.transform.SetParent(Root, false);
                bool xAxis = i < 2; float s = (i % 2 == 0) ? 1 : -1;
                b.transform.position = xAxis ? new Vector3(s * (Half - 3), 20, 0) : new Vector3(0, 20, s * (Half - 3));
                b.size = xAxis ? new Vector3(2, 120, Half * 2) : new Vector3(Half * 2, 120, 2);
            }
        }

        // ---------------- Minimap texture (terrain + roads + buildings) ----------------
        static void BuildMapTexture()
        {
            const int S = TexS;
            MapTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            MapTex.wrapMode = TextureWrapMode.Clamp;
            var px = ColorTex.GetPixels(0);
            for (int i = 0; i < px.Length; i++)
            {
                int xi = i % S, zi = i / S;
                float x = -Half + (xi + 0.5f) / S * Half * 2, z = -Half + (zi + 0.5f) / S * Half * 2;
                if (IsSea(x, z) || InLake(x, z)) px[i] = new Color(0.22f, 0.38f, 0.48f);
                else if (Vegetation.DensityAt(x, z) > 0.55f) px[i] = Color.Lerp(px[i], new Color(0.2f, 0.33f, 0.2f), 0.45f);
            }
            foreach (var r in Roads)
                for (int i = 0; i < r.pts.Count - 1; i++)
                {
                    float len = (r.pts[i + 1] - r.pts[i]).magnitude;
                    for (float t = 0; t <= len; t += 0.8f)
                    {
                        var p = Vector2.Lerp(r.pts[i], r.pts[i + 1], t / len);
                        int xi = (int)((p.x + Half) / (2 * Half) * S), zi = (int)((p.y + Half) / (2 * Half) * S);
                        int rr = r.w >= 8 ? 1 : 0;
                        for (int a = -rr; a <= rr; a++) for (int b = -rr; b <= rr; b++)
                            {
                                int X = xi + a, Z = zi + b;
                                if (X >= 0 && X < S && Z >= 0 && Z < S) px[Z * S + X] = r.w >= 8 ? new Color(0.85f, 0.75f, 0.45f) : new Color(0.78f, 0.76f, 0.7f);
                            }
                    }
                }
            foreach (var b in Props.Footprints)
            {
                int x0 = (int)((b.xMin + Half) / (2 * Half) * S), x1 = (int)((b.xMax + Half) / (2 * Half) * S);
                int z0 = (int)((b.yMin + Half) / (2 * Half) * S), z1 = (int)((b.yMax + Half) / (2 * Half) * S);
                for (int X = x0; X <= x1; X++) for (int Z = z0; Z <= z1; Z++)
                        if (X >= 0 && X < S && Z >= 0 && Z < S) px[Z * S + X] = new Color(0.62f, 0.36f, 0.3f);
            }
            MapTex.SetPixels(px);
            MapTex.Apply();
        }
    }
}
