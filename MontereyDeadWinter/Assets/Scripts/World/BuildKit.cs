using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    public struct Hole
    {
        public float u, w, y0, y1; public bool door;
        public Hole(float u, float w, float y0, float y1, bool door) { this.u = u; this.w = w; this.y0 = y0; this.y1 = y1; this.door = door; }
    }

    public struct Band
    {
        public float y0, y1; public Material m;
        public Band(float y0, float y1, Material m) { this.y0 = y0; this.y1 = y1; this.m = m; }
    }

    /// <summary>Container to create when the interior is built (Storage).</summary>
    public class CSpec { public string kind, flavor; public Vector3 pos; public bool locked; public List<ItemStack> items; }
    /// <summary>Cook station / water tap to create when the interior is built.</summary>
    public class KSpec { public string kind; public Vector3 pos; }

    /// <summary>
    /// Building kit: builds real, enterable architecture in local space (front door side = -Z, ground floor at y = 0):
    /// exterior walls with window/door openings, floor slabs with stair holes, switch-back stairs, roofs,
    /// interior partition walls with doorways, furniture and storage containers.
    /// Shell (walls/floors/roof) and interior (furniture) go into two separate meshes.
    /// </summary>
    public class BB
    {
        public MB S = new MB(), I = new MB();
        public System.Random R;
        public float FH = 3.2f, T = 0.25f, W, D, baseY, drop;
        /// <summary>Buildings are scaled up (wider rooms / doors, higher ceilings) so the 3rd-person camera has room indoors.
        /// Geometry is authored in local units; furniture is counter-scaled so it keeps its real size.</summary>
        public const float HS = 1.25f, VS = 1.12f;
        public Vector3 wpos; public int rot;
        public Band[] facade, inner;
        public Material inWall, floorM, ceilM, glass, frame, trim, roofM, plinth, rail;
        public List<CSpec> C = new List<CSpec>();
        public List<KSpec> K = new List<KSpec>();
        public List<Vector3> Spawns = new List<Vector3>();
        public string flavor = "house";
        public float yardFront, yardBack, yardSide;
        public readonly Dictionary<int, List<Rect>> holes = new Dictionary<int, List<Rect>>();
        readonly List<KeyValuePair<int, Rect>> occ = new List<KeyValuePair<int, Rect>>();
        public readonly List<System.Action<GameObject>> post = new List<System.Action<GameObject>>();

        public static Material M(string hex) { return Mat.Get(hex); }
        public float Rf(float a, float b) { return a + (float)R.NextDouble() * (b - a); }
        public bool Ch(double p) { return R.NextDouble() < p; }
        public T Pick<T>(params T[] a) { return a[R.Next(a.Length)]; }

        public BB(System.Random r, Vector3 worldPos, int rotation)
        {
            R = r; wpos = worldPos; rot = rotation;
            inWall = M("#e2ddd2"); floorM = M("#8a6a4a"); ceilM = M("#efece6"); glass = Mat.Get(N.Hex("#2c3a44"), 0.85f);
            frame = M("#eeeeea"); trim = M("#5c5852"); roofM = M("#4a3a34"); plinth = M("#77736d"); rail = M("#3b3d3f");
        }

        // ------------------------------------------------ placement on terrain
        public Vector3 ToWorld(float lx, float lz)
        {
            return wpos + Quaternion.Euler(0, rot, 0) * new Vector3(lx * HS, 0, lz * HS);
        }

        /// <summary>Sets the footprint and levels the building on the terrain (floor = highest ground + 0.2).</summary>
        public void Size(float w, float d)
        {
            W = w; D = d;
            float y0 = 1e9f, y1 = -1e9f;
            int nx = Mathf.Max(2, Mathf.CeilToInt(w / 4f)), nz = Mathf.Max(2, Mathf.CeilToInt(d / 4f));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    var p = ToWorld(-w / 2 + w * i / nx, -d / 2 + d * j / nz);
                    float h = World.H(p.x, p.z);
                    y0 = Mathf.Min(y0, h); y1 = Mathf.Max(y1, h);
                }
            baseY = y1 + 0.2f;
            drop = (baseY - y0) / VS;
            S.Box(plinth, new Vector3(0, -(drop + 0.6f) / 2, 0), new Vector3(w + 0.1f, drop + 0.6f, d + 0.1f));
        }

        public float GroundDrop(float lx, float lz)
        {
            var p = ToWorld(lx, lz);
            return Mathf.Max(0, baseY - World.H(p.x, p.z)) / VS;
        }

        // ------------------------------------------------ walls
        static List<Vector4> Pieces(float u0, float u1, float y0, float y1, List<Hole> hs)
        {
            var res = new List<Vector4>();
            float cur = u0;
            if (hs != null)
            {
                hs.Sort((a, b) => a.u.CompareTo(b.u));
                foreach (var h in hs)
                {
                    float a = Mathf.Max(u0, h.u - h.w / 2), b = Mathf.Min(u1, h.u + h.w / 2);
                    if (b <= cur + 0.01f) continue;
                    if (a > cur + 0.01f) res.Add(new Vector4(cur, a, y0, y1));
                    a = Mathf.Max(a, cur);
                    if (h.y0 > y0 + 0.01f) res.Add(new Vector4(a, b, y0, Mathf.Min(h.y0, y1)));
                    if (h.y1 < y1 - 0.01f) res.Add(new Vector4(a, b, Mathf.Max(h.y1, y0), y1));
                    cur = b;
                }
            }
            if (cur < u1 - 0.01f) res.Add(new Vector4(cur, u1, y0, y1));
            return res;
        }

        void WallBox(MB mb, Material m, bool alongX, float c, float u0, float u1, float y0, float y1, float t)
        {
            if (u1 - u0 < 0.005f || y1 - y0 < 0.005f) return;
            if (alongX) mb.Box(m, new Vector3((u0 + u1) / 2, (y0 + y1) / 2, c), new Vector3(u1 - u0, y1 - y0, t));
            else mb.Box(m, new Vector3(c, (y0 + y1) / 2, (u0 + u1) / 2), new Vector3(t, y1 - y0, u1 - u0));
        }

        void Banded(MB mb, Band[] bands, Material fallback, bool alongX, float c, Vector4 p, float t)
        {
            if (bands == null) { WallBox(mb, fallback, alongX, c, p.x, p.y, p.z, p.w, t); return; }
            float y = p.z;
            foreach (var b in bands)
            {
                float a = Mathf.Max(p.z, b.y0), e = Mathf.Min(p.w, b.y1);
                if (e <= a) continue;
                if (a > y + 0.001f) WallBox(mb, fallback, alongX, c, p.x, p.y, y, a, t);
                WallBox(mb, b.m, alongX, c, p.x, p.y, a, e, t);
                y = e;
            }
            if (y < p.w - 0.001f) WallBox(mb, fallback, alongX, c, p.x, p.y, y, p.w, t);
        }

        /// <summary>
        /// Wall along X (at z = c) or along Z (at x = c) from u0 to u1, height y0..y1, with openings.
        /// outSide = -1/+1: exterior wall whose facade faces that direction; 0 = interior partition.
        /// </summary>
        public void Wall(bool alongX, float c, float u0, float u1, float y0, float y1, int outSide, List<Hole> hs, Band[] fac = null)
        {
            var pieces = Pieces(u0, u1, y0, y1, hs);
            if (outSide == 0)
            {
                foreach (var p in pieces) Banded(S, inner, inWall, alongX, c, p, 0.12f);
            }
            else
            {
                float to = 0.14f, ti = T - to;
                float co = c + outSide * (T / 2 - to / 2), ci = c - outSide * (T / 2 - ti / 2);
                foreach (var p in pieces)
                {
                    Banded(S, fac ?? facade, inWall, alongX, co, p, to);
                    Banded(S, inner, inWall, alongX, ci, p, ti);
                }
            }
            if (hs == null) return;
            foreach (var h in hs)
            {
                float a = Mathf.Max(u0, h.u - h.w / 2), b = Mathf.Min(u1, h.u + h.w / 2);
                if (b - a < 0.2f) continue;
                float tt = outSide == 0 ? 0.12f : T;
                if (!h.door)
                {
                    WallBox(S, glass, alongX, c, a, b, h.y0, h.y1, 0.04f);
                    if (b - a > 1.8f) WallBox(S, frame, alongX, c, (a + b) / 2 - 0.04f, (a + b) / 2 + 0.04f, h.y0, h.y1, 0.08f);
                    if (outSide != 0)
                    {
                        WallBox(S, frame, alongX, c + outSide * (T / 2 + 0.04f), a - 0.06f, b + 0.06f, h.y0 - 0.07f, h.y0, 0.12f);
                        WallBox(S, frame, alongX, c + outSide * (T / 2 + 0.01f), a - 0.05f, b + 0.05f, h.y1, h.y1 + 0.08f, 0.06f);
                    }
                }
                else
                {
                    WallBox(S, frame, alongX, c, a - 0.06f, a, h.y0, h.y1 + 0.06f, tt + 0.03f);
                    WallBox(S, frame, alongX, c, b, b + 0.06f, h.y0, h.y1 + 0.06f, tt + 0.03f);
                    WallBox(S, frame, alongX, c, a - 0.06f, b + 0.06f, h.y1, h.y1 + 0.06f, tt + 0.03f);
                }
            }
        }

        public static Hole Win(float u, float w, float floorY, float sill = 0.9f, float h = 1.4f) { return new Hole(u, w, floorY + sill, floorY + sill + h, false); }
        public static Hole Door(float u, float w, float floorY, float h = 2.2f) { return new Hole(u, w, floorY, floorY + h, true); }

        /// <summary>Evenly spaced windows between u0 and u1, skipping spots near 'skip' positions.</summary>
        public static List<Hole> Wins(float u0, float u1, float spacing, float w, float floorY, float sill, float h, params float[] skip)
        {
            var l = new List<Hole>();
            int n = Mathf.Max(1, Mathf.FloorToInt((u1 - u0) / spacing));
            for (int i = 0; i < n; i++)
            {
                float u = u0 + (i + 0.5f) * (u1 - u0) / n;
                bool bad = false;
                foreach (var s in skip) if (Mathf.Abs(u - s) < w / 2 + 0.9f) bad = true;
                if (!bad) l.Add(Win(u, w, floorY, sill, h));
            }
            return l;
        }

        /// <summary>Four exterior walls of a rectangle (corners owned by the front/back walls).</summary>
        public void Box4(float x0, float x1, float z0, float z1, float y0, float y1, List<Hole> front, List<Hole> right, List<Hole> back, List<Hole> left)
        {
            Wall(true, z0 + T / 2, x0, x1, y0, y1, -1, front);
            Wall(true, z1 - T / 2, x0, x1, y0, y1, 1, back);
            Wall(false, x1 - T / 2, z0 + T, z1 - T, y0, y1, 1, right);
            Wall(false, x0 + T / 2, z0 + T, z1 - T, y0, y1, -1, left);
        }

        /// <summary>Interior partition with doorways at the given u positions.</summary>
        public void Part(bool alongX, float c, float u0, float u1, int floor, params float[] doors)
        {
            float y = floor * FH;
            var hs = new List<Hole>();
            foreach (var d in doors) { hs.Add(Door(d, 1.0f, y)); Keep(floor, alongX ? new Vector2(d, c) : new Vector2(c, d), 1.0f); }
            Wall(alongX, c, u0, u1, y, y + FH, 0, hs);
        }

        // ------------------------------------------------ floors, stairs, roofs
        public void Hole(int floor, Rect r)
        {
            List<Rect> l; if (!holes.TryGetValue(floor, out l)) { l = new List<Rect>(); holes[floor] = l; }
            l.Add(r);
        }

        static List<Rect> Subtract(Rect r, List<Rect> hs)
        {
            var res = new List<Rect>();
            if (hs == null || hs.Count == 0) { res.Add(r); return res; }
            var xs = new List<float> { r.xMin, r.xMax }; var zs = new List<float> { r.yMin, r.yMax };
            foreach (var h in hs)
            {
                if (h.xMin > r.xMin && h.xMin < r.xMax) xs.Add(h.xMin); if (h.xMax > r.xMin && h.xMax < r.xMax) xs.Add(h.xMax);
                if (h.yMin > r.yMin && h.yMin < r.yMax) zs.Add(h.yMin); if (h.yMax > r.yMin && h.yMax < r.yMax) zs.Add(h.yMax);
            }
            xs.Sort(); zs.Sort();
            for (int j = 0; j < zs.Count - 1; j++)
            {
                float run0 = float.NaN;
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    var c = new Vector2((xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2);
                    bool inHole = false;
                    foreach (var h in hs) if (h.Contains(c)) { inHole = true; break; }
                    if (!inHole && float.IsNaN(run0)) run0 = xs[i];
                    if (inHole && !float.IsNaN(run0)) { res.Add(Rect.MinMaxRect(run0, zs[j], xs[i], zs[j + 1])); run0 = float.NaN; }
                }
                if (!float.IsNaN(run0)) res.Add(Rect.MinMaxRect(run0, zs[j], xs[xs.Count - 1], zs[j + 1]));
            }
            return res;
        }

        /// <summary>Floor slab whose top is at floor*FH (with a ceiling layer underneath for upper floors).</summary>
        public void Slab(int floor, float x0, float x1, float z0, float z1, Material top = null, bool ceiling = true)
        {
            float y = floor * FH;
            List<Rect> hs; holes.TryGetValue(floor, out hs);
            foreach (var r in Subtract(Rect.MinMaxRect(x0, z0, x1, z1), hs))
            {
                S.Box(top ?? floorM, new Vector3(r.center.x, y - 0.06f, r.center.y), new Vector3(r.width, 0.12f, r.height));
                if (floor > 0 && ceiling) S.Box(ceilM, new Vector3(r.center.x, y - 0.17f, r.center.y), new Vector3(r.width, 0.1f, r.height));
            }
        }

        public const float StepRise = 0.2f, StepRun = 0.28f;
        public float FlightLen { get { return Mathf.Round(FH / StepRise) * StepRun; } }

        /// <summary>Switch-back stairs from floor f0 up to f1 occupying x0-1.3 .. x0+L+1.3, z0 .. z0+2.5.</summary>
        public void Stairs(float x0, float z0, int f0, int f1, Material m = null)
        {
            m = m ?? M("#9a958c");
            int steps = Mathf.RoundToInt(FH / StepRise);
            float rise = FH / steps, L = steps * StepRun;
            for (int f = f0; f <= f1; f++) Keep(f, Rect.MinMaxRect(x0 - 1.35f, z0 - 0.1f, x0 + L + 1.35f, z0 + 2.6f));
            for (int k = f0; k < f1; k++)
            {
                bool fwd = (k - f0) % 2 == 0;
                float lz0 = fwd ? z0 : z0 + 1.3f, lz1 = lz0 + 1.2f;
                float yb = k * FH;
                for (int i = 0; i < steps; i++)
                {
                    float x = fwd ? x0 + (i + 0.5f) * StepRun : x0 + L - (i + 0.5f) * StepRun;
                    float top = yb + (i + 1) * rise;
                    S.Box(m, new Vector3(x, (yb + top) / 2 - 0.02f, (lz0 + lz1) / 2), new Vector3(StepRun + 0.01f, top - yb + 0.04f, 1.2f));
                }
                Hole(k + 1, Rect.MinMaxRect(x0, lz0, x0 + L, lz1));
                float ry = (k + 1) * FH;
                // balustrades around the hole on the floor above
                S.Box(rail, new Vector3(x0 + L / 2, ry + 0.5f, z0 + 1.25f), new Vector3(L, 1.0f, 0.06f));
                S.Box(rail, new Vector3(x0 + L / 2, ry + 0.5f, fwd ? z0 + 0.03f : z0 + 2.47f), new Vector3(L, 1.0f, 0.06f));
                S.Box(rail, new Vector3(fwd ? x0 + 0.03f : x0 + L - 0.03f, ry + 0.5f, (lz0 + lz1) / 2), new Vector3(0.06f, 1.0f, 1.2f));
                // handrail along the flight
                for (int s = 0; s < 2; s++)
                {
                    float zr = s == 0 ? lz0 + 0.03f : lz1 - 0.03f;
                    var a = new Vector3(fwd ? x0 : x0 + L, yb + 0.95f, zr); var b = new Vector3(fwd ? x0 + L : x0, yb + FH + 0.95f, zr);
                    S.Seg(rail, a, b, 0.05f);
                }
            }
        }

        public void FlatRoof(float y, float x0, float x1, float z0, float z1, float parapet = 0.7f, Material top = null)
        {
            S.Box(top ?? M("#8f8c86"), new Vector3((x0 + x1) / 2, y + 0.1f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.2f, z1 - z0));
            if (parapet <= 0) return;
            var pm = (facade != null && facade.Length > 0) ? facade[facade.Length - 1].m : trim;
            S.Box(pm, new Vector3((x0 + x1) / 2, y + parapet / 2, z0 + 0.12f), new Vector3(x1 - x0, parapet, 0.24f));
            S.Box(pm, new Vector3((x0 + x1) / 2, y + parapet / 2, z1 - 0.12f), new Vector3(x1 - x0, parapet, 0.24f));
            S.Box(pm, new Vector3(x0 + 0.12f, y + parapet / 2, (z0 + z1) / 2), new Vector3(0.24f, parapet, z1 - z0));
            S.Box(pm, new Vector3(x1 - 0.12f, y + parapet / 2, (z0 + z1) / 2), new Vector3(0.24f, parapet, z1 - z0));
            S.Box(trim, new Vector3((x0 + x1) / 2, y + parapet + 0.04f, (z0 + z1) / 2), new Vector3(x1 - x0 + 0.1f, 0.08f, 0.1f));
        }

        public void Gable(float y, float x0, float x1, float z0, float z1, float h, float over = 0.5f, Material m = null, Material gableEnd = null)
        {
            m = m ?? roofM;
            bool alongX = (x1 - x0) >= (z1 - z0);
            var c = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2);
            if (alongX) S.Prism(m, c, x1 - x0 + over * 2, z1 - z0 + over * 2, h);
            else S.Prism(m, c, z1 - z0 + over * 2, x1 - x0 + over * 2, h, 90);
            // fascia boards
            S.Box(trim, c + new Vector3(0, -0.05f, 0), new Vector3(x1 - x0 + over * 2 + 0.02f, 0.12f, z1 - z0 + over * 2 + 0.02f));
        }

        public void HipRoof(float y, float x0, float x1, float z0, float z1, float h, float over = 0.6f, Material m = null)
        {
            m = m ?? roofM;
            S.Hip(m, new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2), x1 - x0 + over * 2, z1 - z0 + over * 2, h);
            S.Box(trim, new Vector3((x0 + x1) / 2, y - 0.05f, (z0 + z1) / 2), new Vector3(x1 - x0 + over * 2 + 0.02f, 0.12f, z1 - z0 + over * 2 + 0.02f));
        }

        /// <summary>Entrance stoop: landing + steps down to the ground in front of an exterior door.</summary>
        public void Stoop(Vector3 doorOuter, Vector3 outward, float width)
        {
            float dropHere = GroundDrop(doorOuter.x + outward.x * 1.2f, doorOuter.z + outward.z * 1.2f);
            Keep(0, new Vector2(doorOuter.x - outward.x * 0.9f, doorOuter.z - outward.z * 0.9f), 1.1f);
            if (dropHere < 0.12f) return;
            var m = M("#8d8a84");
            int n = Mathf.CeilToInt(dropHere / 0.18f);
            float rise = dropHere / n;
            Vector3 side = new Vector3(outward.z, 0, -outward.x);
            for (int i = 0; i <= n; i++)
            {
                float depth = i == 0 ? 0.9f : 0.32f;
                float d0 = i == 0 ? 0 : 0.9f + (i - 1) * 0.32f;
                float top = -i * rise;
                Vector3 c = doorOuter + outward * (d0 + depth / 2);
                float hgt = top + drop + 0.6f;
                var size = new Vector3(Mathf.Abs(outward.x) > 0.5f ? depth : width + 0.6f, hgt, Mathf.Abs(outward.x) > 0.5f ? width + 0.6f : depth);
                S.Box(m, new Vector3(c.x, top - hgt / 2, c.z), size);
            }
            // side rails if it is high
            if (dropHere > 0.5f)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = doorOuter + side * s * (width / 2 + 0.25f) + Vector3.up * 0.9f;
                    Vector3 b = doorOuter + outward * (0.9f + n * 0.32f) + side * s * (width / 2 + 0.25f) + Vector3.up * (0.9f - dropHere);
                    S.Seg(rail, a, a + outward * 0.9f, 0.05f); S.Seg(rail, a + outward * 0.9f, b, 0.05f);
                }
        }

        // ------------------------------------------------ occupancy (keeps furniture out of doors & stairs)
        public void Keep(int floor, Rect r) { occ.Add(new KeyValuePair<int, Rect>(floor, r)); }
        public void Keep(int floor, Vector2 p, float rad) { Keep(floor, new Rect(p.x - rad, p.y - rad, rad * 2, rad * 2)); }

        bool Free(int floor, Rect r)
        {
            foreach (var kv in occ) if (kv.Key == floor && kv.Value.Overlaps(r)) return false;
            return true;
        }

        // ------------------------------------------------ furniture
        Matrix4x4 cur;
        void Bx(Material m, float x, float y, float z, float sx, float sy, float sz)
        {
            I.Box(m, cur * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.identity, new Vector3(sx, sy, sz)));
        }

        static readonly string[] Fabrics = { "#5a6f86", "#7d5a4a", "#5d7058", "#8a7f6a", "#6b4e6e", "#9a8a72", "#3f4f63" };
        static readonly string[] Woods = { "#6e5038", "#8a6a48", "#5a4232", "#a07e58" };

        /// <summary>Footprint (w along local X, d along local Z) of a furniture kind.</summary>
        public static Vector2 Fp(string k)
        {
            switch (k)
            {
                case "bed": return new Vector2(1.6f, 2.1f);
                case "sbed": return new Vector2(1.0f, 2.0f);
                case "bunk": return new Vector2(1.0f, 2.0f);
                case "hospbed": return new Vector2(1.0f, 2.1f);
                case "sofa": return new Vector2(2.0f, 0.9f);
                case "armchair": return new Vector2(0.9f, 0.9f);
                case "table": return new Vector2(1.4f, 0.9f);
                case "dining": return new Vector2(2.2f, 2.0f);
                case "rtable": return new Vector2(1.9f, 1.9f);
                case "coffee": return new Vector2(1.1f, 0.6f);
                case "tv": return new Vector2(1.5f, 0.45f);
                case "bookshelf": return new Vector2(1.0f, 0.4f);
                case "counter": return new Vector2(1.2f, 0.62f);
                case "sink": return new Vector2(0.9f, 0.62f);
                case "stove": return new Vector2(0.65f, 0.62f);
                case "oven": return new Vector2(0.65f, 0.62f);
                case "micro": return new Vector2(0.9f, 0.62f);
                case "toilet": return new Vector2(0.5f, 0.75f);
                case "tub": return new Vector2(0.8f, 1.7f);
                case "basin": return new Vector2(0.6f, 0.5f);
                case "desk": return new Vector2(1.4f, 1.3f);
                case "sdesk": return new Vector2(0.7f, 1.0f);
                case "tdesk": return new Vector2(1.6f, 0.8f);
                case "board": return new Vector2(3.2f, 0.12f);
                case "shelf": return new Vector2(2.4f, 0.9f);
                case "rack": return new Vector2(2.4f, 0.9f);
                case "pool": return new Vector2(1.5f, 2.6f);
                case "regcounter": return new Vector2(2.2f, 0.7f);
                case "longtable": return new Vector2(1.0f, 3.2f);
                case "wrack": return new Vector2(1.8f, 0.5f);
                case "machine": return new Vector2(2.2f, 1.6f);
                case "plant": return new Vector2(0.5f, 0.5f);
                case "bench": return new Vector2(1.6f, 0.5f);
                case "hay": return new Vector2(1.2f, 1.0f);
                case "forklift": return new Vector2(1.2f, 2.4f);
                case "mailbox": return new Vector2(1.4f, 0.35f);
                case "wardrobe": return new Vector2(1.2f, 0.62f);
                case "dresser": return new Vector2(1.0f, 0.5f);
                case "fridge": return new Vector2(0.78f, 0.72f);
                case "crate": return new Vector2(1.0f, 0.85f);
                case "chest": return new Vector2(1.0f, 0.58f);
                case "toolbox": return new Vector2(0.62f, 0.32f);
                case "ammo_box": return new Vector2(0.52f, 0.28f);
                case "cardboard": return new Vector2(0.62f, 0.48f);
                case "sack": return new Vector2(0.55f, 0.45f);
                case "locker": return new Vector2(0.9f, 0.5f);
                case "medcab": return new Vector2(0.9f, 0.45f);
                default: return new Vector2(0.6f, 0.45f); // bags
            }
        }

        public static bool IsContainer(string k)
        {
            switch (k)
            {
                case "wardrobe": case "dresser": case "fridge": case "crate": case "chest": case "toolbox": case "ammo_box": case "cardboard": case "sack":
                case "medical_bag": case "rucksack": case "school_bag": case "shoulder_strap": case "tactical_backpack": case "hiking_backpack":
                case "shelf": case "locker": case "medcab": case "rack":
                    return true;
            }
            return false;
        }

        /// <summary>Adds furniture geometry (local front = -Z) at floor position p rotated by rot degrees.</summary>
        /// <summary>Furniture pieces drawn with an asset-pack model instead of boxes (instantiated with the interior).</summary>
        public class FModel { public string k; public Vector3 p; public float rot; }
        public readonly List<FModel> Models = new List<FModel>();

        public void Furn(string k, Vector3 p, float rot)
        {
            if (AssetLib.HasFurniture(k) && R.NextDouble() < 0.85) { Models.Add(new FModel { k = k, p = p, rot = rot }); return; }
            cur = Matrix4x4.TRS(p, Quaternion.Euler(0, rot, 0), new Vector3(1 / HS, 1 / VS, 1 / HS));
            var wood = M(Woods[R.Next(Woods.Length)]); var dark = M("#2b2a29"); var white = M("#e9e7e1"); var metal = M("#8f9396");
            var fab = M(Fabrics[R.Next(Fabrics.Length)]);
            var f = Fp(k);
            switch (k)
            {
                case "bed": case "sbed":
                    Bx(wood, 0, 0.2f, 0, f.x, 0.4f, f.y);
                    Bx(white, 0, 0.5f, 0.02f, f.x - 0.08f, 0.2f, f.y - 0.06f);
                    Bx(fab, 0, 0.62f, -0.25f, f.x - 0.04f, 0.06f, f.y * 0.6f);
                    Bx(white, 0, 0.66f, f.y / 2 - 0.3f, f.x - 0.4f, 0.12f, 0.35f);
                    Bx(wood, 0, 0.55f, f.y / 2 - 0.04f, f.x, 1.1f, 0.08f);
                    break;
                case "bunk":
                    for (int i = 0; i < 2; i++) { Bx(metal, 0, 0.35f + i * 1.15f, 0, 0.95f, 0.08f, 1.95f); Bx(M("#56603f"), 0, 0.45f + i * 1.15f, 0, 0.9f, 0.14f, 1.9f); }
                    Bx(metal, -0.45f, 0.95f, -0.95f, 0.05f, 1.9f, 0.05f); Bx(metal, 0.45f, 0.95f, -0.95f, 0.05f, 1.9f, 0.05f);
                    Bx(metal, -0.45f, 0.95f, 0.95f, 0.05f, 1.9f, 0.05f); Bx(metal, 0.45f, 0.95f, 0.95f, 0.05f, 1.9f, 0.05f);
                    break;
                case "hospbed":
                    Bx(metal, 0, 0.35f, 0, 0.95f, 0.08f, 2.0f); Bx(M("#f2f2f0"), 0, 0.5f, 0, 0.9f, 0.2f, 1.95f);
                    Bx(M("#8fb3c9"), 0, 0.62f, -0.3f, 0.92f, 0.05f, 1.2f);
                    Bx(metal, 0, 0.7f, 1.0f, 0.95f, 0.9f, 0.05f); Bx(metal, 0.5f, 0.75f, 0, 0.04f, 0.3f, 1.4f);
                    Bx(metal, 0, 0.17f, 0, 0.6f, 0.34f, 1.6f);
                    break;
                case "sofa":
                    Bx(fab, 0, 0.22f, 0, 2.0f, 0.44f, 0.85f); Bx(fab, 0, 0.6f, 0.32f, 2.0f, 0.5f, 0.22f);
                    Bx(fab, -0.92f, 0.45f, 0, 0.18f, 0.35f, 0.85f); Bx(fab, 0.92f, 0.45f, 0, 0.18f, 0.35f, 0.85f);
                    break;
                case "armchair":
                    Bx(fab, 0, 0.22f, 0, 0.85f, 0.44f, 0.85f); Bx(fab, 0, 0.6f, 0.32f, 0.85f, 0.5f, 0.22f);
                    break;
                case "table": case "coffee":
                    {
                        float h = k == "coffee" ? 0.42f : 0.76f;
                        Bx(wood, 0, h - 0.025f, 0, f.x, 0.05f, f.y);
                        Bx(wood, 0, (h - 0.05f) / 2, 0, 0.12f, h - 0.05f, 0.12f);
                        Bx(wood, 0, 0.03f, 0, f.x * 0.5f, 0.06f, f.y * 0.5f);
                        break;
                    }
                case "dining": case "rtable":
                    {
                        var tm = k == "rtable" ? M("#e2b62e") : wood;
                        Bx(tm, 0, 0.735f, 0, 1.2f, 0.05f, 0.85f); Bx(tm, 0, 0.36f, 0, 0.1f, 0.72f, 0.1f); Bx(tm, 0, 0.03f, 0, 0.6f, 0.06f, 0.5f);
                        for (int i = 0; i < 4; i++)
                        {
                            float cx = i < 2 ? (i == 0 ? -0.35f : 0.35f) : 0, cz = i < 2 ? (i == 0 ? -0.72f : 0.72f) : 0;
                            if (i >= 2) { cx = i == 2 ? -0.85f : 0.85f; cz = 0; }
                            if (i < 2) cx = 0;
                            Chair(tm, cx, cz, i == 0 ? 0 : i == 1 ? 180 : i == 2 ? 270 : 90);
                        }
                        break;
                    }
                case "chair":
                    Chair(wood, 0, 0, 0);
                    break;
                case "tv":
                    Bx(wood, 0, 0.25f, 0, 1.5f, 0.5f, 0.42f); Bx(dark, 0, 0.85f, 0.05f, 1.1f, 0.65f, 0.06f);
                    break;
                case "bookshelf":
                    Bx(wood, 0, 1.0f, 0, 1.0f, 2.0f, 0.38f);
                    for (int i = 0; i < 4; i++) Bx(M(Fabrics[(i + R.Next(3)) % Fabrics.Length]), 0, 0.3f + i * 0.48f, -0.04f, 0.9f, 0.3f, 0.32f);
                    break;
                case "counter":
                    Bx(M("#d9d4c8"), 0, 0.44f, 0, f.x, 0.88f, 0.6f); Bx(M("#5b5650"), 0, 0.9f, -0.01f, f.x, 0.04f, 0.62f);
                    break;
                case "sink":
                    Bx(M("#d9d4c8"), 0, 0.44f, 0, f.x, 0.88f, 0.6f); Bx(metal, 0, 0.9f, 0, f.x, 0.04f, 0.62f); Bx(M("#6d7276"), 0, 0.86f, -0.02f, 0.5f, 0.06f, 0.38f);
                    Bx(metal, 0, 1.05f, 0.24f, 0.04f, 0.3f, 0.04f);
                    break;
                case "stove":
                    Bx(white, 0, 0.45f, 0, 0.62f, 0.9f, 0.6f); Bx(dark, 0, 0.91f, 0, 0.6f, 0.03f, 0.58f); Bx(dark, 0, 0.45f, -0.3f, 0.5f, 0.35f, 0.02f);
                    Bx(M("#3a3a3a"), -0.13f, 0.93f, -0.12f, 0.18f, 0.02f, 0.18f); Bx(M("#3a3a3a"), 0.13f, 0.93f, 0.12f, 0.18f, 0.02f, 0.18f);
                    break;
                case "oven":
                    Bx(metal, 0, 0.45f, 0, 0.62f, 0.9f, 0.6f); Bx(dark, 0, 0.42f, -0.3f, 0.45f, 0.3f, 0.02f); Bx(dark, 0, 0.8f, -0.3f, 0.5f, 0.06f, 0.02f);
                    break;
                case "micro":
                    Bx(M("#d9d4c8"), 0, 0.44f, 0, f.x, 0.88f, 0.6f); Bx(M("#5b5650"), 0, 0.9f, -0.01f, f.x, 0.04f, 0.62f);
                    Bx(M("#cfcfcb"), 0, 1.07f, 0.05f, 0.5f, 0.3f, 0.36f); Bx(dark, -0.05f, 1.07f, -0.13f, 0.32f, 0.2f, 0.02f);
                    break;
                case "toilet":
                    Bx(white, 0, 0.2f, -0.05f, 0.38f, 0.4f, 0.5f); Bx(white, 0, 0.6f, 0.27f, 0.42f, 0.45f, 0.18f);
                    break;
                case "tub":
                    Bx(white, 0, 0.28f, 0, 0.8f, 0.56f, 1.7f); Bx(M("#9fb7c4"), 0, 0.5f, 0, 0.6f, 0.1f, 1.5f);
                    break;
                case "basin":
                    Bx(white, 0, 0.45f, 0.05f, 0.2f, 0.9f, 0.2f); Bx(white, 0, 0.85f, 0, 0.55f, 0.15f, 0.45f); Bx(M("#cfd8dc"), 0, 1.5f, 0.22f, 0.5f, 0.6f, 0.03f);
                    break;
                case "desk":
                    Bx(M("#cfc6b4"), 0, 0.74f, 0, 1.4f, 0.04f, 0.7f); Bx(M("#cfc6b4"), -0.66f, 0.37f, 0, 0.04f, 0.74f, 0.66f); Bx(M("#cfc6b4"), 0.66f, 0.37f, 0, 0.04f, 0.74f, 0.66f);
                    Bx(dark, 0, 0.98f, 0.2f, 0.55f, 0.36f, 0.04f); Bx(dark, 0, 0.8f, 0.2f, 0.1f, 0.1f, 0.1f);
                    Chair(M("#333435"), 0, -0.55f, 0);
                    break;
                case "sdesk":
                    Bx(M("#b89a6c"), 0, 0.68f, 0, 0.65f, 0.04f, 0.48f); Bx(metal, 0, 0.34f, 0, 0.05f, 0.68f, 0.4f);
                    Chair(M("#3d6a8a"), 0, -0.38f, 0);
                    break;
                case "tdesk":
                    Bx(wood, 0, 0.74f, 0, 1.6f, 0.05f, 0.8f); Bx(wood, 0, 0.37f, 0.35f, 1.5f, 0.7f, 0.05f);
                    Bx(wood, -0.75f, 0.37f, 0, 0.05f, 0.74f, 0.78f); Bx(wood, 0.75f, 0.37f, 0, 0.05f, 0.74f, 0.78f);
                    break;
                case "board":
                    Bx(M("#2f4a3a"), 0, 1.5f, 0, 3.2f, 1.2f, 0.05f); Bx(wood, 0, 0.88f, -0.04f, 3.2f, 0.05f, 0.1f);
                    break;
                case "pool":
                    Bx(M("#3b2a20"), 0, 0.38f, 0, 0.5f, 0.7f, 1.4f); Bx(M("#3b2a20"), 0, 0.76f, 0, 1.5f, 0.1f, 2.6f); Bx(M("#2f6b3a"), 0, 0.82f, 0, 1.3f, 0.02f, 2.4f);
                    break;
                case "regcounter":
                    Bx(M("#7a6a58"), 0, 0.5f, 0, 2.2f, 1.0f, 0.7f); Bx(M("#3a3836"), 0, 1.02f, 0, 2.2f, 0.04f, 0.72f); Bx(dark, 0.5f, 1.15f, 0.1f, 0.4f, 0.25f, 0.35f);
                    break;
                case "longtable":
                    Bx(M("#b8b2a6"), 0, 0.74f, 0, 1.0f, 0.04f, 3.2f); Bx(metal, 0, 0.37f, -1.3f, 0.8f, 0.74f, 0.05f); Bx(metal, 0, 0.37f, 1.3f, 0.8f, 0.74f, 0.05f);
                    Bx(M("#b8b2a6"), -0.75f, 0.45f, 0, 0.32f, 0.05f, 3.0f); Bx(M("#b8b2a6"), 0.75f, 0.45f, 0, 0.32f, 0.05f, 3.0f);
                    break;
                case "wrack":
                    Bx(M("#3f4636"), 0, 0.9f, 0.15f, 1.8f, 1.8f, 0.12f);
                    for (int i = 0; i < 5; i++) Bx(dark, -0.7f + i * 0.35f, 1.0f, 0.0f, 0.08f, 1.1f, 0.1f);
                    break;
                case "machine":
                    Bx(M("#56707a"), 0, 0.7f, 0, 2.2f, 1.4f, 1.6f); Bx(M("#c9a23a"), 0, 1.5f, -0.3f, 1.2f, 0.2f, 0.6f); Bx(dark, 0.6f, 1.1f, -0.81f, 0.4f, 0.3f, 0.02f);
                    break;
                case "plant":
                    Bx(M("#8a5a3c"), 0, 0.2f, 0, 0.4f, 0.4f, 0.4f); Bx(M("#3f6b35"), 0, 0.75f, 0, 0.5f, 0.7f, 0.5f);
                    break;
                case "bench":
                    Bx(wood, 0, 0.44f, 0, 1.6f, 0.06f, 0.45f); Bx(metal, -0.7f, 0.22f, 0, 0.06f, 0.44f, 0.4f); Bx(metal, 0.7f, 0.22f, 0, 0.06f, 0.44f, 0.4f);
                    break;
                case "hay":
                    Bx(M("#c9ae5f"), 0, 0.45f, 0, 1.2f, 0.9f, 1.0f);
                    break;
                case "forklift":
                    Bx(M("#d8a12a"), 0, 0.6f, 0.2f, 1.1f, 0.9f, 1.6f); Bx(dark, 0, 1.4f, 0.5f, 1.0f, 0.06f, 1.0f); Bx(dark, 0, 1.1f, -0.65f, 0.9f, 2.0f, 0.1f);
                    Bx(metal, -0.3f, 0.1f, -1.0f, 0.12f, 0.06f, 0.9f); Bx(metal, 0.3f, 0.1f, -1.0f, 0.12f, 0.06f, 0.9f);
                    break;
                case "mailbox":
                    Bx(M("#8b8f92"), 0, 1.3f, 0, 1.4f, 0.9f, 0.3f);
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) Bx(dark, -0.5f + j * 0.33f, 1.05f + i * 0.27f, -0.16f, 0.26f, 0.2f, 0.02f);
                    break;
                // ---------- storage containers
                case "wardrobe":
                    Bx(wood, 0, 1.0f, 0, 1.2f, 2.0f, 0.6f); Bx(dark, 0, 1.0f, -0.305f, 0.02f, 1.9f, 0.01f); Bx(metal, -0.08f, 1.05f, -0.32f, 0.03f, 0.25f, 0.03f); Bx(metal, 0.08f, 1.05f, -0.32f, 0.03f, 0.25f, 0.03f);
                    break;
                case "locker":
                    Bx(M("#5f7480"), 0, 0.95f, 0, 0.9f, 1.9f, 0.5f); Bx(dark, 0, 0.95f, -0.255f, 0.02f, 1.85f, 0.01f);
                    for (int i = 0; i < 2; i++) Bx(dark, -0.22f + i * 0.44f, 1.6f, -0.26f, 0.25f, 0.06f, 0.01f);
                    break;
                case "dresser":
                    Bx(wood, 0, 0.43f, 0, 1.0f, 0.86f, 0.48f);
                    for (int i = 0; i < 3; i++) Bx(dark, 0, 0.18f + i * 0.26f, -0.245f, 0.8f, 0.02f, 0.01f);
                    break;
                case "medcab":
                    Bx(white, 0, 0.95f, 0, 0.9f, 1.9f, 0.44f); Bx(M("#9fc3d6"), 0, 1.35f, -0.225f, 0.8f, 0.9f, 0.01f);
                    Bx(M("#b22a2a"), 0, 0.6f, -0.226f, 0.3f, 0.08f, 0.01f); Bx(M("#b22a2a"), 0, 0.6f, -0.227f, 0.08f, 0.3f, 0.01f);
                    break;
                case "fridge":
                    Bx(M(Ch(0.5) ? "#e8e8e4" : "#b9bcbf"), 0, 0.9f, 0, 0.75f, 1.8f, 0.7f); Bx(dark, 0, 1.2f, -0.355f, 0.73f, 0.02f, 0.01f); Bx(metal, -0.3f, 1.35f, -0.37f, 0.03f, 0.4f, 0.03f);
                    break;
                case "crate":
                    Bx(M("#8a6a42"), 0, 0.4f, 0, 1.0f, 0.8f, 0.82f); Bx(M("#6d5232"), 0, 0.4f, -0.42f, 0.95f, 0.1f, 0.02f); Bx(M("#6d5232"), 0, 0.4f, 0.42f, 0.95f, 0.1f, 0.02f);
                    break;
                case "chest":
                    Bx(M("#5a3e28"), 0, 0.28f, 0, 1.0f, 0.56f, 0.56f); Bx(M("#3c3a36"), -0.35f, 0.29f, 0, 0.06f, 0.58f, 0.58f); Bx(M("#3c3a36"), 0.35f, 0.29f, 0, 0.06f, 0.58f, 0.58f);
                    Bx(M("#b89a3a"), 0, 0.45f, -0.29f, 0.1f, 0.12f, 0.02f);
                    break;
                case "toolbox":
                    Bx(M("#b8322a"), 0, 0.14f, 0, 0.6f, 0.28f, 0.3f); Bx(dark, 0, 0.32f, 0, 0.4f, 0.06f, 0.04f);
                    break;
                case "ammo_box":
                    Bx(M("#4b5638"), 0, 0.14f, 0, 0.5f, 0.28f, 0.26f); Bx(M("#2f3424"), 0, 0.3f, 0, 0.2f, 0.04f, 0.06f);
                    break;
                case "cardboard":
                    {
                        int n = 1 + R.Next(3);
                        for (int i = 0; i < n; i++) Bx(M(i % 2 == 0 ? "#a8875a" : "#b8966a"), Rf(-0.04f, 0.04f), 0.22f + i * 0.44f, Rf(-0.03f, 0.03f), 0.6f - i * 0.06f, 0.44f, 0.46f - i * 0.04f);
                        break;
                    }
                case "sack":
                    Bx(M("#c9b88f"), 0, 0.32f, 0, 0.5f, 0.64f, 0.4f); Bx(M("#b8a67a"), 0, 0.7f, 0, 0.25f, 0.12f, 0.2f);
                    break;
                case "shelf": case "rack":
                    {
                        var sm = k == "rack" ? M("#4f6f8a") : M("#c9c6bf");
                        Bx(sm, 0, 0.9f, 0, 2.4f, 1.8f, 0.08f);
                        for (int i = 0; i < 4; i++)
                        {
                            Bx(sm, 0, 0.1f + i * 0.55f, 0, 2.4f, 0.04f, 0.85f);
                            if (i < 3) for (int j = 0; j < 5; j++) if (Ch(0.75)) Bx(M(Fabrics[(i * 5 + j) % Fabrics.Length]), -0.95f + j * 0.48f, 0.3f + i * 0.55f, Rf(-0.2f, 0.2f), 0.35f, 0.32f, 0.3f);
                        }
                        Bx(sm, -1.18f, 0.9f, 0, 0.04f, 1.8f, 0.85f); Bx(sm, 1.18f, 0.9f, 0, 0.04f, 1.8f, 0.85f);
                        break;
                    }
                case "medical_bag":
                    Bx(white, 0, 0.15f, 0, 0.5f, 0.3f, 0.28f); Bx(M("#b22a2a"), 0, 0.16f, -0.145f, 0.2f, 0.06f, 0.01f); Bx(M("#b22a2a"), 0, 0.16f, -0.146f, 0.06f, 0.2f, 0.01f);
                    break;
                default: // bags
                    {
                        string col = k == "school_bag" ? "#3a6fb0" : k == "tactical_backpack" ? "#4b5240" : k == "hiking_backpack" ? "#c0582c" : k == "shoulder_strap" ? "#6a4a3a" : "#56606a";
                        float h = k == "hiking_backpack" ? 0.7f : k == "shoulder_strap" ? 0.3f : 0.5f;
                        Bx(M(col), 0, h / 2, 0, 0.45f, h, 0.3f); Bx(M("#2b2a29"), 0, h * 0.4f, -0.16f, 0.35f, h * 0.4f, 0.04f);
                        break;
                    }
            }
        }

        void Chair(Material m, float x, float z, float rotY)
        {
            var save = cur;
            cur = cur * Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, rotY, 0), Vector3.one);
            Bx(m, 0, 0.45f, 0, 0.44f, 0.05f, 0.44f); Bx(m, 0, 0.75f, 0.2f, 0.44f, 0.55f, 0.04f); Bx(m, 0, 0.22f, 0, 0.06f, 0.44f, 0.06f);
            cur = save;
        }

        /// <summary>Furniture + (if it is a storage container) a searchable Storage. Returns false if it doesn't fit.</summary>
        public bool Put(string k, int floor, Vector3 p, float rot, string flav = null, bool locked = false)
        {
            var f = Fp(k);
            bool sw = Mathf.Abs(Mathf.DeltaAngle(rot, 90)) < 1 || Mathf.Abs(Mathf.DeltaAngle(rot, 270)) < 1;
            float w = sw ? f.y : f.x, d = sw ? f.x : f.y;
            var r = new Rect(p.x - w / 2, p.z - d / 2, w, d);
            if (!Free(floor, r)) return false;
            Keep(floor, r);
            Furn(k, p, rot);
            if (IsContainer(k))
            {
                Vector3 front = Quaternion.Euler(0, rot, 0) * Vector3.back;
                C.Add(new CSpec { kind = k, flavor = flav ?? flavor, pos = p + front * (f.y / 2 + 0.35f) + Vector3.up * 0.6f, locked = locked });
            }
            switch (k)
            {
                case "bed": case "sbed": case "bunk": case "hospbed":
                    K.Add(new KSpec { kind = "bed", pos = p + Vector3.up * 0.5f });
                    break;
                case "stove": case "oven": case "micro": case "sink": case "basin":
                    {
                        Vector3 front = Quaternion.Euler(0, rot, 0) * Vector3.back;
                        K.Add(new KSpec { kind = k == "micro" ? "microwave" : k == "basin" ? "sink" : k, pos = p + front * (f.y / 2 + 0.3f) + Vector3.up * 0.6f });
                        break;
                    }
            }
            return true;
        }

        // ------------------------------------------------ rooms
        /// <summary>Tries to place a piece against wall 'side' (0 = -Z, 1 = +X, 2 = +Z, 3 = -X) of room rect at fraction t.</summary>
        public bool Against(string k, int floor, Rect room, int side, float t, string flav = null, bool locked = false)
        {
            var f = Fp(k);
            float y = floor * FH;
            float rot = side == 0 ? 180 : side == 1 ? 90 : side == 2 ? 0 : 270;
            Vector3 p;
            float m = 0.03f;
            switch (side)
            {
                case 0: p = new Vector3(Mathf.Lerp(room.xMin + f.x / 2, room.xMax - f.x / 2, t), y, room.yMin + f.y / 2 + m); break;
                case 1: p = new Vector3(room.xMax - f.y / 2 - m, y, Mathf.Lerp(room.yMin + f.x / 2, room.yMax - f.x / 2, t)); break;
                case 2: p = new Vector3(Mathf.Lerp(room.xMin + f.x / 2, room.xMax - f.x / 2, t), y, room.yMax - f.y / 2 - m); break;
                default: p = new Vector3(room.xMin + f.y / 2 + m, y, Mathf.Lerp(room.yMin + f.x / 2, room.yMax - f.x / 2, t)); break;
            }
            float len = side % 2 == 0 ? room.width : room.height;
            if (len < f.x + 0.05f) return false;
            return Put(k, floor, p, rot, flav, locked);
        }

        /// <summary>Tries several positions along the walls until the piece fits.</summary>
        public bool Fit(string k, int floor, Rect room, int prefSide, string flav = null, bool locked = false)
        {
            float[] ts = { 0.5f, 0.15f, 0.85f, 0.32f, 0.68f, 0f, 1f };
            for (int s = 0; s < 4; s++)
            {
                int side = (prefSide + s) % 4;
                foreach (var t in ts) if (Against(k, floor, room, side, t, flav, locked)) return true;
            }
            return false;
        }

        public bool Center(string k, int floor, Rect room, float fx, float fz, float rot = 0, string flav = null)
        {
            return Put(k, floor, new Vector3(Mathf.Lerp(room.xMin, room.xMax, fx), floor * FH, Mathf.Lerp(room.yMin, room.yMax, fz)), rot, flav);
        }

        string Bag() { return Pick("rucksack", "school_bag", "shoulder_strap", "hiking_backpack"); }

        /// <summary>Furnishes a room (inner rectangle, excluding walls) by purpose.</summary>
        public void Room(string type, int floor, float x0, float z0, float x1, float z1, int far = 2)
        {
            var r = Rect.MinMaxRect(x0, z0, x1, z1);
            float y = floor * FH;
            if (type != "corridor" && type != "stairhall") Spawns.Add(new Vector3(r.center.x, y + 0.1f, r.center.y));
            int side1 = (far + 1) % 4, near = (far + 2) % 4, side3 = (far + 3) % 4;
            switch (type)
            {
                case "living":
                    Fit("sofa", floor, r, far); Center("coffee", floor, r, 0.5f, far == 2 ? 0.62f : 0.38f, 0);
                    Fit("tv", floor, r, near); Fit("bookshelf", floor, r, side1); Fit("armchair", floor, r, side3); Fit("plant", floor, r, side1);
                    if (Ch(0.5)) Fit("dresser", floor, r, side3); if (Ch(0.4)) Fit("cardboard", floor, r, near);
                    break;
                case "kitchen":
                    Fit("fridge", floor, r, far); Fit("stove", floor, r, far); Fit("sink", floor, r, far); Fit("counter", floor, r, far);
                    Fit(Ch(0.6) ? "micro" : "counter", floor, r, far); if (Ch(0.5)) Fit("oven", floor, r, side1);
                    if (r.width > 3.2f && r.height > 3.2f) Center("dining", floor, r, 0.5f, 0.45f);
                    if (Ch(0.35)) Fit("cardboard", floor, r, side3);
                    break;
                case "bed":
                    Fit(Ch(0.7) ? "bed" : "sbed", floor, r, far); Fit("wardrobe", floor, r, side1); Fit("dresser", floor, r, side3);
                    if (Ch(0.35)) Fit(Bag(), floor, r, near); if (Ch(0.3)) Fit("cardboard", floor, r, side1);
                    break;
                case "bath":
                    Fit("toilet", floor, r, far); Fit("basin", floor, r, side1); if (r.height > 1.9f && r.width > 1.9f) Fit("tub", floor, r, side3);
                    if (Ch(0.3)) Fit("medical_bag", floor, r, near);
                    break;
                case "studio":
                    Fit("bed", floor, r, far); Fit("wardrobe", floor, r, side1); Fit("fridge", floor, r, side3); Fit("stove", floor, r, side3); Fit("sink", floor, r, side3);
                    Fit("sofa", floor, r, near); Fit("dresser", floor, r, side1); Center("table", floor, r, 0.5f, 0.5f, 90);
                    if (Ch(0.35)) Fit(Bag(), floor, r, near); if (Ch(0.4)) Fit("cardboard", floor, r, side1); if (Ch(0.3)) Fit("micro", floor, r, side3);
                    break;
                case "garage":
                    Fit("toolbox", floor, r, far); Fit("rack", floor, r, side1, "garage"); Fit("cardboard", floor, r, far); if (Ch(0.5)) Fit("sack", floor, r, side3); if (Ch(0.4)) Fit("crate", floor, r, far);
                    break;
                case "office":
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) Center("desk", floor, r, 0.2f + i * 0.3f, 0.3f + j * 0.4f, 0);
                    Fit("dresser", floor, r, far, "office"); Fit("cardboard", floor, r, side1); Fit("plant", floor, r, side3); if (Ch(0.4)) Fit("shoulder_strap", floor, r, near);
                    break;
                case "openoffice":
                    {
                        int nx = Mathf.Max(1, (int)(r.width / 2.6f)), nz = Mathf.Max(1, (int)(r.height / 2.6f));
                        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) if (Ch(0.85)) Center("desk", floor, r, (i + 0.5f) / nx, (j + 0.5f) / nz, 0);
                        Fit("dresser", floor, r, far, "office"); Fit("cardboard", floor, r, side1); Fit("plant", floor, r, side3); Fit("toolbox", floor, r, side1);
                        break;
                    }
                case "meeting":
                    Center("longtable", floor, r, 0.5f, 0.5f, r.width > r.height ? 90 : 0); Fit("plant", floor, r, far); Fit("bookshelf", floor, r, side1);
                    break;
                case "class":
                    {
                        Fit("board", floor, r, far); Against("tdesk", floor, r, far, 0.2f);
                        int nx = Mathf.Clamp((int)(r.width / 1.4f), 1, 5), nz = Mathf.Clamp((int)((r.height - 2.6f) / 1.5f), 1, 4);
                        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                            {
                                float fz = far == 2 ? 0.12f + j * (0.62f / Mathf.Max(1, nz)) : 0.88f - j * (0.62f / Mathf.Max(1, nz));
                                Center("sdesk", floor, r, (i + 0.5f) / nx, fz, far == 2 ? 180 : 0);
                            }
                        Fit("bookshelf", floor, r, side1); for (int i = 0; i < 2; i++) if (Ch(0.6)) Fit("school_bag", floor, r, near, "school");
                        if (Ch(0.4)) Fit("cardboard", floor, r, side3, "school");
                        break;
                    }
                case "ward":
                    {
                        int n = Mathf.Clamp((int)(r.width / 2.2f), 1, 4);
                        for (int i = 0; i < n; i++) Against("hospbed", floor, r, far, n == 1 ? 0.5f : i / (float)(n - 1));
                        Fit("medcab", floor, r, side1, "hospital"); Fit("medical_bag", floor, r, near, "hospital"); Fit("basin", floor, r, side3);
                        break;
                    }
                case "exam":
                    Fit("hospbed", floor, r, far); Fit("desk", floor, r, side1); Fit("medcab", floor, r, side3, "hospital"); Fit("basin", floor, r, near); if (Ch(0.5)) Fit("medical_bag", floor, r, side1, "hospital");
                    break;
                case "surgery":
                    Center("hospbed", floor, r, 0.5f, 0.5f, 90); Fit("medcab", floor, r, far, "hospital"); Fit("medcab", floor, r, side1, "hospital"); Fit("medical_bag", floor, r, side3, "hospital"); Fit("basin", floor, r, near);
                    break;
                case "pharmacy":
                    Fit("medcab", floor, r, far, "hospital"); Fit("medcab", floor, r, far, "hospital"); Fit("shelf", floor, r, side1, "hospital"); Fit("regcounter", floor, r, near); Fit("cardboard", floor, r, side3, "hospital");
                    break;
                case "lobby":
                    Fit("regcounter", floor, r, far); Fit("bench", floor, r, side1); Fit("bench", floor, r, side3); Fit("plant", floor, r, side1); Fit("plant", floor, r, side3);
                    if (r.width > 6) Center("bench", floor, r, 0.5f, 0.5f);
                    break;
                case "aptlobby":
                    Fit("mailbox", floor, r, side1); Fit("bench", floor, r, side3); Fit("plant", floor, r, far); if (Ch(0.5)) Fit("cardboard", floor, r, far);
                    break;
                case "cafeteria":
                    {
                        int nx = Mathf.Clamp((int)(r.width / 2.6f), 1, 4), nz = Mathf.Clamp((int)(r.height / 2.6f), 1, 3);
                        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) Center("dining", floor, r, (i + 0.5f) / nx, (j + 0.5f) / nz);
                        Fit("fridge", floor, r, far); Fit("counter", floor, r, far);
                        break;
                    }
                case "restkitchen":
                    Fit("stove", floor, r, far); Fit("stove", floor, r, far); Fit("oven", floor, r, far); Fit("sink", floor, r, far); Fit("counter", floor, r, far);
                    Fit("fridge", floor, r, side1, "restaurant"); Fit("fridge", floor, r, side1, "restaurant"); Fit("micro", floor, r, side3); Fit("sack", floor, r, near, "restaurant"); Fit("cardboard", floor, r, side3, "restaurant");
                    break;
                case "storage":
                    Fit("rack", floor, r, far); Fit("crate", floor, r, side1); Fit("cardboard", floor, r, side3); Fit("cardboard", floor, r, far); if (Ch(0.5)) Fit("sack", floor, r, near); if (Ch(0.5)) Fit("toolbox", floor, r, side1);
                    break;
                case "closet":
                    Fit("cardboard", floor, r, far); if (Ch(0.5)) Fit(Pick("toolbox", "sack", "crate"), floor, r, side1); if (Ch(0.4)) Fit(Bag(), floor, r, side3);
                    break;
                case "shop":
                    {
                        int rows = Mathf.Clamp((int)((r.width - 2) / 3.2f), 1, 4);
                        for (int i = 0; i < rows; i++) for (int j = 0; j < 2; j++) Center("shelf", floor, r, (i + 0.5f) / rows, 0.42f + j * 0.28f, 90);
                        Fit("fridge", floor, r, far); Fit("fridge", floor, r, far); Fit("fridge", floor, r, far);
                        Fit("regcounter", floor, r, near, null); Fit("cardboard", floor, r, side3);
                        break;
                    }
                case "dining":
                    {
                        int nx = Mathf.Clamp((int)(r.width / 3f), 1, 4), nz = Mathf.Clamp((int)(r.height / 3f), 1, 3);
                        Center("pool", floor, r, 0.75f, 0.45f, 90);
                        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) Center("rtable", floor, r, (i + 0.5f) / nx, (j + 0.5f) / nz);
                        Fit("plant", floor, r, side1);
                        break;
                    }
                case "vault":
                    Against("chest", floor, r, far, 0.2f, "bank", Ch(0.6)); Against("chest", floor, r, far, 0.8f, "bank", Ch(0.6)); Fit("dresser", floor, r, side1, "bank", Ch(0.5));
                    Fit("ammo_box", floor, r, side3, "bank"); Fit("chest", floor, r, side3, "bank", true);
                    break;
                case "bankhall":
                    Center("regcounter", floor, r, 0.3f, 0.75f); Center("regcounter", floor, r, 0.7f, 0.75f); Fit("bench", floor, r, side1); Fit("bench", floor, r, side3); Fit("plant", floor, r, near);
                    Fit("desk", floor, r, side1); Fit("dresser", floor, r, side3, "bank");
                    break;
                case "toilet":
                    Against("toilet", floor, r, far, 0.2f); Against("toilet", floor, r, far, 0.8f); Fit("basin", floor, r, side1); Fit("basin", floor, r, side3);
                    break;
                case "barracks":
                    {
                        int n = Mathf.Clamp((int)(r.width / 1.6f), 1, 8);
                        for (int i = 0; i < n; i++)
                        {
                            Against("bunk", floor, r, 0, (i + 0.5f) / n); Against("bunk", floor, r, 2, (i + 0.5f) / n);
                        }
                        for (int i = 0; i < n; i += 2) { Center("chest", floor, r, (i + 0.5f) / n, 0.32f, 0, "barracks"); Center("chest", floor, r, (i + 0.5f) / n, 0.68f, 180, "barracks"); }
                        if (Ch(0.6)) Fit("tactical_backpack", floor, r, 1, "barracks"); Fit("locker", floor, r, 3, "barracks"); Fit("locker", floor, r, 1, "barracks");
                        break;
                    }
                case "armory":
                    Fit("wrack", floor, r, far, "armory"); Fit("wrack", floor, r, side1, "armory");
                    Fit("ammo_box", floor, r, far, "ammo", Ch(0.3)); Fit("ammo_box", floor, r, side3, "ammo"); Fit("ammo_box", floor, r, side1, "ammo");
                    Fit("crate", floor, r, side3, "armory", Ch(0.3)); Fit("chest", floor, r, near, "armory", Ch(0.5)); Fit("tactical_backpack", floor, r, near, "armory");
                    break;
                case "depot":
                    for (int i = 0; i < 4; i++) Fit("ammo_box", floor, r, i % 4, "ammo"); Fit("crate", floor, r, far, "ammo"); Fit("crate", floor, r, side1, "armory");
                    break;
                case "library":
                    {
                        int rows = Mathf.Clamp((int)(r.width / 2.4f), 1, 5);
                        for (int i = 0; i < rows; i++) Against("bookshelf", floor, r, far, (i + 0.5f) / rows);
                        for (int i = 0; i < rows; i++) Against("bookshelf", floor, r, side1, (i + 0.5f) / rows);
                        Center("table", floor, r, 0.35f, 0.4f); Center("table", floor, r, 0.65f, 0.4f); Fit("regcounter", floor, r, near); Fit("cardboard", floor, r, side3, "library");
                        break;
                    }
                case "workshop":
                    Center("machine", floor, r, 0.3f, 0.5f); Center("machine", floor, r, 0.7f, 0.5f); Fit("rack", floor, r, far, "factory"); Fit("toolbox", floor, r, side1, "factory");
                    Fit("toolbox", floor, r, side3, "factory"); Fit("crate", floor, r, near, "factory"); Fit("cardboard", floor, r, side1, "factory");
                    break;
                case "warehouse":
                    {
                        int rows = Mathf.Clamp((int)(r.width / 4f), 1, 5);
                        for (int i = 0; i < rows; i++) for (int j = 0; j < 2; j++) Center("rack", floor, r, (i + 0.5f) / rows, 0.35f + j * 0.3f, 90);
                        Fit("crate", floor, r, far); Fit("crate", floor, r, side1); Fit("sack", floor, r, side3); Fit("cardboard", floor, r, far); Fit("forklift", floor, r, near);
                        break;
                    }
                case "cabin":
                    Fit("sbed", floor, r, far); Fit("stove", floor, r, side1); Fit("chest", floor, r, side3); Center("table", floor, r, 0.5f, 0.45f);
                    Fit("bookshelf", floor, r, near); if (Ch(0.5)) Fit("wardrobe", floor, r, side1); if (Ch(0.4)) Fit("hiking_backpack", floor, r, near, "cabin");
                    break;
                case "shack":
                    Fit("crate", floor, r, far); Fit("sack", floor, r, side1); if (Ch(0.5)) Fit("toolbox", floor, r, side3);
                    break;
                case "barn":
                    for (int i = 0; i < 5; i++) Fit("hay", floor, r, i % 4); Fit("sack", floor, r, far, "farm"); Fit("sack", floor, r, side1, "farm"); Fit("toolbox", floor, r, side3, "farm"); Fit("crate", floor, r, far, "farm");
                    break;
                case "corridor": case "stairhall":
                    if (Ch(0.25)) Fit("plant", floor, r, far);
                    break;
            }
        }

        // ------------------------------------------------ signs & build
        public void Sign(string text, Vector3 p, float rotY, float size, Color c, Material board, float boardW, float boardH)
        {
            if (board != null) S.Box(board, p + Quaternion.Euler(0, rotY, 0) * new Vector3(0, 0, 0.07f), new Vector3(boardW, boardH, 0.1f), rotY);
            post.Add(go => Props.Label(go.transform, text, p, size, c).transform.localRotation = Quaternion.Euler(0, rotY, 0));
        }
    }
}
