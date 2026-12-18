using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Slot-based storage (HUD design): default pockets (4 slots) + backpack on the Back slot (+N slots) + pouch on the Hip slot (+4),
    /// limited by weight as well. Equipment: Head, Body, Main hand, Off-hand, Hands, Legs, Foot, Back, Hip, Wrist.
    /// </summary>
    public class Inventory
    {
        public static readonly string[] Slots = { "head", "body", "weapon", "offhand", "hands", "wrist", "legs", "feet", "back", "hip" };
        public static readonly string[] SlotVN = { "Đầu", "Thân", "Tay chính", "Tay phụ", "Găng tay", "Cổ tay", "Chân", "Bàn chân", "Lưng (ba lô)", "Hông (túi)" };
        public static readonly string[] SecName = { "Túi mặc định (Pockets)", "Ba lô (Back)", "Túi hông (Hip)" };
        public const int PocketSlots = 4;

        public List<ItemStack> items = new List<ItemStack>();
        public Dictionary<string, ItemStack> eq = new Dictionary<string, ItemStack>();
        /// <summary>Items that did not fit; the player drops them on the ground.</summary>
        public List<ItemStack> spill = new List<ItemStack>();

        public float baseCap = 10f;
        public Inventory() { foreach (var s in Slots) eq[s] = null; }

        public float Weight
        {
            get
            {
                float w = 0;
                foreach (var s in items) w += s.Def.w * s.q;
                foreach (var kv in eq) if (kv.Value != null) w += kv.Value.Def.w * kv.Value.q * 0.5f;
                return w;
            }
        }

        public float Capacity
        {
            get
            {
                // Strength base maximum weight (10 kg +1.5 kg per level) + what worn bags let you carry comfortably
                float c = baseCap;
                foreach (var kv in eq) if (kv.Value != null) c += kv.Value.Def.cap * 0.3f;
                return c;
            }
        }

        public static int BagSlots(ItemDef d) { return d == null ? 0 : d.slot == "hip" ? 4 : Mathf.RoundToInt(d.cap); }

        public int SecSize(int sec)
        {
            if (sec == 0) return PocketSlots;
            if (sec == 1) return eq["back"] != null ? BagSlots(eq["back"].Def) : 0;
            return eq["hip"] != null ? BagSlots(eq["hip"].Def) : 0;
        }

        public int SecUsed(int sec) { int n = 0; foreach (var s in items) if (s.sec == sec) n++; return n; }

        public ItemStack At(int sec, int slot) { foreach (var s in items) if (s.sec == sec && s.slot == slot) return s; return null; }

        bool FreeSlot(out int sec, out int slot)
        {
            for (sec = 0; sec < 3; sec++)
            {
                int n = SecSize(sec);
                for (slot = 0; slot < n; slot++) if (At(sec, slot) == null) return true;
            }
            sec = -1; slot = -1; return false;
        }

        public bool HasRoom { get { int a, b; return FreeSlot(out a, out b); } }

        public float Armor(string slot) { var s = eq[slot]; return s == null ? 0 : s.Def.armor; }
        public float SpeedBonus { get { float b = 0; foreach (var kv in eq) if (kv.Value != null) b += kv.Value.Def.speed; return b; } }
        public ItemStack Weapon { get { return eq["weapon"]; } }

        /// <summary>Puts an item into the first stack / free slot. Returns false (and spills it) when there is no room.</summary>
        public bool Add(ItemStack s)
        {
            var d = s.Def;
            int max = d.MaxStack;
            if (max > 1)
                foreach (var e in items)
                {
                    if (e.id != s.id || e.q >= max) continue;
                    if (d.spoil > 0 && Mathf.Abs(e.age - s.age) > 6f) continue;
                    int t = Mathf.Min(max - e.q, s.q);
                    if (d.spoil > 0) e.age = Mathf.Max(e.age, s.age);
                    e.q += t; s.q -= t;
                    if (s.q <= 0) return true;
                }
            while (s.q > 0)
            {
                int sec, slot;
                if (!FreeSlot(out sec, out slot)) { spill.Add(s); return false; }
                var part = s.q > max ? s.Split(max) : s;
                part.sec = sec; part.slot = slot;
                items.Add(part);
                if (part == s) break;
            }
            return true;
        }

        public bool Add(string id, int q = 1) { return Add(ItemStack.New(id, q)); }

        /// <summary>Moves an item to a given slot (drag & drop); swaps with what is there.</summary>
        public bool MoveTo(ItemStack s, int sec, int slot)
        {
            if (slot >= SecSize(sec)) return false;
            var other = At(sec, slot);
            if (other == s) return true;
            if (other != null && other.id == s.id && s.Def.MaxStack > 1 && items.Contains(s))
            {
                int t = Mathf.Min(s.Def.MaxStack - other.q, s.q);
                if (t > 0) { other.q += t; s.q -= t; if (s.q <= 0) items.Remove(s); return true; }
            }
            if (!items.Contains(s)) { if (other != null) return false; s.sec = sec; s.slot = slot; items.Add(s); return true; }
            if (other != null) { other.sec = s.sec; other.slot = s.slot; }
            s.sec = sec; s.slot = slot;
            return true;
        }

        /// <summary>After a bag is removed, items that no longer fit are spilled.</summary>
        public void Reflow()
        {
            var move = new List<ItemStack>();
            foreach (var s in items) if (s.slot >= SecSize(s.sec)) move.Add(s);
            foreach (var s in move) { items.Remove(s); Add(s); }
        }

        public int Count(string id)
        {
            int n = 0;
            foreach (var s in items) if (s.id == id) n += s.q;
            foreach (var kv in eq) if (kv.Value != null && kv.Value.id == id) n += kv.Value.q;
            return n;
        }

        public bool Has(string id) { return Count(id) > 0; }

        public ItemStack Find(string id)
        {
            foreach (var kv in eq) if (kv.Value != null && kv.Value.id == id) return kv.Value;
            foreach (var s in items) if (s.id == id) return s;
            return null;
        }

        public bool Remove(string id, int q = 1)
        {
            if (Count(id) < q) return false;
            for (int i = items.Count - 1; i >= 0 && q > 0; i--)
            {
                var s = items[i];
                if (s.id != id) continue;
                int t = Mathf.Min(q, s.q); s.q -= t; q -= t;
                if (s.q <= 0) items.RemoveAt(i);
            }
            foreach (var k in Slots) if (q > 0 && eq[k] != null && eq[k].id == id) { int t = Mathf.Min(q, eq[k].q); eq[k].q -= t; q -= t; if (eq[k].q <= 0) eq[k] = null; }
            return true;
        }

        public void Consume(ItemStack s, int q = 1)
        {
            s.q -= q;
            if (s.q > 0) return;
            items.Remove(s);
            foreach (var k in Slots) if (eq[k] == s) eq[k] = null;
        }

        /// <summary>Removes the stack wherever it is (slots or equipment).</summary>
        public void Take(ItemStack s)
        {
            items.Remove(s);
            foreach (var k in Slots) if (eq[k] == s) { eq[k] = null; if (k == "back" || k == "hip") Reflow(); }
        }

        public string SlotOf(ItemDef d)
        {
            if (d.IsWeapon) return "weapon";
            if (d.light || d.id == "flare") return "offhand";
            return d.slot;
        }

        public void Equip(ItemStack s, string slot = null)
        {
            slot = slot ?? SlotOf(s.Def);
            if (slot == null) return;
            var cur = eq[slot];
            if (s.q > 1 && s.Def.cat != Cat.Throw && s.Def.cat != Cat.Ammo) { var one = s.Split(1); eq[slot] = one; }
            else { items.Remove(s); eq[slot] = s; }
            if (cur != null) Add(cur);
            if (slot == "back" || slot == "hip") Reflow();
        }

        public void Unequip(string slot)
        {
            var cur = eq[slot];
            if (cur == null) return;
            eq[slot] = null;
            if (slot == "back" || slot == "hip") Reflow();
            Add(cur);
        }

        public bool IsEquipped(ItemStack s) { foreach (var k in Slots) if (eq[k] == s) return true; return false; }

        /// <summary>Ages perishable food. Returns true if something rotted.</summary>
        public bool Age(float hours)
        {
            bool rotted = false;
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                var d = s.Def;
                if (d.spoil <= 0) continue;
                s.age += hours;
                if (s.age >= d.spoil)
                {
                    items[i] = new ItemStack { id = "rotten", q = s.q, sec = s.sec, slot = s.slot };
                    rotted = true;
                }
            }
            return rotted;
        }
    }
}
