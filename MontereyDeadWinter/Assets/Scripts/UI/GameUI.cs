using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>All UI in IMGUI (no assets / packages needed): HUD, inventory, loot, map, menus.</summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I;
        bool invOpen, paused, deathShown, bigMap;
        Lootable loot;
        ItemStack sel;
        int tab;
        Vector2 scrollInv, scrollLoot, scrollEq;
        readonly List<KeyValuePair<float, string>> msgs = new List<KeyValuePair<float, string>>();

        GUIStyle sLabel, sSmall, sTitle, sBig, sBox, sBtn, sBtnSel, sPrompt, sShadow;
        Texture2D tPanel, tDark, tWhite, tHp, tSt, tHu, tTh, tBack, tRust;
        float scale; float W, H;

        static readonly string[] Tabs = { "Tất cả", "Ăn", "Uống", "Y tế", "Vũ khí", "Trang bị", "Công cụ", "Vật liệu" };
        static readonly Dictionary<Cat, string> CatVN = new Dictionary<Cat, string>
        {
            { Cat.Food, "Đồ ăn" }, { Cat.Drink, "Nước uống" }, { Cat.Med, "Hồi máu & buff" }, { Cat.Melee, "Vũ khí cận chiến" }, { Cat.Ranged, "Vũ khí tầm xa" },
            { Cat.Throw, "Vũ khí ném" }, { Cat.Ammo, "Đạn" }, { Cat.Tool, "Công cụ" }, { Cat.Equip, "Trang bị" }, { Cat.Mat, "Vật liệu" }, { Cat.Repair, "Đồ sửa chữa" }, { Cat.Misc, "Khác" }
        };

        public bool Blocking { get { return Game.I == null || !Game.I.started || invOpen || loot != null || paused || deathShown || bigMap; } }

        void Awake() { I = this; }

        public void Msg(string s)
        {
            msgs.Add(new KeyValuePair<float, string>(Time.time, s));
            if (msgs.Count > 7) msgs.RemoveAt(0);
        }

        public void OpenLoot(Lootable l) { loot = l; scrollLoot = Vector2.zero; }
        public void ToggleInventory(bool open) { invOpen = open; if (open) loot = null; }
        public void ShowDeath() { deathShown = true; invOpen = false; loot = null; }

        void Update()
        {
            if (Game.I == null) return;
            if (Game.I.started && !deathShown)
            {
                if (GIn.Down(KeyCode.Tab) || GIn.Down(KeyCode.I)) { invOpen = !invOpen; loot = null; bigMap = false; }
                if (GIn.Down(KeyCode.M) && Player.I != null && Player.I.inv.Has("map")) bigMap = !bigMap;
                if (GIn.Down(KeyCode.Escape))
                {
                    if (invOpen || loot != null || bigMap) { invOpen = false; loot = null; bigMap = false; }
                    else paused = !paused;
                }
                if (loot != null && Player.I != null && (loot.transform.position - Player.I.Pos).magnitude > 5f) loot = null;
            }
            bool lockIt = !Blocking && Application.isFocused;
            Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockIt;
        }

        // ---------------- styles ----------------
        static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (sLabel != null) return;
            tPanel = Tex(new Color(0.07f, 0.09f, 0.11f, 0.86f)); tDark = Tex(new Color(0, 0, 0, 0.55f)); tWhite = Tex(Color.white);
            tHp = Tex(N.Hex("#c2483a")); tSt = Tex(N.Hex("#d9c27a")); tHu = Tex(N.Hex("#c98b4a")); tTh = Tex(N.Hex("#5b9bc4"));
            tBack = Tex(new Color(1, 1, 1, 0.12f)); tRust = Tex(N.Hex("#8e3a2c"));
            sLabel = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true }; sLabel.normal.textColor = N.Hex("#e9eef1");
            sSmall = new GUIStyle(sLabel) { fontSize = 15 }; sSmall.normal.textColor = N.Hex("#aab6bf");
            sTitle = new GUIStyle(sLabel) { fontSize = 26, fontStyle = FontStyle.Bold };
            sBig = new GUIStyle(sLabel) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sShadow = new GUIStyle(sLabel); sShadow.normal.textColor = new Color(0, 0, 0, 0.7f);
            sPrompt = new GUIStyle(sLabel) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sBox = new GUIStyle(GUI.skin.box); sBox.normal.background = tPanel; sBox.border = new RectOffset(0, 0, 0, 0);
            sBtn = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 6, 6) };
            sBtn.normal.background = Tex(new Color(1, 1, 1, 0.07f)); sBtn.hover.background = Tex(new Color(1, 1, 1, 0.18f)); sBtn.active.background = tRust;
            sBtn.normal.textColor = sBtn.hover.textColor = sBtn.active.textColor = N.Hex("#e9eef1");
            sBtnSel = new GUIStyle(sBtn); sBtnSel.normal.background = tRust; sBtnSel.hover.background = tRust;
        }

        void Shadowed(Rect r, string s, GUIStyle st)
        {
            var c = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        void Bar(float x, float y, float w, string label, float v, Texture2D t)
        {
            GUI.DrawTexture(new Rect(x, y, w, 18), tDark);
            GUI.DrawTexture(new Rect(x + 2, y + 2, (w - 4) * Mathf.Clamp01(v / 100f), 14), t);
            Shadowed(new Rect(x + 6, y - 3, w, 24), label + "  " + Mathf.CeilToInt(v), sSmall);
        }

        // ---------------- main GUI ----------------
        void OnGUI()
        {
            if (Game.I == null || Player.I == null) return;
            Styles();
            scale = Screen.height / 1000f;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
            W = Screen.width / scale; H = Screen.height / scale;
            var p = Player.I;

            if (p.hurtFlash > 0) { GUI.color = new Color(0.6f, 0, 0, p.hurtFlash * 0.35f); GUI.DrawTexture(new Rect(0, 0, W, H), tWhite); GUI.color = Color.white; }
            if (!Game.I.started) { StartScreen(); return; }
            Hud(p);
            if (invOpen) Inventory(p);
            if (loot != null) LootWindow(p);
            if (bigMap) BigMap(p);
            if (paused) Pause();
            if (deathShown) Death();
        }

        void StartScreen()
        {
            GUI.color = new Color(1, 1, 1, 0.92f); GUI.DrawTexture(new Rect(0, 0, W, H), tPanel); GUI.color = Color.white;
            float x = Mathf.Max(40, W / 2 - 520);
            GUI.Label(new Rect(x, 90, 1040, 80), "MONTEREY: VỊNH CHẾT", new GUIStyle(sBig) { alignment = TextAnchor.MiddleLeft, fontSize = 60 });
            GUI.Label(new Rect(x, 165, 1040, 40), "Demo sinh tồn zombie 3D  ·  Vịnh Monterey, California  ·  bản đồ 1.5 km, khí hậu ven biển", sTitle);
            GUI.Label(new Rect(x, 225, 500, 420),
                "Bạn tỉnh dậy bên chiếc bán tải đỏ trong rừng thông Del Monte.\n\n" +
                "• Lục soát cabin gần đó để lấy chìa khóa xe, rìu, bản đồ.\n" +
                "• Mọi công trình đều vào được: nhà, chung cư, bệnh viện, trường học, ngân hàng, cây xăng, nhà hàng, văn phòng, bãi đỗ xe... Lục tủ, thùng, ba lô (Storage) và cẩn thận zombie trong nhà.\n" +
                "• Nấu thịt bằng bếp ga / lò nướng / lò vi sóng / lửa trại. Đun sôi nước bẩn bằng nồi, ấm, bi đông.\n" +
                "• Lấy nước ở hồ (bẩn), giếng, bồn nước, vòi nước, hoặc trải tấm nhựa hứng mưa (sạch).\n" +
                "• Zombie có thể nghe, nhìn, đuổi, xô ngã, bốc cháy và đi theo đàn (Horde).\n" +
                "• Khám phá: Monterey, Pacific Grove, Carmel, Seaside, Sand City, Marina, cảng Cannery Row, Fort Ord, nông trại thung lũng Salinas, hồ Laguna Seca (cá sấu!).", sLabel);
            GUI.Label(new Rect(x + 540, 225, 500, 420),
                "ĐIỀU KHIỂN\n" +
                "WASD / phím mũi tên  di chuyển      Shift  chạy      Space  nhảy\n" +
                "Chuột  nhìn      Chuột trái  đánh / bắn      Chuột phải  ngắm\n" +
                "V  xô ngã zombie      R  nạp đạn      Q  đổi vũ khí      F  đèn pin\n" +
                "E  tương tác / lục soát / lái xe      G  lấy nước vào đồ chứa\n" +
                "Tab hoặc I  túi đồ      M  bản đồ lớn      Esc  tạm dừng\n\n" +
                "Ban đêm zombie đông và nhanh hơn. Tiếng súng, tiếng chạy và xe thu hút chúng. Đánh zombie đang ngã gây x1.5 sát thương.\n\nLưu ý: tắt bộ gõ tiếng Việt (Unikey/EVKey) khi chơi, vì nó chặn phím W.", sLabel);
            if (GUI.Button(new Rect(x, 650, 260, 56), "  Bắt đầu sinh tồn", sBtnSel)) Game.I.StartGame();
            GUI.Label(new Rect(x, 720, 900, 30), "Bản demo dựng hoàn toàn bằng code (không cần asset). Đồ họa low-poly, khí hậu ven biển California.", sSmall);
        }

        void Hud(Player p)
        {
            var dn = DayNight.I;
            // stats (Body: HP, Stamina / State: Hunger, Thirst)
            float bx = 24, by = H - 150;
            GUI.DrawTexture(new Rect(bx - 10, by - 14, 300, 140), tDark);
            Bar(bx, by, 280, "Máu (HP)", p.hp, tHp);
            Bar(bx, by + 30, 280, "Thể lực", p.stamina, tSt);
            Bar(bx, by + 60, 280, "Độ no", p.hunger, tHu);
            Bar(bx, by + 90, 280, "Độ nước", p.thirst, tTh);
            var st = new List<string>();
            if (p.exhausted) st.Add("Kiệt sức"); if (p.hunger < 20) st.Add("Đói"); if (p.thirst < 20) st.Add("Khát");
            if (p.inv.Weight > p.inv.Capacity) st.Add("Quá tải"); if (p.running) st.Add("Đang chạy");
            if (st.Count > 0) Shadowed(new Rect(bx, by - 44, 400, 28), string.Join("  ·  ", st.ToArray()), sLabel);
            // top-left: area & time
            bool watch = p.inv.eq["wrist"] != null;
            Shadowed(new Rect(24, 18, 700, 30), World.AreaName(p.Pos.x, p.Pos.z), sTitle);
            Shadowed(new Rect(24, 52, 700, 26), "Ngày " + dn.day + "  ·  " + dn.TimeText(watch) + (watch ? "" : "  (đeo Watch để xem giờ chính xác)") + (dn.Raining ? "  ·  Mưa" : "") + "  ·  Đã giết: " + Game.I.kills, sSmall);
            // weapon
            var w = p.inv.Weapon;
            string wt = w == null ? "Tay không" : w.Def.name;
            string ws = "";
            if (w != null)
            {
                var d = w.Def;
                if (d.cat == Cat.Ranged) ws = w.mag + " / " + d.mag + "   (dự trữ " + p.inv.Count(d.ammo) + ")";
                else if (d.cat == Cat.Melee) ws = "Độ bền " + w.dur + "/" + d.dur;
                else ws = "x" + w.q;
            }
            GUI.DrawTexture(new Rect(W - 330, H - 100, 310, 80), tDark);
            Shadowed(new Rect(W - 315, H - 94, 300, 32), wt, sTitle);
            Shadowed(new Rect(W - 315, H - 58, 300, 28), ws + (p.lightOn ? "   ·  Đèn: bật" : ""), sSmall);
            // crosshair
            if (!Blocking && !p.InCar)
            {
                bool ranged = w != null && (w.Def.cat == Cat.Ranged || w.Def.cat == Cat.Throw);
                if (ranged || p.aiming) Shadowed(new Rect(W / 2 - 20, H / 2 - 20, 40, 40), "+", new GUIStyle(sPrompt) { fontSize = 30 });
            }
            // prompt
            string prompt = null;
            if (p.InCar) prompt = "[E] Xuống xe   ·   " + Mathf.RoundToInt(Mathf.Abs(p.car.speed) * 3.6f) + " km/h   ·   W/S ga, A/D lái, Space phanh";
            else if (p.focus != null) { prompt = p.focus.Prompt(p); }
            else if (p.seaPrompt != null) prompt = p.seaPrompt;
            if (prompt != null && !Blocking)
            {
                GUI.DrawTexture(new Rect(W / 2 - 330, H - 210, 660, 40), tDark);
                Shadowed(new Rect(W / 2 - 330, H - 210, 660, 40), prompt, sPrompt);
            }
            // messages
            float my = H / 2 - 40;
            for (int i = 0; i < msgs.Count; i++)
            {
                float age = Time.time - msgs[i].Key;
                if (age > 7) continue;
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(7 - age));
                Shadowed(new Rect(24, my, 620, 50), msgs[i].Value, sLabel);
                my += 30;
                GUI.color = Color.white;
            }
            // compass (Compass item)
            if (p.inv.Has("compass") && Camera.main != null)
            {
                float yaw = Camera.main.transform.eulerAngles.y;
                GUI.DrawTexture(new Rect(W / 2 - 220, 16, 440, 34), tDark);
                string[] labels = { "B", "ĐB", "Đ", "ĐN", "N", "TN", "T", "TB" };
                for (int i = 0; i < 8; i++)
                {
                    float a = Mathf.DeltaAngle(yaw, i * 45f);
                    if (Mathf.Abs(a) > 85) continue;
                    Shadowed(new Rect(W / 2 + a * 2.4f - 25, 18, 50, 30), labels[i], new GUIStyle(sPrompt) { fontSize = i % 2 == 0 ? 20 : 15 });
                }
                GUI.DrawTexture(new Rect(W / 2 - 1, 46, 2, 10), tWhite);
            }
            // minimap (Map item)
            if (p.inv.Has("map") && World.MapTex != null) MiniMap(p, new Rect(W - 236, 16, 220, 220), 160f);
            // controls hint
            Shadowed(new Rect(W - 600, H - 130, 580, 26), "Tab: túi đồ   E: tương tác   V: xô ngã   Q: đổi vũ khí   F: đèn   Esc: menu", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleRight });
        }

        void MiniMap(Player p, Rect r, float span)
        {
            GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), tDark);
            float S = World.Half * 2;
            float u = (p.Pos.x + World.Half) / S, v = (p.Pos.z + World.Half) / S, s = span / S;
            GUI.DrawTextureWithTexCoords(r, World.MapTex, new Rect(u - s / 2, v - s / 2, s, s));
            Marker(r.center, Camera.main != null ? Camera.main.transform.eulerAngles.y : 0);
            Shadowed(new Rect(r.x, r.yMax + 2, r.width, 22), "Bản đồ (M: phóng to)", sSmall);
        }

        void Marker(Vector2 c, float yaw)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw, c * scale);
            GUI.color = N.Hex("#ff5a3c");
            GUI.DrawTexture(new Rect(c.x - 4, c.y - 9, 8, 18), tWhite);
            GUI.DrawTexture(new Rect(c.x - 8, c.y - 9, 16, 5), tWhite);
            GUI.color = Color.white;
            GUI.matrix = m;
        }

        void BigMap(Player p)
        {
            float s = Mathf.Min(W, H) - 120;
            var r = new Rect(W / 2 - s / 2, H / 2 - s / 2, s, s);
            GUI.DrawTexture(new Rect(r.x - 6, r.y - 40, r.width + 12, r.height + 50), tPanel);
            GUI.Label(new Rect(r.x, r.y - 36, r.width, 30), "Bản đồ Vịnh Monterey (gần đúng, Bắc ở trên)  ·  M / Esc để đóng", sTitle);
            GUI.DrawTexture(r, World.MapTex);
            System.Action<Vector2, string> L = (wp, name) =>
            {
                var q = new Vector2(r.x + (wp.x + World.Half) / (World.Half * 2) * r.width, r.yMax - (wp.y + World.Half) / (World.Half * 2) * r.height);
                Shadowed(new Rect(q.x - 120, q.y - 12, 240, 24), name, new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
            };
            foreach (var kv in World.Labels) L(kv.Key, kv.Value);
            var pp = new Vector2(r.x + (p.Pos.x + World.Half) / (World.Half * 2) * r.width, r.yMax - (p.Pos.z + World.Half) / (World.Half * 2) * r.height);
            Marker(pp, Camera.main != null ? Camera.main.transform.eulerAngles.y : 0);
        }

        // ---------------- Inventory ----------------
        bool InTab(ItemDef d)
        {
            switch (tab)
            {
                case 1: return d.cat == Cat.Food;
                case 2: return d.cat == Cat.Drink || d.waterCap > 0;
                case 3: return d.cat == Cat.Med;
                case 4: return d.IsWeapon || d.cat == Cat.Ammo;
                case 5: return d.cat == Cat.Equip;
                case 6: return d.cat == Cat.Tool || d.cat == Cat.Repair;
                case 7: return d.cat == Cat.Mat || d.cat == Cat.Misc;
            }
            return true;
        }

        void Inventory(Player p)
        {
            var inv = p.inv;
            float w = Mathf.Min(1240, W - 40), h = Mathf.Min(760, H - 40);
            var r = new Rect(W / 2 - w / 2, H / 2 - h / 2, w, h);
            GUI.Box(r, GUIContent.none, sBox);
            GUI.Label(new Rect(r.x + 20, r.y + 12, 600, 36), "Túi đồ & Trang bị", sTitle);
            if (GUI.Button(new Rect(r.xMax - 130, r.y + 12, 110, 36), "  Đóng (Tab)", sBtn)) invOpen = false;
            float colW = (w - 80) / 3f;
            // --- equipment column
            float x0 = r.x + 20, y0 = r.y + 60;
            GUI.Label(new Rect(x0, y0, colW, 26), "Bảo vệ & lưu trữ", sLabel);
            float wt = inv.Weight, cap = inv.Capacity;
            GUI.DrawTexture(new Rect(x0, y0 + 30, colW, 16), tDark);
            GUI.DrawTexture(new Rect(x0 + 2, y0 + 32, (colW - 4) * Mathf.Clamp01(wt / cap), 12), wt > cap ? tHp : tTh);
            GUI.Label(new Rect(x0, y0 + 48, colW, 24), "Cân nặng " + wt.ToString("0.0") + " / " + cap.ToString("0") + " kg" + (wt > cap ? "  (quá tải: chậm)" : ""), sSmall);
            scrollEq = GUI.BeginScrollView(new Rect(x0, y0 + 76, colW, h - 210), scrollEq, new Rect(0, 0, colW - 20, Inventory_Slots() * 52));
            float yy = 0;
            for (int i = 0; i < MDW.Inventory.Slots.Length; i++)
            {
                string slot = MDW.Inventory.Slots[i];
                var it = inv.eq[slot];
                string txt = MDW.Inventory.SlotVN[i] + ": " + (it == null ? "-" : it.Def.name);
                if (it != null && it.Def.armor > 0) txt += "  (" + it.Def.armor + "%)";
                if (it != null && it.Def.cap > 0) txt += "  (+" + it.Def.cap + "kg)";
                GUI.Label(new Rect(0, yy, colW - 110, 48), txt, sSmall);
                if (it != null && GUI.Button(new Rect(colW - 105, yy + 4, 82, 34), " Tháo", sBtn)) { inv.Unequip(slot); }
                yy += 52;
            }
            GUI.EndScrollView();
            var station = CookStation.NearestTo(p.Pos);
            bool nearFire = station != null;
            if (GUI.Button(new Rect(x0, r.yMax - 120, colW, 44), " Dựng lửa trại (3 Wood + Lighter/Matches)", sBtn)) p.BuildCampfire();
            GUI.Label(new Rect(x0, r.yMax - 70, colW, 50), nearFire ? "Đang ở gần " + station.Name + ": có thể Nấu thịt và Đun nước." : "Bếp ga, lò nướng, lò vi sóng hoặc lửa trại dùng để nấu thịt và đun sôi nước bẩn.", sSmall);

            // --- item list column
            float x1 = x0 + colW + 20;
            float tw = colW / 4f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tr = new Rect(x1 + (i % 4) * tw, y0 + (i / 4) * 34, tw - 4, 30);
                if (GUI.Button(tr, Tabs[i], tab == i ? sBtnSel : sBtn)) tab = i;
            }
            var list = new List<ItemStack>();
            foreach (var s in inv.items) if (InTab(s.Def)) list.Add(s);
            scrollInv = GUI.BeginScrollView(new Rect(x1, y0 + 76, colW, h - 150), scrollInv, new Rect(0, 0, colW - 20, Mathf.Max(1, list.Count) * 40));
            for (int i = 0; i < list.Count; i++)
            {
                if (GUI.Button(new Rect(0, i * 40, colW - 22, 36), list[i].Label, list[i] == sel ? sBtnSel : sBtn)) sel = list[i];
            }
            if (list.Count == 0) GUI.Label(new Rect(4, 4, colW, 30), "Trống.", sSmall);
            GUI.EndScrollView();

            // --- details column
            float x2 = x1 + colW + 20;
            if (sel != null && !inv.items.Contains(sel)) sel = null;
            if (sel == null) { GUI.Label(new Rect(x2, y0, colW, 60), "Chọn một vật phẩm để xem và dùng.", sSmall); return; }
            var d = sel.Def;
            GUI.Label(new Rect(x2, y0, colW, 32), d.name, sTitle);
            var info = new System.Text.StringBuilder();
            info.AppendLine(CatVN[d.cat] + "  ·  " + d.w + " kg" + (sel.q > 1 ? "  ·  x" + sel.q : ""));
            if (d.hunger != 0) info.AppendLine("Độ no " + (d.hunger > 0 ? "+" : "") + d.hunger);
            if (d.thirst != 0) info.AppendLine("Độ nước " + (d.thirst > 0 ? "+" : "") + d.thirst);
            if (d.hp != 0) info.AppendLine("Máu " + (d.hp > 0 ? "+" : "") + d.hp);
            if (d.heal > 0) info.AppendLine("Hồi máu +" + d.heal);
            if (d.stam > 0) info.AppendLine("Thể lực +" + d.stam);
            if (d.spoil > 0) info.AppendLine("Độ tươi " + Mathf.RoundToInt(100 * (1 - sel.age / d.spoil)) + "%  (hỏng sau ~" + Mathf.RoundToInt((d.spoil - sel.age) / DayNight.HoursPerSecond / 60f) + " phút chơi)");
            if (d.cat == Cat.Melee) info.AppendLine("Sát thương " + d.dmg + "  ·  Tầm " + d.range + "m  ·  Độ bền " + sel.dur + "/" + d.dur);
            if (d.cat == Cat.Ranged) info.AppendLine("Sát thương " + d.dmg + (d.pellets > 1 ? " x" + d.pellets : "") + "  ·  Băng " + sel.mag + "/" + d.mag + "  ·  Đạn: " + DB.Get(d.ammo).name + (d.auto ? "  ·  Tự động" : ""));
            if (d.cat == Cat.Throw && d.dmg > 0) info.AppendLine("Sát thương " + d.dmg + (d.radius > 0 ? " (vùng " + d.radius + "m)" : ""));
            if (d.cat == Cat.Equip) info.AppendLine("Vị trí: " + SlotName(d.slot) + (d.armor > 0 ? "  ·  Bảo vệ " + d.armor + "%" : "") + (d.cap > 0 ? "  ·  +" + d.cap + " kg" : "") + (d.speed != 0 ? "  ·  Tốc độ " + (d.speed > 0 ? "+" : "") + Mathf.RoundToInt(d.speed * 100) + "%" : ""));
            if (d.repair > 0) info.AppendLine("Sửa +" + d.repair + " độ bền" + (d.repairKind == 1 ? " (vũ khí có lưỡi)" : d.repairKind == 2 ? " (vũ khí có cán)" : ""));
            if (d.needOpener) info.AppendLine("Cần Can opener để mở.");
            if (d.raw) info.AppendLine("Thịt sống: nấu ở bếp / lò / lửa trại trước khi ăn.");
            if (d.waterCap > 0) info.AppendLine("Đồ chứa nước: " + sel.water + "/" + d.waterCap + " phần" + (sel.water > 0 ? (sel.clean ? " (sạch)" : " (BẨN)") : "") + (d.metal ? "  ·  kim loại (đun trên bếp / lửa)" : "  ·  đun bằng lò vi sóng"));
            if (d.desc != null) info.AppendLine(d.desc);
            GUI.Label(new Rect(x2, y0 + 40, colW, 260), info.ToString(), sSmall);
            float by = y0 + 300;
            System.Func<string, bool> B = (label) => { bool c = GUI.Button(new Rect(x2, by, colW, 40), " " + label, sBtn); by += 46; return c; };
            if ((d.cat == Cat.Food || d.cat == Cat.Drink) && !d.needOpener && B(d.cat == Cat.Food ? "Ăn" : "Uống")) p.UseItem(sel);
            if (sel != null && d.needOpener && B("Mở hộp (Can opener)" + (inv.Has("can_opener") ? "" : " - chưa có"))) p.OpenCan(sel);
            if (sel != null && d.cookTo != null && B("Nấu chín" + (nearFire ? "" : " (cần bếp / lửa trại)"))) p.Cook(sel);
            if (sel != null && d.boilTo != null && B("Đun sôi thành nước sạch" + (nearFire ? "" : " (cần bếp / lửa trại)"))) p.Cook(sel);
            if (sel != null && d.waterCap > 0)
            {
                if (sel.water > 0 && B("Uống 1 phần (" + (sel.clean ? "sạch" : "BẨN") + ")")) p.UseItem(sel);
                if (sel != null && sel.water > 0 && !sel.clean && B("Đun sôi nước" + (nearFire ? " (" + station.Name + ")" : " (cần bếp / lửa trại)"))) p.Cook(sel);
                if (sel != null && sel.water > 0 && B("Đổ hết nước")) { sel.water = 0; sel.clean = true; }
                if (sel != null && sel.water == 0) GUI.Label(new Rect(x2, by, colW, 30), "Rỗng: đứng gần hồ / giếng / bồn / vòi / tấm nhựa và nhấn G.", sSmall);
            }
            if (sel != null && d.id == "plastic_sheeting" && B("Trải ra hứng nước mưa")) { p.UseItem(sel); invOpen = false; }
            if (sel != null && d.cat == Cat.Med && B("Dùng")) p.UseItem(sel);
            if (sel != null && (d.cat == Cat.Equip || d.IsWeapon) && B("Trang bị")) { p.UseItem(sel); sel = null; }
            if (sel != null && d.id == "battery" && B("Lắp vào Flashlight")) p.UseItem(sel);
            if (sel != null && d.light && B("Bật / tắt đèn (F)")) p.ToggleLight();
            if (sel != null && d.repair > 0)
            {
                var targets = new List<ItemStack>();
                foreach (var s in inv.items) if (s.Def.cat == Cat.Melee && s.dur < s.Def.dur) targets.Add(s);
                if (inv.Weapon != null && inv.Weapon.Def.cat == Cat.Melee && inv.Weapon.dur < inv.Weapon.Def.dur) targets.Add(inv.Weapon);
                foreach (var t in targets) if (B("Sửa " + t.Def.name + " [" + t.dur + "/" + t.Def.dur + "]")) { p.Repair(t, sel); break; }
                if (targets.Count == 0) GUI.Label(new Rect(x2, by, colW, 30), "Không có vũ khí cận chiến cần sửa.", sSmall);
            }
            if (sel != null && inv.items.Contains(sel))
            {
                if (GUI.Button(new Rect(x2, r.yMax - 64, colW / 2 - 5, 40), " Vứt 1", sBtn)) Drop(p, sel, 1);
                else if (sel != null && GUI.Button(new Rect(x2 + colW / 2 + 5, r.yMax - 64, colW / 2 - 5, 40), " Vứt hết", sBtn)) Drop(p, sel, sel.q);
            }
        }

        int Inventory_Slots() { return MDW.Inventory.Slots.Length; }

        static string SlotName(string s)
        {
            int i = System.Array.IndexOf(MDW.Inventory.Slots, s);
            return i >= 0 ? MDW.Inventory.SlotVN[i] : s;
        }

        void Drop(Player p, ItemStack s, int q)
        {
            var part = q >= s.q ? s : s.Split(q);
            if (part == s) p.inv.items.Remove(s);
            // drop into a pile on the ground that can be looted again
            Lootable pile = null;
            foreach (var i in Interactable.All) { var l = i as Lootable; if (l != null && l.lootType == "pile" && (l.transform.position - p.Pos).magnitude < 2.5f) { pile = l; break; } }
            if (pile == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.position = p.Pos + Vector3.up * 0.15f;
                go.transform.localScale = new Vector3(0.6f, 0.3f, 0.45f);
                go.GetComponent<MeshRenderer>().sharedMaterial = Mat.Get("#5a4a3c");
                pile = go.AddComponent<Lootable>();
                pile.lootType = "pile"; pile.label = "Đồ bạn đã vứt"; pile.items = new List<ItemStack>(); pile.radius = 1.6f;
            }
            pile.items.Add(part);
            if (part == s) sel = null;
            p.Msg("Đã vứt " + part.Def.name + (part.q > 1 ? " x" + part.q : "") + ".");
        }

        // ---------------- Loot ----------------
        void LootWindow(Player p)
        {
            float w = 640, h = 600;
            var r = new Rect(W / 2 - w / 2, H / 2 - h / 2, w, h);
            GUI.Box(r, GUIContent.none, sBox);
            GUI.Label(new Rect(r.x + 20, r.y + 12, w - 160, 36), loot.label, sTitle);
            if (GUI.Button(new Rect(r.xMax - 130, r.y + 12, 110, 36), "  Đóng (Esc)", sBtn)) { loot = null; return; }
            GUI.Label(new Rect(r.x + 20, r.y + 50, w - 40, 24), "Cân nặng: " + p.inv.Weight.ToString("0.0") + " / " + p.inv.Capacity.ToString("0") + " kg", sSmall);
            var items = loot.items;
            scrollLoot = GUI.BeginScrollView(new Rect(r.x + 20, r.y + 84, w - 40, h - 170), scrollLoot, new Rect(0, 0, w - 60, Mathf.Max(1, items.Count) * 44));
            for (int i = 0; i < items.Count; i++)
            {
                GUI.Label(new Rect(0, i * 44 + 6, w - 200, 34), items[i].Label + "   (" + (items[i].Def.w * items[i].q).ToString("0.0") + " kg)", sLabel);
                if (GUI.Button(new Rect(w - 170, i * 44 + 2, 100, 36), "  Lấy", sBtn)) { p.inv.Add(items[i]); p.Msg("Nhặt " + items[i].Def.name + (items[i].q > 1 ? " x" + items[i].q : "")); items.RemoveAt(i); break; }
            }
            if (items.Count == 0) GUI.Label(new Rect(0, 4, w, 30), "Không còn gì.", sSmall);
            GUI.EndScrollView();
            if (items.Count > 0 && GUI.Button(new Rect(r.x + 20, r.yMax - 70, 200, 46), "  Lấy hết", sBtnSel))
            {
                foreach (var s in items) p.inv.Add(s);
                p.Msg("Đã lấy hết đồ trong " + loot.label + ".");
                items.Clear();
            }
        }

        void Pause()
        {
            GUI.color = new Color(1, 1, 1, 0.85f); GUI.DrawTexture(new Rect(0, 0, W, H), tPanel); GUI.color = Color.white;
            GUI.Label(new Rect(0, H / 2 - 200, W, 80), "TẠM DỪNG", sBig);
            if (GUI.Button(new Rect(W / 2 - 140, H / 2 - 80, 280, 50), "  Tiếp tục", sBtnSel)) paused = false;
            if (GUI.Button(new Rect(W / 2 - 140, H / 2 - 20, 280, 50), "  Chơi lại từ đầu", sBtn)) { paused = false; Game.I.Restart(); }
            GUI.Label(new Rect(W / 2 - 400, H / 2 + 60, 800, 200), "WASD di chuyển · Shift chạy · Chuột trái đánh/bắn · Chuột phải ngắm · V xô ngã · R nạp đạn · Q đổi vũ khí · F đèn · E tương tác · G lấy nước · Tab túi đồ · M bản đồ", new GUIStyle(sSmall) { alignment = TextAnchor.UpperCenter });
        }

        void Death()
        {
            GUI.color = new Color(0.25f, 0.02f, 0.02f, 0.75f); GUI.DrawTexture(new Rect(0, 0, W, H), tWhite); GUI.color = Color.white;
            GUI.Label(new Rect(0, H / 2 - 160, W, 90), "BẠN ĐÃ CHẾT", sBig);
            GUI.Label(new Rect(0, H / 2 - 60, W, 40), "Sống sót " + DayNight.I.day + " ngày  ·  Giết " + Game.I.kills + " zombie", new GUIStyle(sTitle) { alignment = TextAnchor.MiddleCenter });
            if (GUI.Button(new Rect(W / 2 - 130, H / 2 + 20, 260, 52), "  Chơi lại", sBtnSel)) { deathShown = false; Game.I.Restart(); }
        }
    }
}
