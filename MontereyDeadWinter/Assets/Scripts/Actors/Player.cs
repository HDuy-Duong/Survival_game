using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Main character: Body (HP, Stamina), State (Hunger, Thirst, Run -> tired/hungry), Protection (head/body/hands/legs/feet),
    /// Storage (inventory), combat, interaction, third-person camera.
    /// </summary>
    public partial class Player : MonoBehaviour
    {
        public static Player I;
        public Inventory inv = new Inventory();
        public float stamina = 100, hunger = 75, thirst = 70;
        public bool dead, running, exhausted, aiming, lightOn;
        public Vehicle car;
        public bool InCar { get { return car != null; } }
        public Vector3 Pos { get { return InCar ? car.transform.position : transform.position; } }
        public float hurtFlash;
        public Interactable focus;
        public string seaPrompt;

        // ---- health states (note "Health"): Bleeding, Broken bone, Poisoned, Infected, Sick -> Stunned, Wet, Tired / Well-rested, Burning...
        public float fatigue = 12, wet, bleed, poison, infection, sick, stun, burnT, wellRested, boneT, painkiller;
        public bool splinted, crouch, sleeping;
        public string surface = "";
        public Act act = Act.Idle; float actT, actDur; System.Action actDone; string actLabel;
        public bool Busy { get { return actT > 0; } }
        public float ActProgress { get { return actDur > 0 ? 1 - actT / actDur : 0; } }
        public string ActLabel { get { return actLabel; } }
        float vaultT, vaultDur; Vector3 vaultA, vaultB; bool climbing;
        float airMinVy, roofT; bool outdoors = true;

        CharacterController cc; public Body rig; Camera cam; Light torch;
        float yaw = 100, pitch = 12, vy, atkCd, animT, recoil, footT;
        Transform packVis;
        Transform weaponVis; string weaponVisId; float meleeTilt; // carry angle of a melee weapon below the fist tunnel
        const int Mask = ~(1 << 2);

        public void Init(Vector3 pos)
        {
            I = this;
            transform.position = pos;
            gameObject.layer = 2;
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.5f; cc.slopeLimit = 50;
            // main character from the reference: brown hair, glasses, light-blue T-shirt, dark brown trousers, black shoes
            rig = Body.Create(transform, Outfit.Player());
            rig.SetLayer(Body.VisLayer);
            cam = Camera.main;
            if (cam == null) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 900f;
            var tg = new GameObject("Flashlight"); tg.transform.SetParent(cam.transform, false); tg.transform.localPosition = new Vector3(0.3f, -0.2f, 0.5f);
            torch = tg.AddComponent<Light>(); torch.type = LightType.Spot; torch.spotAngle = 55; torch.range = 32; torch.intensity = 2.4f; torch.color = new Color(1f, 0.95f, 0.85f); torch.enabled = false;
            torch.shadows = LightShadows.Soft;
            // starting clothes & a few supplies
            inv.Add("tshirt"); inv.Find("tshirt").col = "#7d9ad6"; inv.Equip(inv.Find("tshirt"));
            inv.Add("pants"); inv.Find("pants").col = "#4a3d35"; inv.Equip(inv.Find("pants"));
            inv.Add("sneakers"); inv.Find("sneakers").col = "#3a332e"; inv.Equip(inv.Find("sneakers"));
            inv.Add("shoulder_strap"); inv.Equip(inv.Find("shoulder_strap"));
            inv.Add("flashlight"); inv.Equip(inv.Find("flashlight"), "offhand");
            inv.Add("snack"); inv.Add("bottled_water"); inv.Add("bandage"); inv.Add("band_aid", 2);
            inv.Add("knife"); inv.Equip(inv.Find("knife"));
            inv.Find("flashlight").charge = 70;
        }

        public void Msg(string s) { if (GameUI.I != null) GameUI.I.Msg(s); }

        bool Blocked { get { return GameUI.I == null || GameUI.I.Blocking; } }

        void Update()
        {
            if (Game.I == null || !Game.I.started) return;
            float dt = Time.deltaTime;
            hurtFlash = Mathf.Max(0, hurtFlash - dt * 1.5f);
            if (dead) { rig.Animate(Act.Dead, 0, 0, 1, 0, dt); return; }
            inv.baseCap = StrMaxWeight;
            Stats(dt);
            if (InCar) { DriveInput(dt); UpdateLight(dt); if (car != null && car.Open) rig.Animate(Act.Drive, 0, 0, 0, 0, dt); return; }
            if (actT > 0)
            {
                actT -= dt;
                if (actT <= 0) { var d = actDone; actDone = null; actLabel = null; if (d != null) d(); }
            }
            Move(dt);
            if (!Blocked && stun <= 0) { Combat(dt); Interact(); Hotkeys(); }
            UpdateWeaponVisual();
            UpdateLight(dt);
        }

        // ---------------- Survival stats ----------------
        void Stats(float dt)
        {
            float runMul = running ? 1f : 0f;
            hunger -= dt * (0.06f + 0.07f * runMul);   // Run -> Hunger
            thirst -= dt * (0.085f + 0.06f * runMul);
            bool moving = cc != null && cc.velocity.sqrMagnitude > 1;
            StaminaTick(dt, moving);
            HealthStates(dt);
            if (dead) return;
            if (stamina <= 0 && !exhausted) { exhausted = true; Msg("Kiệt sức! Không thể chạy cho tới khi thể lực hồi lại 20%."); }
            if (exhausted && stamina > 20) exhausted = false;
            // slow natural recovery when fed, watered and not hurt
            if (hunger > 60 && thirst > 60 && !Bleeding && poison <= 0 && infection < 60) Heal(0.08f * dt * (wellRested > 0 ? 1.5f : 1f));
            hunger = Mathf.Clamp(hunger, 0, 100); thirst = Mathf.Clamp(thirst, 0, 100);
            // Strength: carrying a heavy load trains it
            if (moving && inv.Weight > inv.Capacity * 0.7f) StrengthXp(dt * 0.03f);
            if (inv.Age(DayNight.HoursPerSecond * dt)) Msg("Một ít thức ăn đã bị hỏng (Rotten).");
            if (hp <= 0) Die();
        }

        public void Hit(float dmg, string src)
        {
            if (dead) return;
            int idx = PickPart();
            float arm = inv.Armor(PartSlot[idx]);
            float guard = 1 - Mathf.Clamp(arm, 0, 80) / 100f;
            float real = dmg * guard;
            DamagePart(idx, real); hurtFlash = 1;
            Msg(src + " tấn công vào " + PartName[idx].ToLower() + ": -" + real.ToString("0.#") + " máu" + (arm > 0 ? " (giáp chặn " + arm + "%)" : ""));
            if (Random.value < 0.35f * guard) { pBleed[idx] = Mathf.Max(pBleed[idx], 0.5f) + 0.3f; Msg(PartName[idx] + " đang chảy máu (Bleeding)! Dùng Bandage / Band-Aid."); }
            if (src == "Zombie" && !Bitten && Random.value < 0.04f * guard) { biteT = 0; Msg("BỊ CẮN (Bitten)! Bạn có " + BiteCure.ToString("0") + " giây để sát trùng bằng Antiseptic, nếu không sẽ chết!"); }
            if (src == "Zombie") AddDirt(4f);
            if (idx >= (int)BP.HandL && idx <= (int)BP.LegR && Random.value < 0.04f * guard) BreakBone(idx);
            if (idx == (int)BP.Head && Random.value < 0.3f * guard) Stun(0.8f);
            SFX.Play("hurt", transform.position);
            if (part[(int)BP.Head] <= 0 || part[(int)BP.Body] <= 0 || hp <= 0) Die();
        }

        public void Hurt(float dmg, string src)
        {
            if (dead) return;
            WholeBody(dmg); hurtFlash = Mathf.Max(hurtFlash, 0.5f);
            if (part[(int)BP.Head] <= 0 || part[(int)BP.Body] <= 0 || hp <= 0) Die();
        }

        void Die()
        {
            if (dead) return;
            dead = true;
            if (InCar) ExitVehicle();
            actT = 0; actDone = null;
            // Player corpse: everything you carried stays here as Storage
            var cg = new GameObject("PlayerCorpse");
            cg.transform.position = transform.position + Vector3.up * 0.3f;
            if (World.Root != null) cg.transform.SetParent(World.Root, true);
            var l = cg.AddComponent<Lootable>();
            l.lootType = "player"; l.label = "Xác của bạn (Player corpse)"; l.radius = 1.6f;
            l.items = new List<ItemStack>(inv.items);
            foreach (var kv in inv.eq) if (kv.Value != null) l.items.Add(kv.Value);
            GameUI.I.ShowDeath();
        }

        // ---------------- Movement ----------------
        void Move(float dt)
        {
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward, right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Vector2 input = Vector2.zero;
            if (!Blocked)
            {
                if (GIn.Key(KeyCode.W) || GIn.Key(KeyCode.UpArrow)) input.y += 1; if (GIn.Key(KeyCode.S) || GIn.Key(KeyCode.DownArrow)) input.y -= 1;
                if (GIn.Key(KeyCode.D) || GIn.Key(KeyCode.RightArrow)) input.x += 1; if (GIn.Key(KeyCode.A) || GIn.Key(KeyCode.LeftArrow)) input.x -= 1;
            }
            Vector3 wish = fwd * input.y + right * input.x;
            if (wish.sqrMagnitude > 1) wish.Normalize();
            if (stun > 0 || sleeping) wish = Vector3.zero;
            if (vaultT > 0) { DoVault(dt, fwd); return; }
            if (!Blocked && (GIn.Down(KeyCode.C) || GIn.Down(KeyCode.LeftControl))) crouch = !crouch;
            aiming = !Blocked && GIn.Mouse(1) && stun <= 0;
            running = !Blocked && GIn.Key(KeyCode.LeftShift) && wish.sqrMagnitude > 0.1f && !exhausted && stamina > 0 && !aiming && !Busy && BrokenLegs < 2;
            if (running) crouch = false;
            float spd = (running ? 6.4f : 3.5f) * (1 + inv.SpeedBonus) * MoveSpeed;
            if (crouch) spd *= 0.5f;
            if (aiming) spd *= 0.6f;
            if (Busy) spd *= 0.45f;
            if (fatigue > 90) spd *= 0.85f;
            spd *= SurfaceSpeed(surface);
            bool grounded = cc.isGrounded;
            if (grounded)
            {
                // Fall damage / broken bone on hard landings
                if (airMinVy < -12f)
                {
                    // landing hits the feet and legs
                    float dmg = (-airMinVy - 12f) * 5f;
                    DamagePart((int)BP.Feet, dmg * 0.5f); DamagePart((int)BP.LegL, dmg * 0.25f); DamagePart((int)BP.LegR, dmg * 0.25f); hurtFlash = 0.6f;
                    Msg("Ngã từ trên cao: bàn chân -" + (dmg * 0.5f).ToString("0") + ", chân -" + (dmg * 0.25f).ToString("0") + " mỗi bên");
                    if (airMinVy < -15f) BreakBone(Random.value < 0.5f ? (int)BP.LegL : (int)BP.LegR);
                }
                airMinVy = 0;
                vy = -1f;
                if (!Blocked && GIn.Down(KeyCode.Space) && stun <= 0 && !Busy)
                {
                    if (!TryVault(fwd, wish) && stamina > 2 && BrokenLegs == 0) { vy = 5.5f; stamina -= 2; crouch = false; }
                }
            }
            else { vy -= 18f * dt; airMinVy = Mathf.Min(airMinVy, vy); }
            cc.height = crouch ? 1.2f : 1.8f; cc.center = new Vector3(0, cc.height / 2, 0);
            cc.Move((wish * spd + Vector3.up * vy) * dt);
            if (transform.position.y < World.H(transform.position.x, transform.position.z) - 2) transform.position = new Vector3(transform.position.x, World.H(transform.position.x, transform.position.z) + 1, transform.position.z);
            // facing
            Vector3 face = aiming || atkCd > 0 || act == Act.Throw || act == Act.Reload ? fwd : wish;
            if (face.sqrMagnitude > 0.01f) rig.transform.rotation = Quaternion.Slerp(rig.transform.rotation, Quaternion.LookRotation(face), dt * 12f);
            float m = wish.magnitude * (running ? 1f : 0.6f);
            animT += dt * (running ? 11f : crouch ? 5f : 7f) * Mathf.Max(0.2f, wish.magnitude);
            Animate(grounded, m, dt);
            if (m > 0.1f && grounded) { footT -= dt * (running ? 1.6f : 1f); if (footT <= 0) { footT = crouch ? 0.7f : 0.45f; SFX.Play("step", transform.position, crouch ? 0.1f : SurfaceVolume(surface)); } }
            if (running) Spawner.Noise(transform.position, 9);
            surfT -= dt; if (surfT <= 0) { surfT = 0.3f; surface = DetectSurface(); }
            // swimming in the bay is not allowed: push back to shore
            if (World.IsSea(transform.position.x - 1, transform.position.z) && World.H(transform.position.x, transform.position.z) < -0.8f)
            {
                cc.Move(Vector3.right * 4 * dt);
                WholeBody(2 * dt);
                if (Random.value < 0.01f) Msg("Sóng biển và dòng chảy quá mạnh! Quay lại bờ.");
            }
        }

        void LateUpdate()
        {
            if (cam == null || Game.I == null) return;
            LateUpdate2();
            if (!Blocked)
            {
                var md = GIn.MouseDelta();
                yaw += md.x * 0.12f; pitch -= md.y * 0.12f;
            }
            pitch = Mathf.Clamp(pitch - recoil, -40, 75);
            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 20);
            Vector3 pivot = InCar ? car.transform.position + Vector3.up * (car.Open ? 1.9f : 2.4f) : transform.position + Vector3.up * (crouch ? 1.15f : 1.65f);
            float dist = InCar ? (car.Open ? 4.5f : car.type == "boxtruck" ? 10.5f : 8.5f) : aiming ? 2.1f : 4.2f;
            float shoulder = InCar ? 0 : 0.55f;
            var rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 desired = pivot + rot * new Vector3(shoulder, 0, -dist);
            Vector3 dir = desired - pivot;
            RaycastHit hit;
            if (Physics.SphereCast(pivot, 0.2f, dir.normalized, out hit, dir.magnitude, Mask, QueryTriggerInteraction.Ignore))
                desired = pivot + dir.normalized * Mathf.Max(0.4f, hit.distance - 0.1f);
            float gh = World.H(desired.x, desired.z) + 0.4f;
            if (desired.y < gh) desired.y = gh;
            cam.transform.position = desired;
            cam.transform.rotation = rot;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, aiming ? 45 : 62, Time.deltaTime * 10);
        }

        // ---------------- Combat ----------------
        void Combat(float dt)
        {
            atkCd -= dt;
            var w = inv.Weapon; var d = w != null ? w.Def : null;
            if (Busy) return;
            if (GIn.Down(KeyCode.R) && d != null && d.cat == Cat.Ranged) Reload();
            if (atkCd > 0 || Cursor.lockState != CursorLockMode.Locked) return;
            if (GIn.Down(KeyCode.V)) { Shove(); return; }
            bool press = GIn.MouseDown(0), hold = GIn.Mouse(0);
            if (d == null || d.cat == Cat.Melee) { if (press || hold) Melee(w, d); }
            else if (d.cat == Cat.Ranged) { if (press || (d.auto && hold)) Shoot(w, d); }
            else if (d.cat == Cat.Throw) { if (press) ThrowItem(w, d); }
        }

        void Melee(ItemStack w, ItemDef d)
        {
            float dmg = MeleeDamage(d), range = d != null ? d.range : 1.6f, cd = (d != null ? d.cd : 0.5f) / ActionSpeed;
            if (stamina < 5) cd *= 1.5f;
            stamina = Mathf.Max(0, stamina - SwingCost(d));
            atkCd = cd; rig.swing = 1f; Play(Act.Melee, Mathf.Max(0.45f, cd));
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            rig.transform.rotation = Quaternion.LookRotation(fwd);
            Vector3 origin = transform.position + Vector3.up * 1.1f;
            var done = new HashSet<IDamageable>();
            bool any = false;
            foreach (var c in Physics.OverlapSphere(origin + fwd * range * 0.5f, range * 0.75f, Mask, QueryTriggerInteraction.Collide))
            {
                var t = c.GetComponentInParent<IDamageable>();
                if (t == null || done.Contains(t) || !t.Alive) continue;
                Vector3 to = c.transform.position - transform.position; to.y = 0;
                if (Vector3.Angle(fwd, to) > 75) continue;
                done.Add(t);
                t.Damage(dmg, transform.position, false);
                any = true; AddDirt(1.2f);
                StrengthXp(0.5f + (d != null ? d.w * 0.3f : 0));
            }
            SFX.Play(any ? "hit" : "swing", transform.position);
            Spawner.Noise(transform.position, 8);
            if (any && w != null && d.dur > 0)
            {
                w.dur--;
                if (w.dur <= 0) { Msg(d.name + " đã hỏng! (dùng Duct tape / Glue / Whetstone / Handle để sửa trước khi hỏng)"); inv.eq["weapon"] = null; }
            }
        }

        /// <summary>V: shove the zombies in front back (Knocked back). Costs stamina, does no damage.</summary>
        void Shove()
        {
            if (stamina < 6) { Msg("Quá mệt để xô đẩy."); return; }
            stamina = Mathf.Max(0, stamina - 7.5f); atkCd = 0.6f / ActionSpeed; rig.swing = 1f; Play(Act.Melee, 0.5f);
            StrengthXp(0.3f);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            rig.transform.rotation = Quaternion.LookRotation(fwd);
            int n = 0;
            foreach (var z in Spawner.Z)
            {
                if (z == null || !z.Alive) continue;
                Vector3 to = z.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 1.4f) continue; to.y = 0;
                if (to.magnitude > 1.9f || Vector3.Angle(fwd, to) > 70) continue;
                z.Shove(transform.position, stamina > 30 ? 1f : 0.6f); n++;
            }
            SFX.Play(n > 0 ? "hit" : "swing", transform.position);
            if (n > 0) Msg("Xô ngã " + n + " zombie! (đánh zombie đang ngã: x1.5 sát thương)");
        }

        void Shoot(ItemStack w, ItemDef d)
        {
            if (w.mag <= 0) { Msg("Hết đạn! Nhấn R để nạp (" + DB.Get(d.ammo).name + ": " + inv.Count(d.ammo) + ")"); atkCd = 0.4f; SFX.Play("click", transform.position); return; }
            w.mag--; atkCd = d.cd; Play(Act.Fire, 0.25f);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            rig.transform.rotation = Quaternion.LookRotation(fwd);
            Vector3 muzzle = rig.hand.position + rig.transform.forward * 0.4f;
            for (int i = 0; i < Mathf.Max(1, d.pellets); i++)
            {
                Vector3 dir = (cam.transform.forward + Random.insideUnitSphere * d.spread * (aiming ? 0.5f : 1.4f)).normalized;
                RaycastHit hit;
                Vector3 end = cam.transform.position + dir * 150f;
                if (Physics.Raycast(cam.transform.position, dir, out hit, 150f, Mask, QueryTriggerInteraction.Collide))
                {
                    end = hit.point;
                    var t = hit.collider.GetComponentInParent<IDamageable>();
                    var hb = hit.collider.GetComponent<Hitbox>();
                    if (t != null && t.Alive) t.Damage(d.dmg, transform.position, hb != null && hb.head);
                }
                Fx.Tracer(muzzle, end);
            }
            recoil += d.cat == Cat.Ranged && d.ammo == "ammo_762" ? 4f : 1.5f;
            Spawner.Noise(transform.position, d.noise);
            SFX.Play(d.ammo == "arrow" ? "bow" : "gun", transform.position);
        }

        void Reload()
        {
            var w = inv.Weapon; var d = w.Def;
            int need = d.mag - w.mag, have = inv.Count(d.ammo);
            if (need <= 0) return;
            if (have <= 0) { Msg("Không có " + DB.Get(d.ammo).name + "."); return; }
            SFX.Play("click", transform.position);
            StartAction(Act.Reload, 1.4f, "Nạp đạn", () =>
            {
                if (inv.Weapon != w) return;
                int take = Mathf.Min(d.mag - w.mag, inv.Count(d.ammo));
                inv.Remove(d.ammo, take); w.mag += take;
                Msg("Nạp đạn " + d.name + " [" + w.mag + "/" + d.mag + "]");
                SFX.Play("click", transform.position);
            });
        }

        void ThrowItem(ItemStack w, ItemDef d)
        {
            atkCd = 0.8f / ActionSpeed; rig.swing = 1f; Play(Act.Throw, 0.7f);
            stamina = Mathf.Max(0, stamina - ThrowCost(d));
            Vector3 v = cam.transform.forward * (d.throwKind == "knife" ? 24f : 15f) + Vector3.up * (d.throwKind == "knife" ? 1f : 4f);
            Projectile.Throw(d.throwKind, d.dmg, d.radius, transform.position + Vector3.up * 1.6f + cam.transform.forward * 0.8f, v);
            w.q--;
            if (w.q <= 0) inv.eq["weapon"] = null;
            SFX.Play("swing", transform.position);
        }

        // ---------------- Interaction ----------------
        void Interact()
        {
            focus = Interactable.Nearest(transform.position);
            seaPrompt = null;
            if (focus == null && transform.position.x < World.CoastX(transform.position.z) + 6) seaPrompt = "[E] Uống nước biển (mặn: -nước, -máu)" + (HasFillable() ? "   [G] Lấy nước biển (mặn)" : "");
            if (GIn.Down(KeyCode.E))
            {
                if (focus != null) focus.Use(this);
                else if (seaPrompt != null) { thirst = Mathf.Max(0, thirst - 10); Hurt(5, "Nước biển"); Msg("Nước biển mặn: -10 nước, -5 máu. Hãy tìm nước sạch!"); }
            }
            if (GIn.Down(KeyCode.G) && focus != null && focus.Prompt2(this) != null) focus.Use2(this);
            else if (GIn.Down(KeyCode.G) && focus == null && seaPrompt != null && HasFillable()) FillContainers(false, 9999, "biển", true);
            if (GIn.Down(KeyCode.B)) GameUI.I.OpenBuild();
        }

        void Hotkeys()
        {
            if (GIn.Down(KeyCode.Q)) CycleWeapon();
            if (GIn.Down(KeyCode.F)) ToggleLight();
        }

        // ================================================================ animation & actions
        Act shotAct; float shotT, shotDur;
        float surfT;

        /// <summary>Plays a short one-shot animation (melee swing, fire recoil, throw, equip) on top of moving.</summary>
        public void Play(Act a, float dur) { shotAct = a; shotT = shotDur = dur; }

        /// <summary>Timed action (eat, drink, use, reload, build, repair): plays its animation, then runs 'done'.</summary>
        public bool StartAction(Act a, float dur, string label, System.Action done)
        {
            if (Busy) { Msg("Đang " + (actLabel ?? "bận") + "..."); return false; }
            dur /= ActionSpeed; // Action Speed (note): wet, overweight, broken hands, pain, stunned... make everything slower
            act = a; actT = actDur = dur; actDone = done; actLabel = label;
            return true;
        }

        public void CancelAction() { actT = 0; actDone = null; actLabel = null; }

        int WeaponKind()
        {
            var w = inv.Weapon; if (w == null) return 0;
            var d = w.Def;
            if (d.cat == Cat.Melee) return 1;
            if (d.cat == Cat.Ranged) return d.mag > 12 || d.id.Contains("rifle") || d.id == "shotgun" || d.id == "carbine" || d.id.Contains("bow") ? 3 : 2;
            return 4;
        }

        void Animate(bool grounded, float m, float dt)
        {
            Act a; float k = 0;
            int wk = WeaponKind();
            shotT -= dt;
            bool looting = GameUI.I != null && GameUI.I.LootTarget != null;
            if (!grounded && vy > -8f && airMinVy > -30) a = Act.Jump;
            else if (actT > 0) { a = act; k = ActProgress; }
            else if (shotT > 0) { a = shotAct; k = 1 - shotT / shotDur; }
            else if (looting) a = Act.Loot;
            else if (aiming && (wk == 2 || wk == 3)) a = Act.Aim;
            else if (aiming && wk == 4) { a = Act.Throw; k = 0.35f; }
            else if (crouch) a = m > 0.05f ? Act.CrouchWalk : Act.Crouch;
            else if (m > 0.05f && Limping && painkiller <= 0) a = Act.Limp;
            else if (running) a = Act.Sprint;
            else if (m > 0.05f) a = Act.Walk;
            else a = Act.Idle;
            if (!grounded && airMinVy < -8f) a = Act.Jump;
            if (DebugShots.Force.HasValue) { a = DebugShots.Force.Value; if (a == Act.Walk || a == Act.Sprint) { m = 1; animT += dt * (a == Act.Sprint ? 14f : 8f); } }
            rig.Animate(a, Mathf.Clamp01(m / 0.6f), animT, k, wk, dt);
            if (weaponVis != null && meleeTilt > 0)
            {
                // relaxed carry: the head hangs forward-down; swings use the straight fist tunnel
                bool carry = a == Act.Idle || a == Act.Walk || a == Act.Crouch || a == Act.CrouchWalk || a == Act.Limp || a == Act.Sprint || a == Act.Jump;
                var tq = Quaternion.Euler(carry ? meleeTilt : 0, 0, 0);
                weaponVis.localRotation = Quaternion.Slerp(weaponVis.localRotation, tq, 1 - Mathf.Exp(-12f * dt));
            }
            // clothes, shoes, hat, bags...: the model is dressed from the equipment slots
            if (rig.Skinned) { rig.SetLook(Look.FromInventory(inv, true)); return; }
            bool pack = inv.eq["back"] != null;
            if (pack && packVis == null)
            {
                packVis = Rig.Part(rig.chest, new Vector3(0, 0.12f, -0.22f), new Vector3(0.36f, 0.46f, 0.2f), N.Hex(inv.eq["back"].id.Contains("tactical") ? "#4b5240" : "#5a4632"));
                Rig.Part(packVis, new Vector3(0, -0.25f, 0.3f), new Vector3(0.9f, 0.3f, 0.6f), N.Hex("#3d3128"));
                foreach (var t in packVis.GetComponentsInChildren<Transform>()) t.gameObject.layer = Body.VisLayer;
            }
            else if (!pack && packVis != null) { Destroy(packVis.gameObject); packVis = null; }
        }

        // ---- Vault / Climb (Space at a low wall, fence, car or ledge)
        bool TryVault(Vector3 fwd, Vector3 wish)
        {
            Vector3 dir = wish.sqrMagnitude > 0.01f ? wish.normalized : rig.transform.forward;
            dir.y = 0; dir.Normalize();
            Vector3 feet = transform.position;
            RaycastHit h;
            if (!Physics.Raycast(feet + Vector3.up * 0.45f, dir, out h, 1.0f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (h.collider.GetComponentInParent<IDamageable>() != null) return false;
            // find the top of the obstacle
            RaycastHit top;
            Vector3 probe = h.point + dir * 0.3f + Vector3.up * 2.6f;
            if (!Physics.Raycast(probe, Vector3.down, out top, 2.6f, Mask, QueryTriggerInteraction.Ignore)) return false;
            float hgt = top.point.y - feet.y;
            if (hgt < 0.35f || hgt > 2.3f) return false;
            // something above the top? (need room for the body)
            if (Physics.Raycast(top.point + Vector3.up * 0.1f, Vector3.up, 1.7f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (stamina < 1) { Msg("Quá mệt để trèo."); return true; }
            if (BrokenLegs > 0 && hgt > 1.3f) { Msg("Chân gãy: không leo được."); return true; }
            Vector3 over = top.point + dir * 0.8f;
            RaycastHit far = new RaycastHit();
            bool thin = hgt <= 1.3f && Physics.Raycast(over + Vector3.up * 0.3f, Vector3.down, out far, hgt + 1.0f, Mask, QueryTriggerInteraction.Ignore) && far.point.y < top.point.y - 0.3f
                        && !Physics.Raycast(top.point + Vector3.up * 0.4f, dir, 1.2f, Mask, QueryTriggerInteraction.Ignore);
            vaultA = feet;
            if (thin) { vaultB = far.point + dir * 0.3f; climbing = false; vaultDur = 0.65f; }
            else { vaultB = top.point + dir * 0.35f; climbing = hgt > 1.3f; vaultDur = climbing ? 1.3f : 0.7f; }
            vaultT = vaultDur; cc.enabled = false; crouch = false;
            stamina = Mathf.Max(0, stamina - (climbing ? 16f : 0.4f)); // Climb -16%, Vault -0.4% (note)
            rig.transform.rotation = Quaternion.LookRotation(dir);
            Spawner.Noise(feet, 6);
            return true;
        }

        void DoVault(float dt, Vector3 fwd)
        {
            vaultT -= dt;
            float k = 1 - Mathf.Clamp01(vaultT / vaultDur);
            float peak = Mathf.Max(vaultA.y, vaultB.y) + (climbing ? 0.1f : 0.35f);
            float horiz = climbing ? Mathf.Clamp01((k - 0.55f) / 0.45f) : k;
            float vert = climbing ? Mathf.Clamp01(k / 0.7f) : Mathf.Sin(k * Mathf.PI);
            Vector3 p = Vector3.Lerp(vaultA, vaultB, horiz);
            p.y = climbing ? Mathf.Lerp(vaultA.y, vaultB.y, Mathf.SmoothStep(0, 1, vert)) : Mathf.Lerp(Mathf.Lerp(vaultA.y, vaultB.y, k), peak, vert);
            transform.position = p;
            animT += dt * 6;
            rig.Animate(climbing ? Act.Climb : Act.Vault, 0, animT, k, WeaponKind(), dt);
            if (vaultT <= 0) { transform.position = vaultB + Vector3.up * 0.05f; cc.enabled = true; vy = -1; airMinVy = 0; }
        }

        // ---- surfaces (note "Flooring"): footsteps & speed
        static readonly string[] SurfVN = { "Đường nhựa", "Vỉa hè", "Vạch qua đường", "Đường đất", "Đường sỏi", "Đường lát đá", "Bãi cỏ (Meadow)", "Bụi rậm (Brush)", "Cát", "Sàn gỗ", "Sàn gạch (Tiles)", "Bê tông" };

        string DetectSurface()
        {
            RaycastHit h;
            Vector3 p = transform.position;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out h, 1.5f, Mask, QueryTriggerInteraction.Ignore))
            {
                var b = h.collider.GetComponentInParent<Bld>();
                if (b != null)
                {
                    switch (b.type)
                    {
                        case "hospital": case "school": case "office": case "store": case "bank": case "restaurant": case "gas": case "library": return "Sàn gạch (Tiles)";
                        case "carpark": case "warehouse": case "factory": case "barracks": case "armory": case "depot": return "Bê tông";
                        default: return "Sàn gỗ";
                    }
                }
                if (h.collider.name == "Roads") return World.RoadSurface(p.x, p.z);
            }
            return World.GroundSurface(p.x, p.z);
        }

        static float SurfaceSpeed(string s)
        {
            switch (s)
            {
                case "Cát": return 0.85f;
                case "Bụi rậm (Brush)": return 0.8f;
                case "Đường sỏi": return 0.95f;
                case "Đường đất": return 0.97f;
                default: return 1f;
            }
        }

        static float SurfaceVolume(string s)
        {
            switch (s)
            {
                case "Sàn gỗ": return 0.35f;
                case "Đường sỏi": return 0.4f;
                case "Bụi rậm (Brush)": return 0.32f;
                case "Cát": case "Bãi cỏ (Meadow)": return 0.15f;
                default: return 0.25f;
            }
        }

        // ---- health states
        public bool Limping { get { return BrokenLegs > 0 || part[(int)BP.LegL] < 6 || part[(int)BP.LegR] < 6 || part[(int)BP.Feet] < 6; } }

        public void BreakBone()
        {
            BreakBone(Random.value < 0.5f ? (int)BP.LegL : (int)BP.LegR);
        }

        public void SetOnFire(float t)
        {
            if (wet > 40 || (DayNight.I != null && DayNight.I.Raining && outdoors)) return;
            if (burnT <= 0) Msg("Bạn đang bốc cháy (Burning)! Tránh xa lửa.");
            burnT = Mathf.Max(burnT, t);
        }

        void HealthStates(float dt)
        {
            // fatigue -> Tired; sleeping in a bed -> Well-rested
            fatigue = Mathf.Clamp(fatigue + dt * (running ? 0.16f : 0.08f), 0, 100);
            if (wellRested > 0) wellRested -= dt;
            if (painkiller > 0) painkiller -= dt;
            // wet: rain outdoors; dries indoors and near a fire
            roofT -= dt;
            if (roofT <= 0) { roofT = 0.5f; outdoors = !Physics.Raycast(transform.position + Vector3.up * 2.2f, Vector3.up, 40f, Mask, QueryTriggerInteraction.Ignore); }
            bool rain = DayNight.I != null && DayNight.I.Raining && outdoors && !InCar;
            var fire = CookStation.NearestTo(transform.position, 4f);
            bool warm = fire != null && fire.on && fire.temp > 80;
            BodyParts(dt, rain, warm);
            if (dead) return;
            if (wet > 70 && !warm && Random.value < dt * 0.004f && sick <= 0) { sick = 90; Msg("Bị ướt lâu nên cảm lạnh (Sick)."); }
            // bleeding

            // poisoned
            if (poison > 0) { poison -= dt; DamagePart((int)BP.Body, 0.2f * dt); }
            // sick -> stunned (vomiting)
            if (sick > 0)
            {
                sick -= dt;
                if (stun <= 0 && Random.value < dt * 0.04f) { thirst = Mathf.Max(0, thirst - 4); Msg("Buồn nôn, choáng váng..."); Stun(1.2f); }
            }
            if (stun > 0) stun -= dt;
            // infected: grows; antiseptic only helps while early
            if (infection > 0) { infection = Mathf.Min(100, infection + dt * 0.05f); if (infection > 60) WholeBody(0.12f * dt); }
            // burning
            if (burnT > 0) { burnT -= dt; WholeBody(6f * dt); if (rain || wet > 40) burnT = 0; if (Random.value < dt * 2) SFX.Play("hurt", transform.position, 0.4f); }
            // broken bone heals slowly (3x with a splint)
            if (part[(int)BP.Head] <= 0 || part[(int)BP.Body] <= 0 || hp <= 0) Die();
        }

        /// <summary>HUD chips: text + severity (0 good, 1 warning, 2 danger).</summary>
        public List<KeyValuePair<string, int>> States()
        {
            var l = new List<KeyValuePair<string, int>>();
            System.Action<string, int> A = (t, k) => l.Add(new KeyValuePair<string, int>(t, k));
            if (Starving) A("Đói lả (Starving)", 2); else if (Hungry) A("Đói (Hungry) -5% sát thương", 1);
            if (Dehydrated) A("Mất nước (Dehydrated)", 2); else if (thirst < 25) A("Khát (Thirsty)", 1);
            if (PainStacks > 0) A("Đau (Pain) x" + PainStacks, 2);
            if (fatigue > 70) A("Mệt mỏi (Tired)", 1);
            if (wellRested > 0) A("Ngủ đủ (Well-rested)", 0);
            if (WetStacks > 0) A("Ướt (Wet) x" + WetStacks, 1);
            for (int i = 0; i < Parts; i++) if (pBleed[i] > 0) A("Chảy máu: " + PartName[i].ToLower(), 2);
            for (int i = 0; i < Parts; i++) if (pBone[i] > 0) A("Gãy xương " + PartName[i].ToLower() + (pSplint[i] ? " (đã nẹp)" : ""), 2);
            if (poison > 0) A("Ngộ độc (Poisoned)", 2);
            if (infection > 0) A("Nhiễm trùng (Infected) " + Mathf.RoundToInt(infection) + "%", 2);
            if (Bitten) A(biteT < BiteCure ? "BỊ CẮN: sát trùng trong " + Mathf.CeilToInt(BiteCure - biteT) + "s!" : "Vết cắn không chữa được: " + Mathf.CeilToInt(BiteDeath - biteT) + "s", 2);
            if (Stunned) A("Choáng (Stunned)" + (stunnedT > 0 ? " " + Mathf.CeilToInt(stunnedT) + "s" : ""), 2); else if (sick > 0) A("Ốm (Sick)", 1);
            if (dirt >= 1) A("Bẩn (Dirty) " + Mathf.RoundToInt(dirt) + "%", dirt >= 100 ? 2 : dirt > 50 ? 1 : 0);
            if (Exhausted0) A("Hết thể lực: -50% sát thương, -35% hành động", 2);
            if (DayNight.I != null && DayNight.I.Mist) A("Sương mù: tầm nhìn -25%", 1);
            if (burnT > 0) A("Bốc cháy (Burning)", 2);
            if (Overweight > 0) A("Quá tải (Overweight) +" + Overweight.ToString("0.#") + " kg", 1);
            if (exhausted) A("Kiệt sức", 1);
            if (painkiller > 0) A("Giảm đau", 0);
            if (l.Count == 0 || (l.Count == 1 && l[0].Value == 0)) l.Insert(0, new KeyValuePair<string, int>("Khỏe mạnh (Healthy)", 0));
            return l;
        }

        /// <summary>Sleep in a bed: time passes, fatigue is gone, Well-rested for a while.</summary>
        public void Sleep()
        {
            if (fatigue < 25) { Msg("Bạn chưa buồn ngủ."); return; }
            foreach (var z in Spawner.Z) if (z != null && z.Alive && (z.transform.position - transform.position).magnitude < 14f) { Msg("Không thể ngủ khi có zombie ở gần!"); return; }
            StartAction(Act.Crouch, 2.5f, "Đi ngủ", () =>
            {
                float hours = Mathf.Clamp(fatigue / 12f, 2f, 8f);
                if (DayNight.I != null) DayNight.I.Skip(hours);
                hunger = Mathf.Max(0, hunger - hours * 2.5f); thirst = Mathf.Max(0, thirst - hours * 3.5f);
                if (!Starving && !Dehydrated) Heal(hours * 5); fatigue = 0; wellRested = 300; if (!Starving) stamina = 100;
                for (int i = 0; i < Parts; i++) { if (pBone[i] > 0) pBone[i] = Mathf.Max(1, pBone[i] - hours * 40); pWet[i] = 0; }
                wetStacks.Clear(); stunnedT = 0;
                Msg("Đã ngủ " + hours.ToString("0") + " giờ. Tỉnh dậy sảng khoái (Well-rested).");
            });
        }

        // ---- dropping / picking up
        public void DropItem(ItemStack s, int q)
        {
            if (s == null) return;
            ItemStack part;
            if (q >= s.q) { inv.Take(s); part = s; }
            else part = s.Split(q);
            GroundPile.Drop(transform.position + rig.transform.forward * 0.6f, part);
            Play(Act.Loot, 0.5f);
            Msg("Đã thả " + part.Def.name + (part.q > 1 ? " x" + part.q : "") + " xuống đất.");
        }

        void Spill()
        {
            if (inv.spill.Count == 0) return;
            foreach (var s in inv.spill) GroundPile.Drop(transform.position + rig.transform.forward * 0.5f, s);
            Msg("Túi đầy - " + inv.spill.Count + " món rơi xuống đất.");
            inv.spill.Clear();
        }

        void LateUpdate2()
        {
            Spill();
            // guns point where the camera looks while aiming / firing
            if (weaponVis != null && cam != null)
            {
                int wk = WeaponKind();
                if ((wk == 2 || wk == 3) && (aiming || (shotT > 0 && shotAct == Act.Fire) || act == Act.Aim))
                    weaponVis.rotation = Quaternion.LookRotation(cam.transform.forward);
                else weaponVis.localRotation = Quaternion.Euler(wk == 1 ? 80 : 60, 0, 0);
            }
        }

        // ---- Build (note: Build action)
        public static readonly string[][] Recipes =
        {
            new[] { "campfire", "Lửa trại", "3 Wood + Lighter/Matches" },
            new[] { "grill", "Bếp nướng dã chiến", "4 Scrap metal + 2 Stone" },
            new[] { "barricade", "Rào chắn gỗ", "4 Wood + 4 Nails + Hammer" },
            new[] { "crate", "Thùng chứa đồ (18 ô)", "5 Wood + 6 Nails + Hammer" },
        };

        public bool CanBuild(string id, out string why)
        {
            why = null;
            switch (id)
            {
                case "campfire":
                    if (inv.Count("wood") < 3) why = "Cần 3 Wood.";
                    else if (!((inv.Find("lighter") != null && inv.Find("lighter").uses > 0) || (inv.Find("matches") != null && inv.Find("matches").uses > 0))) why = "Cần Lighter hoặc Matches.";
                    break;
                case "grill": if (inv.Count("scrap_metal") < 4 || inv.Count("stone") < 2) why = "Cần 4 Scrap metal + 2 Stone."; break;
                case "barricade": if (inv.Count("wood") < 4 || inv.Count("nails") < 4 || !inv.Has("hammer")) why = "Cần 4 Wood + 4 Nails + Hammer."; break;
                case "crate": if (inv.Count("wood") < 5 || inv.Count("nails") < 6 || !inv.Has("hammer")) why = "Cần 5 Wood + 6 Nails + Hammer."; break;
            }
            if (why == null && InCar) why = "Hãy xuống xe.";
            return why == null;
        }

        public void Build(string id)
        {
            string why;
            if (!CanBuild(id, out why)) { Msg(why); return; }
            if (id == "campfire") { BuildCampfire(); return; }
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            StartAction(Act.Build, 3.2f, "Xây dựng", () =>
            {
                string w2; if (!CanBuild(id, out w2)) { Msg(w2); return; }
                Vector3 p = transform.position + fwd * 1.6f;
                RaycastHit h; float gy = World.H(p.x, p.z);
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 4f, Mask, QueryTriggerInteraction.Ignore)) gy = h.point.y;
                p.y = gy;
                var mb = new MB();
                var wood = Mat.Get("#7a5a3c"); var dark = Mat.Get("#5a4230");
                GameObject go;
                switch (id)
                {
                    case "grill":
                        inv.Remove("scrap_metal", 4); inv.Remove("stone", 2);
                        mb.Box(Mat.Get("#4a4c4e"), new Vector3(0, 0.55f, 0), new Vector3(0.9f, 0.3f, 0.55f));
                        for (int i = 0; i < 4; i++) mb.Box(Mat.Get("#2d2e2f"), new Vector3(i < 2 ? -0.4f : 0.4f, 0.25f, i % 2 == 0 ? -0.22f : 0.22f), new Vector3(0.05f, 0.5f, 0.05f));
                        for (int i = 0; i < 6; i++) mb.Box(Mat.Get("#9a9b98"), new Vector3(-0.38f + i * 0.15f, 0.72f, 0), new Vector3(0.02f, 0.02f, 0.5f));
                        go = mb.Make("Grill", World.Root);
                        go.transform.position = p; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
                        go.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.8f, 0.6f);
                        var st = go.AddComponent<CookStation>(); st.kind = "grill"; st.radius = 1.6f;
                        Msg("Đã dựng bếp nướng dã chiến. Thêm Củi / Than vào ô nhiên liệu rồi Bật bếp.");
                        break;
                    case "barricade":
                        inv.Remove("wood", 4); inv.Remove("nails", 4);
                        for (int i = 0; i < 4; i++) mb.Box(wood, new Vector3(0, 0.3f + i * 0.42f, 0), new Vector3(2.4f, 0.3f, 0.08f), 0);
                        mb.Box(dark, new Vector3(-1f, 0.9f, -0.06f), new Vector3(0.12f, 1.8f, 0.1f)); mb.Box(dark, new Vector3(1f, 0.9f, -0.06f), new Vector3(0.12f, 1.8f, 0.1f));
                        go = mb.Make("Barricade", World.Root);
                        go.transform.position = p; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
                        var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(2.4f, 1.9f, 0.2f); bc.center = new Vector3(0, 0.95f, 0);
                        Msg("Đã dựng rào chắn gỗ - zombie phải đi vòng.");
                        break;
                    default:
                        inv.Remove("wood", 5); inv.Remove("nails", 6);
                        mb.Box(wood, new Vector3(0, 0.35f, 0), new Vector3(1.1f, 0.7f, 0.7f));
                        mb.Box(dark, new Vector3(0, 0.71f, 0), new Vector3(1.14f, 0.06f, 0.74f));
                        go = mb.Make("BuiltCrate", World.Root);
                        go.transform.position = p; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
                        var cb = go.AddComponent<BoxCollider>(); cb.size = new Vector3(1.1f, 0.75f, 0.7f); cb.center = new Vector3(0, 0.37f, 0);
                        var l = go.AddComponent<Lootable>(); l.lootType = "built_crate"; l.label = "Thùng chứa tự đóng"; l.items = new List<ItemStack>(); l.radius = 1.4f;
                        Msg("Đã đóng thùng chứa đồ (18 ô).");
                        break;
                }
                SFX.Play("chop", p);
                Spawner.Noise(p, 15);
            });
        }

        void CycleWeapon()
        {
            var list = new List<ItemStack>();
            foreach (var s in inv.items) if (s.Def.IsWeapon) list.Add(s);
            if (list.Count == 0) { if (inv.Weapon != null) { inv.Unequip("weapon"); Msg("Tay không."); } return; }
            inv.Equip(list[0]); Play(Act.Equip, 0.55f);
            Msg("Cầm: " + inv.Weapon.Def.name);
        }

        public void ToggleLight()
        {
            bool head = inv.eq["head"] != null && inv.eq["head"].id == "headlamp";
            var fl = inv.Find("flashlight");
            if (!head && (fl == null || fl.charge <= 0)) { Msg(fl == null ? "Không có Flashlight / Headlamp." : "Flashlight hết pin - lắp Battery."); lightOn = false; return; }
            lightOn = !lightOn;
            SFX.Play("click", transform.position);
        }

        void UpdateLight(float dt)
        {
            bool head = inv.eq["head"] != null && inv.eq["head"].id == "headlamp";
            var fl = inv.Find("flashlight");
            if (lightOn && !head && fl != null)
            {
                fl.charge -= dt * 0.35f;
                if (fl.charge <= 0) { fl.charge = 0; lightOn = false; Msg("Flashlight hết pin."); }
            }
            if (lightOn && !head && fl == null) lightOn = false;
            torch.enabled = lightOn;
        }

        void UpdateWeaponVisual()
        {
            var w = inv.Weapon;
            string id = w != null ? w.id : null;
            if (id == weaponVisId) return;
            weaponVisId = id;
            if (weaponVis != null) Destroy(weaponVis.gameObject);
            rig.weaponGrip = null; meleeTilt = 0;
            if (w == null) return;
            var d = w.Def;
            var g = new GameObject("Weapon").transform;
            g.SetParent(rig.hand, false);
            g.localRotation = Quaternion.Euler(90, 0, 0);
            bool fist = rig.Skinned;
            if (fist && d.cat == Cat.Ranged) rig.weaponGrip = g;
            if (fist && d.cat != Cat.Ranged) g.localRotation = Quaternion.identity;
            if (fist && AssetLib.HasWeapon(d.id) && AssetLib.Weapon(d.id, g) != null)
            {
                // asset-pack model: handle / pistol grip sits in the closed fist (see AssetLib.Weapon)
                foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = Body.VisLayer;
                weaponVis = g;
                if (d.cat == Cat.Melee) meleeTilt = MeleeTilt(g);
                return;
            }
            if (d.cat == Cat.Melee)
            {
                // the handle runs through the closed fist (thumb side forward), like a real grip
                if (fist) g.localRotation = Quaternion.identity;
                float len = d.range * 0.45f;
                Rig.Part(g, new Vector3(0, 0, len / 2 - (fist ? 0.07f : 0)), new Vector3(0.04f, 0.04f, len), N.Hex("#4a3b30"));
                Color hc = d.blade ? N.Hex("#a7aaad") : N.Hex("#55585b");
                if (d.id == "axe") Rig.Part(g, new Vector3(0, 0.1f, len), new Vector3(0.04f, 0.25f, 0.18f), hc);
                else if (d.blade) Rig.Part(g, new Vector3(0, 0, len * 0.9f), new Vector3(0.03f, 0.06f, len * 0.9f), hc);
                else Rig.Part(g, new Vector3(0, 0, len), new Vector3(0.1f, 0.1f, 0.14f), hc);
            }
            else if (d.cat == Cat.Ranged)
            {
                float len = d.mag > 12 || d.id.Contains("rifle") || d.id == "shotgun" || d.id == "carbine" ? 0.85f : d.id.Contains("bow") ? 0.9f : 0.3f;
                // barrel above the fist along the forearm, grip handle through the fingers
                Rig.Part(g, new Vector3(0, fist ? 0.075f : 0, len / 2 - (fist ? 0.05f : 0)), new Vector3(0.05f, 0.07f, len), N.Hex("#2b2d2f"));
                if (fist) Rig.Part(g, new Vector3(0, 0.02f, 0), new Vector3(0.04f, 0.12f, 0.06f), N.Hex("#232426"));
                if (len > 0.5f) Rig.Part(g, new Vector3(0, -0.06f, -0.05f), new Vector3(0.06f, 0.14f, 0.25f), N.Hex("#4a3b30"));
            }
            else { if (fist) g.localRotation = Quaternion.identity; Rig.Part(g, new Vector3(0, fist ? -0.01f : 0, fist ? 0 : 0.05f), new Vector3(0.08f, 0.08f, 0.09f), N.Hex("#3d4632")); }
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = Body.VisLayer;
            weaponVis = g;
            if (fist && d.cat == Cat.Melee) meleeTilt = MeleeTilt(g);
        }

        /// <summary>How far a melee weapon tips down when carried: steep for short tools, flatter for long ones so the tip stays off the ground.</summary>
        static float MeleeTilt(Transform g)
        {
            float reach = 0.3f;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    reach = Mathf.Max(reach, g.InverseTransformPoint(c).z);
                }
            }
            // the fist is ~0.78 m above the ground with the arm hanging; keep ~0.15 m of clearance
            return Mathf.Clamp(Mathf.Asin(Mathf.Clamp01(0.6f / reach)) * Mathf.Rad2Deg, 22f, 50f);
        }

        // ---------------- Vehicle ----------------
        public void EnterVehicle(Vehicle v)
        {
            car = v; cc.enabled = false; crouch = false; CancelAction();
            yaw = v.transform.eulerAngles.y;
            if (v.Open) { rig.transform.SetParent(v.transform, false); rig.transform.localPosition = new Vector3(0, v.SeatH, v.IsBike ? -0.25f : -0.35f); rig.transform.localRotation = Quaternion.identity; }
            else rig.gameObject.SetActive(false);
            v.StartEngine(this);
            Msg((v.Open ? "Lên " : "Lái ") + v.Name + ": W/S ga - lùi, A/D lái, Space phanh, F đèn, Shift khởi động lại máy, E xuống xe." + (v.IsBike ? " Đạp xe tốn thể lực." : ""));
        }

        public void ExitVehicle()
        {
            if (car == null) return;
            Vector3 p = car.transform.position - car.transform.right * 2.2f;
            p.y = World.H(p.x, p.z) + 0.3f;
            car.speed = 0; car.running = false; car.SetLights(false);
            rig.transform.SetParent(transform, false); rig.transform.localPosition = Vector3.zero; rig.transform.localRotation = car.transform.rotation;
            rig.transform.rotation = Quaternion.Euler(0, car.transform.eulerAngles.y, 0);
            car = null;
            transform.position = p;
            cc.enabled = true; rig.gameObject.SetActive(true);
        }

        void DriveInput(float dt)
        {
            transform.position = car.transform.position;
            float thr = 0, st = 0; bool brake = false;
            if (!Blocked)
            {
                if (GIn.Key(KeyCode.W) || GIn.Key(KeyCode.UpArrow)) thr += 1; if (GIn.Key(KeyCode.S) || GIn.Key(KeyCode.DownArrow)) thr -= 1;
                if (GIn.Key(KeyCode.D) || GIn.Key(KeyCode.RightArrow)) st += 1; if (GIn.Key(KeyCode.A) || GIn.Key(KeyCode.LeftArrow)) st -= 1;
                brake = GIn.Key(KeyCode.Space);
                if (GIn.Down(KeyCode.E)) { ExitVehicle(); return; }
                if (GIn.Down(KeyCode.F)) { if (car.headlightBroken) Msg("Đèn pha bị vỡ - thay Headlight bulb."); else car.SetLights(!car.lightsOn); }
                if (GIn.Down(KeyCode.LeftShift) && !car.running && !car.IsBike) car.StartEngine(this);
            }
            car.Drive(thr, st, brake, dt, this);
            if (car == null) return;
            if (car.running && !car.IsBike) Spawner.Noise(car.transform.position, Mathf.Abs(car.speed) > 2 ? (car.exhaustBroken ? 55 : 30) : 12);
            // let the camera drift behind the truck
            float cy = car.transform.eulerAngles.y;
            if (Mathf.Abs(car.speed) > 3) yaw = Mathf.LerpAngle(yaw, cy, dt * 1.5f);
        }

        // ---------------- Item actions (called from UI) ----------------
        public void UseItem(ItemStack s)
        {
            var d = s.Def;
            if (d.waterCap > 0) { if (s.water > 0) StartAction(Act.Drink, 1.6f, "Uống nước", () => DrinkFrom(s)); else DrinkFrom(s); return; }
            switch (d.cat)
            {
                case Cat.Food:
                case Cat.Drink:
                    if (d.needOpener) { Msg("Cần mở hộp bằng Can opener trước."); return; }
                    StartAction(d.cat == Cat.Food ? Act.Eat : Act.Drink, d.cat == Cat.Food ? 2.2f : 1.5f, d.cat == Cat.Food ? "Ăn" : "Uống", () => Consume(s));
                    break;
                case Cat.Med:
                    StartAction(Act.Use, d.id == "surgical_kit" ? 4f : d.id == "splint" || d.id == "first_aid_kit" ? 3f : d.id == "antiseptic" || d.id == "vitamin" ? 1f : 1.6f, "Dùng " + d.name, () => Medicate(s));
                    break;
                case Cat.Mat:
                    if (d.id == "plastic_sheeting") { DeploySheet(s); return; }
                    if (d.id == "cloth") { if (WetStacks == 0) { Msg("Bạn không bị ướt."); return; } StartAction(Act.Use, 2.5f, "Lau khô", () => { DryOff(); Msg("Đã lau khô bằng Cloth."); }); return; }
                    if (d.id == "battery")
                    {
                        var fl = inv.Find("flashlight");
                        if (fl == null) { Msg("Không có Flashlight để lắp pin."); return; }
                        StartAction(Act.Use, 1.2f, "Thay pin", () => { fl.charge = 100; inv.Consume(s); Msg("Đã thay pin Flashlight (100%)."); });
                    }
                    break;
                case Cat.Tool:
                    if (d.id == "towel") { if (WetStacks == 0) { Msg("Bạn không bị ướt."); return; } StartAction(Act.Use, 2f, "Lau khô", () => { DryOff(); Msg("Đã lau khô người (hết Wet)."); }); return; }
                    if (d.id == "soap") { Wash(s); return; }
                    if (d.light) ToggleLight();
                    else if (inv.SlotOf(d) != null) Equip(s, null);
                    else Msg(d.desc ?? d.name);
                    break;
                default:
                    if (inv.SlotOf(d) != null) Equip(s, null);
                    break;
            }
        }

        public void Equip(ItemStack s, string slot)
        {
            slot = slot ?? inv.SlotOf(s.Def);
            if (slot == null) return;
            inv.Equip(s, slot);
            Play(Act.Equip, 0.55f);
            Msg("Trang bị: " + s.Def.name);
        }

        void Consume(ItemStack s)
        {
            var d = s.Def;
            if (s.q <= 0) return;
            hunger = Mathf.Clamp(hunger + d.hunger, 0, 100);
            thirst = Mathf.Clamp(thirst + d.thirst, 0, 100);
            stamina = Mathf.Clamp(stamina + d.stam, 0, 100);
            if (d.hp < 0) Hurt(-d.hp, d.name); else Heal(d.hp);
            string fx = (d.hunger != 0 ? (d.hunger > 0 ? " +" : " ") + d.hunger + " no" : "") + (d.thirst != 0 ? (d.thirst > 0 ? " +" : " ") + d.thirst + " nước" : "") + (d.hp != 0 ? (d.hp > 0 ? " +" : " ") + d.hp + " máu" : "");
            Msg((d.cat == Cat.Food ? "Ăn " : "Uống ") + d.name + ":" + fx + (d.raw ? " (thịt sống - ngộ độc!)" : d.dirty ? " (nước bẩn!)" : d.id == "rotten" ? " (đồ hỏng!)" : ""));
            if (d.raw) poison = Mathf.Max(poison, 45);
            if (d.id == "rotten") { poison = Mathf.Max(poison, 60); sick = Mathf.Max(sick, 60); }
            if (d.dirty && Random.value < 0.6f) sick = Mathf.Max(sick, 45);
            if (d.id == "energy_drink" || d.id == "coffee") fatigue = Mathf.Max(0, fatigue - 25);
            if (d.emptyTo != null) inv.Add(d.emptyTo);
            inv.Consume(s);
            SFX.Play("eat", transform.position);
        }

        /// <summary>Healing & buffs: each med treats its own health state.</summary>
        void Medicate(ItemStack s)
        {
            var d = s.Def;
            if (s.q <= 0) return;
            string fx = "";
            switch (d.id)
            {
                case "band_aid":
                    {
                        int i = Worst(pBleed);
                        if (i < 0) fx = "không có vết thương chảy máu";
                        else if (pBleed[i] <= 0.9f) { pBleed[i] = 0; fx = "cầm máu " + PartName[i].ToLower(); }
                        else { pBleed[i] *= 0.6f; fx = PartName[i] + ": vết thương lớn - cần Bandage"; }
                    }
                    break;
                case "bandage": { int i = Worst(pBleed); if (i >= 0) { pBleed[i] = 0; fx = "đã cầm máu " + PartName[i].ToLower(); } else fx = "băng bó"; } break;
                case "first_aid_kit": for (int i = 0; i < Parts; i++) pBleed[i] = 0; poison = Mathf.Min(poison, 10); fx = "cầm máu toàn thân, sơ cứu"; break;
                case "surgical_kit":
                    for (int i = 0; i < Parts; i++) { pBleed[i] = 0; if (pBone[i] > 0) { pBone[i] *= 0.3f; pSplint[i] = true; } }
                    if (infection > 0 && infection < 40) infection = 0; fx = "phẫu thuật: cầm máu, nắn xương"; break;
                case "antiseptic":
                    if (Bitten && biteT < BiteCure) { biteT = -1; fx = "đã sát trùng vết cắn kịp thời!"; }
                    else if (Bitten) fx = "vết cắn đã không thể chữa được";
                    else if (infection > 0 && infection < 25) { infection = 0; fx = "đã sát trùng - hết nhiễm trùng"; } else if (infection > 0) fx = "nhiễm trùng đã quá nặng"; else fx = "sát trùng vết thương";
                    break;
                case "vitamin": stunnedT = 0; stun = 0; fx = "hết choáng (Stunned)"; break;
                case "painkiller": painkiller = 150; fx = "giảm đau: hết ảnh hưởng của Pain trong một lúc"; break;
                case "splint":
                    {
                        int i = -1; for (int j = 0; j < Parts; j++) if (pBone[j] > 0 && !pSplint[j]) { i = j; break; }
                        if (i < 0) { Msg("Không có xương gãy cần nẹp."); return; }
                        pSplint[i] = true; fx = "đã nẹp " + PartName[i].ToLower() + " (lành nhanh x3)";
                    }
                    break;
            }
            if (d.heal > 0) { int m = MostHurt(); float add = Mathf.Min(d.heal, PartMax[m] - part[m]); part[m] += add; if (d.heal - add > 0) Heal(d.heal - add); }
            Msg("Dùng " + d.name + (d.heal > 0 ? ": +" + d.heal + " máu" : "") + (fx != "" ? " · " + fx : ""));
            inv.Consume(s);
        }

        /// <summary>Soap + 1 L of water from a container (or standing in water): Dirty back to 0%.</summary>
        void Wash(ItemStack soap)
        {
            if (dirt < 1) { Msg("Bạn đang sạch sẽ."); return; }
            ItemStack water = null;
            foreach (var t in inv.items) if (t.Def.waterCap > 0 && t.water >= 1) { water = t; break; }
            bool inWater = transform.position.x < World.CoastX(transform.position.z) + 6;
            if (water == null && !inWater) { Msg("Cần 1 L nước trong đồ chứa (chai, bình...) hoặc đứng ở chỗ có nước để tắm rửa."); return; }
            StartAction(Act.Use, 4f, "Tắm rửa", () =>
            {
                if (!inWater && water != null) water.water = Mathf.Max(0, water.water - 1);
                dirt = 0; soap.uses--; if (soap.uses <= 0) inv.Consume(soap);
                Msg("Đã tắm rửa sạch sẽ (Dirty 0%).");
            });
        }

        public void OpenCan(ItemStack s)
        {
            if (!inv.Has("can_opener")) { Msg("Cần Can opener."); return; }
            inv.Consume(s);
            var o = ItemStack.New(s.Def.openTo); o.age = 0;
            inv.Add(o);
            Msg("Đã mở " + s.Def.name + ".");
        }

        // ---------------- Water containers ----------------
        public bool HasFillable()
        {
            foreach (var s in inv.items) if (s.Def.waterCap > 0 && (s.water < s.Def.waterCap)) return true;
            return false;
        }

        /// <summary>Fill every container that has room. Clean water only goes into clean or empty ones; dirty water spoils the mix.</summary>
        public int FillContainers(bool clean, int max, string src) { return FillContainers(clean, max, src, false); }

        public int FillContainers(bool clean, int max, string src, bool salt)
        {
            int used = 0, n = 0;
            foreach (var s in inv.items)
            {
                var d = s.Def;
                if (d.waterCap <= 0 || s.water >= d.waterCap || used >= max) continue;
                int add = Mathf.Min(d.waterCap - s.water, max - used);
                if (s.water == 0) { s.clean = clean; s.salt = salt; } else { s.clean = s.clean && clean; s.salt = s.salt || salt; }
                s.water += add; used += add; n++;
            }
            if (n == 0) Msg("Không có đồ chứa nước còn chỗ trống (Empty bottle, Cup, Glass, Canteen, Waterskin, Pot, Kettle).");
            else Msg("Lấy " + used + " phần nước " + (salt ? "MẶN" : clean ? "sạch" : "BẨN") + " từ " + src + " vào " + n + " đồ chứa." + (clean ? "" : " Đun sôi trước khi uống!"));
            SFX.Play("eat", transform.position, 0.5f);
            return used;
        }

        void DrinkFrom(ItemStack s)
        {
            if (s.water <= 0) { Msg(s.Def.name + " đang rỗng. Lấy nước ở hồ, giếng, bồn nước, vòi nước hoặc tấm nhựa hứng mưa (phím G)."); return; }
            s.water--;
            thirst = Mathf.Min(100, thirst + 20);
            if (s.salt) { thirst = Mathf.Max(0, thirst - 30); Hurt(6, "Nước mặn"); Msg("Nước biển MẶN: càng khát hơn, -6 máu. Đun sôi để chưng cất!"); }
            else if (s.clean) Msg("Uống nước sạch từ " + s.Def.name + ": +20 nước");
            else { Hurt(5, "Nước bẩn"); if (Random.value < 0.5f) sick = Mathf.Max(sick, 40); Msg("Uống nước BẨN từ " + s.Def.name + ": +20 nước, -5 máu. Hãy đun sôi!"); }
            if (s.water == 0) { s.clean = true; s.salt = false; }
            SFX.Play("eat", transform.position);
        }

        /// <summary>Plastic sheeting: lay it out to catch clean rain water.</summary>
        void DeploySheet(ItemStack s)
        {
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 p = transform.position + fwd * 1.6f;
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.up, 40f, Mask, QueryTriggerInteraction.Ignore)) { Msg("Phải trải tấm nhựa ngoài trời (không có mái che phía trên)."); return; }
            RaycastHit h; float gy = World.H(p.x, p.z);
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out h, 4f, Mask, QueryTriggerInteraction.Ignore)) gy = h.point.y;
            inv.Consume(s);
            RainCollector.Create(new Vector3(p.x, gy, p.z), yaw);
            Msg("Đã trải tấm nhựa hứng nước mưa. Khi trời mưa, quay lại lấy nước sạch (phím G).");
        }

        /// <summary>Puts an item onto the nearest cooking station (input slot) and opens its panel.</summary>
        public void Cook(ItemStack s)
        {
            var st = CookStation.NearestTo(transform.position);
            if (st == null) { Msg("Cần đứng gần bếp ga, lò nướng, lò vi sóng, lửa trại hoặc bếp nướng."); return; }
            string why;
            if (!st.CanCook(s, out why)) { Msg(why); return; }
            for (int i = 0; i < st.input.Length; i++)
                if (st.input[i] == null)
                {
                    inv.Take(s); st.input[i] = s;
                    Msg("Đặt " + s.Def.name + " lên " + st.Name + (st.on ? "." : " - nhớ Bật bếp."));
                    GameUI.I.OpenCook(st);
                    return;
                }
            Msg(st.Name + " đã đầy (2 ô nấu).");
            GameUI.I.OpenCook(st);
        }

        public void Repair(ItemStack weapon, ItemStack tool)
        {
            var wd = weapon.Def; var td = tool.Def;
            if (td.repairKind == 1 && !wd.blade) { Msg("Whetstone chỉ mài vũ khí có lưỡi."); return; }
            if (td.repairKind == 2 && !wd.handle) { Msg("Handle chỉ dùng cho vũ khí có cán (axe, hammer, spear)."); return; }
            int before = weapon.dur;
            weapon.dur = Mathf.Min(wd.dur, weapon.dur + Mathf.RoundToInt(td.repair));
            inv.Consume(tool);
            Msg("Sửa " + wd.name + ": " + before + " -> " + weapon.dur);
        }

        public void BuildCampfire()
        {
            string why; if (!CanBuild("campfire", out why)) { Msg(why); return; }
            StartAction(Act.Build, 2.5f, "Nhóm lửa trại", BuildCampfireNow);
        }

        void BuildCampfireNow()
        {
            if (inv.Count("wood") < 3) { Msg("Cần 3 Wood (lấy từ cây đổ trong rừng)."); return; }
            var lighter = inv.Find("lighter"); var matches = inv.Find("matches");
            var src = (lighter != null && lighter.uses > 0) ? lighter : (matches != null && matches.uses > 0) ? matches : null;
            if (src == null) { Msg("Cần Lighter hoặc Matches."); return; }
            inv.Remove("wood", 3);
            src.uses--;
            if (src.uses <= 0) { inv.Consume(src); Msg(src.Def.name + " đã dùng hết."); }
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 p = transform.position + fwd * 1.8f;
            p.y = World.H(p.x, p.z);
            Campfire.Create(p);
            Msg("Đã nhóm lửa trại. Nhấn E ở lửa trại để mở bếp: thêm củi, nấu thịt, đun nước.");
        }
    }
}
