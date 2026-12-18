using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Main character: Body (HP, Stamina), State (Hunger, Thirst, Run -> tired/hungry), Protection (head/body/hands/legs/feet),
    /// Storage (inventory), combat, interaction, third-person camera.
    /// </summary>
    public class Player : MonoBehaviour
    {
        public static Player I;
        public Inventory inv = new Inventory();
        public float hp = 100, stamina = 100, hunger = 75, thirst = 70;
        public bool dead, running, exhausted, aiming, lightOn;
        public Vehicle car;
        public bool InCar { get { return car != null; } }
        public Vector3 Pos { get { return InCar ? car.transform.position : transform.position; } }
        public float hurtFlash;
        public Interactable focus;
        public string seaPrompt;

        CharacterController cc; Rig rig; Camera cam; Light torch;
        float yaw = 100, pitch = 12, vy, atkCd, animT, recoil, footT;
        Transform weaponVis; string weaponVisId;
        const int Mask = ~(1 << 2);

        public void Init(Vector3 pos)
        {
            I = this;
            transform.position = pos;
            gameObject.layer = 2;
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.5f; cc.slopeLimit = 50;
            rig = Rig.Humanoid(transform, N.Hex("#c9a88f"), N.Hex("#46525c"), N.Hex("#34383f"), N.Hex("#2b2520"), N.Hex("#7e2e25"), false);
            foreach (var t in rig.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            cam = Camera.main;
            if (cam == null) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 900f;
            var tg = new GameObject("Flashlight"); tg.transform.SetParent(cam.transform, false); tg.transform.localPosition = new Vector3(0.3f, -0.2f, 0.5f);
            torch = tg.AddComponent<Light>(); torch.type = LightType.Spot; torch.spotAngle = 55; torch.range = 32; torch.intensity = 2.4f; torch.color = new Color(1f, 0.95f, 0.85f); torch.enabled = false;
            torch.shadows = LightShadows.Soft;
            // starting clothes & a few supplies
            inv.Add("tshirt"); inv.Equip(inv.Find("tshirt"));
            inv.Add("jeans"); inv.Equip(inv.Find("jeans"));
            inv.Add("sneakers"); inv.Equip(inv.Find("sneakers"));
            inv.Add("snack"); inv.Add("bottled_water"); inv.Add("bandage"); inv.Add("flashlight");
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
            if (dead) return;
            Stats(dt);
            if (InCar) { DriveInput(dt); UpdateLight(dt); return; }
            Move(dt);
            if (!Blocked) { Combat(dt); Interact(); Hotkeys(); }
            UpdateWeaponVisual();
            UpdateLight(dt);
        }

        // ---------------- Survival stats ----------------
        void Stats(float dt)
        {
            float runMul = running ? 1f : 0f;
            hunger -= dt * (0.07f + 0.07f * runMul);   // Run -> Hunger
            thirst -= dt * (0.1f + 0.06f * runMul);
            if (running) stamina -= 15f * dt;          // Run -> Tired (Stamina)
            else stamina += (cc != null && cc.velocity.sqrMagnitude > 1 ? 8f : 14f) * dt;
            stamina = Mathf.Clamp(stamina, 0, 100);
            if (stamina <= 0 && !exhausted) { exhausted = true; Msg("Kiệt sức! Không thể chạy cho tới khi hồi thể lực."); }
            if (exhausted && stamina > 30) exhausted = false;
            if (hunger <= 0) hp -= 0.5f * dt;
            if (thirst <= 0) hp -= 0.7f * dt;
            if (hunger > 60 && thirst > 60) hp += 0.15f * dt;
            hunger = Mathf.Clamp(hunger, 0, 100); thirst = Mathf.Clamp(thirst, 0, 100); hp = Mathf.Min(hp, 100);
            if (inv.Age(DayNight.HoursPerSecond * dt)) Msg("Một ít thức ăn đã bị hỏng (Rotten).");
            if (hp <= 0) Die();
        }

        public void Hit(float dmg, string src)
        {
            if (dead) return;
            string[] parts = { "head", "body", "hands", "legs", "feet" };
            string[] vn = { "đầu", "thân", "tay", "chân", "bàn chân" };
            float[] wts = { 0.15f, 0.4f, 0.17f, 0.18f, 0.1f };
            float r = Random.value; int idx = 0;
            for (int i = 0; i < wts.Length; i++) { r -= wts[i]; if (r <= 0) { idx = i; break; } }
            float arm = inv.Armor(parts[idx]);
            float real = dmg * (1 - Mathf.Clamp(arm, 0, 80) / 100f);
            hp -= real; hurtFlash = 1;
            Msg(src + " tấn công vào " + vn[idx] + ": -" + real.ToString("0") + " máu" + (arm > 0 ? " (giáp chặn " + arm + "%)" : ""));
            SFX.Play("hurt", transform.position);
            if (hp <= 0) Die();
        }

        public void Hurt(float dmg, string src)
        {
            if (dead) return;
            hp -= dmg; hurtFlash = Mathf.Max(hurtFlash, 0.5f);
            if (hp <= 0) Die();
        }

        void Die()
        {
            if (dead) return;
            dead = true; hp = 0;
            if (InCar) ExitVehicle();
            rig.transform.localRotation = Quaternion.Euler(-85, 0, 0);
            rig.transform.localPosition = new Vector3(0, 0.2f, 0);
            // Player corpse: everything you carried stays here as Storage
            var cg = new GameObject("PlayerCorpse");
            cg.transform.position = transform.position + Vector3.up * 0.3f;
            if (World.Root != null) cg.transform.SetParent(World.Root, true);
            var l = cg.AddComponent<Lootable>();
            l.lootType = "player"; l.label = "Xác của bạn (Player corpse)"; l.radius = 1.6f;
            l.items = new List<ItemStack>(inv.items);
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
            aiming = !Blocked && GIn.Mouse(1);
            float over = inv.Weight / inv.Capacity;
            running = !Blocked && GIn.Key(KeyCode.LeftShift) && wish.sqrMagnitude > 0.1f && !exhausted && !aiming && over < 1.25f;
            float spd = (running ? 6.6f : 3.6f) * (1 + inv.SpeedBonus);
            if (aiming) spd *= 0.6f;
            if (over > 1) spd *= Mathf.Clamp(1 - (over - 1) * 1.2f, 0.35f, 1f);
            if (cc.isGrounded) { vy = -1f; if (!Blocked && GIn.Down(KeyCode.Space) && stamina > 8) { vy = 5.5f; stamina -= 8; } }
            else vy -= 18f * dt;
            cc.Move((wish * spd + Vector3.up * vy) * dt);
            if (transform.position.y < World.H(transform.position.x, transform.position.z) - 2) transform.position = new Vector3(transform.position.x, World.H(transform.position.x, transform.position.z) + 1, transform.position.z);
            // facing
            Vector3 face = aiming || atkCd > 0 ? fwd : wish;
            if (face.sqrMagnitude > 0.01f) rig.transform.rotation = Quaternion.Slerp(rig.transform.rotation, Quaternion.LookRotation(face), dt * 12f);
            float m = wish.magnitude * (running ? 1f : 0.6f);
            animT += dt * (running ? 11f : 7f) * Mathf.Max(0.2f, wish.magnitude);
            rig.Animate(m, animT, dt);
            if (m > 0.1f) { footT -= dt * (running ? 1.6f : 1f); if (footT <= 0) { footT = 0.45f; SFX.Play("step", transform.position, 0.25f); } }
            if (running) Spawner.Noise(transform.position, 9);
            // swimming in the bay is not allowed: push back to shore
            if (World.IsSea(transform.position.x - 1, transform.position.z) && World.H(transform.position.x, transform.position.z) < -0.8f)
            {
                cc.Move(Vector3.right * 4 * dt);
                hp -= 2 * dt;
                if (Random.value < 0.01f) Msg("Sóng biển và dòng chảy quá mạnh! Quay lại bờ.");
            }
        }

        void LateUpdate()
        {
            if (cam == null || Game.I == null) return;
            if (!Blocked)
            {
                var md = GIn.MouseDelta();
                yaw += md.x * 0.12f; pitch -= md.y * 0.12f;
            }
            pitch = Mathf.Clamp(pitch - recoil, -40, 75);
            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 20);
            Vector3 pivot = InCar ? car.transform.position + Vector3.up * 2.4f : transform.position + Vector3.up * 1.65f;
            float dist = InCar ? 8.5f : aiming ? 2.1f : 4.2f;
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
            float dmg = d != null ? d.dmg : 7, range = d != null ? d.range : 1.6f, cd = d != null ? d.cd : 0.5f;
            if (stamina < 5) { dmg *= 0.5f; cd *= 1.5f; }
            stamina = Mathf.Max(0, stamina - (d != null ? 4 + d.w * 2 : 3));
            atkCd = cd; rig.swing = 1f;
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
                any = true;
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
            stamina -= 9; atkCd = 0.6f; rig.swing = 1f;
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
            w.mag--; atkCd = d.cd;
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
            int take = Mathf.Min(need, have);
            inv.Remove(d.ammo, take); w.mag += take;
            atkCd = 1.2f;
            Msg("Nạp đạn " + d.name + " [" + w.mag + "/" + d.mag + "]");
            SFX.Play("click", transform.position);
        }

        void ThrowItem(ItemStack w, ItemDef d)
        {
            atkCd = 0.8f; rig.swing = 1f;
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
            if (focus == null && transform.position.x < World.CoastX(transform.position.z) + 6) seaPrompt = "[E] Uống nước biển (mặn: -nước, -máu)";
            if (GIn.Down(KeyCode.E))
            {
                if (focus != null) focus.Use(this);
                else if (seaPrompt != null) { thirst = Mathf.Max(0, thirst - 10); Hurt(5, "Nước biển"); Msg("Nước biển mặn: -10 nước, -5 máu. Hãy tìm nước sạch!"); }
            }
            if (GIn.Down(KeyCode.G) && focus != null && focus.Prompt2(this) != null) focus.Use2(this);
        }

        void Hotkeys()
        {
            if (GIn.Down(KeyCode.Q)) CycleWeapon();
            if (GIn.Down(KeyCode.F)) ToggleLight();
        }

        void CycleWeapon()
        {
            var list = new List<ItemStack>();
            foreach (var s in inv.items) if (s.Def.IsWeapon) list.Add(s);
            if (list.Count == 0) { if (inv.Weapon != null) { inv.Unequip("weapon"); Msg("Tay không."); } return; }
            inv.Equip(list[0]);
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
            if (w == null) return;
            var d = w.Def;
            var g = new GameObject("Weapon").transform;
            g.SetParent(rig.hand, false);
            g.localRotation = Quaternion.Euler(90, 0, 0);
            if (d.cat == Cat.Melee)
            {
                float len = d.range * 0.45f;
                Rig.Part(g, new Vector3(0, 0, len / 2), new Vector3(0.05f, 0.05f, len), N.Hex("#4a3b30"));
                Color hc = d.blade ? N.Hex("#a7aaad") : N.Hex("#55585b");
                if (d.id == "axe") Rig.Part(g, new Vector3(0, 0.1f, len), new Vector3(0.04f, 0.25f, 0.18f), hc);
                else if (d.blade) Rig.Part(g, new Vector3(0, 0, len * 0.9f), new Vector3(0.03f, 0.06f, len * 0.9f), hc);
                else Rig.Part(g, new Vector3(0, 0, len), new Vector3(0.1f, 0.1f, 0.14f), hc);
            }
            else if (d.cat == Cat.Ranged)
            {
                float len = d.mag > 12 || d.id.Contains("rifle") || d.id == "shotgun" || d.id == "carbine" ? 0.85f : d.id.Contains("bow") ? 0.9f : 0.3f;
                Rig.Part(g, new Vector3(0, 0, len / 2), new Vector3(0.07f, 0.12f, len), N.Hex("#2b2d2f"));
                if (len > 0.5f) Rig.Part(g, new Vector3(0, -0.06f, -0.05f), new Vector3(0.06f, 0.14f, 0.25f), N.Hex("#4a3b30"));
            }
            else Rig.Part(g, new Vector3(0, 0, 0.05f), new Vector3(0.12f, 0.12f, 0.14f), N.Hex("#3d4632"));
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            weaponVis = g;
        }

        // ---------------- Vehicle ----------------
        public void EnterVehicle(Vehicle v)
        {
            car = v; cc.enabled = false; rig.gameObject.SetActive(false);
            yaw = v.transform.eulerAngles.y;
            Msg("Lái xe: W/S ga - lùi, A/D lái, Space phanh, E xuống xe. Tông zombie gây sát thương!");
        }

        public void ExitVehicle()
        {
            if (car == null) return;
            Vector3 p = car.transform.position - car.transform.right * 2.2f;
            p.y = World.H(p.x, p.z) + 0.3f;
            car.speed = 0;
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
                if (GIn.Down(KeyCode.F)) ToggleLight();
            }
            car.Drive(thr, st, brake, dt);
            if (Mathf.Abs(car.speed) > 2) Spawner.Noise(car.transform.position, 30);
            // let the camera drift behind the truck
            float cy = car.transform.eulerAngles.y;
            if (Mathf.Abs(car.speed) > 3) yaw = Mathf.LerpAngle(yaw, cy, dt * 1.5f);
        }

        // ---------------- Item actions (called from UI) ----------------
        public void UseItem(ItemStack s)
        {
            var d = s.Def;
            if (d.waterCap > 0) { DrinkFrom(s); return; }
            switch (d.cat)
            {
                case Cat.Food:
                case Cat.Drink:
                    if (d.needOpener) { Msg("Cần mở hộp bằng Can opener trước."); return; }
                    hunger = Mathf.Clamp(hunger + d.hunger, 0, 100);
                    thirst = Mathf.Clamp(thirst + d.thirst, 0, 100);
                    stamina = Mathf.Clamp(stamina + d.stam, 0, 100);
                    if (d.hp < 0) Hurt(-d.hp, d.name); else hp = Mathf.Min(100, hp + d.hp);
                    string fx = (d.hunger != 0 ? (d.hunger > 0 ? " +" : " ") + d.hunger + " no" : "") + (d.thirst != 0 ? (d.thirst > 0 ? " +" : " ") + d.thirst + " nước" : "") + (d.hp != 0 ? (d.hp > 0 ? " +" : " ") + d.hp + " máu" : "");
                    Msg((d.cat == Cat.Food ? "Ăn " : "Uống ") + d.name + ":" + fx + (d.raw ? " (thịt sống - ngộ độc!)" : d.dirty ? " (nước bẩn!)" : d.id == "rotten" ? " (đồ hỏng!)" : ""));
                    if (d.emptyTo != null) inv.Add(d.emptyTo);
                    inv.Consume(s);
                    SFX.Play("eat", transform.position);
                    break;
                case Cat.Med:
                    hp = Mathf.Min(100, hp + d.heal);
                    Msg("Dùng " + d.name + ": +" + d.heal + " máu");
                    inv.Consume(s);
                    break;
                case Cat.Mat:
                    if (d.id == "plastic_sheeting") { DeploySheet(s); return; }
                    if (d.id == "battery")
                    {
                        var fl = inv.Find("flashlight");
                        if (fl == null) { Msg("Không có Flashlight để lắp pin."); return; }
                        fl.charge = 100; inv.Consume(s); Msg("Đã thay pin Flashlight (100%).");
                    }
                    break;
                case Cat.Tool:
                    if (d.light) ToggleLight();
                    else Msg(d.desc ?? d.name);
                    break;
                default:
                    if (inv.SlotOf(d) != null) { inv.Equip(s); Msg("Trang bị: " + d.name); }
                    break;
            }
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
        public int FillContainers(bool clean, int max, string src)
        {
            int used = 0, n = 0;
            foreach (var s in inv.items)
            {
                var d = s.Def;
                if (d.waterCap <= 0 || s.water >= d.waterCap || used >= max) continue;
                int add = Mathf.Min(d.waterCap - s.water, max - used);
                if (s.water == 0) s.clean = clean; else s.clean = s.clean && clean;
                s.water += add; used += add; n++;
            }
            if (n == 0) Msg("Không có đồ chứa nước còn chỗ trống (Empty bottle, Cup, Glass, Canteen, Waterskin, Pot, Kettle).");
            else Msg("Lấy " + used + " phần nước " + (clean ? "sạch" : "BẨN") + " từ " + src + " vào " + n + " đồ chứa." + (clean ? "" : " Đun sôi trước khi uống!"));
            SFX.Play("eat", transform.position, 0.5f);
            return used;
        }

        void DrinkFrom(ItemStack s)
        {
            if (s.water <= 0) { Msg(s.Def.name + " đang rỗng. Lấy nước ở hồ, giếng, bồn nước, vòi nước hoặc tấm nhựa hứng mưa (phím G)."); return; }
            s.water--;
            thirst = Mathf.Min(100, thirst + 20);
            if (s.clean) Msg("Uống nước sạch từ " + s.Def.name + ": +20 nước");
            else { Hurt(5, "Nước bẩn"); Msg("Uống nước BẨN từ " + s.Def.name + ": +20 nước, -5 máu. Hãy đun sôi!"); }
            if (s.water == 0) s.clean = true;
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

        public void Cook(ItemStack s)
        {
            var st = CookStation.NearestTo(transform.position);
            if (st == null) { Msg("Cần đứng gần bếp ga, lò nướng, lò vi sóng hoặc lửa trại."); return; }
            var d = s.Def;
            if (d.waterCap > 0)
            {
                if (s.water <= 0 || s.clean) { Msg(s.water <= 0 ? "Đồ chứa đang rỗng." : "Nước này đã sạch."); return; }
                if (st.kind == "microwave" && d.metal) { Msg("Không được cho đồ kim loại (" + d.name + ") vào lò vi sóng!"); return; }
                if (st.kind != "microwave" && !d.metal) { Msg(d.name + " không đặt lên lửa được - dùng Pot / Kettle / Canteen, hoặc lò vi sóng cho Cup / Glass / Bottle."); return; }
                if (d.id == "waterskin") { Msg("Túi da không đun được - đổ sang nồi / ấm."); return; }
                s.clean = true;
                Msg("Đun sôi " + s.water + " phần nước trong " + d.name + " bằng " + st.Name + " -> nước sạch.");
                SFX.Play("eat", transform.position);
                return;
            }
            string to = d.cookTo ?? d.boilTo;
            if (to == null) return;
            inv.Consume(s);
            var o = ItemStack.New(to); o.age = 0;
            inv.Add(o);
            Msg((d.cookTo != null ? "Nấu chín: " : "Đun sôi: ") + d.name + " -> " + DB.Get(to).name + " (" + st.Name + ")");
            SFX.Play("eat", transform.position);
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
            Msg("Đã nhóm lửa trại. Mở túi đồ để Nấu thịt / Đun nước bẩn.");
        }
    }

    /// <summary>The drivable rusty red pickup (needs the Key from the cabin).</summary>
    public class Vehicle : Interactable
    {
        public float speed;
        float bumpCd;
        const int Mask = ~(1 << 2);

        protected override void OnEnable() { radius = 3.4f; gameObject.layer = 2; base.OnEnable(); }

        public override string Prompt(Player p)
        {
            return p.inv.Has("key") ? "[E] Lái xe bán tải" : "Xe bán tải đỏ (cần Key - tìm trong cabin gần đây)";
        }

        public override void Use(Player p)
        {
            if (!p.inv.Has("key")) { p.Msg("Xe bị khóa. Chìa khóa có lẽ ở trong cabin."); return; }
            p.EnterVehicle(this);
        }

        public void Drive(float thr, float steer, bool brake, float dt)
        {
            bumpCd -= dt;
            if (thr > 0) speed += (speed < 0 ? 16f : 7f) * dt;
            else if (thr < 0) speed -= (speed > 0 ? 16f : 5f) * dt;
            else speed = Mathf.MoveTowards(speed, 0, 3f * dt);
            if (brake) speed = Mathf.MoveTowards(speed, 0, 22f * dt);
            speed = Mathf.Clamp(speed, -7f, 24f);
            float yaw = transform.eulerAngles.y + steer * 60f * dt * Mathf.Clamp(speed / 6f, -1f, 1f);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 pos = transform.position;
            Vector3 next = pos + fwd * speed * dt;
            RaycastHit hit;
            float dir = Mathf.Sign(speed);
            if (Mathf.Abs(speed) > 0.05f && Physics.SphereCast(pos + Vector3.up * 1.1f, 0.85f, fwd * dir, out hit, 2.0f + Mathf.Abs(speed) * dt, Mask, QueryTriggerInteraction.Ignore))
            {
                bool soft = hit.collider.GetComponentInParent<IDamageable>() != null;
                if (!soft)
                {
                    if (bumpCd <= 0 && Mathf.Abs(speed) > 6) { SFX.Play("hit", hit.point); if (Player.I != null) Player.I.Hurt(Mathf.Abs(speed) * 0.4f, "Va chạm"); bumpCd = 1; }
                    speed = -speed * 0.25f;
                    next = pos;
                }
            }
            if (World.H(next.x, next.z) < 0.15f || Mathf.Abs(next.x) > World.Half - 5 || Mathf.Abs(next.z) > World.Half - 5) { speed = 0; next = pos; }
            float hf = World.H(next.x + fwd.x * 2, next.z + fwd.z * 2), hb = World.H(next.x - fwd.x * 2, next.z - fwd.z * 2);
            Vector3 r = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            float hr = World.H(next.x + r.x, next.z + r.z), hl = World.H(next.x - r.x, next.z - r.z);
            next.y = Mathf.Max((hf + hb) / 2, World.H(next.x, next.z)) + 0.12f;
            if (World.NearRoad(next.x, next.z, 0)) next.y += 0.15f;
            float pitch = Mathf.Atan2(hf - hb, 4f) * Mathf.Rad2Deg, roll = Mathf.Atan2(hr - hl, 2f) * Mathf.Rad2Deg;
            transform.position = next;
            transform.rotation = Quaternion.Euler(-pitch, yaw, roll);
        }
    }
}
