using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>Body parts of the main character (Gameplay note: Head, Hands, Legs, Foot, Body).</summary>
    public enum BP { Head, Body, HandL, HandR, LegL, LegR, Feet }

    /// <summary>
    /// Main character stats from the Gameplay note: HP per body part (bleeding, broken bone, wet, pain, stunned),
    /// Hunger (hungry / starving), Thirst (dehydrated), Action Speed, Movement Speed, Stamina, Strength (level,
    /// carry weight, melee damage) and Vision.
    /// </summary>
    public partial class Player
    {
        public const int Parts = 7;
        public static readonly string[] PartName = { "Đầu", "Thân", "Tay trái", "Tay phải", "Chân trái", "Chân phải", "Bàn chân" };
        public static readonly float[] PartMax = { 25, 35, 18, 18, 20, 20, 22 };
        public static readonly string[] PartSlot = { "head", "body", "hands", "hands", "legs", "legs", "feet" };
        public readonly float[] part = (float[])PartMax.Clone();
        public readonly float[] pBleed = new float[Parts];   // bleeding strength per part
        public readonly float[] pBone = new float[Parts];    // broken bone timer (hands / legs)
        public readonly bool[] pSplint = new bool[Parts];
        public readonly float[] pWet = new float[Parts];     // 0..100

        // Gameplay note v2: Wet = up to 6 stacks, each with its own 1-minute cooldown; Dirty 0..100%; Bitten timer; Stunned 45 s.
        public readonly List<float> wetStacks = new List<float>();
        public float dirt;                 // 0..100 (100% = -10% action speed)
        public float biteT = -1;           // seconds since a zombie bite (-1 = not bitten)
        public float stunnedT;             // Stunned debuff timer (removed after 45 s or by a Vitamin)
        public const float BiteCure = 15f, BiteDeath = 30f, StunnedTime = 45f;
        public bool Bitten { get { return biteT >= 0; } }
        float wetAddT;

        public float MaxHp { get { float s = 0; foreach (var m in PartMax) s += m; return s; } }

        /// <summary>Total HP. Damage set through it is spread over the whole body; healing goes to the most hurt parts.</summary>
        public float hp
        {
            get { float s = 0; for (int i = 0; i < Parts; i++) s += part[i]; return s; }
            set
            {
                float d = value - hp;
                if (Mathf.Abs(d) < 1e-6f) return;
                if (d < 0) WholeBody(-d);
                else Heal(d);
            }
        }
        public float Hp01 { get { return hp / MaxHp; } }

        public void WholeBody(float dmg)
        {
            float tot = MaxHp;
            for (int i = 0; i < Parts; i++) part[i] = Mathf.Max(0, part[i] - dmg * PartMax[i] / tot);
        }

        public void Heal(float amount)
        {
            for (int k = 0; k < 40 && amount > 0.001f; k++)
            {
                int worst = -1; float wr = 1;
                for (int i = 0; i < Parts; i++) { float r = part[i] / PartMax[i]; if (r < wr) { wr = r; worst = i; } }
                if (worst < 0) break;
                float add = Mathf.Min(amount, Mathf.Max(0.5f, (PartMax[worst] - part[worst]) * 0.5f), PartMax[worst] - part[worst]);
                part[worst] += add; amount -= add;
            }
        }

        public void DamagePart(int i, float dmg) { part[i] = Mathf.Max(0, part[i] - dmg); }

        // ------------------------------------------------------------ states
        public bool Bleeding { get { foreach (var b in pBleed) if (b > 0) return true; return false; } }
        public bool HandBroken(int i) { return pBone[i] > 0 || part[i] <= 0; }
        public int BrokenHands { get { return (HandBroken((int)BP.HandL) ? 1 : 0) + (HandBroken((int)BP.HandR) ? 1 : 0); } }
        public int BrokenLegs { get { return (HandBroken((int)BP.LegL) ? 1 : 0) + (HandBroken((int)BP.LegR) ? 1 : 0); } }
        public bool Hungry { get { return hunger < 25; } }
        public bool Starving { get { return hunger <= 5; } }
        public bool Dehydrated { get { return thirst <= 5; } }
        /// <summary>Stunned (note): a head blow, sickness, or starving / dehydrated.</summary>
        public bool Stunned { get { return stunnedT > 0 || stun > 0 || Starving || Dehydrated; } }
        public int WetStacks { get { return wetStacks.Count; } }
        public bool Exhausted0 { get { return stamina <= 0.5f; } }

        /// <summary>Stunned for 45 s (vision -35%, action / movement -10%). A Vitamin removes it.</summary>
        public void Stun(float freeze)
        {
            if (stunnedT <= 0) Msg("Choáng (Stunned) trong " + StunnedTime.ToString("0") + " giây: tầm nhìn -35%, hành động / di chuyển -10%. Vitamin giải choáng.");
            stunnedT = StunnedTime; stun = Mathf.Max(stun, freeze);
        }

        public void AddWet(int n)
        {
            for (int i = 0; i < n && wetStacks.Count < 6; i++) wetStacks.Add(60f);
        }

        /// <summary>Dry with a towel / cloth: removes every Wet stack.</summary>
        public void DryOff() { wetStacks.Clear(); for (int i = 0; i < Parts; i++) pWet[i] = 0; }

        public void AddDirt(float d) { dirt = Mathf.Clamp(dirt + d, 0, 100); }
        /// <summary>Pain: one stack per bleeding or broken part (+1 when starving). Painkillers hide it.</summary>
        public int PainStacks
        {
            get
            {
                if (painkiller > 0) return 0;
                int n = 0;
                for (int i = 0; i < Parts; i++) if (pBleed[i] > 0 || pBone[i] > 0) n++;
                if (Starving) n++;
                return n;
            }
        }

        // ------------------------------------------------------------ strength
        public int strLvl = 1; public float strXp;
        public float StrMaxWeight { get { return 10f + Mathf.Min(10f, 1.5f * (strLvl - 1)); } }
        public float StrDamage { get { return Mathf.Min(20f, 5f + 0.5f * (strLvl - 1)); } }
        public float StrXpNeed { get { return 8f + strLvl * 4f; } }
        public void StrengthXp(float x)
        {
            strXp += x;
            while (strXp >= StrXpNeed) { strXp -= StrXpNeed; strLvl++; Msg("Sức mạnh (Strength) lên cấp " + strLvl + ": mang tối đa " + StrMaxWeight.ToString("0.#") + " kg, sát thương cận chiến cơ bản " + StrDamage.ToString("0.#") + "."); }
        }
        public float Overweight { get { return Mathf.Max(0, inv.Weight - inv.Capacity); } }

        // ------------------------------------------------------------ derived speeds
        /// <summary>Action Speed (note): 100% minus wet, overweight, broken hands, pain, stunned, dehydrated, starving.</summary>
        public float ActionSpeed
        {
            get
            {
                float s = 1f - 0.025f * WetStacks - (Overweight > 0 ? 0.3f : 0) - 0.2f * BrokenHands - 0.1f * PainStacks
                          - (Stunned ? 0.1f : 0) - (Dehydrated ? 0.1f : 0) - (Starving ? 0.1f : 0)
                          - 0.1f * dirt / 100f - (Exhausted0 ? 0.35f : 0);
                return Mathf.Clamp(s, 0.2f, 1f);
            }
        }

        /// <summary>Movement Speed (note): 100% minus broken legs, overweight (per kg), stunned, starving, dehydrated.</summary>
        public float MoveSpeed
        {
            get
            {
                float s = 1f - 0.3f * BrokenLegs * (painkiller > 0 ? 0.6f : 1f) - 0.025f * Overweight - (Stunned ? 0.1f : 0) - (Starving ? 0.15f : 0) - (Dehydrated ? 0.15f : 0);
                return Mathf.Clamp(s, 0.15f, 1f);
            }
        }

        /// <summary>Vision (note): stunned -35%, mist -25%.</summary>
        public float Vision
        {
            get
            {
                float v = 1f - (Stunned ? 0.35f : 0) - (DayNight.I != null && DayNight.I.Mist ? 0.25f : 0);
                return Mathf.Clamp(v, 0.3f, 1f);
            }
        }

        /// <summary>Melee damage: Strength base damage + weapon, -5% hungry / -25% starving.</summary>
        public float MeleeDamage(ItemDef d)
        {
            float dmg = StrDamage + (d != null ? d.dmg : 0);
            if (Starving) dmg *= 0.75f; else if (Hungry) dmg *= 0.95f;
            if (Exhausted0) dmg *= 0.5f;   // 0% stamina: -50% melee damage
            return dmg;
        }

        float dazeT = 8f, starveMsgT;

        /// <summary>Per-second body simulation for the note: bleeding, broken bones, wet parts, starving / dehydrated, death.</summary>
        void BodyParts(float dt, bool rain, bool warm)
        {
            // wet (note): max 6 stacks; standing in the rain adds a stack every few seconds (fewer with a raincoat / hat /
            // boots); each stack has its own 1-minute cooldown; a towel / cloth or a heat source removes them
            var e = inv.eq;
            bool coat = e["body"] != null && e["body"].id == "raincoat";
            int exposed = 0;
            for (int i = 0; i < Parts; i++)
            {
                bool covered = i == (int)BP.Head ? e["head"] != null || coat
                             : i == (int)BP.Body ? coat
                             : i == (int)BP.HandL || i == (int)BP.HandR ? e["hands"] != null && coat
                             : i == (int)BP.Feet ? e["feet"] != null && (e["feet"].id == "boots" || e["feet"].id == "hiking_boots")
                             : coat && e["legs"] != null;
                if (rain && !covered) { exposed++; pWet[i] = Mathf.Min(100, pWet[i] + dt * 3f * DayNight.I.Rain); }
                else pWet[i] = Mathf.Max(0, pWet[i] - dt * (warm ? 6f : outdoors ? 0.5f : 1f));
            }
            if (rain && exposed > 0)
            {
                wetAddT += dt * DayNight.I.Rain * exposed / Parts;
                if (wetAddT >= 8f) { wetAddT = 0; if (wetStacks.Count < 6) { AddWet(1); if (wetStacks.Count == 1) Msg("Bị ướt (Wet): -2.5% tốc độ hành động mỗi lớp. Lau bằng Towel / Cloth hoặc sưởi gần lửa."); } }
            }
            else
            {
                for (int i = wetStacks.Count - 1; i >= 0; i--)
                {
                    wetStacks[i] -= dt * (warm ? 12f : 1f);
                    if (wetStacks[i] <= 0) wetStacks.RemoveAt(i);
                }
            }
            if (WetStacks == 0) for (int i = 0; i < Parts; i++) pWet[i] = Mathf.Min(pWet[i], 20);
            wet = WetStacks / 6f * 100f;

            // dirty: rain washes it slowly
            if (rain) dirt = Mathf.Max(0, dirt - dt * 0.15f);
            // dirty open wounds can get infected
            if (dirt > 60 && Bleeding && infection <= 0 && Random.value < dt * 0.002f) { infection = 1; Msg("Vết thương bẩn bị nhiễm trùng (Infected). Dùng Antiseptic."); }

            // bitten (note): 15 s to clean the bite with Antiseptic, then it can't be cured; 15 s more and you die
            if (biteT >= 0)
            {
                float before = biteT;
                biteT += dt;
                if (before < BiteCure && biteT >= BiteCure) Msg("Vết cắn đã không thể chữa được nữa...");
                if (biteT >= BiteDeath) { Msg("Bạn đã chết vì vết cắn của zombie."); Die(); return; }
            }
            if (stunnedT > 0) { stunnedT -= dt; if (stunnedT <= 0) Msg("Hết choáng."); }

            // bleeding and broken bones, per part
            for (int i = 0; i < Parts; i++)
            {
                if (pBleed[i] > 0) { DamagePart(i, pBleed[i] * 0.35f * dt); pBleed[i] = Mathf.Max(0, pBleed[i] - dt * 0.004f); }
                if (pBone[i] > 0) { pBone[i] -= dt * (pSplint[i] ? 3f : 1f); if (pBone[i] <= 0) { pBone[i] = 0; pSplint[i] = false; Msg(PartName[i] + ": xương đã lành."); } }
            }
            bleed = 0; foreach (var b in pBleed) bleed = Mathf.Max(bleed, b);
            boneT = 0; foreach (var b in pBone) boneT = Mathf.Max(boneT, b);
            splinted = false; for (int i = 0; i < Parts; i++) if (pBone[i] > 0 && pSplint[i]) splinted = true;

            // starving: -0.75 HP/s for the whole body; dehydrated: -1 HP/s; both make you stunned (dizzy spells)
            if (Starving) WholeBody(0.75f * dt);
            if (Dehydrated) WholeBody(1f * dt);
            if (Starving || Dehydrated)
            {
                dazeT -= dt;
                if (dazeT <= 0) { dazeT = Random.Range(14f, 26f); stun = Mathf.Max(stun, 0.6f); }
                starveMsgT -= dt;
                if (starveMsgT <= 0) { starveMsgT = 30f; Msg(Starving && Dehydrated ? "Đói lả và mất nước: mất máu toàn thân, choáng váng!" : Starving ? "Đói lả (Starving): -0.75 máu/giây, choáng, đánh yếu hơn. Ăn ngay!" : "Mất nước (Dehydrated): -1 máu/giây, choáng. Uống nước ngay!"); }
            }
            if (part[(int)BP.Head] <= 0 || part[(int)BP.Body] <= 0 || hp <= 0) Die();
        }

        /// <summary>A blow from a zombie / animal lands on one body part; that slot's armour reduces it.</summary>
        int PickPart()
        {
            float[] w = { 0.12f, 0.3f, 0.13f, 0.13f, 0.1f, 0.1f, 0.12f };
            float r = Random.value;
            for (int i = 0; i < w.Length; i++) { r -= w[i]; if (r <= 0) return i; }
            return 1;
        }

        public void BreakBone(int i)
        {
            if (i != (int)BP.HandL && i != (int)BP.HandR && i != (int)BP.LegL && i != (int)BP.LegR) return;
            if (pBone[i] > 0) return;
            pBone[i] = 600; pSplint[i] = false;
            Msg("Gãy xương " + PartName[i].ToLower() + " (Broken bone)! " + (i >= (int)BP.LegL ? "-30% tốc độ di chuyển" : "-20% tốc độ hành động") + ". Dùng Splint để cố định.");
            SFX.Play("hurt", transform.position);
        }

        /// <summary>Most-urgent part for a treatment.</summary>
        int Worst(float[] arr, bool positive = true)
        {
            int best = -1; float v = 0;
            for (int i = 0; i < Parts; i++) if (arr[i] > v) { v = arr[i]; best = i; }
            return best;
        }

        int MostHurt()
        {
            int best = 0; float r = 2;
            for (int i = 0; i < Parts; i++) { float q = part[i] / PartMax[i]; if (q < r) { r = q; best = i; } }
            return best;
        }

        /// <summary>Stamina per the note: walk +1.2%/s, crouch +2.4%/s, standing +1.5%/s, sprint -2.4%/s; starving: can't increase.</summary>
        void StaminaTick(float dt, bool moving)
        {
            if (InCar && car != null && car.IsBike) return;   // the bike handles it (Vehicle.Drive)
            float rate;
            if (running) rate = -2.4f;
            else if (crouch) rate = 2.4f;
            else if (moving) rate = 1.2f;
            else rate = 1.5f;
            if (rate > 0)
            {
                if (Starving) rate = 0;
                rate *= (wellRested > 0 ? 1.3f : 1f) * (fatigue > 70 ? 0.6f : 1f);
            }
            stamina = Mathf.Clamp(stamina + rate * dt, 0, 100);
        }

        /// <summary>Swing: -7.5% stamina per kg of weapon (fists count 0.4 kg). Throw: -3.75% per kg of the item.</summary>
        public float SwingCost(ItemDef d) { return 7.5f * Mathf.Max(0.4f, d != null ? d.w : 0.4f); }
        public float ThrowCost(ItemDef d) { return 3.75f * Mathf.Max(0.2f, d != null ? d.w : 0.2f); }
    }
}
