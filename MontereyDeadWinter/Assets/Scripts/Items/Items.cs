using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    public enum Cat { Food, Drink, Med, Melee, Ranged, Throw, Ammo, Tool, Equip, Mat, Repair, Misc }

    /// <summary>Static definition of an item (from the design mind-map).</summary>
    public class ItemDef
    {
        public string id, name; public Cat cat; public float w;
        // consumables
        public float hunger, thirst, hp, stam, heal, spoil; // spoil = game hours until rotten (0 = never)
        public string cookTo, openTo, emptyTo, boilTo; public bool needOpener, raw, dirty;
        // melee
        public float dmg, range, cd; public int dur; public bool blade, handle;
        // ranged
        public string ammo; public int mag, pellets = 1; public bool auto; public float spread, noise;
        // throwables
        public string throwKind; public float radius;
        // equipment
        public string slot; public float armor, cap, speed;
        // misc
        public float repair; public int repairKind; // 0 any, 1 blade, 2 handle
        public bool light; public int uses;
        // water containers: portions of water it holds; metal = can be boiled on a stove/fire (not in a microwave)
        public int waterCap; public bool metal;
        public string desc;

        public bool Stackable { get { return spoil <= 0 && dur <= 0 && mag <= 0 && uses <= 0 && !light && waterCap <= 0; } }
        public bool IsWeapon { get { return cat == Cat.Melee || cat == Cat.Ranged || cat == Cat.Throw; } }

        public ItemDef Food(float h, float t = 0, float hpv = 0) { hunger = h; thirst = t; hp = hpv; return this; }
        public ItemDef Spoil(float hours) { spoil = hours; return this; }
        public ItemDef Melee(float d, float r, float c, int du, bool bl = false, bool ha = false) { dmg = d; range = r; cd = c; dur = du; blade = bl; handle = ha; return this; }
        public ItemDef Gun(float d, string am, int mg, float c, float spr, float noi, bool au = false, int pel = 1) { dmg = d; ammo = am; mag = mg; cd = c; spread = spr; noise = noi; auto = au; pellets = pel; range = 150; return this; }
        public ItemDef Throw(string kind, float d, float rad) { throwKind = kind; dmg = d; radius = rad; return this; }
        public ItemDef Wear(string s, float arm, float capv = 0, float spd = 0) { slot = s; armor = arm; cap = capv; speed = spd; return this; }
        public ItemDef Desc(string d) { desc = d; return this; }
        public ItemDef Holds(int cap, bool isMetal) { waterCap = cap; metal = isMetal; return this; }
    }

    /// <summary>A concrete item (stack) in an inventory or container.</summary>
    [System.Serializable]
    public class ItemStack
    {
        public string id; public int q = 1; public float age; public int dur; public int mag; public float charge; public int uses;
        public int water; public bool clean = true; // water containers
        public ItemDef Def { get { return DB.Get(id); } }

        public static ItemStack New(string id, int q = 1)
        {
            var d = DB.Get(id);
            var s = new ItemStack { id = id, q = q, dur = d.dur, uses = d.uses, charge = d.light ? Random.Range(40f, 100f) : 0 };
            if (d.spoil > 0) s.age = Random.Range(0f, d.spoil * 0.35f);
            if (d.cat == Cat.Ranged) s.mag = Random.Range(0, d.mag + 1);
            return s;
        }

        public ItemStack Split(int n)
        {
            var s = (ItemStack)MemberwiseClone();
            s.q = n; q -= n;
            return s;
        }

        public string Label
        {
            get
            {
                var d = Def;
                string t = d.name;
                if (q > 1) t += " x" + q;
                if (d.spoil > 0) t += "  (" + Mathf.RoundToInt(100 * (1 - age / d.spoil)) + "% tươi)";
                if (d.dur > 0) t += "  [" + dur + "/" + d.dur + "]";
                if (d.cat == Cat.Ranged) t += "  [" + mag + "/" + d.mag + "]";
                if (d.light) t += "  (pin " + Mathf.RoundToInt(charge) + "%)";
                if (d.uses > 0) t += "  (" + uses + " lần)";
                if (d.waterCap > 0) t += water > 0 ? "  [" + water + "/" + d.waterCap + " nước " + (clean ? "sạch" : "BẨN") + "]" : "  [rỗng]";
                return t;
            }
        }
    }

    public static class DB
    {
        static Dictionary<string, ItemDef> D;
        static readonly Dictionary<string, List<KeyValuePair<string, int>>> Loot = new Dictionary<string, List<KeyValuePair<string, int>>>();

        public static ItemDef Get(string id)
        {
            if (D == null) Build();
            ItemDef d;
            if (!D.TryGetValue(id, out d)) Debug.LogError("Unknown item " + id);
            return d;
        }

        public static IEnumerable<ItemDef> All { get { if (D == null) Build(); return D.Values; } }

        static ItemDef A(string id, string name, Cat c, float w)
        {
            var d = new ItemDef { id = id, name = name, cat = c, w = w };
            D[id] = d;
            return d;
        }

        static void Build()
        {
            D = new Dictionary<string, ItemDef>();
            // ---------- Food: meat (raw -> cooking -> cooked, both spoil -> Rotten)
            string[] meats = { "pork", "beef", "chicken", "sausage", "lamb", "fish", "venison", "rabbit", "game", "bird", "gator" };
            string[] meatNames = { "Pork", "Beef", "Chicken", "Sausage", "Lamb", "Fish", "Venison", "Rabbit meat", "Small game meat", "Bird meat", "Alligator meat" };
            for (int i = 0; i < meats.Length; i++)
            {
                var r = A("raw_" + meats[i], (meats[i] == "sausage" ? "" : "Raw ") + meatNames[i], Cat.Food, 0.5f).Food(12, 0, -10).Spoil(24);
                r.cookTo = "cooked_" + meats[i]; r.raw = true;
                r.Desc("Thịt sống: ăn sống dễ ngộ độc (-HP). Nấu ở bếp ga / lò nướng / lò vi sóng / lửa trại.");
                A("cooked_" + meats[i], "Cooked " + meatNames[i], Cat.Food, 0.45f).Food(35, 0, 4).Spoil(48).Desc("Thịt chín, no lâu. Vẫn sẽ hỏng theo thời gian.");
            }
            A("rotten", "Rotten Food", Cat.Food, 0.4f).Food(5, -5, -15).Desc("Đồ ăn đã hỏng. Ăn sẽ mất máu.");
            // ---------- Canned food
            A("canned_tuna", "Canned tuna", Cat.Food, 0.3f).Food(28, -3);
            A("instant_noodles", "Instant noodles", Cat.Food, 0.15f).Food(22, -8);
            A("instant_oatmeal", "Instant oatmeal", Cat.Food, 0.2f).Food(18, -2);
            A("protein_bar", "Protein bar", Cat.Food, 0.1f).Food(20, -2, 1);
            A("snack", "Snack", Cat.Food, 0.1f).Food(10, -3);
            A("canned_salmon", "Canned salmon", Cat.Food, 0.3f).Food(28, -2);
            A("crackers", "Crackers", Cat.Food, 0.15f).Food(14, -6);
            string[] cans = { "corn", "beans", "spam", "tomatoes" };
            string[] canNames = { "Canned corn", "Canned beans", "Spam", "Canned tomatoes" };
            float[] canH = { 24, 30, 32, 15 }, canT = { 6, 2, -4, 12 };
            for (int i = 0; i < cans.Length; i++)
            {
                var c = A("canned_" + cans[i], canNames[i], Cat.Food, 0.4f);
                c.needOpener = true; c.openTo = "opened_" + cans[i];
                c.Desc("Cần Can opener để mở.");
                A("opened_" + cans[i], "Opened " + canNames[i], Cat.Food, 0.35f).Food(canH[i], canT[i]).Spoil(30);
            }
            // ---------- Vegetables & fruits
            A("cabbage", "Cabbage", Cat.Food, 0.6f).Food(10, 4).Spoil(96);
            A("green_onion", "Green onion", Cat.Food, 0.1f).Food(4, 1).Spoil(72);
            A("potato", "Potato", Cat.Food, 0.3f).Food(12, 0, -1).Spoil(160);
            A("tomato", "Tomato", Cat.Food, 0.2f).Food(6, 6).Spoil(72);
            A("eggplant", "Eggplant", Cat.Food, 0.3f).Food(8, 2).Spoil(96);
            A("corn", "Corn", Cat.Food, 0.3f).Food(10, 1).Spoil(96);
            A("mushroom", "Mushroom", Cat.Food, 0.1f).Food(6, 1).Spoil(48);
            A("carrot", "Carrot", Cat.Food, 0.2f).Food(8, 3).Spoil(120);
            A("banana", "Banana", Cat.Food, 0.2f).Food(12, 2).Spoil(60);
            A("avocado", "Avocado", Cat.Food, 0.25f).Food(16, 1).Spoil(72);
            A("orange", "Orange", Cat.Food, 0.2f).Food(8, 10).Spoil(120);
            A("apple", "Apple", Cat.Food, 0.2f).Food(9, 6).Spoil(120);
            A("watermelon", "Watermelon", Cat.Food, 3f).Food(10, 28).Spoil(96);
            // ---------- Water (clean / dirty)
            A("bottled_water", "Bottled water", Cat.Drink, 0.6f).Food(0, 40).emptyTo = "empty_bottle";
            A("soda", "Soda", Cat.Drink, 0.4f).Food(3, 25);
            A("energy_drink", "Energy drink", Cat.Drink, 0.3f).Food(2, 20).stam = 60;
            A("iced_tea", "Iced tea", Cat.Drink, 0.4f).Food(2, 30);
            A("cola", "Cola", Cat.Drink, 0.4f).Food(3, 25);
            var uw = A("unfiltered_water", "Unfiltered water", Cat.Drink, 0.6f).Food(0, 30, -8);
            uw.dirty = true; uw.emptyTo = "empty_bottle"; uw.boilTo = "bottled_water"; uw.Desc("Nước bẩn: giải khát nhưng mất máu. Đun sôi ở lửa trại để thành nước sạch.");
            uw.Desc("Nước bẩn: giải khát nhưng mất máu. Đổ vào nồi / ấm và đun sôi ở bếp hoặc lửa trại.");
            // ---------- Water containers (fill at lake / well / water tank / sink with G)
            A("empty_bottle", "Empty bottle", Cat.Misc, 0.05f).Holds(2, false).Desc("Đồ chứa nước (nhựa). Lấy nước bằng phím G. Đun được trong lò vi sóng.");
            A("cup", "Cup", Cat.Misc, 0.15f).Holds(1, false).Desc("Cốc sứ: đun được trong lò vi sóng.");
            A("glass", "Glass", Cat.Misc, 0.15f).Holds(1, false).Desc("Ly thủy tinh: đun được trong lò vi sóng.");
            A("canteen", "Canteen", Cat.Misc, 0.4f).Holds(4, true).Desc("Bi đông kim loại: đun được trên bếp / lửa trại.");
            A("waterskin", "Waterskin", Cat.Misc, 0.2f).Holds(4, false).Desc("Túi da đựng nước. Không đun trực tiếp được.");
            A("pot", "Pot", Cat.Misc, 1.0f).Holds(6, true).Desc("Nồi: đun sôi nhiều nước bẩn cùng lúc (bếp ga / lò nướng / lửa trại).");
            A("kettle", "Kettle", Cat.Misc, 0.8f).Holds(5, true).Desc("Ấm đun nước (bếp ga / lửa trại).");
            // ---------- Healing & buffs
            A("painkiller", "Painkiller", Cat.Med, 0.05f).heal = 12;
            A("antiseptic", "Antiseptic", Cat.Med, 0.15f).heal = 6;
            A("first_aid_kit", "First aid kit", Cat.Med, 0.8f).heal = 45;
            A("bandage", "Bandage", Cat.Med, 0.1f).heal = 18;
            A("band_aid", "Band-Aid", Cat.Med, 0.02f).heal = 8;
            A("surgical_kit", "Surgical kit", Cat.Med, 1f).heal = 65;
            A("splint", "Splint", Cat.Med, 0.4f).heal = 15;
            // ---------- Melee
            A("wrench", "Wrench", Cat.Melee, 1.2f).Melee(18, 2.1f, 0.75f, 60, false, false);
            A("hammer", "Hammer", Cat.Melee, 1f).Melee(20, 2.0f, 0.7f, 70, false, true);
            A("scissors", "Scissors", Cat.Melee, 0.2f).Melee(9, 1.6f, 0.35f, 30, true);
            A("axe", "Axe", Cat.Melee, 2.5f).Melee(38, 2.3f, 1.05f, 80, true, true).Desc("Chặt cây đổ được nhiều gỗ hơn.");
            A("knife", "Knife", Cat.Melee, 0.3f).Melee(14, 1.7f, 0.4f, 50, true);
            A("crowbar", "Crowbar", Cat.Melee, 2f).Melee(26, 2.3f, 0.85f, 120).Desc("Cạy được cửa / thùng bị khóa (gây tiếng ồn).");
            A("spear", "Spear", Cat.Melee, 1.5f).Melee(27, 3.0f, 0.8f, 50, true, true);
            A("sword", "Sword", Cat.Melee, 1.8f).Melee(33, 2.5f, 0.75f, 70, true);
            A("katana", "Katana", Cat.Melee, 1.4f).Melee(42, 2.6f, 0.65f, 90, true);
            // ---------- Ranged
            A("bow", "Bow", Cat.Ranged, 1f).Gun(48, "arrow", 1, 1.0f, 0.004f, 4);
            A("crossbow", "Crossbow", Cat.Ranged, 2.5f).Gun(65, "arrow", 1, 1.6f, 0.002f, 6);
            A("pistol", "Pistol", Cat.Ranged, 0.9f).Gun(34, "ammo_9mm", 12, 0.25f, 0.018f, 45);
            A("revolver", "Revolver", Cat.Ranged, 1.1f).Gun(55, "ammo_357", 6, 0.45f, 0.014f, 55);
            A("assault_rifle", "Assault rifle", Cat.Ranged, 3.4f).Gun(30, "ammo_556", 30, 0.1f, 0.028f, 70, true);
            A("carbine", "Carbine", Cat.Ranged, 2.8f).Gun(36, "ammo_556", 20, 0.18f, 0.018f, 65);
            A("sniper_rifle", "Sniper rifle", Cat.Ranged, 4.5f).Gun(120, "ammo_762", 5, 1.2f, 0.001f, 90);
            A("smg", "Submachine gun", Cat.Ranged, 2.2f).Gun(22, "ammo_9mm", 30, 0.07f, 0.045f, 50, true);
            A("shotgun", "Shotgun", Cat.Ranged, 3.2f).Gun(16, "ammo_shell", 6, 0.9f, 0.07f, 75, false, 8);
            A("throwing_knife", "Throwing Knife", Cat.Throw, 0.2f).Throw("knife", 38, 0);
            A("grenade", "Grenade", Cat.Throw, 0.4f).Throw("grenade", 150, 7);
            A("molotov", "Molotov cocktail", Cat.Throw, 0.6f).Throw("fire", 14, 5);
            A("ammo_9mm", "9mm Ammo", Cat.Ammo, 0.01f);
            A("ammo_357", ".357 Ammo", Cat.Ammo, 0.015f);
            A("ammo_556", "5.56 Ammo", Cat.Ammo, 0.012f);
            A("ammo_762", "7.62 Ammo", Cat.Ammo, 0.02f);
            A("ammo_shell", "Shotgun Shell", Cat.Ammo, 0.03f);
            A("arrow", "Arrow", Cat.Ammo, 0.05f);
            // ---------- Tools
            A("saw", "Saw", Cat.Tool, 1f).Desc("Cưa cây đổ được nhiều gỗ hơn.");
            A("screwdriver", "Screwdriver", Cat.Tool, 0.2f).Desc("Mở cốp xe bị khóa.");
            A("lighter", "Lighter", Cat.Tool, 0.05f).uses = 12;
            A("matches", "Matches", Cat.Tool, 0.05f).uses = 5;
            var fl = A("flashlight", "Flashlight", Cat.Tool, 0.4f); fl.light = true; fl.Desc("Phím F bật/tắt. Lắp Battery để sạc.");
            A("flare", "Flare", Cat.Throw, 0.2f).Throw("flare", 0, 0).Desc("Ném ra: ánh sáng đỏ thu hút zombie trong 60 giây.");
            A("lockpick", "Lockpick", Cat.Tool, 0.05f).Desc("Mở khóa yên lặng.");
            A("key", "Key (Pickup)", Cat.Tool, 0.02f).Desc("Chìa khóa chiếc bán tải đỏ gần cabin.");
            A("map", "Map", Cat.Tool, 0.05f).Desc("Hiện bản đồ nhỏ (phím M phóng to).");
            A("can_opener", "Can opener", Cat.Tool, 0.1f).Desc("Mở đồ hộp.");
            A("compass", "Compass", Cat.Tool, 0.1f).Desc("Hiện la bàn trên màn hình.");
            // ---------- Repair
            var r1 = A("glue", "Glue", Cat.Repair, 0.1f); r1.repair = 20;
            var r2 = A("duct_tape", "Duct tape", Cat.Repair, 0.1f); r2.repair = 35;
            var r3 = A("whetstone", "Whetstone", Cat.Repair, 0.3f); r3.repair = 45; r3.repairKind = 1;
            var r4 = A("handle", "Handle", Cat.Repair, 0.5f); r4.repair = 60; r4.repairKind = 2;
            // ---------- Materials
            string[] mats = { "rope", "nails", "battery", "wood", "stone", "scrap_metal", "metal", "cloth", "leather", "wire", "glass_shard", "paper", "plastic_sheeting" };
            string[] matNames = { "Rope", "Nails", "Battery", "Wood", "Stone", "Scrap metal", "Metal", "Cloth", "Leather", "Wire", "Glass (material)", "Paper", "Plastic sheeting" };
            float[] matW = { 0.4f, 0.02f, 0.1f, 1.2f, 1f, 0.6f, 1f, 0.1f, 0.3f, 0.1f, 0.3f, 0.02f, 0.5f };
            for (int i = 0; i < mats.Length; i++) A(mats[i], matNames[i], Cat.Mat, matW[i]);
            Get("wood").Desc("3 Wood + Lighter/Matches = lửa trại để nấu ăn & đun nước.");
            Get("battery").Desc("Lắp vào Flashlight.");
            Get("plastic_sheeting").Desc("Trải ra ngoài trời (Túi đồ > Trải) để hứng nước mưa sạch vào đồ chứa.");
            // ---------- Equipment (Protection slots: head/body/hands/legs/foot + back/hip storage)
            A("helmet", "Helmet", Cat.Equip, 1f).Wear("head", 15);
            A("gas_mask", "Gas Mask", Cat.Equip, 0.6f).Wear("head", 5);
            A("headset", "Headset", Cat.Equip, 0.2f).Wear("head", 1);
            A("cap", "Cap", Cat.Equip, 0.1f).Wear("head", 2);
            A("cowboy_hat", "Cowboy hat", Cat.Equip, 0.2f).Wear("head", 3);
            A("goggles", "Goggles", Cat.Equip, 0.2f).Wear("head", 2);
            A("hard_hat", "Hard hat", Cat.Equip, 0.5f).Wear("head", 12);
            var hl = A("headlamp", "Headlamp", Cat.Equip, 0.2f).Wear("head", 1); hl.Desc("Đội lên để có đèn rảnh tay.");
            A("army_helmet", "Army helmet", Cat.Equip, 1.3f).Wear("head", 25);
            A("body_armor", "Body armor", Cat.Equip, 4f).Wear("body", 40, 0, -0.06f);
            A("vest", "Vest", Cat.Equip, 0.8f).Wear("body", 14);
            A("tshirt", "T-shirt", Cat.Equip, 0.2f).Wear("body", 3);
            A("tank_top", "Tank top", Cat.Equip, 0.1f).Wear("body", 1);
            A("shirt", "Shirt", Cat.Equip, 0.3f).Wear("body", 4);
            A("jacket", "Jacket", Cat.Equip, 1f).Wear("body", 10);
            A("raincoat", "Raincoat", Cat.Equip, 0.6f).Wear("body", 6);
            A("gloves", "Gloves", Cat.Equip, 0.2f).Wear("hands", 12);
            A("watch", "Watch", Cat.Equip, 0.05f).Wear("wrist", 0).Desc("Hiện giờ chính xác.");
            A("pants", "Pants", Cat.Equip, 0.5f).Wear("legs", 6);
            A("jeans", "Jeans", Cat.Equip, 0.7f).Wear("legs", 10);
            A("shorts", "Shorts", Cat.Equip, 0.2f).Wear("legs", 2);
            A("dress", "Dress", Cat.Equip, 0.3f).Wear("legs", 2);
            A("sweatpants", "Sweatpants", Cat.Equip, 0.4f).Wear("legs", 4);
            A("medical_bag", "Medical bag", Cat.Equip, 0.5f).Wear("back", 0, 8);
            A("rucksack", "Rucksack", Cat.Equip, 0.8f).Wear("back", 0, 12);
            A("school_bag", "School bag", Cat.Equip, 0.5f).Wear("back", 0, 8);
            A("shoulder_strap", "Shoulder strap bag", Cat.Equip, 0.3f).Wear("back", 0, 5);
            A("tactical_backpack", "Tactical backpack", Cat.Equip, 1.2f).Wear("back", 2, 20);
            A("hiking_backpack", "Hiking backpack", Cat.Equip, 1.4f).Wear("back", 0, 25, -0.03f);
            A("belt", "Belt", Cat.Equip, 0.2f).Wear("hip", 0, 3);
            A("boots", "Boots", Cat.Equip, 1f).Wear("feet", 10);
            A("sneakers", "Sneakers", Cat.Equip, 0.5f).Wear("feet", 3, 0, 0.08f);
            A("hiking_boots", "Hiking boots", Cat.Equip, 0.9f).Wear("feet", 8, 0, 0.03f);
            A("moccasins", "Moccasins", Cat.Equip, 0.3f).Wear("feet", 1);

            BuildLoot();
        }

        // ---------------- Loot tables ----------------
        static void L(string type, string spec)
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (var part in spec.Split(','))
            {
                var kv = part.Trim().Split(':');
                if (kv.Length != 2) continue;
                list.Add(new KeyValuePair<string, int>(kv[0], int.Parse(kv[1])));
            }
            Loot[type] = list;
        }

        static void BuildLoot()
        {
            const string kitchen = "canned_beans:6,canned_corn:4,canned_spam:4,canned_tomatoes:3,instant_noodles:6,instant_oatmeal:3,crackers:5,snack:6,bottled_water:8,soda:4,cola:4,iced_tea:3,apple:3,orange:3,banana:3,potato:3,carrot:3,cabbage:2,avocado:2,can_opener:4,raw_sausage:2,raw_chicken:2";
            L("house", kitchen + ",cup:3,glass:3,pot:2,kettle:2,plastic_sheeting:1,band_aid:4,painkiller:3,bandage:3,knife:3,hammer:2,screwdriver:2,scissors:2,matches:3,lighter:2,flashlight:2,battery:3,tshirt:3,shirt:2,jacket:2,jeans:2,pants:2,sweatpants:2,dress:1,shorts:1,cap:2,sneakers:2,moccasins:1,school_bag:1,shoulder_strap:1,duct_tape:2,glue:2,cloth:3,paper:3,watch:1,belt:1,map:1");
            L("cabin", "canteen:2,pot:2,kettle:2,waterskin:1,plastic_sheeting:2,raw_venison:1,raw_rabbit:1,axe:3,knife:3,matches:5,lighter:3,wood:6,rope:4,canned_beans:4,canned_tuna:3,instant_oatmeal:3,bottled_water:5,hiking_boots:2,jacket:3,raincoat:2,gloves:2,hiking_backpack:1,bow:1,arrow:3,flashlight:2,battery:2,whetstone:2,handle:1,saw:2,raw_fish:2,mushroom:3,compass:1,cowboy_hat:1,headlamp:1");
            L("store", "canned_tuna:5,canned_salmon:3,canned_beans:4,canned_corn:4,instant_noodles:6,protein_bar:5,snack:8,crackers:5,bottled_water:9,soda:6,cola:6,energy_drink:4,iced_tea:5,battery:5,lighter:4,matches:3,can_opener:4,duct_tape:3,band_aid:3,painkiller:2,banana:2,apple:2");
            L("gas", "snack:6,soda:5,cola:5,energy_drink:4,bottled_water:6,lighter:4,matches:3,flashlight:3,battery:4,duct_tape:4,map:4,wrench:3,crowbar:2,screwdriver:2,gloves:2,cap:2,protein_bar:3,crackers:3,wire:2,scrap_metal:2");
            L("hospital", "first_aid_kit:4,bandage:7,band_aid:6,painkiller:6,antiseptic:6,surgical_kit:2,splint:3,medical_bag:2,gloves:3,scissors:3,bottled_water:3,gas_mask:1,goggles:1");
            L("bank", "pistol:2,ammo_9mm:4,revolver:1,ammo_357:2,vest:2,paper:5,watch:2,shirt:3,pants:2,glue:2,headset:2,snack:2");
            L("library", "paper:8,map:3,compass:2,school_bag:3,snack:3,glue:3,scissors:2,iced_tea:2,shirt:2,cap:1");
            L("school", "paper:6,school_bag:4,snack:5,crackers:3,soda:3,band_aid:3,scissors:3,glue:3,map:2,compass:1,sweatpants:2,tshirt:3,sneakers:2,tank_top:2");
            L("restaurant", "pot:3,kettle:2,cup:3,glass:3,raw_pork:4,raw_beef:4,raw_chicken:4,raw_sausage:3,raw_lamb:2,raw_fish:3,cabbage:3,green_onion:3,tomato:3,eggplant:2,corn:2,potato:3,carrot:3,mushroom:2,knife:4,cola:4,iced_tea:3,bottled_water:3,can_opener:2,lighter:2,canned_tomatoes:3");
            L("hotel", "tshirt:3,shirt:3,dress:2,jeans:2,pants:2,sneakers:2,moccasins:2,shoulder_strap:2,rucksack:2,soda:3,snack:4,bottled_water:4,band_aid:3,painkiller:2,watch:1,headset:1,cowboy_hat:1,raincoat:1");
            L("office", "paper:8,glue:3,scissors:3,energy_drink:4,cola:3,snack:4,watch:2,headset:3,shirt:4,pants:3,shoulder_strap:2,band_aid:2,flashlight:1,battery:2");
            L("mall", "tshirt:4,tank_top:3,shirt:4,jacket:4,raincoat:2,jeans:4,pants:3,shorts:2,dress:3,sweatpants:3,sneakers:4,boots:2,moccasins:2,cap:3,cowboy_hat:2,goggles:1,gloves:2,watch:2,belt:2,rucksack:3,school_bag:3,hiking_backpack:2,shoulder_strap:2,katana:1,sword:1,snack:3,soda:3");
            L("factory", "hard_hat:4,gloves:4,boots:3,nails:5,scrap_metal:6,metal:5,wire:5,saw:3,hammer:4,crowbar:3,wrench:4,glue:3,duct_tape:4,handle:3,headlamp:2,battery:3,vest:2,rope:3,glass_shard:2,plastic_sheeting:2");
            L("construction", "plastic_sheeting:4,hard_hat:5,gloves:4,boots:3,nails:6,wood:6,scrap_metal:4,metal:4,saw:3,hammer:4,crowbar:2,rope:3,headlamp:2,duct_tape:2");
            L("port", "raw_fish:7,canned_salmon:4,canned_tuna:4,rope:6,raincoat:3,boots:3,flare:4,knife:3,bottled_water:3,scrap_metal:3,gloves:2,map:2,compass:2,wire:2");
            L("lighthouse", "flashlight:4,battery:5,flare:4,compass:3,map:3,raincoat:2,canned_beans:2,bottled_water:3,matches:2,rope:2,headlamp:2");
            L("armory", "pistol:4,assault_rifle:3,carbine:3,sniper_rifle:1,shotgun:2,smg:2,ammo_9mm:6,ammo_556:6,ammo_762:2,ammo_shell:4,grenade:3,army_helmet:4,body_armor:3,tactical_backpack:2,gas_mask:2,goggles:2,knife:2,throwing_knife:2");
            L("ammo", "ammo_9mm:6,ammo_556:7,ammo_762:3,ammo_shell:5,ammo_357:3,grenade:3,molotov:2,arrow:2");
            L("barracks", "canteen:4,plastic_sheeting:2,protein_bar:5,canned_beans:4,canned_spam:3,bottled_water:5,boots:4,pants:4,vest:3,army_helmet:2,tactical_backpack:1,belt:3,gloves:2,knife:3,band_aid:3,bandage:3,lighter:2,flashlight:2,battery:2,pistol:1,ammo_9mm:2");
            L("canteen", "cup:3,pot:2,canteen:3,canned_beans:5,canned_corn:4,canned_spam:5,canned_tomatoes:3,instant_noodles:4,protein_bar:4,bottled_water:6,iced_tea:3,raw_beef:2,raw_chicken:2,potato:3,can_opener:3,knife:2");
            L("fieldhospital", "first_aid_kit:4,bandage:6,surgical_kit:2,splint:3,antiseptic:4,painkiller:4,medical_bag:2,gas_mask:1");
            L("tent", "canteen:2,plastic_sheeting:2,protein_bar:3,bottled_water:3,canned_beans:2,ammo_556:2,ammo_9mm:2,bandage:2,flare:2,rope:2,cloth:2,boots:1,vest:1");
            L("car", "plastic_sheeting:1,duct_tape:3,wrench:3,screwdriver:2,bottled_water:3,snack:3,map:3,flare:2,flashlight:2,battery:2,crowbar:1,energy_drink:2,cola:2,rope:1,band_aid:2,first_aid_kit:1,pistol:1,ammo_9mm:1");
            L("farm", "plastic_sheeting:3,pot:1,waterskin:1,raw_pork:3,raw_beef:2,raw_chicken:4,raw_lamb:2,potato:4,carrot:4,cabbage:4,corn:4,tomato:3,eggplant:2,watermelon:2,apple:3,green_onion:3,spear:2,rope:3,leather:3,wood:3,gloves:2,boots:2,cowboy_hat:2,shotgun:1,ammo_shell:2");
            // ---- storage kinds (containers in buildings); mixed with the building's flavor table
            L("wardrobe", "tshirt:5,shirt:5,jacket:4,raincoat:3,jeans:4,pants:4,shorts:2,dress:3,sweatpants:3,tank_top:2,sneakers:3,boots:2,moccasins:2,cap:3,cowboy_hat:1,gloves:2,belt:2,rucksack:1,school_bag:1,shoulder_strap:1,cloth:3");
            L("locker", "tshirt:3,shirt:2,pants:2,sneakers:2,boots:2,gloves:2,cap:2,energy_drink:2,snack:3,band_aid:2,painkiller:1,lighter:2,flashlight:1,battery:2,shoulder_strap:1,headset:1,watch:1");
            L("dresser", "tshirt:3,tank_top:2,shorts:2,sweatpants:2,cloth:4,paper:3,band_aid:3,painkiller:3,bandage:2,lighter:2,matches:2,battery:3,flashlight:1,watch:2,belt:2,scissors:2,glue:2,duct_tape:1,map:1,compass:1,lockpick:1,pistol:1,ammo_9mm:1");
            L("medcab", "painkiller:6,band_aid:6,bandage:5,antiseptic:5,first_aid_kit:1,splint:1,scissors:2");
            L("fridge", "raw_pork:3,raw_beef:3,raw_chicken:3,raw_sausage:4,raw_fish:2,tomato:3,cabbage:2,green_onion:3,carrot:3,eggplant:2,mushroom:2,apple:3,orange:3,watermelon:1,avocado:2,bottled_water:6,soda:4,cola:4,iced_tea:4,energy_drink:2");
            L("shelf", "canned_tuna:4,canned_salmon:3,canned_beans:4,canned_corn:4,canned_spam:3,canned_tomatoes:3,instant_noodles:5,instant_oatmeal:3,protein_bar:4,snack:6,crackers:4,bottled_water:6,soda:4,cola:4,can_opener:2,paper:2,battery:2,lighter:2");
            L("rack", "wood:3,rope:3,nails:3,scrap_metal:3,metal:2,wire:3,cloth:2,plastic_sheeting:3,duct_tape:2,glue:2,hammer:1,saw:1,pot:1,kettle:1,battery:2");
            L("crate", "wood:3,rope:2,scrap_metal:3,nails:2,cloth:2,stone:2,canned_tuna:2,bottled_water:2,duct_tape:1,plastic_sheeting:2,metal:1,wire:1");
            L("chest", "canned_beans:3,canned_spam:2,protein_bar:2,bottled_water:3,lighter:2,matches:2,rope:2,knife:2,axe:1,crowbar:1,flashlight:2,battery:2,first_aid_kit:1,bandage:2,canteen:2,compass:1,map:1,whetstone:1,handle:1,revolver:1,ammo_357:1,shotgun:1,ammo_shell:1");
            L("toolbox", "hammer:4,wrench:4,screwdriver:5,saw:2,nails:5,wire:4,duct_tape:4,glue:3,whetstone:2,handle:2,crowbar:1,lockpick:1,scissors:2,gloves:2,battery:2,flashlight:1,headlamp:1");
            L("ammo_box", "ammo_9mm:6,ammo_556:6,ammo_762:2,ammo_shell:4,ammo_357:3,arrow:2,grenade:1,flare:2");
            L("cardboard", "paper:5,cloth:3,snack:3,crackers:2,canned_beans:2,instant_noodles:3,bottled_water:3,soda:2,battery:2,duct_tape:2,glue:1,tshirt:2,sneakers:1,plastic_sheeting:2,cup:1,glass:1");
            L("sack", "potato:5,carrot:4,corn:4,cabbage:3,apple:3,stone:3,cloth:3,rope:2,leather:2,wood:2,mushroom:2");
            L("medical_bag", "bandage:5,band_aid:5,painkiller:4,antiseptic:4,first_aid_kit:2,splint:2,surgical_kit:1,scissors:1");
            L("rucksack", "bottled_water:3,snack:3,protein_bar:2,canned_beans:2,lighter:2,matches:2,rope:2,cloth:2,flashlight:1,battery:2,knife:1,map:1,jacket:1,canteen:1");
            L("school_bag", "paper:5,snack:4,crackers:2,soda:2,band_aid:2,scissors:2,glue:2,map:1,compass:1,tshirt:1,cup:1");
            L("shoulder_strap", "snack:3,band_aid:2,painkiller:2,lighter:2,paper:2,watch:1,battery:1,energy_drink:1,soda:1,lockpick:1");
            L("tactical_backpack", "ammo_9mm:3,ammo_556:3,protein_bar:3,bottled_water:2,bandage:3,first_aid_kit:1,flare:2,knife:2,canteen:2,pistol:1,grenade:1,gloves:1,compass:1,map:1");
            L("hiking_backpack", "bottled_water:3,protein_bar:3,canned_beans:2,instant_oatmeal:2,rope:3,matches:2,lighter:2,flashlight:2,battery:2,compass:2,map:2,raincoat:2,plastic_sheeting:2,canteen:2,waterskin:2,kettle:1,knife:1,axe:1");
            L("garage", "wrench:4,hammer:3,screwdriver:4,crowbar:2,saw:2,duct_tape:4,glue:3,nails:4,wire:3,scrap_metal:4,metal:2,battery:3,flashlight:2,rope:3,gloves:2,plastic_sheeting:3,hard_hat:1,headlamp:1");
            L("human", "snack:3,bottled_water:3,band_aid:3,painkiller:2,lighter:2,matches:1,cloth:2,paper:2,watch:2,ammo_9mm:1,pistol:1,knife:2,cap:2,battery:2,flashlight:1,map:1,canteen:1,protein_bar:2,canned_beans:1,lockpick:1");
            L("zombie", "snack:3,bottled_water:2,band_aid:3,painkiller:2,lighter:2,cloth:4,paper:2,watch:1,ammo_9mm:1,knife:1,cap:1,battery:1");
        }

        public static List<ItemStack> Roll(string type, int min = 2, int max = 5)
        {
            if (D == null) Build();
            var res = new List<ItemStack>();
            List<KeyValuePair<string, int>> list;
            if (!Loot.TryGetValue(type, out list)) return res;
            int total = 0;
            foreach (var kv in list) if (D.ContainsKey(kv.Key)) total += kv.Value;
            int n = Random.Range(min, max + 1);
            for (int i = 0; i < n; i++)
            {
                int r = Random.Range(0, total);
                foreach (var kv in list)
                {
                    if (!D.ContainsKey(kv.Key)) continue;
                    r -= kv.Value;
                    if (r < 0)
                    {
                        var d = D[kv.Key];
                        int q = 1;
                        if (d.cat == Cat.Ammo) q = Random.Range(6, 25);
                        else if (d.cat == Cat.Mat) q = Random.Range(1, 4);
                        else if (d.cat == Cat.Throw) q = Random.Range(1, 3);
                        res.Add(ItemStack.New(kv.Key, q));
                        break;
                    }
                }
            }
            return res;
        }
    }
}
