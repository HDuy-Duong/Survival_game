using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Blueprints of the enterable buildings. House_1..4, Apartment_1..4, Hospital_1, Restaurant_1 and School_1 follow the
    /// reference renders the designer supplied (adapted to low-poly); Bank, Convenience store, Gas station, Office building
    /// and Carpark follow the note's Building list; plus cabins, barns, warehouses and Fort Ord's military buildings.
    /// </summary>
    public static class Arch
    {
        static Material M(string h) { return Mat.Get(h); }

        /// <summary>Footprint (w, d) incl. yard, used by the town planner before placing.</summary>
        public static Vector2 Lot(string type)
        {
            if (AssetLib.IsLandmark(type)) return AssetLib.LandmarkLot(type);
            return LotRaw(type) * BB.HS;
        }

        static Vector2 LotRaw(string type)
        {
            switch (type)
            {
                case "house1": return new Vector2(14, 13);
                case "house2": return new Vector2(15, 15);
                case "house3": return new Vector2(12, 10);
                case "house4": return new Vector2(14, 15);
                case "apt1": return new Vector2(13, 13);
                case "apt2": return new Vector2(15, 14);
                case "apt3": return new Vector2(17, 14);
                case "apt4": case "hotel": return new Vector2(18, 15);
                case "hospital": return new Vector2(38, 30);
                case "school": return new Vector2(42, 19);
                case "restaurant": return new Vector2(14, 15);
                case "bank": return new Vector2(18, 15);
                case "store": return new Vector2(15, 12);
                case "gas": return new Vector2(16, 23);
                case "office": return new Vector2(20, 16);
                case "carpark": return new Vector2(28, 36);
                case "warehouse": return new Vector2(22, 16);
                case "factory": return new Vector2(28, 20);
                case "library": return new Vector2(18, 14);
                default: return new Vector2(12, 12);
            }
        }

        public static GameObject Place(string type, float x, float z, int rot, Transform root, System.Random R)
        {
            if (AssetLib.IsLandmark(type))
            {
                var lm = AssetLib.PlaceLandmark(type, x, z, rot, root);
                if (lm != null) return lm;
                type = AssetLib.LandmarkFallback(type);
            }
            var b = new BB(R, new Vector3(x, 0, z), rot);
            switch (type)
            {
                case "house1": House1(b, false); break;
                case "farmhouse": House1(b, true); break;
                case "house2": House2(b); break;
                case "house3": House3(b); break;
                case "house4": House4(b); break;
                case "apt1": Apartment(b, 1, null); break;
                case "apt2": Apartment(b, 2, null); break;
                case "apt3": Apartment(b, 3, null); break;
                case "apt4": Apartment(b, 4, null); break;
                case "hotel": Apartment(b, 4, "HOTEL"); break;
                case "hospital": Hospital(b); break;
                case "school": School(b); break;
                case "restaurant": Restaurant(b); break;
                case "bank": Bank(b); break;
                case "store": Store(b); break;
                case "gas": Gas(b); break;
                case "office": Office(b); break;
                case "carpark": Carpark(b); break;
                case "warehouse": Simple(b, 20, 14, 6f, "#7e6b5c", "gable", "warehouse", true, "CANNERY", "port"); break;
                case "factory": Simple(b, 26, 18, 7f, "#6f7377", "gable", "workshop", true, "FACTORY", "factory"); break;
                case "library": Simple(b, 16, 12, 4.2f, "#8b6f5c", "flat", "library", false, "LIBRARY", "library"); break;
                case "barn": Simple(b, 14, 10, 5f, "#7a3328", "gable", "barn", true, null, "farm"); break;
                case "cabin": Simple(b, 7, 6, 2.8f, "#6a5242", "gable", "cabin", false, null, "cabin"); break;
                case "shack": Simple(b, 4.6f, 4.2f, 2.5f, "#5a4a3c", "gable", "shack", false, null, "cabin"); break;
                case "keeper": Simple(b, 8, 7, 2.9f, "#d9d6cd", "gable", "cabin", false, null, "lighthouse"); break;
                case "barracks": Simple(b, 20, 8, 3.2f, "#6b6d55", "gable", "barracks", false, "BARRACKS", "barracks"); break;
                case "armory": Simple(b, 12, 10, 3.6f, "#5d6250", "flat", "armory", false, "ARMORY", "armory"); break;
                case "depot": Simple(b, 10, 8, 3.4f, "#5d6250", "flat", "depot", true, "AMMO", "ammo"); break;
                case "canteen": Simple(b, 14, 10, 3.6f, "#6b6d55", "flat", "cafeteria", false, "CANTEEN", "canteen"); break;
                default: House1(b, false); break;
            }
            var go = b.S.Make(type, root);
            go.transform.position = new Vector3(x, b.baseY, z);
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            go.transform.localScale = new Vector3(BB.HS, BB.VS, BB.HS);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            foreach (var a in b.post) a(go);
            var bld = go.AddComponent<Bld>();
            bld.Init(b, type);
            // footprint (with yard) for vegetation / spawning / map
            float fw = b.W + b.yardSide * 2, fz0 = -b.D / 2 - b.yardFront, fz1 = b.D / 2 + b.yardBack;
            var c0 = b.ToWorld(-fw / 2, fz0); var c1 = b.ToWorld(fw / 2, fz1);
            Props.Footprints.Add(Rect.MinMaxRect(Mathf.Min(c0.x, c1.x) - 0.5f, Mathf.Min(c0.z, c1.z) - 0.5f, Mathf.Max(c0.x, c1.x) + 0.5f, Mathf.Max(c0.z, c1.z) + 0.5f));
            Props.Statics.Add(go);
            return go;
        }

        static Band[] One(Material m) { return new[] { new Band(-50, 500, m) }; }

        static void Downpipes(BB b, float x0, float x1, float z0, float z1, float h)
        {
            var m = M("#3a3b3c");
            b.S.Box(m, new Vector3(x0 - 0.08f, h / 2, z0 - 0.08f), new Vector3(0.1f, h, 0.1f));
            b.S.Box(m, new Vector3(x1 + 0.08f, h / 2, z1 + 0.08f), new Vector3(0.1f, h, 0.1f));
        }

        // =============================================================== HOUSE 1 (brick + stucco bungalow, porch)
        static void House1(BB b, bool farm)
        {
            b.FH = 3.0f; b.Size(13, 9.5f);
            float H = b.FH, T = b.T;
            var brick = farm ? M("#b3a993") : M(b.Pick("#b8823f", "#a8743a", "#c08a48"));
            var stucco = M(b.Pick("#dcd6ca", "#e2dccf", "#d4cfc4"));
            b.facade = new[] { new Band(-5, 1.3f, brick), new Band(1.3f, 99, stucco) };
            b.roofM = M(farm ? "#5a4a40" : b.Pick("#4a3a34", "#3d3633", "#5a4436")); b.trim = M("#5b3d2c");
            b.inWall = M(b.Pick("#e6dfd2", "#dfe3e0", "#e8dcc8")); b.frame = M("#f0efea");
            b.flavor = farm ? "farm" : "house";
            float x0 = -6.5f, x1 = 6.5f, z0 = -4.75f, z1 = 4.75f;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            var front = new List<Hole> { BB.Door(-2.4f, 1.1f, 0), BB.Win(-5f, 1.2f, 0), BB.Win(0.4f, 1.3f, 0), BB.Win(2.8f, 1.2f, 0), BB.Win(5f, 1.2f, 0) };
            var right = new List<Hole> { BB.Door(-2.4f, 0.95f, 0), BB.Win(2.6f, 1.2f, 0) };
            var back = new List<Hole> { BB.Win(-4.4f, 1.2f, 0), BB.Win(-0.3f, 0.7f, 0, 1.4f, 0.7f), BB.Win(3.6f, 1.2f, 0) };
            var left = new List<Hole> { BB.Win(-2.2f, 1.2f, 0), BB.Win(2.6f, 1.2f, 0) };
            b.Box4(x0, x1, z0, z1, 0, H, front, right, back, left);
            b.Stoop(new Vector3(-2.4f, 0, z0), Vector3.back, 1.1f);
            b.Stoop(new Vector3(x1, 0, -2.4f), Vector3.right, 0.95f);
            float xi0 = x0 + T, xi1 = x1 - T, zi0 = z0 + T, zi1 = z1 - T;
            b.Part(true, 0.3f, xi0, xi1, 0, -3.9f, -0.3f, 3.6f);
            b.Part(false, -1.6f, 0.36f, zi1, 0);
            b.Part(false, 1.0f, 0.36f, zi1, 0);
            b.Part(false, 1.6f, zi0, 0.24f, 0, -2.0f);
            b.Room("living", 0, xi0, zi0, 1.54f, 0.24f, 2);
            b.Room("kitchen", 0, 1.66f, zi0, xi1, 0.24f, 2);
            b.Room("bed", 0, xi0, 0.36f, -1.66f, zi1, 2);
            b.Room("bath", 0, -1.54f, 0.36f, 0.94f, zi1, 2);
            b.Room("bed", 0, 1.06f, 0.36f, xi1, zi1, 2);
            b.Slab(1, x0, x1, z0, z1, b.ceilM);
            b.Gable(H, x0, x1, z0, z1, 2.4f, 0.55f);
            b.S.Box(M("#6e5a4c"), new Vector3(-3.2f, H + 1.9f, 1.4f), new Vector3(0.7f, 2.4f, 0.7f));
            // covered porch on the front-right (as in the reference)
            float pd = b.GroundDrop(4.35f, -5.9f);
            b.S.Box(M("#7a5a40"), new Vector3(4.35f, -0.08f, -5.85f), new Vector3(4.3f, 0.16f, 2.1f));
            b.S.Box(b.plinth, new Vector3(4.35f, -(pd + 0.6f) / 2 - 0.16f, -5.85f), new Vector3(4.1f, pd + 0.6f, 1.9f));
            for (int i = 0; i < 2; i++) b.S.Box(stucco, new Vector3(i == 0 ? 2.45f : 6.25f, H / 2, -6.7f), new Vector3(0.28f, H, 0.28f));
            b.S.Box(b.roofM, new Vector3(4.35f, H + 0.08f, -5.95f), new Vector3(4.8f, 0.16f, 2.5f));
            b.S.Box(b.rail, new Vector3(6.4f, 0.9f, -5.8f), new Vector3(0.05f, 0.05f, 1.9f));
            b.S.Box(b.rail, new Vector3(4.35f, 0.9f, -6.8f), new Vector3(3.6f, 0.05f, 0.05f));
            for (int i = 0; i < 7; i++) b.S.Box(b.rail, new Vector3(2.7f + i * 0.55f, 0.45f, -6.8f), new Vector3(0.04f, 0.9f, 0.04f));
            b.Put("armchair", 0, new Vector3(5.4f, 0, -5.4f), 200);
            b.Keep(0, Rect.MinMaxRect(2.2f, -7f, 6.5f, -4.75f));
            Downpipes(b, x0, x1, z0, z1, H);
            b.yardFront = 2.5f; b.yardSide = 0.5f;
        }

        // =============================================================== HOUSE 2 (two-storey modern, garage, balcony, pergola)
        static void House2(BB b)
        {
            b.FH = 3.0f; b.Size(14, 10);
            float H = b.FH;
            var white = M("#ebe9e3"); var wood = M(b.Pick("#c89a62", "#b98a55", "#a9805a")); var stone = M("#a89a80");
            b.facade = new[] { new Band(-5, 0.45f, stone), new Band(0.45f, H, white), new Band(H, 99, wood) };
            b.roofM = M("#2f3133"); b.trim = M("#3a3c3e"); b.frame = M("#c9a06a"); b.inWall = M("#eeece6"); b.floorM = M("#b59672");
            float L = b.FlightLen;
            float sx0 = -0.6f, sz0 = 5 - b.T - 2.5f;
            b.Stairs(sx0, sz0, 0, 1);
            b.Slab(0, -6.9f, 6.9f, -4.9f, 4.9f);
            b.Slab(1, -2.5f, 7f, -5f, 5f);
            b.Slab(1, -7f, -2.5f, -5f, 5f, b.ceilM);
            b.Slab(2, -2.5f, 7f, -5f, 5f, b.ceilM);
            b.Box4(-7, 7, -5, 5, 0, H,
                new List<Hole> { BB.Door(-4.75f, 3.0f, 0, 2.4f), BB.Door(0.3f, 1.6f, 0, 2.4f), BB.Win(3.6f, 2.6f, 0, 0.3f, 2.3f), BB.Win(6.0f, 0.9f, 0) },
                new List<Hole> { BB.Win(-2f, 1.6f, 0), BB.Win(1.5f, 1.6f, 0) },
                new List<Hole> { BB.Door(1.2f, 2.0f, 0, 2.4f), BB.Win(4.8f, 1.4f, 0), BB.Win(-4.75f, 1.0f, 0, 1.4f, 0.6f) },
                new List<Hole> { BB.Win(0, 1.0f, 0, 1.5f, 0.6f) });
            b.Box4(-2.5f, 7, -5, 5, H, 2 * H,
                new List<Hole> { BB.Win(-0.4f, 1.4f, H), BB.Win(2.3f, 1.4f, H), BB.Door(5.4f, 1.0f, H) },
                new List<Hole> { BB.Win(-2.5f, 1.0f, H), BB.Win(2f, 1.0f, H) },
                new List<Hole> { BB.Win(-0.5f, 1.2f, H), BB.Win(5.8f, 0.8f, H, 1.4f, 0.7f) },
                new List<Hole> { BB.Win(-2f, 1.0f, H), BB.Win(2f, 1.0f, H) });
            b.Stoop(new Vector3(0.3f, 0, -5), Vector3.back, 1.6f);
            b.Stoop(new Vector3(-4.75f, 0, -5), Vector3.back, 3.0f);
            b.Stoop(new Vector3(1.2f, 0, 5), Vector3.forward, 2.0f);
            // ground floor
            b.Part(false, -2.5f, -4.75f, 4.75f, 0, 3.4f);
            b.Part(false, 5.0f, 2.2f, 4.75f, 0, 3.4f);
            b.Part(true, 2.2f, 5.06f, 6.75f, 0);
            b.Room("garage", 0, -6.75f, -4.75f, -2.56f, 4.75f, 3);
            b.Room("living", 0, -2.44f, -4.75f, 2.6f, 2.0f, 3);
            b.Room("kitchen", 0, 2.6f, -4.75f, 6.75f, 2.0f, 1);
            b.Room("bath", 0, 5.06f, 2.26f, 6.75f, 4.75f, 1);
            // upper floor
            b.Part(true, 1.1f, -2.25f, 6.75f, 1, -1.4f, 4.3f);
            b.Part(false, 2.0f, -4.75f, 1.04f, 1);
            b.Part(false, 5.0f, 1.16f, 4.75f, 1, 3.4f);
            b.Room("bed", 1, -2.25f, -4.75f, 1.94f, 1.04f, 3);
            b.Room("bed", 1, 2.06f, -4.75f, 6.75f, 1.04f, 1);
            b.Room("bath", 1, 5.06f, 1.16f, 6.75f, 4.75f, 1);
            // roofs
            b.HipRoof(H, -7, -2.5f, -5, 5, 1.0f, 0.5f);
            b.HipRoof(2 * H, -2.5f, 7, -5, 5, 1.6f, 0.8f);
            b.S.Box(M("#8a7f72"), new Vector3(-1.2f, 2 * H + 1.4f, 2.2f), new Vector3(0.7f, 2.2f, 0.7f));
            // balcony with metal railing (reachable from the bedroom door)
            b.S.Box(M("#cfcac0"), new Vector3(5.4f, H - 0.1f, -5.85f), new Vector3(3.0f, 0.2f, 1.7f));
            b.S.Box(b.rail, new Vector3(5.4f, H + 0.95f, -6.68f), new Vector3(3.0f, 0.06f, 0.06f));
            b.S.Box(b.rail, new Vector3(3.92f, H + 0.95f, -5.85f), new Vector3(0.06f, 0.06f, 1.7f));
            b.S.Box(b.rail, new Vector3(6.88f, H + 0.95f, -5.85f), new Vector3(0.06f, 0.06f, 1.7f));
            for (int i = 0; i < 8; i++) b.S.Box(b.rail, new Vector3(4.0f + i * 0.4f, H + 0.48f, -6.68f), new Vector3(0.03f, 0.95f, 0.03f));
            b.S.Box(b.rail, new Vector3(3.92f, H + 0.48f, -5.85f), new Vector3(0.04f, 0.95f, 1.6f));
            b.S.Box(b.rail, new Vector3(6.88f, H + 0.48f, -5.85f), new Vector3(0.04f, 0.95f, 1.6f));
            // pergola + terrace at the back
            var pw = M("#a5784a");
            b.S.Box(M("#b9b2a2"), new Vector3(0.5f, -0.06f, 6.6f), new Vector3(5.6f, 0.12f, 3.2f));
            b.S.Box(b.plinth, new Vector3(0.5f, -(b.GroundDrop(0.5f, 6.6f) + 0.6f) / 2 - 0.12f, 6.6f), new Vector3(5.4f, b.GroundDrop(0.5f, 6.6f) + 0.6f, 3.0f));
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) b.S.Box(pw, new Vector3(-2f + i * 5f, 1.25f, 5.6f + j * 2.4f), new Vector3(0.2f, 2.5f, 0.2f));
            for (int i = 0; i < 6; i++) b.S.Box(pw, new Vector3(0.5f, 2.55f, 5.2f + i * 0.6f), new Vector3(5.6f, 0.12f, 0.1f));
            b.S.Box(pw, new Vector3(-2f, 2.65f, 6.8f), new Vector3(0.14f, 0.14f, 3.6f)); b.S.Box(pw, new Vector3(3f, 2.65f, 6.8f), new Vector3(0.14f, 0.14f, 3.6f));
            Downpipes(b, -7, 7, -5, 5, H);
            b.yardFront = 2.5f; b.yardBack = 3.5f;
            b.flavor = "house";
        }

        // =============================================================== HOUSE 3 (cottage: red gable roof, recessed porch)
        static void House3(BB b)
        {
            b.FH = 3.0f; b.Size(11, 9);
            float H = b.FH, T = b.T;
            var white = M(b.Pick("#ece8de", "#efe6d6", "#e3e6e2"));
            b.facade = One(white); b.roofM = M(b.Pick("#8b3f2a", "#9a4a2e", "#7d3a28")); b.trim = M("#6e6a64"); b.inWall = M("#f1ece2");
            var shutter = M(b.Pick("#5b7a8f", "#6b8a6a", "#7a5a4a"));
            b.Slab(0, 0.1f, 5.4f, -4.4f, 4.4f); b.Slab(0, -5.4f, 0.1f, -1.4f, 4.4f);
            b.S.Box(M("#9a7a55"), new Vector3(-2.75f, -0.06f, -3.0f), new Vector3(5.5f, 0.12f, 3.0f));
            b.Wall(true, -4.5f + T / 2, 0, 5.5f, 0, H, -1, new List<Hole> { BB.Win(2.7f, 1.4f, 0) });
            b.Wall(true, -1.5f + T / 2, -5.5f, 0.25f, 0, H, -1, new List<Hole> { BB.Door(-3.3f, 1.0f, 0), BB.Win(-1.2f, 1.0f, 0) });
            b.Wall(false, 0.125f, -4.25f, -1.5f, 0, H, -1, new List<Hole> { BB.Win(-2.9f, 0.9f, 0) });
            b.Wall(false, -5.5f + T / 2, -1.25f, 4.25f, 0, H, -1, new List<Hole> { BB.Win(1.5f, 1.2f, 0) });
            b.Wall(false, 5.5f - T / 2, -4.25f, 4.25f, 0, H, 1, new List<Hole> { BB.Win(-2.5f, 1.1f, 0), BB.Win(2.0f, 1.1f, 0) });
            b.Wall(true, 4.5f - T / 2, -5.5f, 5.5f, 0, H, 1, new List<Hole> { BB.Win(-3f, 1.1f, 0), BB.Win(0.5f, 0.7f, 0, 1.4f, 0.7f), BB.Win(3.5f, 1.1f, 0) });
            b.Keep(0, new Vector2(-3.3f, -0.6f), 1.1f);
            // porch post & wooden railing
            b.S.Box(white, new Vector3(-5.3f, H / 2, -4.3f), new Vector3(0.18f, H, 0.18f));
            var rw = M("#b07a48");
            b.S.Box(rw, new Vector3(-4.6f, 0.9f, -4.4f), new Vector3(1.5f, 0.06f, 0.06f)); b.S.Box(rw, new Vector3(-1.3f, 0.9f, -4.4f), new Vector3(2.4f, 0.06f, 0.06f));
            b.S.Box(rw, new Vector3(-5.4f, 0.9f, -2.95f), new Vector3(0.06f, 0.06f, 2.9f));
            for (int i = 0; i < 4; i++) b.S.Box(rw, new Vector3(-5.3f + i * 0.4f, 0.45f, -4.4f), new Vector3(0.04f, 0.9f, 0.04f));
            for (int i = 0; i < 6; i++) b.S.Box(rw, new Vector3(-2.4f + i * 0.4f, 0.45f, -4.4f), new Vector3(0.04f, 0.9f, 0.04f));
            for (int i = 0; i < 7; i++) b.S.Box(rw, new Vector3(-5.4f, 0.45f, -4.2f + i * 0.4f), new Vector3(0.04f, 0.9f, 0.04f));
            b.Stoop(new Vector3(-3.25f, 0, -4.5f), Vector3.back, 1.1f);
            b.Put("chair", 0, new Vector3(-1.0f, 0, -2.4f), 160);
            b.Put("plant", 0, new Vector3(-4.8f, 0, -2.0f), 0);
            for (int s = -1; s <= 1; s += 2) b.S.Box(shutter, new Vector3(2.7f + s * 0.95f, 1.6f, -4.62f), new Vector3(0.36f, 1.4f, 0.04f));
            // interior
            b.Part(true, 1.4f, -5.25f, 5.25f, 0, -2.6f, 2.9f);
            b.Part(false, 0.125f, -1.25f, 1.34f, 0, 0.0f);
            b.Part(false, 1.1f, 1.46f, 4.25f, 0);
            b.Room("living", 0, -5.25f, -1.25f, 0.07f, 1.34f, 3);
            b.Room("kitchen", 0, 0.19f, -4.25f, 5.25f, 1.34f, 1);
            b.Room("bed", 0, -5.25f, 1.46f, 1.04f, 4.25f, 2);
            b.Room("bath", 0, 1.16f, 1.46f, 5.25f, 4.25f, 2);
            b.Slab(1, -5.5f, 5.5f, -4.5f, 4.5f, b.ceilM);
            b.Gable(H, -5.5f, 5.5f, -4.5f, 4.5f, 2.6f, 0.45f);
            b.S.Box(M("#8a4a36"), new Vector3(3.6f, H + 2.2f, 0.9f), new Vector3(0.7f, 2.6f, 0.7f));
            b.S.Box(M("#5a5a5a"), new Vector3(3.6f, H + 3.6f, 0.9f), new Vector3(0.3f, 0.3f, 0.3f));
            Downpipes(b, -5.5f, 5.5f, -4.5f, 4.5f, H);
            b.yardFront = 1.5f; b.flavor = "house";
        }

        // =============================================================== HOUSE 4 (white house, black hip roof, dormers, garden fence)
        static void House4(BB b)
        {
            b.FH = 3.0f; b.Size(13, 8.5f);
            float H = b.FH;
            var white = M("#f2f2ee"); var pillar = M("#6f7376");
            b.facade = One(white); b.roofM = M("#1e1f22"); b.trim = M("#2a2b2d"); b.frame = M("#f7f7f4"); b.inWall = M("#ece9e2");
            b.Slab(0, -6.4f, 6.4f, -4.15f, 4.15f);
            b.Box4(-6.5f, 6.5f, -4.25f, 4.25f, 0, H,
                new List<Hole> { BB.Door(-5.0f, 2.4f, 0, 2.3f), BB.Win(-1.9f, 1.2f, 0), BB.Door(0.6f, 1.0f, 0), BB.Win(3.4f, 1.4f, 0) },
                new List<Hole> { BB.Win(-1.5f, 1.2f, 0), BB.Win(1.8f, 1.2f, 0) },
                new List<Hole> { BB.Win(-4.9f, 0.9f, 0, 1.3f, 0.7f), BB.Win(-0.8f, 1.2f, 0), BB.Win(2.4f, 0.7f, 0, 1.5f, 0.6f), BB.Win(4.8f, 1.2f, 0) },
                new List<Hole> { BB.Win(1.5f, 0.8f, 0, 1.4f, 0.6f) });
            b.Stoop(new Vector3(0.6f, 0, -4.25f), Vector3.back, 1.0f);
            b.Stoop(new Vector3(-5.0f, 0, -4.25f), Vector3.back, 2.4f);
            foreach (var p in new[] { new Vector2(-6.55f, -4.3f), new Vector2(6.55f, -4.3f), new Vector2(-6.55f, 4.3f), new Vector2(6.55f, 4.3f), new Vector2(-3.5f, -4.35f) })
                b.S.Box(pillar, new Vector3(p.x, H / 2, p.y), new Vector3(0.42f, H, 0.42f));
            b.S.Box(white, new Vector3(0.6f, H - 0.35f, -5.1f), new Vector3(2.6f, 0.15f, 1.7f));
            for (int s = -1; s <= 1; s += 2) b.S.Box(pillar, new Vector3(0.6f + s * 1.15f, (H - 0.4f) / 2, -5.8f), new Vector3(0.3f, H - 0.4f, 0.3f));
            b.Part(false, -3.5f, -4.0f, 4.0f, 0, 2.0f);
            b.Part(true, 0.6f, -3.44f, 6.25f, 0, -1.5f, 3.8f);
            b.Part(false, 1.9f, -4.0f, 0.54f, 0, -1.6f);
            b.Part(false, 2.9f, 0.66f, 4.0f, 0);
            b.Room("garage", 0, -6.25f, -4.0f, -3.56f, 4.0f, 3);
            b.Room("living", 0, -3.44f, -4.0f, 1.84f, 0.54f, 2);
            b.Room("kitchen", 0, 1.96f, -4.0f, 6.25f, 0.54f, 1);
            b.Room("bed", 0, -3.44f, 0.66f, 2.84f, 4.0f, 2);
            b.Room("bath", 0, 2.96f, 0.66f, 6.25f, 4.0f, 2);
            b.Slab(1, -6.5f, 6.5f, -4.25f, 4.25f, b.ceilM);
            b.HipRoof(H, -6.5f, 6.5f, -4.25f, 4.25f, 2.4f, 0.5f);
            foreach (var dx in new[] { -2.0f, 2.6f })
            {
                b.S.Box(white, new Vector3(dx, H + 0.95f, -2.2f), new Vector3(1.5f, 1.2f, 1.3f));
                b.S.Box(b.glass, new Vector3(dx, H + 0.95f, -2.87f), new Vector3(0.9f, 0.7f, 0.04f));
                b.S.Box(b.frame, new Vector3(dx, H + 0.95f, -2.89f), new Vector3(0.06f, 0.7f, 0.03f));
                b.S.Prism(b.roofM, new Vector3(dx, H + 1.55f, -2.2f), 1.5f, 1.9f, 0.55f, 90);
            }
            b.S.Cyl(M("#d8d8d4"), new Vector3(3.8f, H + 1.6f, 1.5f), 0.4f, 0.1f, 0.25f, 8);
            // front garden: white posts with lattice panels (as in the reference)
            float fz = -4.25f - 5.5f;
            var latt = M("#2b3a2b");
            System.Action<float, float, float, float> Fence = (ax, az, bx2, bz2) =>
            {
                Vector2 a = new Vector2(ax, az), c = new Vector2(bx2, bz2);
                float len = (c - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / 2.2f));
                for (int i = 0; i <= n; i++)
                {
                    var q = Vector2.Lerp(a, c, i / (float)n); float gy = -b.GroundDrop(q.x, q.y);
                    b.S.Box(white, new Vector3(q.x, gy + 0.4f, q.y), new Vector3(0.36f, 1.0f, 0.36f));
                    if (i < n)
                    {
                        var q2 = Vector2.Lerp(a, c, (i + 1) / (float)n); var m = (q + q2) / 2; float my = -b.GroundDrop(m.x, m.y);
                        bool alongX = Mathf.Abs(c.x - a.x) > Mathf.Abs(c.y - a.y);
                        float sl = (q2 - q).magnitude;
                        b.S.Box(latt, new Vector3(m.x, my + 0.45f, m.y), alongX ? new Vector3(sl, 0.6f, 0.06f) : new Vector3(0.06f, 0.6f, sl));
                        b.S.Box(white, new Vector3(m.x, my + 0.82f, m.y), alongX ? new Vector3(sl, 0.12f, 0.2f) : new Vector3(0.2f, 0.12f, sl));
                    }
                }
            };
            Fence(-6.5f, fz, -0.3f, fz); Fence(1.5f, fz, 6.5f, fz); Fence(-6.5f, fz, -6.5f, -4.4f); Fence(6.5f, fz, 6.5f, -4.4f);
            float dd = b.GroundDrop(-5f, -7f);
            b.S.Box(M("#b9b6ae"), new Vector3(-5f, -dd + 0.02f - 0.1f, -7.0f), new Vector3(2.8f, 0.2f, 5.4f));
            b.yardFront = 5.8f; b.flavor = "house";
        }

        // =============================================================== APARTMENTS 1-4 (+ hotel)
        static void Apartment(BB b, int kind, string sign)
        {
            int floors; float W, D;
            switch (kind) { case 1: floors = 6; W = 11.5f; D = 11; break; case 2: floors = 5; W = 13; D = 11; break; case 3: floors = 6; W = 15; D = 12; break; default: floors = 9; W = 16; D = 13; break; }
            b.FH = 3.2f; b.T = 0.3f; b.Size(W, D);
            float T = b.T, L = b.FlightLen, top = floors * b.FH;
            Material wall, ground; var white = M("#e9ecea");
            switch (kind)
            {
                case 1: wall = M("#b98a6e"); ground = white; break;
                case 2: wall = M("#d9894e"); ground = M("#efe3c4"); break;
                case 3: wall = M("#e3d27a"); ground = M("#e3d27a"); break;
                default: wall = M(b.Pick("#9b5a3c", "#8a4f36", "#a0663f")); ground = wall; break;
            }
            b.facade = new[] { new Band(-5, b.FH, ground), new Band(b.FH, 500, wall) };
            b.inWall = M(b.Pick("#e8e3d8", "#dfe2dc", "#ece2d0")); b.floorM = M(b.Pick("#9a7a58", "#8a8a84", "#a58a66"));
            b.frame = kind == 2 ? M("#5a3a2a") : M("#f0f0ec");
            float x0 = -W / 2, x1 = W / 2, z0 = -D / 2, z1 = D / 2;
            float cx0 = -L / 2, cz0 = z1 - T - 2.5f, hz0 = cz0 - 1.6f;
            float closetX = L / 2 + 1.4f;
            b.Stairs(cx0, cz0, 0, floors - 1);
            for (int f = 0; f < floors; f++) b.Slab(f, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Slab(floors, x0, x1, z0, z1, M("#8f8c86"));
            for (int f = 0; f < floors; f++)
            {
                float y = f * b.FH;
                List<Hole> front;
                if (f == 0)
                {
                    if (kind == 4) front = new List<Hole> { BB.Door(0, 1.4f, 0, 2.4f), BB.Door(-2.4f, 1.2f, 0, 2.3f), BB.Door(2.4f, 1.2f, 0, 2.3f), BB.Win(-5.4f, 4.0f, 0, 0.3f, 2.3f), BB.Win(5.4f, 4.0f, 0, 0.3f, 2.3f) };
                    else { front = BB.Wins(x0 + T, x1 - T, 3.2f, 1.3f, y, 0.9f, 1.5f, 0); front.Add(BB.Door(0, 1.6f, 0, 2.4f)); }
                }
                else
                {
                    front = BB.Wins(x0 + T + 0.2f, -0.4f, kind == 4 ? 2.0f : 2.8f, 1.3f, y, 0.9f, 1.5f);
                    front.AddRange(BB.Wins(0.4f, x1 - T - 0.2f, kind == 4 ? 2.0f : 2.8f, 1.3f, y, 0.9f, 1.5f));
                }
                var back = BB.Wins(x0 + T, x1 - T, 3.0f, 1.2f, y, 1.0f, 1.3f);
                var side = BB.Wins(z0 + T, z1 - T, 3.0f, 1.2f, y, 0.9f, 1.5f);
                var side2 = BB.Wins(z0 + T, z1 - T, 3.0f, 1.2f, y, 0.9f, 1.5f);
                b.Box4(x0, x1, z0, z1, y, y + b.FH, front, side, back, side2);
                // partitions
                if (f > 0)
                {
                    b.Part(true, hz0, x0 + T, x1 - T, f, -W / 4, W / 4);
                    b.Part(false, 0, z0 + T, hz0 - 0.06f, f);
                    b.Room("studio", f, x0 + T, z0 + T, -0.06f, hz0 - 0.06f, 3);
                    b.Room("studio", f, 0.06f, z0 + T, x1 - T, hz0 - 0.06f, 1);
                }
                else if (kind == 4)
                {
                    b.Part(true, hz0, x0 + T, x1 - T, 0, 0);
                    b.Part(false, -1.4f, z0 + T, hz0 - 0.06f, 0);
                    b.Part(false, 1.4f, z0 + T, hz0 - 0.06f, 0);
                    b.Room("shop", 0, x0 + T, z0 + T, -1.46f, hz0 - 0.06f, 3);
                    b.Room("shop", 0, 1.46f, z0 + T, x1 - T, hz0 - 0.06f, 1);
                    b.Room("aptlobby", 0, -1.34f, z0 + T, 1.34f, hz0 - 0.06f, 2);
                }
                else b.Room("aptlobby", 0, x0 + T, z0 + T, x1 - T, hz0, 2);
                if (x1 - T - closetX > 1.2f)
                {
                    b.Part(false, -closetX, cz0, z1 - T, f); b.Part(false, closetX, cz0, z1 - T, f);
                    b.Part(true, cz0, x0 + T, -closetX, f, (x0 + T - closetX) / 2);
                    b.Part(true, cz0, closetX, x1 - T, f, (x1 - T + closetX) / 2);
                    b.Room(f == 0 ? "storage" : "closet", f, x0 + T, cz0 + 0.06f, -closetX - 0.06f, z1 - T, 2);
                    b.Room(f == 0 ? "closet" : "bath", f, closetX + 0.06f, cz0 + 0.06f, x1 - T, z1 - T, 2);
                }
                b.Room("corridor", f, x0 + T, hz0, x1 - T, cz0, 2);
            }
            b.Stoop(new Vector3(0, 0, z0), Vector3.back, 1.6f);
            if (kind == 4) { b.Stoop(new Vector3(-2.4f, 0, z0), Vector3.back, 1.2f); b.Stoop(new Vector3(2.4f, 0, z0), Vector3.back, 1.2f); }
            b.FlatRoof(top, x0, x1, z0, z1, kind == 2 ? 0 : 0.8f);
            // ---- facade details per reference
            if (kind == 1)
            {
                foreach (var px in new[] { x0 - 0.02f, -0.45f, 0.45f, x1 + 0.02f })
                    b.S.Box(white, new Vector3(px, (b.FH + top) / 2, z0 - 0.08f), new Vector3(0.6f, top - b.FH, 0.16f));
                b.S.Box(white, new Vector3(0, top + 0.5f, 0), new Vector3(W + 0.8f, 0.3f, D + 0.8f));
                b.S.Box(M("#c9ccca"), new Vector3(0, b.FH - 0.1f, z0 - 0.5f), new Vector3(3.2f, 0.2f, 1.0f));
            }
            else if (kind == 2)
            {
                var cream = M("#efe3c4"); var gl = Mat.Transparent(new Color(0.7f, 0.82f, 0.86f, 0.45f), 0.8f);
                b.S.Box(cream, new Vector3(0, (b.FH + top) / 2, z0 - 0.05f), new Vector3(3.0f, top - b.FH, 0.1f));
                for (int f = 1; f < floors; f++)
                    foreach (var bx in new[] { x0 + 1.9f, x1 - 1.9f })
                    {
                        float y = f * b.FH;
                        b.S.Box(cream, new Vector3(bx, y - 0.08f, z0 - 0.6f), new Vector3(2.8f, 0.16f, 1.2f));
                        b.S.Box(gl, new Vector3(bx, y + 0.5f, z0 - 1.18f), new Vector3(2.8f, 1.0f, 0.04f));
                        b.S.Box(gl, new Vector3(bx - 1.38f, y + 0.5f, z0 - 0.6f), new Vector3(0.04f, 1.0f, 1.2f));
                        b.S.Box(gl, new Vector3(bx + 1.38f, y + 0.5f, z0 - 0.6f), new Vector3(0.04f, 1.0f, 1.2f));
                    }
                b.S.Box(cream, new Vector3(0, top + 0.15f, 0), new Vector3(W + 1.4f, 0.3f, D + 1.4f));
            }
            else if (kind == 3)
            {
                var green = M("#6ab04c");
                for (int f = 1; f < floors; f++)
                    foreach (var h in BB.Wins(x0 + T + 0.2f, -0.4f, 2.8f, 1.3f, 0, 0, 0))
                        for (int s = -1; s <= 1; s += 2)
                            b.S.Box(green, new Vector3(s * Mathf.Abs(h.u), f * b.FH + 0.55f, z0 - 0.32f), new Vector3(1.6f, 0.45f, 0.5f));
                b.S.Box(M("#9a9a94"), new Vector3(0, top + 1.3f, z1 - 2.2f), new Vector3(3.2f, 2.6f, 3.0f));
                b.S.Box(M("#5a7a4a"), new Vector3(0.6f, top + 1.1f, z1 - 3.72f), new Vector3(0.9f, 2.0f, 0.05f));
                for (int i = 0; i < 3; i++) b.S.Box(M("#b9bcbf"), new Vector3(-3 + i * 1.2f, top + 0.6f, 0), new Vector3(0.4f, 0.4f, D - 2));
            }
            else
            {
                for (int f = 1; f < floors; f++)
                    foreach (var h in BB.Wins(x0 + T + 0.2f, x1 - T - 0.2f, 2.0f, 1.3f, 0, 0, 0))
                        b.S.Box(M("#c9c4ba"), new Vector3(h.u, f * b.FH + 0.82f, z0 - 0.12f), new Vector3(1.5f, 0.1f, 0.25f));
                b.S.Box(M("#6a6a66"), new Vector3(0, top + 1.0f, 2), new Vector3(3, 2, 3));
                b.post.Add(go => { });
                b.Sign(sign ?? b.Pick("MINI MART", "PHARMACY", "LAUNDRY"), new Vector3(-5.4f, 2.75f, z0 - 0.2f), 0, 0.08f, new Color(0.95f, 0.9f, 0.8f), M("#2d2f31"), 4.2f, 0.6f);
                if (sign != null) b.Sign(sign, new Vector3(0, top - 1.2f, z0 - 0.2f), 0, 0.2f, new Color(0.95f, 0.85f, 0.6f), null, 0, 0);
            }
            b.flavor = kind == 4 && sign != null ? "hotel" : "house";
            b.yardFront = 2;
        }

        // ---------------------------------------------------------- generic corridor floor (hospital, school)
        static void CorridorFloor(BB b, int f, float x0, float x1, float z0, float z1, float cz0, float cz1, float[] fc, string[] ft, float[] bc, string[] bt)
        {
            float y = f * b.FH;
            var fh = new List<Hole>(); var bh = new List<Hole>();
            for (int i = 0; i < ft.Length; i++)
            {
                bool wide = ft[i].StartsWith("*"); float u = (fc[i] + fc[i + 1]) / 2;
                float w = wide ? Mathf.Min(4f, fc[i + 1] - fc[i] - 0.6f) : 1.1f;
                if (!wide) u = fc[i + 1] - 1.2f;
                fh.Add(BB.Door(u, w, y)); b.Keep(f, new Vector2(u, cz0 - 0.7f), Mathf.Max(1.0f, w / 2));
            }
            for (int i = 0; i < bt.Length; i++)
            {
                bool wide = bt[i].StartsWith("*"); float u = (bc[i] + bc[i + 1]) / 2;
                float w = wide ? Mathf.Min(3f, bc[i + 1] - bc[i] - 0.6f) : 1.1f;
                if (!wide) u = bc[i + 1] - 1.2f;
                if (wide && bt[i] == "*stairhall") u = bc[i + 1] - 1.6f;
                bh.Add(BB.Door(u, w, y)); b.Keep(f, new Vector2(u, cz1 + 0.7f), Mathf.Max(1.0f, w / 2));
            }
            b.Wall(true, cz0, x0, x1, y, y + b.FH, 0, fh);
            b.Wall(true, cz1, x0, x1, y, y + b.FH, 0, bh);
            for (int i = 1; i < fc.Length - 1; i++) b.Wall(false, fc[i], z0, cz0 - 0.06f, y, y + b.FH, 0, null);
            for (int i = 1; i < bc.Length - 1; i++) b.Wall(false, bc[i], cz1 + 0.06f, z1, y, y + b.FH, 0, null);
            for (int i = 0; i < ft.Length; i++) b.Room(ft[i].TrimStart('*'), f, fc[i] + 0.06f, z0, fc[i + 1] - 0.06f, cz0 - 0.06f, 0);
            for (int i = 0; i < bt.Length; i++) b.Room(bt[i].TrimStart('*'), f, bc[i] + 0.06f, cz1 + 0.06f, bc[i + 1] - 0.06f, z1, 2);
            b.Room("corridor", f, x0, cz0 + 0.06f, x1, cz1 - 0.06f, 2);
        }

        // =============================================================== HOSPITAL (brick + glass curtain wall, white entrance block, canopy)
        static void Hospital(BB b)
        {
            b.FH = 3.6f; b.T = 0.3f; b.Size(36, 22);
            float H = b.FH, T = b.T;
            var brick = M("#b35a3b"); var white = M("#e8eaea");
            b.facade = One(brick); b.inWall = M("#e9eef0"); b.floorM = M("#c9cdcf"); b.ceilM = M("#f2f3f3"); b.frame = M("#d9dcdc"); b.glass = Mat.Get(N.Hex("#46667a"), 0.9f);
            b.flavor = "hospital";
            float x0 = -18, x1 = 18, z0 = -11, z1 = 11;
            b.Stairs(-17.7f + 1.35f, z1 - T - 2.5f, 0, 1);
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f); b.Slab(1, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f); b.Slab(2, x0, x1, z0, z1, M("#d9d9d6"));
            for (int f = 0; f < 2; f++)
            {
                float y = f * H;
                List<Hole> front;
                if (f == 0) { front = BB.Wins(x0 + T, -1.6f, 3.2f, 2.6f, y, 0.4f, 2.7f); front.Add(BB.Door(4, 3.2f, y, 2.7f)); front.Add(BB.Win(0.6f, 2.4f, y, 0.4f, 2.7f)); front.Add(BB.Win(7.6f, 2.4f, y, 0.4f, 2.7f)); front.AddRange(BB.Wins(9.6f, x1 - T, 3.2f, 2.2f, y, 0.6f, 2.2f)); }
                else front = BB.Wins(x0 + T, x1 - T, 3.2f, 2.2f, y, 0.6f, 2.4f);
                var back = BB.Wins(x0 + T, x1 - T, 3.6f, 1.8f, y, 0.9f, 1.6f, f == 0 ? 14f : 99f);
                if (f == 0) back.Add(BB.Door(14, 1.6f, y));
                var right = BB.Wins(z0 + T, z1 - T, 3.6f, 1.6f, y, 0.9f, 1.6f, f == 0 ? 0f : 99f);
                if (f == 0) right.Add(BB.Door(0, 2.4f, y, 2.6f));
                var left = BB.Wins(z0 + T, z1 - T, 3.6f, 1.6f, y, 0.9f, 1.6f);
                b.Box4(x0, x1, z0, z1, y, y + H, front, right, back, left);
            }
            b.Stoop(new Vector3(4, 0, z0), Vector3.back, 3.2f); b.Stoop(new Vector3(x1, 0, 0), Vector3.right, 2.4f); b.Stoop(new Vector3(14, 0, z1), Vector3.forward, 1.6f);
            float xi0 = x0 + T, xi1 = x1 - T, zi0 = z0 + T, zi1 = z1 - T;
            CorridorFloor(b, 0, xi0, xi1, zi0, zi1, -1.3f, 1.3f,
                new[] { xi0, -11.5f, -5.5f, -1.5f, 9.5f, xi1 }, new[] { "exam", "pharmacy", "office", "*lobby", "cafeteria" },
                new[] { xi0, -9.6f, -3f, 3f, 8f, xi1 }, new[] { "*stairhall", "ward", "ward", "toilet", "restkitchen" });
            CorridorFloor(b, 1, xi0, xi1, zi0, zi1, -1.3f, 1.3f,
                new[] { xi0, -10f, -2f, 6f, xi1 }, new[] { "ward", "ward", "surgery", "ward" },
                new[] { xi0, -9.6f, -3f, 4f, 11f, xi1 }, new[] { "*stairhall", "office", "storage", "ward", "toilet" });
            b.FlatRoof(2 * H, x0, x1, z0, z1, 0.6f, M("#d9d9d6"));
            // white entrance block + canopy + red cross (reference)
            b.S.Box(white, new Vector3(4, 2 * H - 0.4f, z0 - 0.35f), new Vector3(12.5f, 1.6f, 0.7f));
            b.S.Box(white, new Vector3(-2.2f, H, z0 - 0.3f), new Vector3(0.6f, 2 * H, 0.6f)); b.S.Box(white, new Vector3(10.2f, H, z0 - 0.3f), new Vector3(0.6f, 2 * H, 0.6f));
            b.S.Box(white, new Vector3(4, 3.35f, z0 - 3.0f), new Vector3(13f, 0.3f, 6f));
            for (int s = 0; s < 4; s++) b.S.Box(M("#b9bcbf"), new Vector3(-1.8f + s * 3.9f, 1.6f, z0 - 5.7f), new Vector3(0.18f, 3.2f, 0.18f));
            var red = M("#c0392b");
            b.S.Box(red, new Vector3(-0.6f, 2 * H - 0.4f, z0 - 0.72f), new Vector3(0.9f, 0.3f, 0.04f)); b.S.Box(red, new Vector3(-0.6f, 2 * H - 0.4f, z0 - 0.72f), new Vector3(0.3f, 0.9f, 0.04f));
            b.Sign("HOSPITAL", new Vector3(5.2f, 2 * H - 0.4f, z0 - 0.75f), 0, 0.16f, new Color(0.35f, 0.38f, 0.42f), null, 0, 0);
            for (int i = 0; i < 3; i++) b.S.Box(M("#a9adb0"), new Vector3(-10 + i * 9, 2 * H + 0.9f, 4), new Vector3(2.4f, 1.4f, 1.8f));
            b.yardFront = 7;
        }

        // =============================================================== SCHOOL (4 floors brick, central corridor, glass stairwell)
        static void School(BB b)
        {
            b.FH = 3.4f; b.T = 0.3f; b.Size(40, 15);
            float H = b.FH, T = b.T; int floors = 4;
            var brick = M("#8f5c48"); var stone = M("#d6d0c4");
            b.facade = new[] { new Band(-5, 0.6f, stone), new Band(0.6f, 500, brick) };
            b.inner = new[] { new Band(-5, 1.3f, M("#8fa57e")), new Band(1.3f, 500, M("#a9bd98")) };
            b.floorM = M("#9a9890"); b.ceilM = M("#d8d4cc"); b.frame = M("#2a2a2a");
            b.flavor = "school";
            float x0 = -20, x1 = 20, z0 = -7.5f, z1 = 7.5f, L = b.FlightLen;
            float cx0 = x1 - T - 1.35f - L;
            b.Stairs(cx0, -1.25f, 0, floors - 1);
            for (int f = 0; f < floors; f++) b.Slab(f, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Slab(floors, x0, x1, z0, z1, M("#c9c4b8"));
            for (int f = 0; f < floors; f++)
            {
                float y = f * H;
                var front = BB.Wins(x0 + T, x1 - T, 2.3f, 1.6f, y, 0.9f, 1.8f, f == 0 ? 0f : 99f);
                if (f == 0) front.Add(BB.Door(0, 2.6f, y, 2.6f));
                var back = BB.Wins(x0 + T, x1 - T, 2.3f, 1.6f, y, 0.9f, 1.8f, f == 0 ? -8f : 99f);
                if (f == 0) back.Add(BB.Door(-8, 1.6f, y));
                var left = BB.Wins(z0 + T, z1 - T, 2.4f, 1.4f, y, 0.9f, 1.8f);
                var right = new List<Hole> { BB.Win(0, 2.8f, y, 0.15f, H - 0.35f), BB.Win(-5, 1.4f, y), BB.Win(5, 1.4f, y) };
                b.Box4(x0, x1, z0, z1, y, y + H, front, right, back, left);
                if (f > 0)
                {
                    b.S.Box(stone, new Vector3(0, y, z0 - 0.04f), new Vector3(40.2f, 0.25f, 0.12f)); b.S.Box(stone, new Vector3(0, y, z1 + 0.04f), new Vector3(40.2f, 0.25f, 0.12f));
                    b.S.Box(stone, new Vector3(x0 - 0.04f, y, 0), new Vector3(0.12f, 0.25f, 15.2f)); b.S.Box(stone, new Vector3(x1 + 0.04f, y, 0), new Vector3(0.12f, 0.25f, 15.2f));
                }
            }
            b.Stoop(new Vector3(0, 0, z0), Vector3.back, 3.4f); b.Stoop(new Vector3(-8, 0, z1), Vector3.forward, 1.6f);
            float xi0 = x0 + T, xi1 = x1 - T, zi0 = z0 + T, zi1 = z1 - T, ce = cx0 - 1.4f;
            for (int f = 0; f < floors; f++)
            {
                if (f == 0)
                    CorridorFloor(b, 0, xi0, xi1, zi0, zi1, -1.4f, 1.4f,
                        new[] { xi0, -12.5f, -2.2f, 2.2f, ce, xi1 }, new[] { "class", "cafeteria", "*lobby", "class", "toilet" },
                        new[] { xi0, -11f, -3f, 4f, ce, xi1 }, new[] { "restkitchen", "class", "office", "class", "storage" });
                else
                    CorridorFloor(b, f, xi0, xi1, zi0, zi1, -1.4f, 1.4f,
                        new[] { xi0, -11.6f, -3.5f, 4.6f, ce, xi1 }, new[] { "class", "class", "class", "class", "toilet" },
                        new[] { xi0, -11.6f, -3.5f, 4.6f, ce, xi1 }, new[] { "class", f == 2 ? "library" : "class", "class", "class", "storage" });
            }
            b.FlatRoof(floors * H, x0, x1, z0, z1, 0.9f, M("#c9c4b8"));
            float ry = floors * H;
            for (int i = 0; i < 2; i++) { b.S.Box(M("#b9bcbf"), new Vector3(-6 + i * 10, ry + 0.6f, 0), new Vector3(3, 1.0f, 1.8f)); b.S.Cyl(M("#6a6d70"), new Vector3(-6.7f + i * 10, ry + 1.1f, 0), 0.6f, 0.6f, 0.08f, 10); b.S.Cyl(M("#6a6d70"), new Vector3(-5.3f + i * 10, ry + 1.1f, 0), 0.6f, 0.6f, 0.08f, 10); }
            for (int i = 0; i < 4; i++) b.S.Box(M("#a9adb0"), new Vector3(-16 + i * 10.5f, ry + 0.4f, i % 2 == 0 ? 5.5f : -5.5f), new Vector3(0.8f, 0.6f, 0.8f));
            b.S.Box(M("#7a7d80"), new Vector3(0, ry + 0.8f, 0), new Vector3(0.6f, 1.4f, 0.6f));
            b.S.Box(stone, new Vector3(0, H - 0.2f, z0 - 0.6f), new Vector3(4.2f, 0.25f, 1.4f));
            b.Sign("MONTEREY HIGH SCHOOL", new Vector3(0, H + 0.25f, z0 - 0.12f), 0, 0.1f, new Color(0.92f, 0.9f, 0.84f), M("#3a2a22"), 6.5f, 0.6f);
            b.yardFront = 3;
        }

        // =============================================================== RESTAURANT (open front with columns, yellow/white, tiled interior)
        static void Restaurant(BB b)
        {
            b.FH = 3.4f; b.Size(13, 11);
            float H = b.FH, T = b.T;
            var yellow = M("#d8b03a"); var white = M("#ecebe6");
            b.facade = new[] { new Band(-5, 1.3f, yellow), new Band(1.3f, 99, white) };
            b.inner = new[] { new Band(-5, 1.2f, M("#2f4f9a")), new Band(1.2f, 99, M("#f1f1ee")) };
            b.floorM = M("#dcdad4"); b.ceilM = M("#4a4644"); b.flavor = "restaurant";
            float x0 = -6.5f, x1 = 6.5f, z0 = -5.5f, z1 = 5.5f;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Box4(x0, x1, z0, z1, 0, H,
                new List<Hole> { BB.Door(-3.6f, 4.2f, 0, 2.7f), BB.Door(1.4f, 4.0f, 0, 2.7f) },
                new List<Hole> { BB.Door(-3.5f, 1.1f, 0) },
                new List<Hole> { BB.Door(4.2f, 1.0f, 0) },
                new List<Hole> { BB.Win(-1f, 1.4f, 0, 1.0f, 1.2f) });
            b.Stoop(new Vector3(-3.6f, 0, z0), Vector3.back, 4.2f); b.Stoop(new Vector3(1.4f, 0, z0), Vector3.back, 4.0f);
            b.Stoop(new Vector3(x1, 0, -3.5f), Vector3.right, 1.1f); b.Stoop(new Vector3(4.2f, 0, z1), Vector3.forward, 1.0f);
            b.Wall(true, 1.6f, x0 + T, x1 - T, 0, H, 0, new List<Hole> { BB.Door(0.6f, 1.0f, 0), new Hole(-3f, 2.4f, 0.95f, 2.0f, true) });
            b.Keep(0, new Vector2(0.6f, 1.6f), 1.0f);
            b.Part(false, 2.06f, 1.66f, z1 - T, 0, 3.4f);
            b.Put("regcounter", 0, new Vector3(-3f, 0, 1.05f), 0);
            b.Room("dining", 0, x0 + T, z0 + T, x1 - T, 1.54f, 2);
            b.Room("restkitchen", 0, x0 + T, 1.66f, 2.0f, z1 - T, 2);
            b.Room("storage", 0, 2.12f, 1.66f, x1 - T, z1 - T, 1);
            b.Slab(1, x0, x1, z0, z1, M("#9a9690"));
            b.FlatRoof(H, x0, x1, z0, z1, 0.5f, M("#9a9690"));
            b.S.Box(yellow, new Vector3(-0.95f, H / 2, z0 + 0.15f), new Vector3(0.9f, H, 0.5f));
            b.S.Box(M("#c9c6bd"), new Vector3(0, -0.08f, z0 - 1.2f), new Vector3(13.6f, 0.16f, 2.4f));
            b.S.Box(b.plinth, new Vector3(0, -(b.drop + 0.6f) / 2 - 0.16f, z0 - 1.2f), new Vector3(13.4f, b.drop + 0.6f, 2.2f));
            b.Sign(b.Pick("SEASIDE DINER", "BAY CAFE", "LANCHONETE"), new Vector3(0, H + 0.55f, z0 - 0.15f), 0, 0.14f, new Color(0.72f, 0.12f, 0.1f), M("#f4f1e8"), 8.5f, 1.1f);
            b.S.Box(M("#2a2a2a"), new Vector3(5.2f, 1.6f, z0 - 0.04f), new Vector3(1.0f, 1.3f, 0.05f));
            b.yardFront = 3;
        }

        // =============================================================== BANK
        static void Bank(BB b)
        {
            b.FH = 4.2f; b.Size(16, 12);
            float H = b.FH, T = b.T;
            var stone = M("#cfc8b8");
            b.facade = new[] { new Band(-5, 0.6f, M("#9a9488")), new Band(0.6f, 99, stone) };
            b.floorM = M("#b8b2a6"); b.inWall = M("#e9e2d2"); b.flavor = "bank";
            float x0 = -8, x1 = 8, z0 = -6, z1 = 6;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Box4(x0, x1, z0, z1, 0, H,
                new List<Hole> { BB.Door(0, 2.0f, 0, 2.8f), BB.Win(-4.6f, 1.4f, 0, 1.0f, 2.2f), BB.Win(4.6f, 1.4f, 0, 1.0f, 2.2f), BB.Win(-6.9f, 1.0f, 0, 1.0f, 2.2f), BB.Win(6.9f, 1.0f, 0, 1.0f, 2.2f) },
                BB.Wins(z0 + T, z1 - T, 3, 1.2f, 0, 1.2f, 2.0f),
                new List<Hole> { BB.Door(5.5f, 1.0f, 0), BB.Win(-4, 1.0f, 0, 1.6f, 1.0f) },
                BB.Wins(z0 + T, z1 - T, 3, 1.2f, 0, 1.2f, 2.0f));
            b.Stoop(new Vector3(0, 0, z0 - 0.9f), Vector3.back, 2.4f); b.Stoop(new Vector3(5.5f, 0, z1), Vector3.forward, 1.0f);
            b.S.Box(stone, new Vector3(0, -0.06f, z0 - 0.45f), new Vector3(16.2f, 0.12f, 0.9f));
            foreach (var px in new[] { -5.7f, -1.9f, 1.9f, 5.7f }) b.S.Box(M("#e2dccd"), new Vector3(px, H / 2, z0 - 0.6f), new Vector3(0.6f, H, 0.6f));
            b.S.Box(M("#e2dccd"), new Vector3(0, H + 0.1f, z0 - 0.45f), new Vector3(16.6f, 0.9f, 1.2f));
            b.Part(true, 1.2f, x0 + T, x1 - T, 0, -5, 0.8f, 5.5f);
            b.Part(false, -2.0f, 1.26f, z1 - T, 0); b.Part(false, 3.6f, 1.26f, z1 - T, 0);
            b.Room("bankhall", 0, x0 + T, z0 + T, x1 - T, 1.14f, 2);
            b.Room("office", 0, x0 + T, 1.26f, -2.06f, z1 - T, 2);
            b.Room("vault", 0, -1.94f, 1.26f, 3.54f, z1 - T, 2);
            b.Room("kitchen", 0, 3.66f, 1.26f, x1 - T, z1 - T, 1);
            b.Slab(1, x0, x1, z0, z1, M("#9a968e"));
            b.FlatRoof(H, x0, x1, z0, z1, 0.8f, M("#9a968e"));
            b.Sign("BANK OF MONTEREY", new Vector3(0, H + 0.1f, z0 - 1.08f), 0, 0.11f, new Color(0.25f, 0.22f, 0.18f), null, 0, 0);
            b.yardFront = 2;
        }

        // =============================================================== CONVENIENCE STORE
        static void Store(BB b)
        {
            b.FH = 3.6f; b.Size(14, 10);
            float H = b.FH, T = b.T;
            var beige = M(b.Pick("#d8d2c2", "#cfd2d4")); var red = M(b.Pick("#b8322a", "#2f6b4a", "#2f5d8a"));
            b.facade = new[] { new Band(-5, 2.9f, beige), new Band(2.9f, 99, red) };
            b.floorM = M("#d6d4ce"); b.inWall = M("#efefea"); b.flavor = "store";
            float x0 = -7, x1 = 7, z0 = -5, z1 = 5;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Box4(x0, x1, z0, z1, 0, H,
                new List<Hole> { BB.Door(-4.2f, 1.8f, 0, 2.4f), BB.Win(0.6f, 5.6f, 0, 0.4f, 2.2f), BB.Win(5.0f, 2.2f, 0, 0.4f, 2.2f), BB.Win(-6.1f, 0.9f, 0, 0.4f, 2.2f) },
                new List<Hole> { BB.Win(-2, 1.2f, 0) }, new List<Hole> { BB.Door(4.5f, 1.0f, 0) }, null);
            b.Stoop(new Vector3(-4.2f, 0, z0), Vector3.back, 1.8f); b.Stoop(new Vector3(4.5f, 0, z1), Vector3.forward, 1.0f);
            b.Part(true, 2.6f, x0 + T, x1 - T, 0, 4.5f);
            b.Room("shop", 0, x0 + T, z0 + T, x1 - T, 2.54f, 2);
            b.Room("storage", 0, x0 + T, 2.66f, x1 - T, z1 - T, 2);
            b.Slab(1, x0, x1, z0, z1, M("#8f8c86"));
            b.FlatRoof(H, x0, x1, z0, z1, 0.5f);
            b.Sign(b.Pick("24/7 MART", "QUICK STOP", "BAY MARKET"), new Vector3(0, 3.25f, z0 - 0.1f), 0, 0.12f, new Color(0.97f, 0.95f, 0.9f), null, 0, 0);
            b.yardFront = 2;
        }

        // =============================================================== GAS STATION (shop + canopy + pumps)
        static void Gas(BB b)
        {
            b.FH = 3.4f; b.Size(11, 8);
            float H = b.FH, T = b.T;
            b.facade = new[] { new Band(-5, 2.8f, M("#e6e3dc")), new Band(2.8f, 99, M("#2f5d8a")) };
            b.floorM = M("#d6d4ce"); b.flavor = "gas";
            float x0 = -5.5f, x1 = 5.5f, z0 = -4, z1 = 4;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Box4(x0, x1, z0, z1, 0, H,
                new List<Hole> { BB.Door(-3f, 1.6f, 0, 2.3f), BB.Win(1.4f, 4.4f, 0, 0.5f, 2.0f) }, null, null, new List<Hole> { BB.Win(0, 1.2f, 0) });
            b.Stoop(new Vector3(-3f, 0, z0), Vector3.back, 1.6f);
            b.Part(true, 1.4f, x0 + T, x1 - T, 0, -3.5f, 3.0f);
            b.Part(false, 1.0f, 1.46f, z1 - T, 0);
            b.Room("shop", 0, x0 + T, z0 + T, x1 - T, 1.34f, 2);
            b.Room("storage", 0, x0 + T, 1.46f, 0.94f, z1 - T, 2);
            b.Room("toilet", 0, 1.06f, 1.46f, x1 - T, z1 - T, 2);
            b.Slab(1, x0, x1, z0, z1, M("#8f8c86"));
            b.FlatRoof(H, x0, x1, z0, z1, 0.4f);
            // canopy & pumps
            float cz = -10.5f, ad = b.GroundDrop(0, cz);
            b.S.Box(M("#b9b6ae"), new Vector3(0, -ad - 0.05f, cz), new Vector3(13, 0.2f, 11));
            for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) b.S.Box(M("#d9d9d6"), new Vector3(i * 4.5f, 2.4f - ad, cz + j * 3.5f), new Vector3(0.4f, 4.8f + 0.2f, 0.4f));
            b.S.Box(M("#b03a2e"), new Vector3(0, 5.1f - ad, cz), new Vector3(12, 0.6f, 9));
            b.S.Box(M("#f2f2ef"), new Vector3(0, 4.78f - ad, cz), new Vector3(11.8f, 0.04f, 8.8f));
            for (int i = -1; i <= 1; i += 2)
            {
                b.S.Box(M("#a9a6a0"), new Vector3(i * 2.2f, 0.12f - ad, cz), new Vector3(1.0f, 0.25f, 4.2f));
                for (int j = -1; j <= 1; j += 2) { b.S.Box(M("#e8e6e0"), new Vector3(i * 2.2f, 1.0f - ad, cz + j * 1.1f), new Vector3(0.7f, 1.6f, 0.5f)); b.S.Box(M("#2a2a2a"), new Vector3(i * 2.2f, 1.3f - ad, cz + j * 1.1f - 0.26f), new Vector3(0.4f, 0.3f, 0.02f)); }
            }
            b.post.Add(go =>
            {
                for (int i = -1; i <= 1; i += 2)
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var g = new GameObject("GasPump");
                        g.transform.position = go.transform.TransformPoint(new Vector3(i * 2.2f, 0.4f - ad, cz + j * 1.1f));
                        g.transform.SetParent(go.transform.parent, true);
                        g.AddComponent<GasPump>().left = (float)(b.R.NextDouble() < 0.3 ? 0 : 20 + b.R.NextDouble() * 120);
                    }
            });
            b.S.Box(M("#3a3c3e"), new Vector3(6.2f, 3.5f - ad, -15.6f), new Vector3(0.3f, 7f, 0.3f));
            b.Sign("GAS", new Vector3(6.2f, 7.2f - ad, -15.75f), 0, 0.2f, new Color(1f, 0.95f, 0.85f), M("#b03a2e"), 2.6f, 1.6f);
            b.Sign(b.Pick("BAYSIDE FUEL", "PACIFIC GAS", "FORT ORD FUEL"), new Vector3(0, 3.1f, z0 - 0.1f), 0, 0.09f, new Color(0.95f, 0.95f, 0.95f), null, 0, 0);
            b.Keep(0, Rect.MinMaxRect(-6, -16, 6, -4));
            b.yardFront = 12;
        }

        // =============================================================== OFFICE BUILDING (glass, 5 floors)
        static void Office(BB b)
        {
            b.FH = 3.4f; b.T = 0.3f; b.Size(18, 14);
            float H = b.FH, T = b.T, L = b.FlightLen; int floors = 5;
            var grey = M(b.Pick("#6f7880", "#7c858c", "#5f6a72"));
            b.facade = One(grey); b.glass = Mat.Get(N.Hex("#4f6b7e"), 0.92f); b.frame = M("#b9c0c4"); b.floorM = M("#8e8f8c"); b.flavor = "office";
            float x0 = -9, x1 = 9, z0 = -7, z1 = 7, cz0 = z1 - T - 2.5f, hz = cz0 - 1.6f;
            b.Stairs(-L / 2, cz0, 0, floors - 1);
            for (int f = 0; f < floors; f++) b.Slab(f, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            b.Slab(floors, x0, x1, z0, z1, M("#8f8c86"));
            for (int f = 0; f < floors; f++)
            {
                float y = f * H;
                var front = BB.Wins(x0 + T, x1 - T, 2.6f, 2.2f, y, 0.3f, 2.7f, f == 0 ? 0f : 99f);
                if (f == 0) front.Add(BB.Door(0, 2.4f, y, 2.6f));
                b.Box4(x0, x1, z0, z1, y, y + H, front, BB.Wins(z0 + T, z1 - T, 2.6f, 2.2f, y, 0.3f, 2.7f), BB.Wins(x0 + T, x1 - T, 2.8f, 1.4f, y, 0.9f, 1.8f), BB.Wins(z0 + T, z1 - T, 2.6f, 2.2f, y, 0.3f, 2.7f));
                float cx = L / 2 + 1.45f;
                b.Part(false, -cx, hz, z1 - T, f); b.Part(false, cx, hz, z1 - T, f);
                b.Part(true, hz, x0 + T, -cx, f, (x0 + T - cx) / 2); b.Part(true, hz, cx, x1 - T, f, (x1 - T + cx) / 2);
                b.Room(f == 0 ? "lobby" : "openoffice", f, x0 + T, z0 + T, x1 - T, hz - 0.06f, f == 0 ? 2 : 0);
                b.Room(f == 0 ? "office" : "meeting", f, x0 + T, hz + 0.06f, -cx - 0.06f, z1 - T, 2);
                b.Room(f % 2 == 0 ? "toilet" : "storage", f, cx + 0.06f, hz + 0.06f, x1 - T, z1 - T, 2);
            }
            b.Stoop(new Vector3(0, 0, z0), Vector3.back, 2.4f);
            b.FlatRoof(floors * H, x0, x1, z0, z1, 0.6f);
            b.S.Box(M("#8a8d90"), new Vector3(3, floors * H + 1.2f, 2), new Vector3(4, 2.2f, 3));
            b.S.Box(M("#b9c0c4"), new Vector3(0, H - 0.2f, z0 - 1.2f), new Vector3(5, 0.2f, 2.4f));
            b.Sign(b.Pick("BAYVIEW OFFICES", "MONTEREY TECH", "OCEAN VIEW PLAZA"), new Vector3(0, H + 0.4f, z0 - 0.1f), 0, 0.11f, new Color(0.95f, 0.95f, 0.95f), null, 0, 0);
            b.yardFront = 2.5f;
        }

        // =============================================================== CARPARK (two-level deck with ramp)
        static void Carpark(BB b)
        {
            b.FH = 3.2f; b.Size(26, 34);
            float H = b.FH;
            var conc = M("#8d8b86"); var col = M("#a9a6a0"); var line = M("#e9e6dc"); var yel = M("#d8b03a");
            b.flavor = "car";
            b.Slab(0, -13, 13, -17, 17, conc);
            b.Hole(1, Rect.MinMaxRect(7.7f, -17, 13, 11));
            b.Slab(1, -13, 13, -17, 17, M("#94918b"));
            float rl = Mathf.Sqrt(17 * 17 + H * H), ang = Mathf.Atan2(H, 17) * Mathf.Rad2Deg;
            b.S.Box(conc, Matrix4x4.TRS(new Vector3(10.35f, H / 2 - 0.13f, 2.5f), Quaternion.Euler(-ang, 0, 0), new Vector3(4.9f, 0.25f, rl)));
            foreach (var x in new[] { -12.6f, -4.3f, 4.0f, 7.5f, 12.6f })
                foreach (var z in new[] { -16.6f, -8.3f, 0f, 8.3f, 16.6f })
                {
                    if (x > 7 && z > -7 && z < 12) continue;
                    b.S.Box(col, new Vector3(x, H / 2, z), new Vector3(0.5f, H, 0.5f));
                }
            System.Action<float, float, float, float, float> Par = (ax, az, bx2, bz2, y) => b.S.Box(col, new Vector3((ax + bx2) / 2, y + 0.5f, (az + bz2) / 2), new Vector3(Mathf.Max(0.25f, Mathf.Abs(bx2 - ax)), 1.0f, Mathf.Max(0.25f, Mathf.Abs(bz2 - az))));
            Par(-13, -17, 7.7f, -17, H); Par(-13, 17, 13, 17, H); Par(-13, -17, -13, 17, H); Par(7.7f, -17, 7.7f, 11, H); Par(13, 11, 13, 17, H);
            Par(7.8f, -6, 7.8f, 11, 0); Par(12.9f, -6, 12.9f, 11, 0);
            for (int lvl = 0; lvl < 2; lvl++)
                for (int i = 0; i < 7; i++)
                {
                    float y = lvl * H + 0.01f;
                    b.S.Box(line, new Vector3(-11f + i * 2.8f, y, -12.5f), new Vector3(0.12f, 0.02f, 4.5f));
                    b.S.Box(line, new Vector3(-11f + i * 2.8f, y, 12.5f), new Vector3(0.12f, 0.02f, 4.5f));
                }
            b.S.Box(yel, new Vector3(10.35f, 0.01f, -8.5f), new Vector3(4.6f, 0.02f, 0.3f));
            // booth with a tool box
            b.S.Box(M("#d9d6cd"), new Vector3(10.4f, 1.2f, -15f), new Vector3(2.4f, 2.4f, 2.0f));
            b.S.Box(M("#b8322a"), new Vector3(8.3f, 1.0f, -14.2f), new Vector3(0.1f, 0.1f, 3.5f));
            b.Put("toolbox", 0, new Vector3(-12f, 0, 15.6f), 0);
            b.Put("cardboard", 1, new Vector3(-12f, H, -15.8f), 180);
            b.Spawns.Add(new Vector3(-2, 0.1f, 0)); b.Spawns.Add(new Vector3(-2, H + 0.1f, 0)); b.Spawns.Add(new Vector3(-8, H + 0.1f, 10));
            b.Sign("PARKING", new Vector3(-4, H + 1.5f, -17.15f), 0, 0.16f, new Color(1, 1, 1), M("#2f5d8a"), 5.5f, 1.4f);
            b.post.Add(go =>
            {
                var R = b.R;
                for (int lvl = 0; lvl < 2; lvl++)
                    for (int i = 0; i < 7; i++)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            if (R.NextDouble() > 0.45) continue;
                            var lp = new Vector3(-9.6f + i * 2.8f, lvl * H, s * 12.5f);
                            var wp = go.transform.TransformPoint(lp);
                            Props.CarAt(wp, go.transform.eulerAngles.y + (s < 0 ? 0 : 180) + (float)(R.NextDouble() * 6 - 3), lvl == 0 ? R.NextDouble() < 0.3 : R.NextDouble() < 0.2);
                        }
            });
        }

        // =============================================================== simple single-room buildings
        static void Simple(BB b, float w, float d, float fh, string wallHex, string roof, string room, bool bigDoor, string sign, string flav)
        {
            b.FH = fh; b.Size(w, d);
            float T = b.T, H = fh;
            b.facade = One(M(wallHex)); b.flavor = flav;
            if (room == "cabin" || room == "shack" || room == "barn") { b.floorM = M("#6e5a44"); b.inWall = M(room == "barn" ? "#7a5a44" : "#8a6c50"); }
            if (room == "barracks" || room == "armory" || room == "depot") { b.inWall = M("#c9c7b8"); b.floorM = M("#7a7a72"); }
            if (roof == "gable") b.roofM = M(room == "barn" ? "#3d3a38" : room == "cabin" || room == "shack" ? "#4a3e34" : "#4a4c46");
            float x0 = -w / 2, x1 = w / 2, z0 = -d / 2, z1 = d / 2;
            b.Slab(0, x0 + 0.1f, x1 - 0.1f, z0 + 0.1f, z1 - 0.1f);
            float dw = bigDoor ? Mathf.Min(4f, w * 0.35f) : 1.1f, du = bigDoor ? 0 : -w * 0.2f;
            var front = BB.Wins(x0 + T, x1 - T, 3.0f, 1.2f, 0, 1.0f, 1.2f, du);
            front.Add(BB.Door(du, dw, 0, bigDoor ? Mathf.Min(3.6f, H - 0.5f) : 2.1f));
            var back = BB.Wins(x0 + T, x1 - T, 3.2f, 1.1f, 0, 1.1f, 1.1f, w * 0.3f);
            if (w > 6) back.Add(BB.Door(w * 0.3f, 1.0f, 0));
            b.Box4(x0, x1, z0, z1, 0, H, front, BB.Wins(z0 + T, z1 - T, 3.0f, 1.1f, 0, 1.1f, 1.1f), back, BB.Wins(z0 + T, z1 - T, 3.0f, 1.1f, 0, 1.1f, 1.1f));
            b.Stoop(new Vector3(du, 0, z0), Vector3.back, dw);
            if (w > 6) b.Stoop(new Vector3(w * 0.3f, 0, z1), Vector3.forward, 1.0f);
            b.Room(room, 0, x0 + T, z0 + T, x1 - T, z1 - T, 2);
            if (room == "cafeteria") { b.Fit("stove", 0, Rect.MinMaxRect(x0 + T, z0 + T, x1 - T, z1 - T), 1); b.Fit("oven", 0, Rect.MinMaxRect(x0 + T, z0 + T, x1 - T, z1 - T), 1); }
            if (roof == "gable") { b.Slab(1, x0, x1, z0, z1, b.ceilM); b.Gable(H, x0, x1, z0, z1, Mathf.Min(d * 0.35f, 3.2f), 0.45f); }
            else { b.Slab(1, x0, x1, z0, z1, M("#8f8c86")); b.FlatRoof(H, x0, x1, z0, z1, 0.5f); }
            if (room == "cabin") b.S.Box(M("#5a5450"), new Vector3(w * 0.25f, H + 1.5f, d * 0.15f), new Vector3(0.6f, 2.4f, 0.6f));
            if (room == "barn") { b.S.Box(M("#e8e2d6"), new Vector3(0, 2f, z0 - 0.08f), new Vector3(0.15f, 4f, 0.06f)); }
            if (sign != null) b.Sign(sign, new Vector3(0, Mathf.Min(H - 0.5f, 3.3f), z0 - 0.12f), 0, 0.11f, new Color(0.92f, 0.86f, 0.7f), M("#2d2f31"), sign.Length * 0.5f + 1f, 0.8f);
            b.yardFront = 1;
        }
    }

    /// <summary>
    /// Runtime part of a building: the interior (furniture mesh, storage containers, cook stations, taps) is created lazily
    /// when the player comes near, and hidden again when far away, so a big town stays cheap.
    /// </summary>
    public class Bld : MonoBehaviour
    {
        public static readonly List<Bld> All = new List<Bld>();
        public string type; public float radius;
        public List<Vector3> spawns = new List<Vector3>();
        public bool[] used;
        public bool Built { get { return interior != null; } }
        MB inner; List<CSpec> conts; List<KSpec> stations; List<BB.FModel> models;
        GameObject interior; MeshRenderer ir; float t;
        readonly List<Renderer> furn = new List<Renderer>();

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Init(BB b, string type)
        {
            this.type = type; inner = b.I; conts = b.C; stations = b.K; models = b.Models;
            radius = Mathf.Sqrt(b.W * b.W + b.D * b.D) / 2 * BB.HS;
            foreach (var s in b.Spawns) spawns.Add(transform.TransformPoint(s));
            used = new bool[spawns.Count];
            t = Random.value;
        }

        void Update()
        {
            t -= Time.deltaTime;
            if (t > 0) return;
            t = 0.4f + Random.value * 0.2f;
            var p = Player.I;
            if (p == null) return;
            float d = (p.Pos - transform.position).magnitude - radius;
            if (interior == null) { if (d < 60) BuildInterior(); }
            else if (ir != null)
            {
                bool on = d < 120;
                if (ir.enabled != on) { ir.enabled = on; foreach (var r in furn) if (r != null) r.enabled = on; }
            }
        }

        /// <summary>Guaranteed starter loot in the first chest/crate (or first container) of this building.</summary>
        public void SetStarter(List<ItemStack> items)
        {
            CSpec best = null;
            foreach (var c in conts) if (c.kind == "chest" || c.kind == "crate") { best = c; break; }
            if (best == null && conts.Count > 0) best = conts[0];
            if (best != null) { best.items = items; best.locked = false; }
        }

        public void BuildInterior()
        {
            if (interior != null) return;
            interior = inner.Make("Interior", transform);
            interior.transform.localPosition = Vector3.zero; interior.transform.localRotation = Quaternion.identity;
            ir = interior.GetComponent<MeshRenderer>();
            var mf = interior.GetComponent<MeshFilter>();
            if (mf.sharedMesh.vertexCount > 0) interior.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            if (models != null)
                foreach (var fm in models)
                {
                    var f = BB.Fp(fm.k);
                    var fg = AssetLib.PlaceFurniture(fm.k, interior.transform, fm.p, fm.rot, f, new Vector3(1 / BB.HS, 1 / BB.VS, 1 / BB.HS));
                    if (fg != null) furn.AddRange(fg.GetComponentsInChildren<Renderer>());
                }
            models = null;
            foreach (var c in conts)
            {
                var g = new GameObject("Storage_" + c.kind);
                g.transform.SetParent(transform, false);
                g.transform.localPosition = c.pos;
                var l = g.AddComponent<Lootable>();
                l.lootType = c.kind; l.flavor = c.flavor; l.locked = c.locked; l.label = Lootable.StorageName(c.kind); l.radius = 1.2f; l.items = c.items;
            }
            foreach (var k in stations)
            {
                var g = new GameObject("Station_" + k.kind);
                g.transform.SetParent(transform, false);
                g.transform.localPosition = k.pos;
                if (k.kind == "bed") { var bd = g.AddComponent<Bed>(); bd.radius = 1.4f; continue; }
                if (k.kind == "sink") { var w = g.AddComponent<WaterTap>(); w.kind = "sink"; w.left = Random.Range(0, 5); w.radius = 1.1f; }
                else { var s = g.AddComponent<CookStation>(); s.kind = k.kind; s.radius = 1.1f; }
            }
            inner = null;
        }
    }
}
