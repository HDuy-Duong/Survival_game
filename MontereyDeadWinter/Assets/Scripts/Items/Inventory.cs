using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>Storage + equipment slots (Protection: head/body/hands/legs/feet, plus wrist/back/hip/weapon).</summary>
    public class Inventory
    {
        public static readonly string[] Slots = { "head", "body", "hands", "wrist", "legs", "feet", "back", "hip", "weapon" };
        public static readonly string[] SlotVN = { "Đầu", "Thân", "Tay", "Cổ tay", "Chân", "Bàn chân", "Lưng (balo)", "Hông", "Vũ khí" };
        public List<ItemStack> items = new List<ItemStack>();
        public Dictionary<string, ItemStack> eq = new Dictionary<string, ItemStack>();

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
                float c = 15;
                foreach (var kv in eq) if (kv.Value != null) c += kv.Value.Def.cap;
                return c;
            }
        }

        public float Armor(string slot) { var s = eq[slot]; return s == null ? 0 : s.Def.armor; }
        public float SpeedBonus { get { float b = 0; foreach (var kv in eq) if (kv.Value != null) b += kv.Value.Def.speed; return b; } }
        public ItemStack Weapon { get { return eq["weapon"]; } }

        public void Add(ItemStack s)
        {
            var d = s.Def;
            if (d.Stackable)
            {
                foreach (var e in items) if (e.id == s.id) { e.q += s.q; return; }
            }
            else if (d.spoil > 0 && d.dur <= 0)
            {
                foreach (var e in items) if (e.id == s.id && Mathf.Abs(e.age - s.age) < 6f) { e.age = Mathf.Max(e.age, s.age); e.q += s.q; return; }
            }
            items.Add(s);
        }

        public void Add(string id, int q = 1) { Add(ItemStack.New(id, q)); }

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
            foreach (var s in items) if (s.id == id) return s;
            foreach (var kv in eq) if (kv.Value != null && kv.Value.id == id) return kv.Value;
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
            return true;
        }

        public void Consume(ItemStack s, int q = 1)
        {
            s.q -= q;
            if (s.q > 0) return;
            items.Remove(s);
            foreach (var k in Slots) if (eq[k] == s) eq[k] = null;
        }

        public string SlotOf(ItemDef d)
        {
            if (d.IsWeapon) return "weapon";
            return d.slot;
        }

        public void Equip(ItemStack s)
        {
            string slot = SlotOf(s.Def);
            if (slot == null) return;
            Unequip(slot);
            if (s.q > 1 && s.Def.cat != Cat.Throw) { var one = s.Split(1); eq[slot] = one; }
            else { items.Remove(s); eq[slot] = s; }
        }

        public void Unequip(string slot)
        {
            var cur = eq[slot];
            if (cur == null) return;
            eq[slot] = null;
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
                    items[i] = new ItemStack { id = "rotten", q = s.q };
                    rotted = true;
                }
            }
            if (rotted)
            {
                // merge rotten stacks
                ItemStack first = null;
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (items[i].id != "rotten") continue;
                    if (first == null) { first = items[i]; continue; }
                    first.q += items[i].q; items.RemoveAt(i);
                }
            }
            return rotted;
        }
    }
}
