using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Drivable vehicles (note "Vehicle"): Pickup truck, Motorcycle, Bicycle, SUV, Sedan, Hatchback, Coupe, Armored vehicle, Box truck, Van.
    /// Vehicle state: Tire -> Puncture, Engine -> Stall, Car Battery -> Dead, Fuel tank -> Fuel leak, Trunk, Exhaust pipe, Headlight -> Broken;
    /// motorcycle also Spark plug -> Stall; bicycle only Tire -> Puncture.
    /// </summary>
    public class Vehicle : Interactable
    {
        public string type = "sedan";
        public float speed, fuel, fuelCap = 45, engine = 100;
        public bool[] flat = new bool[4];
        public bool batteryDead, fuelLeak, exhaustBroken, headlightBroken, plugBad, keyInside, hotwired, starter, lightsOn, running;
        public Lootable trunk;
        public float L = 4.4f, W = 2f;
        float bumpCd, stallT;
        Light[] beams;
        const int Mask = ~(1 << 2);

        public bool IsBike { get { return type == "bicycle"; } }
        public bool IsMoto { get { return type == "motorcycle"; } }
        public bool Open { get { return IsBike || IsMoto; } }
        public int Wheels { get { return Open ? 2 : 4; } }
        public float SeatH { get { return IsBike ? 0.55f : IsMoto ? 0.45f : 0; } }
        public float MaxSpeed { get { switch (type) { case "coupe": return 32; case "sedan": return 28; case "motorcycle": return 30; case "suv": return 26; case "hatchback": return 25; case "pickup": return 24; case "van": return 22; case "armored": return 20; case "boxtruck": return 18; case "bicycle": return 9; default: return 24; } } }
        public float Accel { get { return IsBike ? 3f : IsMoto ? 10f : type == "boxtruck" || type == "armored" ? 5f : 7.5f; } }
        public float Burn { get { return IsMoto ? 0.012f : type == "boxtruck" || type == "armored" ? 0.05f : type == "suv" || type == "pickup" || type == "van" ? 0.035f : 0.026f; } }

        public static string TypeName(string t)
        {
            switch (t)
            {
                case "pickup": return "Xe bán tải (Pickup truck)";
                case "motorcycle": return "Xe máy (Motorcycle)";
                case "bicycle": return "Xe đạp (Bicycle)";
                case "suv": return "SUV";
                case "sedan": return "Sedan";
                case "hatchback": return "Hatchback";
                case "coupe": return "Coupe";
                case "armored": return "Xe bọc thép (Armored vehicle)";
                case "boxtruck": return "Xe tải thùng (Box truck)";
                case "van": return "Xe van";
                default: return t;
            }
        }
        public string Name { get { return TypeName(type); } }

        protected override void OnEnable() { radius = Open ? 1.8f : 3.4f; base.OnEnable(); }

        // ------------------------------------------------------------ spawning
        static readonly string[] Colors = { "#6f2a22", "#4a5459", "#7c7a72", "#2f3a44", "#5b5f4a", "#8a8679", "#3a3533", "#6d5a3c", "#c9c6bd", "#2a4a6a", "#8a2f2a", "#d8d4c8" };

        public static string RandomType(System.Random R, string zone = null)
        {
            double r = R.NextDouble();
            if (zone == "mil") return r < 0.4 ? "armored" : r < 0.8 ? "pickup" : "boxtruck";
            if (zone == "farm") return r < 0.6 ? "pickup" : r < 0.8 ? "suv" : "van";
            if (r < 0.22) return "sedan";
            if (r < 0.38) return "hatchback";
            if (r < 0.52) return "suv";
            if (r < 0.64) return "pickup";
            if (r < 0.72) return "coupe";
            if (r < 0.8) return "van";
            if (r < 0.85) return "boxtruck";
            if (r < 0.93) return "motorcycle";
            return "bicycle";
        }

        /// <summary>Creates a vehicle with a random condition. 'good' = starter quality.</summary>
        public static Vehicle Spawn(string type, Vector3 pos, float rot, string color, Transform parent, System.Random R, bool good = false, bool trunkLoot = true)
        {
            float L, W;
            if (color == null) color = type == "armored" ? "#4b5240" : Colors[R.Next(Colors.Length)];
            var go = Mesh(type, color, out L, out W).Make(type, parent);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, rot, 0);
            var v = go.AddComponent<Vehicle>();
            v.type = type; v.L = L; v.W = W;
            go.layer = 2;
            var bc = go.AddComponent<BoxCollider>();
            float h = type == "boxtruck" ? 3.2f : type == "van" ? 2.4f : type == "bicycle" || type == "motorcycle" ? 1.1f : 1.9f;
            bc.size = new Vector3(W, h, L); bc.center = new Vector3(0, h / 2 + 0.15f, 0);
            v.radius = v.Open ? 1.8f : 3.4f;
            System.Func<double, bool> ch = p => !good && R.NextDouble() < p;
            v.fuelCap = v.IsMoto ? 12 : v.IsBike ? 0 : type == "boxtruck" || type == "armored" ? 90 : 50;
            v.fuel = v.IsBike ? 0 : good ? v.fuelCap * 0.45f : (R.NextDouble() < 0.35 ? 0 : (float)(R.NextDouble() * 0.6) * v.fuelCap);
            v.engine = v.IsBike ? 100 : good ? 85 : (float)(25 + R.NextDouble() * 75);
            for (int i = 0; i < 4; i++) v.flat[i] = i < v.Wheels && ch(0.18);
            v.batteryDead = !v.IsBike && ch(0.35);
            v.fuelLeak = !v.IsBike && ch(0.12);
            v.exhaustBroken = !v.IsBike && ch(0.15);
            v.headlightBroken = !v.IsBike && ch(0.25);
            v.plugBad = v.IsMoto && ch(0.35);
            v.keyInside = !v.IsBike && R.NextDouble() < 0.22;
            // headlights
            if (!v.IsBike)
            {
                var ls = new List<Light>();
                for (int s = v.Open ? 0 : -1; s <= (v.Open ? 0 : 1); s += 2)
                {
                    var lg = new GameObject("Beam"); lg.transform.SetParent(go.transform, false);
                    lg.transform.localPosition = new Vector3(s * W * 0.32f, v.Open ? 1.0f : 0.95f, L / 2 + 0.1f);
                    lg.transform.localRotation = Quaternion.Euler(8, 0, 0);
                    var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 60; l.range = 38; l.intensity = 2.2f; l.color = new Color(1f, 0.95f, 0.82f); l.enabled = false;
                    ls.Add(l);
                    if (v.Open) break;
                }
                v.beams = ls.ToArray();
            }
            if (trunkLoot && !v.Open)
            {
                var tg = new GameObject("Trunk"); tg.transform.SetParent(go.transform, false);
                tg.transform.localPosition = new Vector3(0, 0.6f, -L / 2 - 1.0f);
                var t = tg.AddComponent<Lootable>(); t.lootType = "car"; t.label = type == "pickup" ? "Thùng xe bán tải" : type == "boxtruck" ? "Thùng hàng xe tải" : "Cốp xe (Trunk)"; t.locked = R.NextDouble() < 0.3;
                if (type == "boxtruck") t.flavor = "store"; if (type == "armored") t.flavor = "ammo";
                v.trunk = t;
            }
            // cheap culling when far away
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.015f, go.GetComponents<Renderer>()) });
            return v;
        }

        // ------------------------------------------------------------ meshes (low poly, like the reference renders)
        static void Wheel(MB mb, Material tire, Material rim, Vector3 c, float r, float w)
        {
            mb.Box(tire, Matrix4x4.TRS(c, Quaternion.identity, new Vector3(w, r * 2, r * 2) * 0.93f));
            mb.Box(tire, Matrix4x4.TRS(c, Quaternion.Euler(45, 0, 0), new Vector3(w, r * 2, r * 2) * 0.93f));
            mb.Box(rim, Matrix4x4.TRS(c + new Vector3(Mathf.Sign(c.x) * 0.02f, 0, 0), Quaternion.identity, new Vector3(w + 0.02f, r * 0.9f, r * 0.9f)));
        }

        public static MB Mesh(string type, string color, out float L, out float W)
        {
            var mb = new MB();
            var body = Mat.Get(N.Hex(color), 0.35f); var dark = Mat.Get("#1d1f21"); var glass = Mat.Get(N.Hex("#2a343b"), 0.8f);
            var chrome = Mat.Get("#8e8e8a"); var red = Mat.Emissive(N.Hex("#7a1712"), new Color(0.15f, 0.01f, 0f)); var lamp = Mat.Get("#e0dccb");
            var tire = Mat.Get("#202122"); var rim = Mat.Get("#9a9b98");
            if (type == "bicycle")
            {
                L = 1.75f; W = 0.6f;
                var fr = Mat.Get(N.Hex(color), 0.4f);
                Wheel(mb, tire, rim, new Vector3(0, 0.34f, 0.55f), 0.34f, 0.05f); Wheel(mb, tire, rim, new Vector3(0, 0.34f, -0.55f), 0.34f, 0.05f);
                mb.Seg(fr, new Vector3(0, 0.34f, -0.55f), new Vector3(0, 0.85f, -0.15f), 0.04f);
                mb.Seg(fr, new Vector3(0, 0.34f, -0.1f), new Vector3(0, 0.85f, -0.15f), 0.045f);
                mb.Seg(fr, new Vector3(0, 0.34f, -0.1f), new Vector3(0, 0.88f, 0.45f), 0.045f);
                mb.Seg(fr, new Vector3(0, 0.85f, -0.15f), new Vector3(0, 0.88f, 0.45f), 0.045f);
                mb.Seg(fr, new Vector3(0, 0.34f, 0.55f), new Vector3(0, 1.0f, 0.45f), 0.04f);
                mb.Seg(dark, new Vector3(-0.28f, 1.02f, 0.44f), new Vector3(0.28f, 1.02f, 0.44f), 0.035f);
                mb.Box(dark, new Vector3(0, 0.92f, -0.17f), new Vector3(0.14f, 0.05f, 0.26f));
                mb.Box(dark, new Vector3(0, 0.34f, -0.1f), new Vector3(0.12f, 0.12f, 0.12f));
                return mb;
            }
            if (type == "motorcycle")
            {
                L = 2.1f; W = 0.8f;
                Wheel(mb, tire, rim, new Vector3(0, 0.33f, 0.72f), 0.33f, 0.14f); Wheel(mb, tire, rim, new Vector3(0, 0.33f, -0.72f), 0.33f, 0.16f);
                mb.Box(body, new Vector3(0, 0.82f, 0.2f), new Vector3(0.34f, 0.28f, 0.6f));       // tank
                mb.Box(dark, new Vector3(0, 0.82f, -0.35f), new Vector3(0.3f, 0.12f, 0.62f));      // seat
                mb.Box(Mat.Get("#4a4c4e"), new Vector3(0, 0.5f, 0), new Vector3(0.3f, 0.35f, 0.55f)); // engine
                mb.Box(body, new Vector3(0, 0.7f, -0.72f), new Vector3(0.22f, 0.08f, 0.5f));       // rear fender
                mb.Seg(chrome, new Vector3(0, 0.33f, 0.72f), new Vector3(0, 1.05f, 0.5f), 0.06f);
                mb.Seg(dark, new Vector3(-0.38f, 1.08f, 0.48f), new Vector3(0.38f, 1.08f, 0.48f), 0.04f);
                mb.Box(lamp, new Vector3(0, 0.98f, 0.6f), new Vector3(0.18f, 0.16f, 0.08f));
                mb.Seg(chrome, new Vector3(0.17f, 0.4f, 0.1f), new Vector3(0.2f, 0.45f, -0.95f), 0.08f); // exhaust
                mb.Box(red, new Vector3(0, 0.78f, -1.0f), new Vector3(0.12f, 0.06f, 0.03f));
                return mb;
            }
            // ---- cars
            float len, wid = 2f, bodyH = 0.75f, cabH = 0.65f, cabLen, cabZ, ride = 0.85f, wr = 0.4f;
            switch (type)
            {
                case "hatchback": len = 3.9f; cabLen = 2.2f; cabZ = -0.55f; break;
                case "coupe": len = 4.3f; cabLen = 1.7f; cabZ = -0.25f; cabH = 0.55f; ride = 0.78f; break;
                case "suv": len = 4.7f; cabLen = 3.0f; cabZ = -0.55f; cabH = 0.85f; ride = 1.0f; wr = 0.45f; break;
                case "van": len = 5.0f; cabLen = 4.1f; cabZ = -0.4f; cabH = 1.2f; ride = 0.95f; break;
                case "boxtruck": len = 6.6f; cabLen = 1.9f; cabZ = 2.1f; cabH = 1.0f; ride = 1.1f; wid = 2.3f; wr = 0.5f; break;
                case "armored": len = 5.6f; cabLen = 3.6f; cabZ = -0.4f; cabH = 0.95f; ride = 1.15f; wid = 2.4f; wr = 0.55f; break;
                case "pickup": len = 5.2f; cabLen = 1.7f; cabZ = 0.75f; cabH = 0.85f; ride = 0.95f; wr = 0.45f; break;
                default: len = 4.5f; cabLen = 2.3f; cabZ = -0.2f; break;
            }
            L = len; W = wid;
            mb.Box(body, new Vector3(0, ride, 0), new Vector3(wid, bodyH, len));
            mb.Box(dark, new Vector3(0, ride - 0.4f, 0), new Vector3(wid - 0.1f, 0.25f, len - 0.2f));
            float cy = ride + bodyH / 2 + cabH / 2;
            if (type == "armored")
            {
                // sloped armour plates + slit windows + roof hatch
                mb.Box(body, Matrix4x4.TRS(new Vector3(0, cy - 0.05f, cabZ), Quaternion.identity, new Vector3(wid - 0.1f, cabH, cabLen)));
                mb.Box(body, Matrix4x4.TRS(new Vector3(0, ride + 0.2f, len / 2 - 0.35f), Quaternion.Euler(-35, 0, 0), new Vector3(wid, 0.12f, 1.1f)));
                mb.Box(glass, new Vector3(0, cy + 0.1f, cabZ + cabLen / 2 + 0.01f), new Vector3(wid - 0.6f, 0.22f, 0.05f));
                for (int s = -1; s <= 1; s += 2) mb.Box(glass, new Vector3(s * (wid / 2 - 0.04f), cy + 0.1f, cabZ + 0.6f), new Vector3(0.05f, 0.18f, 0.7f));
                mb.Cyl(body, new Vector3(0, cy + cabH / 2 - 0.05f, cabZ - 0.3f), 0.45f, 0.4f, 0.25f, 8);
                mb.Box(dark, new Vector3(0, ride, len / 2 + 0.08f), new Vector3(wid, 0.25f, 0.15f));
            }
            else
            {
                mb.Box(body, new Vector3(0, cy, cabZ), new Vector3(wid - 0.15f, cabH, cabLen));
                mb.Box(glass, new Vector3(0, cy + 0.02f, cabZ + cabLen / 2 + 0.01f), new Vector3(wid - 0.3f, cabH * 0.72f, 0.05f));
                if (type != "boxtruck" && type != "pickup" && type != "van") mb.Box(glass, new Vector3(0, cy + 0.02f, cabZ - cabLen / 2 - 0.01f), new Vector3(wid - 0.3f, cabH * 0.7f, 0.05f));
                else if (type == "pickup") mb.Box(glass, new Vector3(0, cy + 0.02f, cabZ - cabLen / 2 - 0.01f), new Vector3(wid - 0.3f, cabH * 0.6f, 0.05f));
                float gl = type == "van" ? 1.3f : type == "boxtruck" || type == "pickup" ? cabLen - 0.5f : cabLen - 0.3f;
                float gz = type == "van" ? cabZ + cabLen / 2 - 0.8f : cabZ;
                for (int s = -1; s <= 1; s += 2) mb.Box(glass, new Vector3(s * (wid / 2 - 0.07f), cy + 0.03f, gz), new Vector3(0.05f, cabH * 0.65f, gl));
            }
            if (type == "pickup")
            {
                for (int s = -1; s <= 1; s += 2) mb.Box(body, new Vector3(s * (wid / 2 - 0.06f), ride + 0.6f, -1.35f), new Vector3(0.12f, 0.45f, 2.4f));
                mb.Box(body, new Vector3(0, ride + 0.6f, -len / 2 + 0.06f), new Vector3(wid, 0.45f, 0.12f));
            }
            if (type == "boxtruck")
            {
                mb.Box(Mat.Get("#e6e3dc"), new Vector3(0, ride + 1.55f, -0.95f), new Vector3(wid + 0.1f, 2.6f, 4.5f));
                mb.Box(Mat.Get("#9a9890"), new Vector3(0, ride + 1.55f, -3.21f), new Vector3(wid, 2.5f, 0.04f));
            }
            if (type == "suv" || type == "van") mb.Box(dark, new Vector3(0, cy + cabH / 2 + 0.04f, cabZ), new Vector3(wid - 0.4f, 0.06f, cabLen * 0.7f));
            for (int i = -1; i <= 1; i += 2)
            {
                mb.Box(red, new Vector3(i * (wid / 2 - 0.25f), ride + 0.15f, -len / 2 - 0.02f), new Vector3(0.25f, 0.3f, 0.05f));
                mb.Box(lamp, new Vector3(i * (wid / 2 - 0.3f), ride + 0.1f, len / 2 + 0.02f), new Vector3(0.35f, 0.22f, 0.05f));
            }
            mb.Box(chrome, new Vector3(0, ride - 0.25f, len / 2 + 0.06f), new Vector3(wid, 0.18f, 0.12f));
            mb.Box(chrome, new Vector3(0, ride - 0.25f, -len / 2 - 0.06f), new Vector3(wid, 0.18f, 0.12f));
            mb.Seg(Mat.Get("#4a4c4e"), new Vector3(wid * 0.3f, ride - 0.42f, -len / 2 + 0.6f), new Vector3(wid * 0.3f, ride - 0.45f, -len / 2 - 0.12f), 0.08f);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Wheel(mb, tire, rim, new Vector3(i * (wid / 2 - 0.05f), wr, j * len * 0.32f), wr, 0.32f);
            return mb;
        }

        // ------------------------------------------------------------ interaction
        public bool CanStart(Player p, out string why)
        {
            why = null;
            if (IsBike) return true;
            if (!(keyInside || hotwired || p.inv.Has("key"))) { why = "Không có chìa khóa. Nối dây (Screwdriver + Pliers) trong bảng xe [G]."; return false; }
            if (batteryDead) { why = "Ắc quy hết điện - thay Car battery."; return false; }
            if (engine <= 0) { why = "Động cơ hỏng nặng - sửa bằng Wrench + Scrap metal."; return false; }
            if (fuel <= 0) { why = "Hết xăng - đổ xăng bằng Gas can."; return false; }
            return true;
        }

        public override string Prompt(Player p)
        {
            string why;
            bool ok = CanStart(p, out why);
            return (ok ? "[E] " + (Open ? "Lên " : "Lái ") + Name : Name + " - " + why) + "   [G] Tình trạng xe";
        }

        public override void Use(Player p)
        {
            string why;
            if (!CanStart(p, out why))
            {
                p.Msg(why);
                return;
            }
            p.EnterVehicle(this);
        }

        public override string Prompt2(Player p) { return "state"; }
        public override void Use2(Player p) { GameUI.I.OpenVehicle(this); }

        public void SetLights(bool on)
        {
            lightsOn = on && !headlightBroken;
            if (beams != null) foreach (var b in beams) if (b != null) b.enabled = lightsOn && (running || IsMoto);
        }

        /// <summary>Starts the engine; returns false (with a message) when it does not start.</summary>
        public bool StartEngine(Player p)
        {
            string why;
            if (!CanStart(p, out why)) { p.Msg(why); return false; }
            if (IsBike) { running = true; return true; }
            float fail = (engine < 35 ? 0.45f : 0.05f) + (plugBad ? 0.5f : 0);
            if (Random.value < fail) { p.Msg("Động cơ khục khặc rồi tắt... thử lại (E)."); SFX.Play("click", transform.position); return false; }
            running = true; SetLights(lightsOn);
            Spawner.Noise(transform.position, exhaustBroken ? 45 : 25);
            return true;
        }

        public void Drive(float thr, float steer, bool brake, float dt, Player p)
        {
            bumpCd -= dt; stallT -= dt;
            if (!IsBike && running)
            {
                fuel -= dt * Burn * (0.25f + Mathf.Abs(thr));
                if (fuel <= 0) { fuel = 0; running = false; p.Msg("Xe hết xăng!"); }
                // Engine -> Stall; motorcycle Spark plug -> Stall
                float stall = (engine < 35 ? 0.04f : 0) + (plugBad ? 0.05f : 0);
                if (stallT <= 0 && Random.value < stall * dt * 3) { running = false; stallT = 2; p.Msg("Xe chết máy (Stall)! Nhấn Shift để khởi động lại."); SFX.Play("click", transform.position); }
            }
            if (IsBike)
            {
                // Gameplay note: pedalling -0.2% stamina/s, coasting on the bike +1%/s
                if (thr != 0) { if (p.stamina > 0.2f) p.stamina -= dt * 0.2f; else thr *= 0.3f; }
                else if (!p.Starving) p.stamina = Mathf.Min(100, p.stamina + dt * 1f);
            }
            else if (!running) thr = 0;
            int flats = 0; for (int i = 0; i < Wheels; i++) if (flat[i]) flats++;
            float vmax = MaxSpeed * (flats > 0 ? 0.45f : 1) * (engine < 35 ? 0.75f : 1);
            if (thr > 0) speed += (speed < 0 ? 16f : Accel) * dt;
            else if (thr < 0) speed -= (speed > 0 ? 16f : 5f) * dt;
            else speed = Mathf.MoveTowards(speed, 0, 3f * dt);
            if (brake) speed = Mathf.MoveTowards(speed, 0, 22f * dt);
            speed = Mathf.Clamp(speed, -6f, vmax);
            if (flats > 0) steer += 0.25f * Mathf.Sign(flat[0] || flat[1] ? -1 : 1) * Mathf.Clamp01(Mathf.Abs(speed) / 8f);
            float yaw = transform.eulerAngles.y + steer * (Open ? 80f : 60f) * dt * Mathf.Clamp(speed / 6f, -1f, 1f);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 pos = transform.position;
            Vector3 next = pos + fwd * speed * dt;
            RaycastHit hit;
            float dir = Mathf.Sign(speed);
            if (Mathf.Abs(speed) > 0.05f && Physics.SphereCast(pos + Vector3.up * 1.0f, Mathf.Min(W * 0.42f, 0.85f), fwd * dir, out hit, L * 0.4f + Mathf.Abs(speed) * dt, Mask, QueryTriggerInteraction.Ignore))
            {
                bool soft = hit.collider.GetComponentInParent<IDamageable>() != null;
                if (!soft && !hit.collider.transform.IsChildOf(transform))
                {
                    if (bumpCd <= 0 && Mathf.Abs(speed) > 6)
                    {
                        SFX.Play("hit", hit.point);
                        p.Hurt(Mathf.Abs(speed) * (Open ? 1.2f : 0.4f), "Va chạm");
                        engine = Mathf.Max(0, engine - Mathf.Abs(speed) * 0.8f);
                        if (Random.value < 0.4f) headlightBroken = !IsBike;
                        if (Random.value < 0.2f) flat[Random.Range(0, Wheels)] = true;
                        if (Random.value < 0.15f && !IsBike) fuelLeak = true;
                        if (headlightBroken) SetLights(false);
                        bumpCd = 1;
                        if (Open && Mathf.Abs(speed) > 10) { p.Msg("Ngã xe!"); speed = 0; p.ExitVehicle(); return; }
                    }
                    speed = -speed * 0.25f;
                    next = pos;
                }
            }
            if (World.H(next.x, next.z) < 0.15f || Mathf.Abs(next.x) > World.Half - 5 || Mathf.Abs(next.z) > World.Half - 5) { speed = 0; next = pos; }
            float half = Mathf.Min(L / 2, 2f);
            float hf = World.H(next.x + fwd.x * half, next.z + fwd.z * half), hb = World.H(next.x - fwd.x * half, next.z - fwd.z * half);
            Vector3 r = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            float hr = World.H(next.x + r.x, next.z + r.z), hl = World.H(next.x - r.x, next.z - r.z);
            next.y = Mathf.Max((hf + hb) / 2, World.H(next.x, next.z)) + 0.02f;
            if (World.NearRoad(next.x, next.z, 0)) next.y += 0.17f;
            float pitch = Mathf.Atan2(hf - hb, half * 2) * Mathf.Rad2Deg, roll = Open ? -steer * Mathf.Clamp01(Mathf.Abs(speed) / 10f) * 14f : Mathf.Atan2(hr - hl, 2f) * Mathf.Rad2Deg;
            transform.position = next;
            transform.rotation = Quaternion.Euler(-pitch, yaw, roll);
        }

        void Update()
        {
            if (fuelLeak && fuel > 0) fuel = Mathf.Max(0, fuel - Time.deltaTime * 0.01f);
        }

        // ------------------------------------------------------------ repairs (vehicle panel)
        public class Job { public string part, state, action, need; public bool ok, bad; public System.Action<Player> run; }

        public List<Job> Jobs(Player p)
        {
            var l = new List<Job>();
            var inv = p.inv;
            for (int i = 0; i < Wheels; i++)
            {
                int k = i;
                string nm = Open ? (i == 0 ? "Lốp trước" : "Lốp sau") : (new[] { "Lốp trước trái", "Lốp trước phải", "Lốp sau trái", "Lốp sau phải" })[i];
                if (!flat[i]) { l.Add(new Job { part = nm, state = "Tốt" }); continue; }
                bool can = IsBike ? (inv.Has("duct_tape") || inv.Has("spare_tire")) : inv.Has("spare_tire") && (Open || inv.Has("jack"));
                l.Add(new Job
                {
                    part = nm, state = "Thủng (Puncture)", bad = true, action = IsBike ? "Vá lốp" : "Thay lốp", ok = can,
                    need = IsBike ? "Duct tape hoặc Spare tire" : Open ? "Spare tire" : "Jack + Spare tire",
                    run = pl => { if (IsBike && pl.inv.Has("duct_tape")) pl.inv.Remove("duct_tape"); else pl.inv.Remove("spare_tire"); flat[k] = false; pl.Msg("Đã " + (IsBike ? "vá" : "thay") + " " + nm.ToLower() + "."); }
                });
            }
            if (IsBike) return l;
            l.Add(new Job
            {
                part = "Động cơ (Engine)", state = engine <= 0 ? "Hỏng" : engine < 35 ? "Hay chết máy (Stall) " + Mathf.RoundToInt(engine) + "%" : Mathf.RoundToInt(engine) + "%",
                bad = engine < 35, action = engine < 100 ? "Sửa" : null, ok = inv.Has("wrench") && inv.Has("scrap_metal"), need = "Wrench + Scrap metal",
                run = pl => { pl.inv.Remove("scrap_metal"); engine = Mathf.Min(100, engine + 35); pl.Msg("Sửa động cơ: " + Mathf.RoundToInt(engine) + "%"); }
            });
            l.Add(new Job
            {
                part = "Ắc quy (Car battery)", state = batteryDead ? "Hết điện (Dead)" : "Tốt", bad = batteryDead, action = batteryDead ? "Thay ắc quy" : null,
                ok = inv.Has("car_battery") && inv.Has("pliers"), need = "Car battery + Pliers",
                run = pl => { pl.inv.Remove("car_battery"); batteryDead = false; pl.Msg("Đã thay ắc quy."); }
            });
            l.Add(new Job
            {
                part = "Bình xăng (Fuel tank)", state = fuel.ToString("0.0") + " / " + fuelCap + " L" + (fuelLeak ? " - RÒ RỈ (Fuel leak)" : ""), bad = fuelLeak || fuel <= 0,
                action = fuelLeak ? "Vá chỗ rò" : null, ok = inv.Has("duct_tape"), need = "Duct tape",
                run = pl => { pl.inv.Remove("duct_tape"); fuelLeak = false; pl.Msg("Đã vá bình xăng."); }
            });
            var can2 = GasCan(inv);
            l.Add(new Job
            {
                part = "Đổ xăng", state = can2 != null ? "Gas can: " + can2.charge.ToString("0.0") + " L" : "Không có Gas can có xăng", action = fuel < fuelCap ? "Đổ xăng" : null,
                ok = can2 != null, need = "Gas can (bơm ở trạm xăng)",
                run = pl => { var c = GasCan(pl.inv); if (c == null) return; float t = Mathf.Min(c.charge, fuelCap - fuel); c.charge -= t; fuel += t; pl.Msg("Đổ " + t.ToString("0.0") + " L xăng vào xe (" + fuel.ToString("0") + "/" + fuelCap + " L)."); }
            });
            l.Add(new Job
            {
                part = "Ống xả (Exhaust pipe)", state = exhaustBroken ? "Thủng - rất ồn" : "Tốt", bad = exhaustBroken, action = exhaustBroken ? "Sửa" : null,
                ok = inv.Has("wrench") && inv.Has("scrap_metal"), need = "Wrench + Scrap metal",
                run = pl => { pl.inv.Remove("scrap_metal"); exhaustBroken = false; pl.Msg("Đã sửa ống xả."); }
            });
            l.Add(new Job
            {
                part = "Đèn pha (Headlight)", state = headlightBroken ? "Vỡ (Broken)" : "Tốt", bad = headlightBroken, action = headlightBroken ? "Thay bóng" : null,
                ok = inv.Has("light_bulb"), need = "Light bulb",
                run = pl => { pl.inv.Remove("light_bulb"); headlightBroken = false; pl.Msg("Đã thay bóng đèn pha."); }
            });
            if (IsMoto)
                l.Add(new Job
                {
                    part = "Bugi (Spark plug)", state = plugBad ? "Hỏng - hay chết máy" : "Tốt", bad = plugBad, action = plugBad ? "Thay bugi" : null,
                    ok = inv.Has("spark_plug") && inv.Has("wrench"), need = "Spark plug + Wrench",
                    run = pl => { pl.inv.Remove("spark_plug"); plugBad = false; pl.Msg("Đã thay bugi."); }
                });
            bool key = keyInside || hotwired || inv.Has("key");
            l.Add(new Job
            {
                part = "Khởi động", state = keyInside ? "Chìa khóa cắm sẵn" : hotwired ? "Đã nối dây" : inv.Has("key") ? "Có chìa khóa" : "Không có chìa", bad = !key,
                action = key ? null : "Nối dây", ok = inv.Has("screwdriver") && inv.Has("pliers"), need = "Screwdriver + Pliers",
                run = pl => { if (Random.value < 0.75f) { hotwired = true; pl.Msg("Nối dây thành công!"); } else { pl.Msg("Nối dây thất bại, thử lại."); } }
            });
            if (trunk != null) l.Add(new Job { part = "Cốp xe (Trunk)", state = trunk.locked ? "Bị khóa" : "Mở được", action = "Mở cốp", ok = true, run = pl => trunk.Use(pl) });
            return l;
        }

        public static ItemStack GasCan(Inventory inv)
        {
            foreach (var s in inv.items) if (s.id == "gas_can" && s.charge > 0.05f) return s;
            foreach (var kv in inv.eq) if (kv.Value != null && kv.Value.id == "gas_can" && kv.Value.charge > 0.05f) return kv.Value;
            return null;
        }
    }

    /// <summary>Gas pump: fills Gas cans (and a vehicle parked next to it).</summary>
    public class GasPump : Interactable
    {
        public float left = 120;
        protected override void OnEnable() { radius = 1.8f; base.OnEnable(); }
        Vehicle Near(Player p)
        {
            Vehicle best = null; float bd = 7;
            foreach (var i in All) { var v = i as Vehicle; if (v != null && !v.IsBike && (v.transform.position - transform.position).magnitude < bd) { best = v; bd = (v.transform.position - transform.position).magnitude; } }
            return best;
        }
        public override string Prompt(Player p)
        {
            if (left <= 0) return "Cây xăng - đã cạn";
            bool can = false; foreach (var s in p.inv.items) if (s.id == "gas_can" && s.charge < 10) can = true;
            var v = Near(p);
            return (can ? "[E] Bơm xăng vào Gas can" : "Cây xăng (cần Gas can để chứa)") + (v != null ? "   [G] Đổ xăng cho " + v.Name : "") + "  - còn ~" + Mathf.RoundToInt(left) + " L";
        }
        public override void Use(Player p)
        {
            foreach (var s in p.inv.items)
                if (s.id == "gas_can" && s.charge < 10 && left > 0)
                {
                    float t = Mathf.Min(10 - s.charge, left); s.charge += t; left -= t;
                    p.Msg("Bơm " + t.ToString("0.0") + " L xăng vào Gas can (" + s.charge.ToString("0") + "/10 L).");
                    SFX.Play("eat", transform.position, 0.5f);
                    return;
                }
            p.Msg(left <= 0 ? "Cây xăng đã cạn." : "Cần một Gas can chưa đầy.");
        }
        public override string Prompt2(Player p) { return Near(p) != null && left > 0 ? "fuel" : null; }
        public override void Use2(Player p)
        {
            var v = Near(p); if (v == null) return;
            float t = Mathf.Min(v.fuelCap - v.fuel, left); v.fuel += t; left -= t;
            p.Msg("Đổ " + t.ToString("0.0") + " L xăng cho " + v.Name + " (" + v.fuel.ToString("0") + "/" + v.fuelCap + " L)." + (v.fuelLeak ? " Bình xăng đang rò rỉ!" : ""));
        }
    }
}
