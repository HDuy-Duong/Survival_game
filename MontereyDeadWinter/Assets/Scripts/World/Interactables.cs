using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        public float radius = 2.2f;
        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }
        public virtual Vector3 Pos { get { return transform.position; } }
        public abstract string Prompt(Player p);
        public abstract void Use(Player p);
        public virtual string Prompt2(Player p) { return null; }
        public virtual void Use2(Player p) { }

        /// <summary>Closest usable thing on the same floor and not behind a wall.</summary>
        public static Interactable Nearest(Vector3 p)
        {
            Interactable best = null; float bd = 0;
            Vector3 eye = p + Vector3.up * 1.2f;
            foreach (var i in All)
            {
                if (i == null) continue;
                var q = i.Pos;
                float d = new Vector2(q.x - p.x, q.z - p.z).magnitude - i.radius;
                if (d >= 0 || q.y - p.y > 2.2f || p.y - q.y > 1.6f) continue;
                if (best != null && d >= bd) continue;
                Vector3 to = q + Vector3.up * 0.15f - eye;
                RaycastHit h;
                if (to.magnitude > 0.8f && Physics.Raycast(eye, to.normalized, out h, to.magnitude - 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(i.transform) && h.collider.GetComponentInParent<Vehicle>() == null && h.collider.GetComponentInParent<Lootable>() != i) continue;
                best = i; bd = d;
            }
            return best;
        }
    }

    /// <summary>
    /// Storage: any searchable container — furniture (wardrobe, dresser, fridge...), boxes (crate, cardboard, ammo, tool box),
    /// bags left on the floor, car trunks and corpses (animal, zomboid, human, player).
    /// </summary>
    public class Lootable : Interactable
    {
        public string lootType = "house", label = "Thùng đồ", flavor;
        public bool locked;
        public List<ItemStack> items;

        public static string StorageName(string kind)
        {
            switch (kind)
            {
                case "crate": return "Thùng gỗ (Crate)";
                case "ammo_box": return "Hộp đạn (Ammo box)";
                case "cardboard": return "Thùng các-tông (Cardboard box)";
                case "toolbox": return "Hộp đồ nghề (Tool box)";
                case "wardrobe": return "Tủ quần áo (Wardrobe)";
                case "locker": return "Tủ cá nhân (Wardrobe)";
                case "dresser": return "Tủ ngăn kéo (Dresser)";
                case "medcab": return "Tủ thuốc (Dresser)";
                case "sack": return "Bao tải (Sack)";
                case "medical_bag": return "Túi y tế (Medical bag)";
                case "rucksack": return "Ba lô (Rucksack)";
                case "school_bag": return "Cặp sách (School bag)";
                case "shoulder_strap": return "Túi đeo vai (Shoulder strap)";
                case "tactical_backpack": return "Ba lô chiến thuật (Tactical backpack)";
                case "hiking_backpack": return "Ba lô leo núi (Hiking backpack)";
                case "chest": return "Rương (Chest)";
                case "fridge": return "Tủ lạnh (Fridge)";
                case "shelf": return "Kệ hàng";
                case "rack": return "Giá để đồ";
                case "car": return "Cốp xe";
                case "human": return "Xác người";
                case "zombie": return "Xác zombie";
                case "player": return "Xác của bạn";
                default: return "Thùng đồ";
            }
        }

        static bool IsBag(string k) { return k == "medical_bag" || k == "rucksack" || k == "school_bag" || k == "shoulder_strap" || k == "tactical_backpack" || k == "hiking_backpack"; }

        public void EnsureRolled()
        {
            if (items != null) return;
            int min = 1, max = 4;
            switch (lootType)
            {
                case "armory": case "ammo": case "ammo_box": case "chest": min = 2; max = 5; break;
                case "zombie": min = 0; max = 2; break;
                case "fridge": case "shelf": case "wardrobe": case "rack": min = 2; max = 5; break;
                case "cardboard": case "sack": case "toolbox": min = 1; max = 3; break;
            }
            items = DB.Roll(lootType, min, max);
            if (flavor != null && flavor != lootType && Random.value < 0.6f) items.AddRange(DB.Roll(flavor, 0, 2));
            // a bag left on the floor can be taken too
            if (IsBag(lootType) && Random.value < 0.75f) items.Add(ItemStack.New(lootType));
            if (lootType == "fridge") foreach (var s in items) if (s.Def.spoil > 0) s.age = Mathf.Max(s.age, s.Def.spoil * Random.Range(0.3f, 1.1f));
            for (int i = items.Count - 1; i >= 0; i--) if (items[i].Def.spoil > 0 && items[i].age >= items[i].Def.spoil) { items[i] = ItemStack.New("rotten", items[i].q); }
        }

        public override string Prompt(Player p)
        {
            if (locked)
            {
                string tool = p.inv.Has("lockpick") ? "Lockpick" : p.inv.Has("crowbar") ? "Crowbar (ồn)" : (p.inv.Has("screwdriver") && lootType == "car") ? "Screwdriver" : null;
                return tool != null ? "[E] Mở khóa " + label + " bằng " + tool : label + " (bị khóa - cần Lockpick / Crowbar" + (lootType == "car" ? " / Screwdriver" : "") + ")";
            }
            bool empty = items != null && items.Count == 0;
            return "[E] Lục soát: " + label + (empty ? " (trống)" : "");
        }

        public override void Use(Player p)
        {
            if (locked)
            {
                if (p.inv.Has("lockpick")) { locked = false; p.Msg("Đã mở khóa " + label + "."); if (Random.value < 0.25f) { p.inv.Remove("lockpick"); p.Msg("Lockpick bị gãy!"); } }
                else if (p.inv.Has("crowbar")) { locked = false; p.Msg("Cạy mở " + label + " - tiếng ồn thu hút zombie!"); Spawner.Noise(transform.position, 35); }
                else if (p.inv.Has("screwdriver") && lootType == "car") { locked = false; p.Msg("Dùng tua vít mở cốp xe."); }
                else { p.Msg("Bị khóa."); return; }
            }
            EnsureRolled();
            GameUI.I.OpenLoot(this);
        }
    }

    /// <summary>Fallen tree: gives Wood (more with Axe or Saw).</summary>
    public class WoodSource : Interactable
    {
        public int wood = 4;
        protected override void OnEnable() { radius = 3.2f; base.OnEnable(); }
        public override string Prompt(Player p)
        {
            if (wood <= 0) return "Cây đổ (đã hết gỗ)";
            bool tool = p.inv.Has("axe") || p.inv.Has("saw");
            return "[E] Lấy gỗ từ cây đổ" + (tool ? " (có rìu/cưa: x2)" : " (tay không: chậm, ít)");
        }
        public override void Use(Player p)
        {
            if (wood <= 0) return;
            bool tool = p.inv.Has("axe") || p.inv.Has("saw");
            int n = Mathf.Min(wood, tool ? 2 : 1);
            wood -= n;
            p.inv.Add("wood", n);
            p.stamina = Mathf.Max(0, p.stamina - (tool ? 10 : 25));
            p.Msg("+" + n + " Wood" + (tool ? "" : " (tìm Axe hoặc Saw để lấy nhanh hơn)"));
            SFX.Play("chop", transform.position);
        }
    }

    /// <summary>Lake: unfiltered (dirty) water, unlimited.</summary>
    public class WaterSource : Interactable
    {
        public override string Prompt(Player p)
        {
            return "[E] Uống nước hồ (chưa lọc)" + (p.HasFillable() ? "   [G] Lấy nước vào đồ chứa" : "");
        }
        public override void Use(Player p)
        {
            p.thirst = Mathf.Min(100, p.thirst + 25);
            p.Hurt(6, "Nước bẩn");
            p.Msg("Uống nước hồ: +25 nước, -6 máu (nước bẩn). Đun sôi bằng bếp / lửa trại để an toàn.");
        }
        public override string Prompt2(Player p) { return p.HasFillable() ? "fill" : null; }
        public override void Use2(Player p) { p.FillContainers(false, 9999, "hồ"); }
    }

    /// <summary>Water tank (rain water, limited, clean), well (unlimited, clean) or a sink with a little water left in the pipes.</summary>
    public class WaterTap : Interactable
    {
        public string kind = "tank"; public int left = 10;
        string Name { get { return kind == "well" ? "Giếng nước (Well)" : kind == "sink" ? "Vòi nước (còn sót trong ống)" : "Bồn chứa nước (Water tank)"; } }
        public override string Prompt(Player p)
        {
            if (left <= 0) return Name + " - đã cạn";
            return "[E] Uống: " + Name + (kind != "well" ? " (còn " + left + " lượt)" : "") + (p.HasFillable() ? "   [G] Lấy nước" : "");
        }
        public override void Use(Player p)
        {
            if (left <= 0) { p.Msg(Name + " đã cạn."); return; }
            left--;
            p.thirst = Mathf.Min(100, p.thirst + 30);
            p.Msg("Uống nước sạch: +30 nước.");
            SFX.Play("eat", transform.position);
        }
        public override string Prompt2(Player p) { return left > 0 && p.HasFillable() ? "fill" : null; }
        public override void Use2(Player p) { if (left > 0) left -= p.FillContainers(true, left, kind == "well" ? "giếng" : kind == "sink" ? "vòi" : "bồn"); }
    }

    /// <summary>Plastic sheeting laid out in the open: catches clean rain water while it rains.</summary>
    public class RainCollector : Interactable
    {
        public int water; const int Cap = 8; float acc;

        public static RainCollector Create(Vector3 pos, float yaw)
        {
            var mb = new MB();
            var blue = Mat.Get(N.Hex("#3f6f9a"), 0.7f);
            mb.Box(blue, new Vector3(0, 0.05f, 0), new Vector3(1.8f, 0.04f, 1.8f));
            for (int i = 0; i < 4; i++) mb.Box(Mat.Get("#6b5a44"), new Vector3(i < 2 ? -0.9f : 0.9f, 0.2f, i % 2 == 0 ? -0.9f : 0.9f), new Vector3(0.06f, 0.4f, 0.06f));
            var go = mb.Make("RainCollector", World.Root);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var c = go.AddComponent<RainCollector>(); c.radius = 2f;
            var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(w.GetComponent<Collider>());
            w.transform.SetParent(go.transform, false); w.transform.localPosition = new Vector3(0, 0.08f, 0); w.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
            w.GetComponent<MeshRenderer>().sharedMaterial = Mat.Get(N.Hex("#9fc4dc"), 0.9f);
            c.puddle = w.transform;
            return c;
        }
        Transform puddle;

        void Update()
        {
            if (DayNight.I == null || !DayNight.I.Raining || water >= Cap) return;
            acc += Time.deltaTime * DayNight.I.Rain;
            if (acc > 20f) { acc = 0; water++; }
            float k = water / (float)Cap;
            if (puddle != null) puddle.localScale = new Vector3(1.6f * k + 0.01f, 0.01f, 1.6f * k + 0.01f);
        }

        public override string Prompt(Player p)
        {
            if (water <= 0) return "Tấm nhựa hứng mưa (chưa có nước" + (DayNight.I != null && DayNight.I.Raining ? " - đang hứng..." : " - chờ trời mưa") + ")   [E] Thu lại";
            return "[E] Uống nước mưa (còn " + water + ")" + (p.HasFillable() ? "   [G] Lấy nước sạch" : "");
        }
        public override void Use(Player p)
        {
            if (water <= 0) { p.inv.Add("plastic_sheeting"); p.Msg("Đã thu lại Plastic sheeting."); Destroy(gameObject); return; }
            water--; p.thirst = Mathf.Min(100, p.thirst + 25); p.Msg("Uống nước mưa sạch: +25 nước.");
            if (puddle != null) puddle.localScale = new Vector3(1.6f * water / Cap + 0.01f, 0.01f, 1.6f * water / Cap + 0.01f);
        }
        public override string Prompt2(Player p) { return water > 0 && p.HasFillable() ? "fill" : null; }
        public override void Use2(Player p) { if (water > 0) water -= p.FillContainers(true, water, "tấm nhựa hứng mưa"); }
    }

    /// <summary>Cooking station: Oven, Microwave, Stove (indoors) or Campfire. Cooks raw meat and boils water.</summary>
    public class CookStation : Interactable
    {
        public string kind = "stove";
        public string Name
        {
            get
            {
                switch (kind) { case "oven": return "Lò nướng (Oven)"; case "microwave": return "Lò vi sóng (Microwave)"; case "campfire": return "Lửa trại (Campfire)"; default: return "Bếp ga (Stove)"; }
            }
        }
        public static CookStation NearestTo(Vector3 p)
        {
            CookStation best = null; float bd = 3.2f;
            foreach (var i in All)
            {
                var c = i as CookStation;
                if (c == null) continue;
                float d = (c.transform.position - p).magnitude;
                if (d < bd && Mathf.Abs(c.transform.position.y - p.y) < 2.2f) { best = c; bd = d; }
            }
            return best;
        }
        public static bool Near(Vector3 p) { return NearestTo(p) != null; }
        public override string Prompt(Player p) { return "[E] " + Name + ": nấu thịt / đun sôi nước (mở Túi đồ)"; }
        public override void Use(Player p) { GameUI.I.ToggleInventory(true); }
    }

    /// <summary>Campfire built from 3 Wood + Lighter/Matches.</summary>
    public class Campfire : CookStation
    {
        public float life = 240f;
        Light l; Transform flames;

        public static Campfire Create(Vector3 pos)
        {
            var mb = new MB();
            for (int i = 0; i < 6; i++) mb.Box(Mat.Get("#3e322b"), Matrix4x4.TRS(new Vector3(0, 0.15f, 0), Quaternion.Euler(0, i * 60, 70), new Vector3(0.12f, 1.1f, 0.12f)));
            for (int i = 0; i < 8; i++) mb.Box(Mat.Get("#5d6064"), new Vector3(Mathf.Cos(i * 0.785f) * 0.7f, 0.1f, Mathf.Sin(i * 0.785f) * 0.7f), new Vector3(0.3f, 0.22f, 0.3f), i * 30);
            var go = mb.Make("Campfire", null);
            go.transform.position = pos;
            var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(f.GetComponent<Collider>());
            f.transform.SetParent(go.transform, false);
            f.transform.localPosition = new Vector3(0, 0.45f, 0);
            f.transform.localScale = new Vector3(0.35f, 0.6f, 0.35f);
            f.GetComponent<MeshRenderer>().sharedMaterial = Mat.Emissive(new Color(1f, 0.5f, 0.15f), new Color(1.6f, 0.6f, 0.1f));
            var c = go.AddComponent<Campfire>();
            c.kind = "campfire";
            c.flames = f.transform;
            var lg = new GameObject("FireLight"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0, 1.2f, 0);
            c.l = lg.AddComponent<Light>(); c.l.type = LightType.Point; c.l.range = 12; c.l.color = new Color(1f, 0.6f, 0.3f); c.l.intensity = 2.2f;
            c.radius = 3f;
            return c;
        }

        void Update()
        {
            life -= Time.deltaTime;
            float k = 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 6, 0);
            if (l != null) l.intensity = 2.2f * k * Mathf.Clamp01(life / 20f);
            if (flames != null) { flames.localScale = new Vector3(0.35f, 0.6f * k, 0.35f) * Mathf.Clamp01(life / 20f + 0.2f); flames.Rotate(0, 200 * Time.deltaTime, 0); }
            if (DayNight.I != null && DayNight.I.Raining) life -= Time.deltaTime * 1.5f;
            if (life <= 0) Destroy(gameObject);
        }

        public override string Prompt(Player p) { return "[E] Lửa trại: nấu thịt / đun nước (mở Túi đồ) - còn " + Mathf.CeilToInt(life) + "s"; }
    }
}
