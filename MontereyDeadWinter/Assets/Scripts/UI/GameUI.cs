using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// All UI in IMGUI (no assets / packages needed), redesigned after the HUD sheets:
    /// dark panels, EQUIPMENT / NHÂN VẬT (slots around a live portrait), INVENTORY / TÚI ĐỒ (pockets / backpack / hip grids with
    /// icons, stack counts and freshness bars), storage container and cooking-station panels, drag & drop, double-click quick
    /// transfer, right-click actions, tooltips, plus the in-game HUD with health-state chips.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I;
        bool invOpen, paused, deathShown, bigMap, buildOpen;
        Lootable loot; CookStation cook; Vehicle veh;
        public Lootable LootTarget { get { return loot; } }
        ItemStack sel;
        readonly List<KeyValuePair<float, string>> msgs = new List<KeyValuePair<float, string>>();

        GUIStyle sLabel, sSmall, sTiny, sTitle, sHead, sBig, sBox, sBtn, sBtnSel, sBtnGreen, sPrompt, sCount, sCellName, sChip;
        Texture2D tPanel, tDark, tWhite, tHp, tSt, tHu, tTh, tCell, tCellHi, tLine, tGreen, tOrange, tRed, tBg, tHead, tSlotEmpty;
        float scale; float W, H;

        static readonly Dictionary<Cat, string> CatVN = new Dictionary<Cat, string>
        {
            { Cat.Food, "Đồ ăn" }, { Cat.Drink, "Nước uống" }, { Cat.Med, "Hồi máu & buff" }, { Cat.Melee, "Vũ khí cận chiến" }, { Cat.Ranged, "Vũ khí tầm xa" },
            { Cat.Throw, "Vũ khí ném" }, { Cat.Ammo, "Đạn" }, { Cat.Tool, "Công cụ" }, { Cat.Equip, "Trang bị" }, { Cat.Mat, "Vật liệu" }, { Cat.Repair, "Đồ sửa chữa" }, { Cat.Misc, "Khác" }
        };

        bool Panels { get { return invOpen || loot != null || cook != null || veh != null || buildOpen; } }
        public bool Blocking { get { return Game.I == null || !Game.I.started || Panels || paused || deathShown || bigMap; } }

        void Awake() { I = this; }

        public void Msg(string s)
        {
            msgs.Add(new KeyValuePair<float, string>(Time.time, s));
            if (msgs.Count > 7) msgs.RemoveAt(0);
        }

        void CloseAll() { invOpen = false; loot = null; cook = null; veh = null; buildOpen = false; ctx = null; drag = null; }
        public void OpenLoot(Lootable l) { CloseAll(); loot = l; if (Player.I != null) Player.I.Play(Act.Loot, 0.8f); }
        public void OpenCook(CookStation c) { CloseAll(); cook = c; }
        public void OpenVehicle(Vehicle v) { CloseAll(); veh = v; }
        public void OpenBuild() { bool was = buildOpen; CloseAll(); buildOpen = !was; }
        public void ToggleInventory(bool open) { CloseAll(); invOpen = open; }
        public void ShowDeath() { deathShown = true; CloseAll(); }

        void Update()
        {
            if (Game.I == null) return;
            if (Game.I.started && !deathShown)
            {
                if (GIn.Down(KeyCode.Tab) || GIn.Down(KeyCode.I)) { bool o = Panels; CloseAll(); invOpen = !o; bigMap = false; }
                if (GIn.Down(KeyCode.M) && Player.I != null && Player.I.inv.Has("map")) bigMap = !bigMap;
                if (GIn.Down(KeyCode.Escape))
                {
                    if (Panels || bigMap) { CloseAll(); bigMap = false; }
                    else paused = !paused;
                }
                var p = Player.I;
                if (p != null)
                {
                    if (loot != null && (loot == null || (loot.Pos - p.Pos).magnitude > 5f)) loot = null;
                    if (cook != null && (cook == null || (cook.transform.position - p.Pos).magnitude > 5f)) cook = null;
                    if (veh != null && (veh == null || (veh.transform.position - p.Pos).magnitude > 7f) && !p.InCar) veh = null;
                }
            }
            bool lockIt = !Blocking && Application.isFocused;
            Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockIt;
            Portrait();
        }

        // ---------------- portrait camera (EQUIPMENT / NHÂN VẬT) ----------------
        Camera pcam; RenderTexture prt;
        void Portrait()
        {
            var p = Player.I;
            bool want = Panels && p != null && !p.InCar && p.rig != null;
            if (!want) { if (pcam != null) pcam.enabled = false; return; }
            if (pcam == null)
            {
                prt = new RenderTexture(320, 560, 16);
                var g = new GameObject("PortraitCam");
                pcam = g.AddComponent<Camera>();
                pcam.targetTexture = prt; pcam.clearFlags = CameraClearFlags.SolidColor; pcam.backgroundColor = N.Hex("#22262b");
                pcam.cullingMask = 1 << Body.VisLayer; pcam.fieldOfView = 26; pcam.nearClipPlane = 0.1f; pcam.farClipPlane = 20;
            }
            pcam.enabled = true;
            var r = p.rig.transform;
            Vector3 c = r.position + Vector3.up * 0.98f;
            pcam.transform.position = c + r.forward * 4.6f + r.right * 0.4f + Vector3.up * 0.25f;
            pcam.transform.LookAt(c);
        }

        // ---------------- styles ----------------
        static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void Styles()
        {
            if (sLabel != null) return;
            tPanel = Tex(new Color(0.106f, 0.118f, 0.133f, 0.97f)); tDark = Tex(new Color(0, 0, 0, 0.55f)); tWhite = Tex(Color.white);
            tBg = Tex(new Color(0.03f, 0.035f, 0.04f, 0.55f)); tHead = Tex(N.Hex("#23272c"));
            tHp = Tex(N.Hex("#c2483a")); tSt = Tex(N.Hex("#d9c27a")); tHu = Tex(N.Hex("#c98b4a")); tTh = Tex(N.Hex("#5b9bc4"));
            tCell = Tex(N.Hex("#2a2e34")); tCellHi = Tex(N.Hex("#3a4049")); tLine = Tex(N.Hex("#3d434b")); tSlotEmpty = Tex(N.Hex("#22262b"));
            tGreen = Tex(N.Hex("#5fbf5a")); tOrange = Tex(N.Hex("#e0a03a")); tRed = Tex(N.Hex("#d0503c"));
            sLabel = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true }; sLabel.normal.textColor = N.Hex("#e6e9ec");
            sSmall = new GUIStyle(sLabel) { fontSize = 14 }; sSmall.normal.textColor = N.Hex("#9aa4ae");
            sTiny = new GUIStyle(sLabel) { fontSize = 11, fontStyle = FontStyle.Bold, wordWrap = false }; sTiny.normal.textColor = N.Hex("#8b949e");
            sTitle = new GUIStyle(sLabel) { fontSize = 24, fontStyle = FontStyle.Bold };
            sHead = new GUIStyle(sLabel) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = false };
            sBig = new GUIStyle(sLabel) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sPrompt = new GUIStyle(sLabel) { fontSize = 19, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sCount = new GUIStyle(sLabel) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight, wordWrap = false };
            sCellName = new GUIStyle(sLabel) { fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = true }; sCellName.normal.textColor = N.Hex("#d5dae0");
            sChip = new GUIStyle(sLabel) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            sBox = new GUIStyle(GUI.skin.box); sBox.normal.background = tPanel; sBox.border = new RectOffset(0, 0, 0, 0);
            sBtn = new GUIStyle(GUI.skin.button) { fontSize = 15, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 4, 4) };
            sBtn.normal.background = Tex(N.Hex("#2f343b")); sBtn.hover.background = Tex(N.Hex("#3e454e")); sBtn.active.background = Tex(N.Hex("#4a525c"));
            sBtn.normal.textColor = sBtn.hover.textColor = sBtn.active.textColor = N.Hex("#e6e9ec");
            sBtnSel = new GUIStyle(sBtn); sBtnSel.normal.background = Tex(N.Hex("#8e3a2c")); sBtnSel.hover.background = Tex(N.Hex("#a3463a"));
            sBtnGreen = new GUIStyle(sBtn); sBtnGreen.normal.background = Tex(N.Hex("#3f7a3b")); sBtnGreen.hover.background = Tex(N.Hex("#4d9148"));
        }

        void Shadowed(Rect r, string s, GUIStyle st)
        {
            var c = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.75f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        void Frame(Rect r, Texture2D fill, Texture2D line, float t = 1)
        {
            if (fill != null) GUI.DrawTexture(r, fill);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), line); GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), line);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), line); GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), line);
        }

        void Bar(float x, float y, float w, string label, float v, Texture2D t)
        {
            GUI.DrawTexture(new Rect(x, y, w, 18), tDark);
            GUI.DrawTexture(new Rect(x + 2, y + 2, (w - 4) * Mathf.Clamp01(v / 100f), 14), t);
            Shadowed(new Rect(x + 6, y - 2, w, 22), label + "  " + Mathf.CeilToInt(v), sSmall);
        }

        /// <summary>HP of each body part (Gameplay note) on a little figure: colour = health, B bleeding, G broken bone, drops = wet.</summary>
        void BodyFigure(Player p, Rect r)
        {
            Frame(r, tPanel, tLine);
            GUI.Label(new Rect(r.x + 10, r.y + 2, 200, 20), "CƠ THỂ", sTiny);
            float cx = r.x + 62, top = r.y + 24;
            // part rectangles: head, body, left hand, right hand, left leg, right leg, feet (figure faces the viewer: its left is on the right)
            Rect[] pr =
            {
                new Rect(cx - 11, top, 22, 22), new Rect(cx - 19, top + 25, 38, 48),
                new Rect(cx + 22, top + 25, 13, 50), new Rect(cx - 35, top + 25, 13, 50),
                new Rect(cx + 2, top + 76, 15, 42), new Rect(cx - 17, top + 76, 15, 42),
                new Rect(cx - 21, top + 120, 42, 14),
            };
            var bold = new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            for (int i = 0; i < Player.Parts; i++)
            {
                float q = p.part[i] / Player.PartMax[i];
                Color c = q <= 0 ? new Color(0.15f, 0.15f, 0.15f) : q > 0.5f ? Color.Lerp(new Color(0.9f, 0.75f, 0.2f), new Color(0.35f, 0.75f, 0.35f), (q - 0.5f) * 2) : Color.Lerp(new Color(0.8f, 0.15f, 0.12f), new Color(0.9f, 0.75f, 0.2f), q * 2);
                if (p.pWet[i] > 30) c = Color.Lerp(c, new Color(0.3f, 0.5f, 0.95f), 0.35f);
                GUI.color = c; GUI.DrawTexture(pr[i], tWhite); GUI.color = Color.white;
                string mark = (p.pBleed[i] > 0 ? "B" : "") + (p.pBone[i] > 0 ? (p.pSplint[i] ? "n" : "G") : "");
                if (mark != "") GUI.Label(pr[i], mark, bold);
            }
            // numbers per part
            float tx = r.x + 112, ty = r.y + 22;
            for (int i = 0; i < Player.Parts; i++)
            {
                GUI.Label(new Rect(tx, ty + i * 17, 120, 18), Player.PartName[i] + " " + Mathf.CeilToInt(p.part[i]) + "/" + Player.PartMax[i], sTiny);
            }
            GUI.Label(new Rect(r.x + 10, r.yMax - 22, r.width - 14, 20),
                "Hđ " + Mathf.RoundToInt(p.ActionSpeed * 100) + "%  Dc " + Mathf.RoundToInt(p.MoveSpeed * 100) + "%  Nhìn " + Mathf.RoundToInt(p.Vision * 100) + "%  Sức Lv" + p.strLvl, sTiny);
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
            if (!Panels) Hud(p); else Screens(p);
            if (bigMap) BigMap(p);
            if (paused) Pause();
            if (deathShown) Death();
        }

        // ================================================================ HUD
        void Hud(Player p)
        {
            var dn = DayNight.I;
            // stats panel (Body: HP, Stamina / State: Hunger, Thirst) + fatigue
            float bx = 24, by = H - 176;
            Frame(new Rect(bx - 12, by - 14, 312, 166), tPanel, tLine);
            GUI.Label(new Rect(bx, by - 12, 280, 20), "TÌNH TRẠNG", sTiny);
            by += 10;
            Bar(bx, by, 280, "Máu " + Mathf.CeilToInt(p.hp) + "/" + Mathf.RoundToInt(p.MaxHp) + "  ·  %", p.Hp01 * 100f, tHp);
            Bar(bx, by + 27, 280, "Thể lực", p.stamina, tSt);
            Bar(bx, by + 54, 280, "Độ no", p.hunger, tHu);
            Bar(bx, by + 81, 280, "Độ nước", p.thirst, tTh);
            Bar(bx, by + 108, 280, "Tỉnh táo", 100 - p.fatigue, tGreen);
            BodyFigure(p, new Rect(bx + 312, H - 190, 236, 166));
            // health-state chips
            var st = p.States();
            float cx = bx - 12, cy = by - 52;
            foreach (var kv in st)
            {
                float w = sChip.CalcSize(new GUIContent(kv.Key)).x + 18;
                if (cx + w > 640) { cx = bx - 12; cy -= 30; }
                var t = kv.Value == 2 ? tRed : kv.Value == 1 ? tOrange : tGreen;
                GUI.color = new Color(1, 1, 1, 0.9f); GUI.DrawTexture(new Rect(cx, cy, w, 24), t); GUI.color = Color.white;
                GUI.Label(new Rect(cx, cy, w, 24), kv.Key, sChip);
                cx += w + 6;
            }
            // top-left: area, surface & time
            bool watch = p.inv.eq["wrist"] != null;
            Shadowed(new Rect(24, 16, 800, 30), World.AreaName(p.Pos.x, p.Pos.z), sTitle);
            Shadowed(new Rect(24, 50, 900, 24), "Ngày " + dn.day + "  ·  " + dn.TimeText(watch) + (watch ? "" : "  (đeo Watch để xem giờ chính xác)") + (dn.Raining ? "  ·  Mưa" : "") + "  ·  Đã giết: " + Game.I.kills, sSmall);
            if (!p.InCar && p.surface != "") Shadowed(new Rect(24, 74, 600, 24), "Mặt đất: " + p.surface + (p.crouch ? "  ·  Đang ngồi (C)" : ""), sSmall);
            // weapon panel
            var wpn = p.inv.Weapon;
            Rect wr = new Rect(W - 350, H - 112, 330, 92);
            Frame(wr, tPanel, tLine);
            if (wpn != null && wpn.Def.Icon != null) GUI.DrawTexture(new Rect(wr.x + 8, wr.y + 8, 76, 76), wpn.Def.Icon, ScaleMode.ScaleToFit);
            else { Frame(new Rect(wr.x + 8, wr.y + 8, 76, 76), tSlotEmpty, tLine); GUI.Label(new Rect(wr.x + 8, wr.y + 8, 76, 76), wpn == null ? "Tay" : wpn.Def.Short, sCellName); }
            string ws = "";
            if (wpn != null)
            {
                var d = wpn.Def;
                if (d.cat == Cat.Ranged) ws = wpn.mag + " / " + d.mag + "   (dự trữ " + p.inv.Count(d.ammo) + ")";
                else if (d.cat == Cat.Melee) ws = "Độ bền " + wpn.dur + "/" + d.dur;
                else ws = "x" + wpn.q;
            }
            GUI.Label(new Rect(wr.x + 94, wr.y + 10, 230, 30), wpn == null ? "Tay không" : wpn.Def.name, sHead);
            GUI.Label(new Rect(wr.x + 94, wr.y + 40, 230, 24), ws, sSmall);
            GUI.Label(new Rect(wr.x + 94, wr.y + 62, 230, 24), p.lightOn ? "Đèn: bật" : "", sSmall);
            // crosshair
            if (!Blocking && !p.InCar)
            {
                bool ranged = wpn != null && (wpn.Def.cat == Cat.Ranged || wpn.Def.cat == Cat.Throw);
                if (ranged || p.aiming) Shadowed(new Rect(W / 2 - 20, H / 2 - 20, 40, 40), "+", new GUIStyle(sPrompt) { fontSize = 30 });
            }
            // timed action progress
            if (p.Busy)
            {
                var r = new Rect(W / 2 - 160, H - 270, 320, 44);
                Frame(r, tPanel, tLine);
                GUI.Label(new Rect(r.x, r.y + 2, r.width, 22), p.ActLabel + "...", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
                GUI.DrawTexture(new Rect(r.x + 10, r.y + 28, (r.width - 20), 8), tDark);
                GUI.DrawTexture(new Rect(r.x + 10, r.y + 28, (r.width - 20) * p.ActProgress, 8), tGreen);
            }
            // vehicle HUD
            if (p.InCar) VehicleHud(p.car);
            // prompt
            string prompt = null;
            if (p.InCar) prompt = "[E] Xuống xe   ·   " + Mathf.RoundToInt(Mathf.Abs(p.car.speed) * 3.6f) + " km/h   ·   W/S ga, A/D lái, Space phanh, F đèn";
            else if (p.focus != null) prompt = p.focus.Prompt(p);
            else if (p.seaPrompt != null) prompt = p.seaPrompt;
            if (prompt != null && !Blocking)
            {
                float pw = Mathf.Min(W - 100, Mathf.Max(520, sPrompt.CalcSize(new GUIContent(prompt)).x + 40));
                GUI.DrawTexture(new Rect(W / 2 - pw / 2, H - 216, pw, 40), tDark);
                Shadowed(new Rect(W / 2 - pw / 2, H - 216, pw, 40), prompt, sPrompt);
            }
            // messages
            float my = H / 2 - 60;
            for (int i = 0; i < msgs.Count; i++)
            {
                float age = Time.time - msgs[i].Key;
                if (age > 7) continue;
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(7 - age));
                Shadowed(new Rect(24, my, 640, 50), msgs[i].Value, sLabel);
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
            Shadowed(new Rect(W - 760, H - 140, 740, 24), "Tab: túi đồ   E: tương tác   C: ngồi   Space: nhảy/vượt rào   B: xây dựng   V: xô ngã   Q: vũ khí   F: đèn", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleRight });
        }

        void VehicleHud(Vehicle v)
        {
            var r = new Rect(W / 2 - 230, H - 130, 460, 66);
            Frame(r, tPanel, tLine);
            GUI.Label(new Rect(r.x + 12, r.y + 4, 300, 24), v.Name, sHead);
            GUI.Label(new Rect(r.xMax - 140, r.y + 4, 130, 24), Mathf.RoundToInt(Mathf.Abs(v.speed) * 3.6f) + " km/h", new GUIStyle(sHead) { alignment = TextAnchor.UpperRight });
            if (!v.IsBike)
            {
                GUI.Label(new Rect(r.x + 12, r.y + 32, 60, 22), "Xăng", sSmall);
                GUI.DrawTexture(new Rect(r.x + 60, r.y + 38, 150, 10), tDark);
                GUI.DrawTexture(new Rect(r.x + 60, r.y + 38, 150 * Mathf.Clamp01(v.fuel / Mathf.Max(1, v.fuelCap)), 10), v.fuel < v.fuelCap * 0.15f ? tRed : tOrange);
                var warn = new List<string>();
                if (!v.running) warn.Add("Máy tắt (Shift)");
                for (int i = 0; i < v.Wheels; i++) if (v.flat[i]) { warn.Add("Thủng lốp"); break; }
                if (v.engine < 35) warn.Add("Động cơ yếu");
                if (v.fuelLeak) warn.Add("Rò xăng");
                if (v.exhaustBroken) warn.Add("Ống xả hỏng");
                if (v.headlightBroken) warn.Add("Vỡ đèn");
                GUI.Label(new Rect(r.x + 222, r.y + 32, 230, 26), string.Join(" · ", warn.ToArray()), new GUIStyle(sSmall) { normal = { textColor = N.Hex("#e0a03a") } });
            }
            else GUI.Label(new Rect(r.x + 12, r.y + 32, 400, 22), "Đạp xe tốn thể lực" + (v.flat[0] || v.flat[1] ? "  ·  Thủng lốp!" : ""), sSmall);
        }

        // ================================================================ INVENTORY SCREENS
        class SR { public int k; public int sec, idx; public string eq; public ItemStack item; public SR(int k) { this.k = k; } }
        // k: 0 inventory cell, 1 equipment slot, 2 storage container, 3 cook fuel, 4 cook input, 5 cook output, 6 cook tray
        SR drag, ctx, hover; Vector2 dragStart, ctxPos; bool dragMoved;
        readonly List<Rect> panelRects = new List<Rect>();
        float cs = 76;

        void Screens(Player p)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), tBg);
            panelRects.Clear();
            if (Event.current.type == EventType.Repaint) hover = null;
            float gap = 14;
            cs = Mathf.Clamp((W - 80 - 2 * gap - 360 - 470) / 6.3f, 56, 78);
            float wA = 360, wB = cs * 6 + 30, wC = Mathf.Clamp(W - 80 - 2 * gap - wA - wB, 380, 520);
            float total = wA + wB + wC + 2 * gap, x = (W - total) / 2, y = 40, h = H - 80;
            var rA = new Rect(x, y, wA, h); var rB = new Rect(x + wA + gap, y, wB, h); var rC = new Rect(x + wA + wB + 2 * gap, y, wC, h);
            EquipmentPanel(p, rA);
            InventoryPanel(p, rB);
            if (loot != null) LootPanel(p, rC);
            else if (cook != null) CookPanel(p, rC);
            else if (veh != null) VehiclePanel(p, rC);
            else if (buildOpen) BuildPanel(p, rC);
            else DetailPanel(p, rC);
            GUI.Label(new Rect(x, y + h + 6, total, 24), "Kéo vật phẩm giữa các ô hoặc click đúp để chuyển nhanh  ·  Chuột phải: hành động  ·  Kéo ra ngoài bảng: thả xuống đất  ·  Tab / Esc: đóng", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
            ContextMenu(p);
            Tooltip(p);
            DragLayer(p);
        }

        void PanelHeader(Rect r, string en, string vn, string right = null)
        {
            Frame(r, tPanel, tLine);
            panelRects.Add(r);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, 44), tHead);
            GUI.Label(new Rect(r.x + 14, r.y + 10, r.width - 28, 26), en + " / " + vn, sHead);
            if (right != null) GUI.Label(new Rect(r.x + 14, r.y + 10, r.width - 28, 26), right, new GUIStyle(sSmall) { alignment = TextAnchor.MiddleRight });
        }

        // ---------------- cells ----------------
        void Cell(Rect r, ItemStack s, SR sr, string placeholder = null, bool accent = false)
        {
            sr.item = s;
            var e = Event.current;
            bool over = r.Contains(e.mousePosition);
            bool dragging = drag != null && dragMoved && drag.item == s && s != null;
            Frame(r, over ? tCellHi : (s == null && placeholder != null ? tSlotEmpty : tCell), accent ? tGreen : tLine, accent ? 2 : 1);
            if (s != null && !dragging)
            {
                var d = s.Def;
                var ic = d.Icon;
                if (ic != null) GUI.DrawTexture(new Rect(r.x + 6, r.y + 5, r.width - 12, r.height - 16), ic, ScaleMode.ScaleToFit);
                else GUI.Label(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 12), d.Short, sCellName);
                if (s.q > 1) Shadowed(new Rect(r.x, r.y + 2, r.width - 5, 18), "x" + s.q, sCount);
                float k; Texture2D bt;
                if (BarOf(s, out k, out bt))
                {
                    GUI.DrawTexture(new Rect(r.x + 5, r.yMax - 8, r.width - 10, 4), tDark);
                    GUI.DrawTexture(new Rect(r.x + 5, r.yMax - 8, (r.width - 10) * k, 4), bt);
                }
                if (sel == s) Frame(r, null, tOrange, 2);
            }
            else if (placeholder != null) GUI.Label(r, placeholder, new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter, wordWrap = true });
            if (!over) return;
            if (e.type == EventType.Repaint) hover = sr;
            if (e.type == EventType.MouseDown)
            {
                ctx = null;
                if (e.button == 1 && s != null) { ctx = sr; ctxPos = e.mousePosition; sel = s; e.Use(); }
                else if (e.button == 0)
                {
                    if (e.clickCount >= 2 && s != null) { Quick(Player.I, sr); drag = null; }
                    else { drag = s != null ? sr : null; dragStart = e.mousePosition; dragMoved = false; if (s != null) sel = s; }
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && drag != null)
            {
                if (dragMoved && !SameSlot(drag, sr)) Transfer(Player.I, drag, sr);
                drag = null; e.Use();
            }
        }

        static bool SameSlot(SR a, SR b) { return a.k == b.k && a.sec == b.sec && a.idx == b.idx && a.eq == b.eq; }

        bool BarOf(ItemStack s, out float k, out Texture2D t)
        {
            var d = s.Def; k = 0; t = tGreen;
            if (d.spoil > 0) { k = Mathf.Clamp01(1 - s.age / d.spoil); t = k > 0.5f ? tGreen : k > 0.2f ? tOrange : tRed; return true; }
            if (d.dur > 0) { k = Mathf.Clamp01(s.dur / (float)d.dur); t = k > 0.5f ? tGreen : k > 0.2f ? tOrange : tRed; return true; }
            if (d.waterCap > 0) { k = s.water / (float)d.waterCap; t = s.salt ? tOrange : s.clean ? tTh : tRed; return true; }
            if (d.light) { k = s.charge / 100f; t = tSt; return true; }
            if (d.id == "gas_can") { k = s.charge / 10f; t = tOrange; return true; }
            if (d.cat == Cat.Ranged) { k = s.mag / (float)Mathf.Max(1, d.mag); t = tSt; return true; }
            return false;
        }

        // ---------------- EQUIPMENT / NHÂN VẬT ----------------
        static readonly string[] LeftSlots = { "head", "body", "weapon", "hands", "feet" }, RightSlots = { "back", "offhand", "hip", "legs", "wrist" };
        static readonly Dictionary<string, string> SlotEN = new Dictionary<string, string>
        { { "head", "HEAD" }, { "body", "BODY" }, { "weapon", "MAIN HAND" }, { "hands", "HANDS" }, { "feet", "FOOT" }, { "back", "BACK" }, { "offhand", "OFF-HAND" }, { "hip", "HIP" }, { "legs", "LEGS" }, { "wrist", "WRIST" } };

        void EquipmentPanel(Player p, Rect r)
        {
            PanelHeader(r, "EQUIPMENT", "NHÂN VẬT");
            var inv = p.inv;
            float sz = Mathf.Min(84, (r.height - 170) / 5f - 20);
            float top = r.y + 62;
            if (prt != null) { var pr = new Rect(r.x + sz + 30, top, r.width - 2 * sz - 60, sz * 5 + 80); GUI.DrawTexture(pr, prt, ScaleMode.ScaleAndCrop); Frame(pr, null, tLine); }
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? LeftSlots : RightSlots;
                float sx = side == 0 ? r.x + 14 : r.xMax - 14 - sz;
                for (int i = 0; i < list.Length; i++)
                {
                    string slot = list[i];
                    float sy = top + i * (sz + 20);
                    string lab = SlotEN[slot];
                    if (slot == "back") lab += " (" + (inv.eq["back"] != null ? "+" + inv.SecSize(1) : "Ba lô") + ")";
                    if (slot == "hip") lab += " (" + (inv.eq["hip"] != null ? "+" + inv.SecSize(2) : "Túi") + ")";
                    GUI.Label(new Rect(sx - 10, sy, sz + 20, 16), lab, new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter });
                    Cell(new Rect(sx, sy + 16, sz, sz), inv.eq[slot], new SR(1) { eq = slot }, SlotName(slot), (slot == "back" || slot == "hip") && inv.eq[slot] != null);
                }
            }
            // summary
            float yy = top + 5 * (sz + 20) + 10;
            float armor = 0; foreach (var k in new[] { "head", "body", "hands", "legs", "feet" }) armor += inv.Armor(k);
            GUI.Label(new Rect(r.x + 14, yy, r.width - 28, 22), "Bảo vệ trung bình: " + Mathf.RoundToInt(armor / 5f) + "%   ·   Tốc độ " + (inv.SpeedBonus >= 0 ? "+" : "") + Mathf.RoundToInt(inv.SpeedBonus * 100) + "%", sSmall);
            yy += 26;
            float bw = (r.width - 40) / 2;
            if (GUI.Button(new Rect(r.x + 14, yy, bw, 34), "Xây dựng (B)", buildOpen ? sBtnSel : sBtn)) { bool b = buildOpen; loot = null; cook = null; veh = null; buildOpen = !b; invOpen = true; }
            if (GUI.Button(new Rect(r.x + 26 + bw, yy, bw, 34), "Đóng (Tab)", sBtn)) CloseAll();
        }

        static string SlotName(string s)
        {
            int i = System.Array.IndexOf(MDW.Inventory.Slots, s);
            return i >= 0 ? MDW.Inventory.SlotVN[i] : s;
        }

        // ---------------- INVENTORY / TÚI ĐỒ ----------------
        void InventoryPanel(Player p, Rect r)
        {
            var inv = p.inv;
            float wt = inv.Weight, cap = inv.Capacity;
            PanelHeader(r, "INVENTORY", "TÚI ĐỒ", wt.ToString("0.0") + " / " + cap.ToString("0.0") + " kg");
            GUI.DrawTexture(new Rect(r.x + 14, r.y + 50, r.width - 28, 8), tDark);
            GUI.DrawTexture(new Rect(r.x + 14, r.y + 50, (r.width - 28) * Mathf.Clamp01(wt / cap), 8), wt > cap ? tRed : wt > cap * 0.8f ? tOrange : tGreen);
            float y = r.y + 68;
            string[] titles = { "TÚI MẶC ĐỊNH (Pockets)", "BA LÔ (Back)", "TÚI HÔNG (Hip)" };
            for (int sec = 0; sec < 3; sec++)
            {
                int n = inv.SecSize(sec);
                string t = titles[sec] + (sec == 1 && n > 0 ? " - Mở rộng +" + n + " ô" : sec == 2 && n > 0 ? " - Mở rộng +" + n + " ô" : "");
                GUI.Label(new Rect(r.x + 14, y, r.width - 90, 20), t, sTiny);
                GUI.Label(new Rect(r.xMax - 80, y, 66, 20), n > 0 ? inv.SecUsed(sec) + "/" + n : "", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleRight });
                y += 22;
                if (n == 0)
                {
                    Frame(new Rect(r.x + 14, y, r.width - 28, 34), tSlotEmpty, tLine);
                    GUI.Label(new Rect(r.x + 14, y, r.width - 28, 34), sec == 1 ? "Chưa đeo ba lô - kéo một Backpack vào ô BACK" : "Chưa đeo túi hông - kéo Belt pouch vào ô HIP", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
                    y += 44; continue;
                }
                int cols = 6;
                for (int i = 0; i < n; i++)
                {
                    var cr = new Rect(r.x + 14 + (i % cols) * cs, y + (i / cols) * cs, cs - 4, cs - 4);
                    Cell(cr, inv.At(sec, i), new SR(0) { sec = sec, idx = i });
                }
                y += Mathf.CeilToInt(n / (float)cols) * cs + 10;
            }
        }

        // ---------------- storage container ----------------
        void LootPanel(Player p, Rect r)
        {
            loot.EnsureRolled();
            var items = loot.items;
            float kg = 0; foreach (var s in items) kg += s.Def.w * s.q;
            PanelHeader(r, "HÒM CHỨA", loot.label.ToUpper(), items.Count + "/" + loot.Cap + " ô · " + kg.ToString("0.0") + " kg");
            float y = r.y + 58;
            float bw = (r.width - 40) / 2;
            if (GUI.Button(new Rect(r.x + 14, y, bw, 34), "Loot All", sBtnGreen)) LootAll(p);
            var around = Lootable.Around(p.Pos);
            if (GUI.Button(new Rect(r.x + 26 + bw, y, bw, 34), "Đổi hòm (" + around.Count + ")", sBtn) && around.Count > 1)
            {
                int i = around.IndexOf(loot); var nx = around[(i + 1) % around.Count]; nx.EnsureRolled(); loot = nx;
            }
            y += 46;
            int cols = Mathf.Max(4, Mathf.FloorToInt((r.width - 28) / cs));
            float c2 = (r.width - 28) / cols;
            for (int i = 0; i < loot.Cap; i++)
            {
                var cr = new Rect(r.x + 14 + (i % cols) * c2, y + (i / cols) * c2, c2 - 4, c2 - 4);
                Cell(cr, i < items.Count ? items[i] : null, new SR(2) { idx = i });
            }
            y += Mathf.CeilToInt(loot.Cap / (float)cols) * c2 + 8;
            if (items.Count == 0) GUI.Label(new Rect(r.x + 14, y, r.width - 28, 24), "Không còn gì.", sSmall);
        }

        void LootAll(Player p)
        {
            int n = 0;
            var copy = new List<ItemStack>(loot.items);
            foreach (var s in copy)
            {
                loot.items.Remove(s);
                if (!p.inv.Add(s)) { var rest = p.inv.spill[p.inv.spill.Count - 1]; p.inv.spill.RemoveAt(p.inv.spill.Count - 1); loot.items.Add(rest); p.Msg("Túi đồ đã đầy."); break; }
                n++;
            }
            if (n > 0) { p.Msg("Đã lấy " + n + " món từ " + loot.label + "."); p.Play(Act.Loot, 0.7f); }
        }

        // ---------------- cooking station ----------------
        void CookPanel(Player p, Rect r)
        {
            var c = cook;
            PanelHeader(r, "BẾP", c.Name.ToUpper(), c.on ? "Đang bật" : "Đang tắt");
            float y = r.y + 54;
            GUI.Label(new Rect(r.x + 14, y, r.width - 28, 20), "Ưu tiên nấu thực phẩm  ·  đun sôi nước bẩn / nước biển", sSmall);
            y += 26;
            float bw = (r.width - 40) / 2;
            if (GUI.Button(new Rect(r.x + 14, y, bw, 34), c.on ? "Tắt bếp" : "Bật bếp", c.on ? sBtnSel : sBtnGreen)) c.Toggle(p);
            var around = CookStation.Around(p.Pos);
            if (GUI.Button(new Rect(r.x + 26 + bw, y, bw, 34), "Đổi bếp (" + around.Count + ")", sBtn) && around.Count > 1) { int i = around.IndexOf(c); cook = around[(i + 1) % around.Count]; return; }
            y += 46;
            GUI.Label(new Rect(r.x + 14, y, 200, 22), "Nhiệt độ: " + Mathf.RoundToInt(c.temp) + "°C", sLabel);
            GUI.Label(new Rect(r.x + 200, y, r.width - 214, 22), c.FuelLabel + ": " + Mathf.RoundToInt(c.FuelPct * 100) + "%", new GUIStyle(sLabel) { alignment = TextAnchor.UpperRight });
            y += 26;
            GUI.DrawTexture(new Rect(r.x + 14, y, r.width - 28, 10), tDark);
            GUI.DrawTexture(new Rect(r.x + 14, y, (r.width - 28) * c.FuelPct, 10), c.FuelPct < 0.15f ? tRed : tOrange);
            y += 22;
            float s = Mathf.Min(cs, 72);
            if (c.UsesFuel)
            {
                GUI.Label(new Rect(r.x + 14, y, r.width, 20), "NHIÊN LIỆU (Củi / Than / Giấy / Vải)", sTiny); y += 22;
                for (int i = 0; i < c.fuel.Length; i++) Cell(new Rect(r.x + 14 + i * (s + 6), y, s, s), c.fuel[i], new SR(3) { idx = i }, "Củi / Than");
                y += s + 14;
            }
            // input -> progress -> output
            GUI.Label(new Rect(r.x + 14, y, 200, 20), "INPUT (SỐNG / THÔ)", sTiny);
            GUI.Label(new Rect(r.xMax - 14 - 2 * s - 6, y, 2 * s + 6, 20), "OUTPUT (ĐÃ CHUYỂN)", sTiny);
            y += 22;
            for (int i = 0; i < 2; i++)
            {
                Cell(new Rect(r.x + 14, y + i * (s + 6), s, s), c.input[i], new SR(4) { idx = i }, "Thịt / Cá / Nước");
                float ax = r.x + 24 + s, aw = r.width - 2 * s - 2 * 6 - 28 - 2 * (s + 6) + s + 6 - 20;
                aw = r.xMax - 14 - 2 * s - 6 - 10 - ax;
                GUI.DrawTexture(new Rect(ax, y + i * (s + 6) + s / 2 - 4, aw, 8), tDark);
                GUI.DrawTexture(new Rect(ax, y + i * (s + 6) + s / 2 - 4, aw * Mathf.Clamp01(c.prog[i]), 8), tGreen);
                GUI.Label(new Rect(ax, y + i * (s + 6) + s / 2 - 26, aw, 20), c.input[i] != null ? Mathf.RoundToInt(c.prog[i] * 100) + "%  →" : "→", new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter });
                Cell(new Rect(r.xMax - 14 - 2 * s - 6 + (s + 6), y + i * (s + 6), s, s), c.output[i], new SR(5) { idx = i });
            }
            y += 2 * (s + 6) + 10;
            int used = 0; foreach (var t in c.tray) if (t != null) used++;
            GUI.Label(new Rect(r.x + 14, y, r.width, 20), "KHAY THÀNH PHẨM PHỤ  " + used + "/6", sTiny); y += 22;
            float ts = Mathf.Min(s, (r.width - 28) / 6f - 4);
            for (int i = 0; i < 6; i++) Cell(new Rect(r.x + 14 + i * (ts + 4), y, ts, ts), c.tray[i], new SR(6) { idx = i });
            y += ts + 12;
            string why = null;
            if (!c.UsesFuel && c.energy <= 0) why = c.kind == "stove" ? "Bếp đã hết gas." : "Mất điện - thiết bị không hoạt động.";
            GUI.Label(new Rect(r.x + 14, y, r.width - 28, 60), why ?? "Click đúp: chuyển nhanh. Kéo Củi / Than vào ô nhiên liệu, Thịt / Cá / đồ chứa nước bẩn vào ô INPUT.", sSmall);
        }

        // ---------------- vehicle state ----------------
        void VehiclePanel(Player p, Rect r)
        {
            var v = veh;
            PanelHeader(r, "XE", v.Name.ToUpper(), Mathf.RoundToInt(v.engine) + "% máy");
            float y = r.y + 58;
            foreach (var j in v.Jobs(p))
            {
                Frame(new Rect(r.x + 14, y, r.width - 28, 52), tCell, j.bad ? tRed : tLine);
                GUI.Label(new Rect(r.x + 24, y + 4, r.width - 170, 22), j.part, sHead);
                GUI.Label(new Rect(r.x + 24, y + 26, r.width - 170, 22), j.state + (j.action != null && !j.ok && j.need != null ? "  ·  cần " + j.need : ""), new GUIStyle(sSmall) { normal = { textColor = j.bad ? N.Hex("#e07a5f") : N.Hex("#9aa4ae") } });
                if (j.action != null)
                {
                    GUI.enabled = j.ok && !p.Busy;
                    if (GUI.Button(new Rect(r.xMax - 140, y + 9, 116, 34), j.action, j.ok ? sBtnGreen : sBtn))
                    {
                        var job = j;
                        if (job.action == "Mở cốp") job.run(p);
                        else p.StartAction(job.part.StartsWith("Lốp") ? Act.Loot : Act.Build, job.action == "Đổ xăng" ? 2f : 3.5f, job.action, () => job.run(p));
                    }
                    GUI.enabled = true;
                }
                y += 58;
                if (y > r.yMax - 60) break;
            }
        }

        // ---------------- build ----------------
        void BuildPanel(Player p, Rect r)
        {
            PanelHeader(r, "BUILD", "XÂY DỰNG");
            float y = r.y + 58;
            foreach (var rc in Player.Recipes)
            {
                string why; bool ok = p.CanBuild(rc[0], out why);
                Frame(new Rect(r.x + 14, y, r.width - 28, 56), tCell, ok ? tGreen : tLine);
                GUI.Label(new Rect(r.x + 24, y + 4, r.width - 170, 22), rc[1], sHead);
                GUI.Label(new Rect(r.x + 24, y + 28, r.width - 170, 22), rc[2], sSmall);
                GUI.enabled = ok && !p.Busy;
                if (GUI.Button(new Rect(r.xMax - 130, y + 11, 106, 34), "Xây", ok ? sBtnGreen : sBtn)) { p.Build(rc[0]); CloseAll(); }
                GUI.enabled = true;
                y += 64;
            }
            GUI.Label(new Rect(r.x + 14, y + 6, r.width - 28, 80), "Công trình được dựng ngay trước mặt. Lửa trại / bếp nướng dùng để nấu ăn, rào chắn chặn đường zombie, thùng chứa giữ đồ.", sSmall);
        }

        // ---------------- item details (default third column) ----------------
        void DetailPanel(Player p, Rect r)
        {
            PanelHeader(r, "ITEM", "CHI TIẾT");
            var inv = p.inv;
            if (sel != null && !inv.items.Contains(sel) && !inv.IsEquipped(sel)) sel = null;
            if (sel == null)
            {
                GUI.Label(new Rect(r.x + 14, r.y + 60, r.width - 28, 120), "Chọn một vật phẩm để xem chi tiết.\nChuột phải vào vật phẩm để Ăn / Uống / Dùng / Trang bị / Thả.\n\nGần thùng, tủ, xác: nhấn E để mở hòm chứa.\nGần bếp / lửa trại: nhấn E để mở bếp.", sSmall);
                return;
            }
            var d = sel.Def;
            if (d.Icon != null) GUI.DrawTexture(new Rect(r.x + 14, r.y + 58, 96, 96), d.Icon, ScaleMode.ScaleToFit);
            else { Frame(new Rect(r.x + 14, r.y + 58, 96, 96), tSlotEmpty, tLine); GUI.Label(new Rect(r.x + 14, r.y + 58, 96, 96), d.Short, sCellName); }
            GUI.Label(new Rect(r.x + 122, r.y + 58, r.width - 136, 30), d.name, sTitle);
            GUI.Label(new Rect(r.x + 122, r.y + 92, r.width - 136, 60), CatVN[d.cat] + "  ·  " + d.w + " kg" + (sel.q > 1 ? "  ·  x" + sel.q : ""), sSmall);
            GUI.Label(new Rect(r.x + 14, r.y + 164, r.width - 28, 220), Info(sel), sSmall);
            float by = r.y + 390;
            foreach (var a in Actions(p, sel, inv.IsEquipped(sel) ? 1 : 0))
            {
                if (by > r.yMax - 44) break;
                if (GUI.Button(new Rect(r.x + 14, by, r.width - 28, 36), a.Key, sBtn)) { a.Value(); break; }
                by += 42;
            }
        }

        string Info(ItemStack s)
        {
            var d = s.Def;
            var info = new System.Text.StringBuilder();
            if (d.hunger != 0) info.AppendLine("Độ no " + (d.hunger > 0 ? "+" : "") + d.hunger);
            if (d.thirst != 0) info.AppendLine("Độ nước " + (d.thirst > 0 ? "+" : "") + d.thirst);
            if (d.hp != 0) info.AppendLine("Máu " + (d.hp > 0 ? "+" : "") + d.hp);
            if (d.heal > 0) info.AppendLine("Hồi máu +" + d.heal);
            if (d.stam > 0) info.AppendLine("Thể lực +" + d.stam);
            if (d.spoil > 0) info.AppendLine("Độ tươi " + Mathf.RoundToInt(100 * (1 - s.age / d.spoil)) + "%  (hỏng sau ~" + Mathf.RoundToInt((d.spoil - s.age) / DayNight.HoursPerSecond / 60f) + " phút chơi)");
            if (d.cat == Cat.Melee) info.AppendLine("Sát thương " + d.dmg + "  ·  Tầm " + d.range + "m  ·  Độ bền " + s.dur + "/" + d.dur);
            if (d.cat == Cat.Ranged) info.AppendLine("Sát thương " + d.dmg + (d.pellets > 1 ? " x" + d.pellets : "") + "  ·  Băng " + s.mag + "/" + d.mag + "  ·  Đạn: " + DB.Get(d.ammo).name + (d.auto ? "  ·  Tự động" : ""));
            if (d.cat == Cat.Throw && d.dmg > 0) info.AppendLine("Sát thương " + d.dmg + (d.radius > 0 ? " (vùng " + d.radius + "m)" : ""));
            if (d.cat == Cat.Equip) info.AppendLine("Vị trí: " + SlotName(d.slot) + (d.armor > 0 ? "  ·  Bảo vệ " + d.armor + "%" : "") + (d.cap > 0 ? "  ·  +" + MDW.Inventory.BagSlots(d) + " ô" : "") + (d.speed != 0 ? "  ·  Tốc độ " + (d.speed > 0 ? "+" : "") + Mathf.RoundToInt(d.speed * 100) + "%" : ""));
            if (d.repair > 0) info.AppendLine("Sửa +" + d.repair + " độ bền" + (d.repairKind == 1 ? " (vũ khí có lưỡi)" : d.repairKind == 2 ? " (vũ khí có cán)" : ""));
            if (d.fuel > 0) info.AppendLine("Nhiên liệu: cháy ~" + Mathf.RoundToInt(d.fuel) + " giây");
            if (d.needOpener) info.AppendLine("Cần Can opener để mở.");
            if (d.raw) info.AppendLine("Thịt sống: nấu ở bếp / lò / lửa trại trước khi ăn (ăn sống bị Ngộ độc).");
            if (d.waterCap > 0) info.AppendLine("Đồ chứa nước: " + s.water + "/" + d.waterCap + " phần" + (s.water > 0 ? (s.salt ? " (MẶN)" : s.clean ? " (sạch)" : " (BẨN)") : "") + (d.metal ? "  ·  kim loại (đun trên bếp / lửa)" : "  ·  đun bằng lò vi sóng"));
            if (d.light) info.AppendLine("Pin " + Mathf.RoundToInt(s.charge) + "%");
            if (d.id == "gas_can") info.AppendLine("Xăng: " + s.charge.ToString("0.0") + " / 10 L");
            if (d.uses > 0) info.AppendLine("Còn " + s.uses + " lần dùng");
            if (d.desc != null) info.AppendLine(d.desc);
            return info.ToString();
        }

        // ---------------- actions (right-click menu & detail buttons) ----------------
        List<KeyValuePair<string, System.Action>> Actions(Player p, ItemStack s, int where)
        {
            var l = new List<KeyValuePair<string, System.Action>>();
            System.Action<string, System.Action> A = (t, a) => l.Add(new KeyValuePair<string, System.Action>(t, a));
            var d = s.Def; var inv = p.inv;
            if (where >= 2)
            {
                A("Lấy vào túi", () => Quick(p, ctxSrc));
                return l;
            }
            if ((d.cat == Cat.Food || d.cat == Cat.Drink) && !d.needOpener) A(d.cat == Cat.Food ? "Ăn" : "Uống", () => p.UseItem(s));
            if (d.needOpener) A("Mở hộp" + (inv.Has("can_opener") ? "" : " (cần Can opener)"), () => p.OpenCan(s));
            if (d.cookTo != null) A("Nấu chín (đặt lên bếp gần nhất)", () => p.Cook(s));
            if (d.boilTo != null) A("Đun sôi (đặt lên bếp gần nhất)", () => p.Cook(s));
            if (d.waterCap > 0)
            {
                if (s.water > 0) A("Uống 1 phần (" + (s.salt ? "MẶN" : s.clean ? "sạch" : "BẨN") + ")", () => p.UseItem(s));
                if (s.water > 0 && (!s.clean || s.salt)) A("Đun sôi (đặt lên bếp gần nhất)", () => p.Cook(s));
                if (s.water > 0) A("Đổ hết nước", () => { s.water = 0; s.clean = true; s.salt = false; });
            }
            if (d.id == "plastic_sheeting") A("Trải ra hứng nước mưa", () => { p.UseItem(s); CloseAll(); });
            if (d.cat == Cat.Med) A("Dùng", () => p.UseItem(s));
            if (d.id == "battery") A("Lắp vào Flashlight", () => p.UseItem(s));
            if (d.light) A("Bật / tắt đèn (F)", () => p.ToggleLight());
            if (where == 1) A("Tháo ra", () => { foreach (var k in MDW.Inventory.Slots) if (inv.eq[k] == s) { inv.Unequip(k); break; } });
            else if (inv.SlotOf(d) != null) A("Trang bị (" + SlotName(inv.SlotOf(d)) + ")", () => p.Equip(s, null));
            if (d.repair > 0)
            {
                var targets = new List<ItemStack>();
                foreach (var t in inv.items) if (t.Def.cat == Cat.Melee && t.dur < t.Def.dur) targets.Add(t);
                if (inv.Weapon != null && inv.Weapon.Def.cat == Cat.Melee && inv.Weapon.dur < inv.Weapon.Def.dur) targets.Add(inv.Weapon);
                foreach (var t in targets) { var tt = t; A("Sửa " + t.Def.name + " [" + t.dur + "/" + t.Def.dur + "]", () => p.StartAction(Act.Use, 2.5f, "Sửa vũ khí", () => p.Repair(tt, s))); }
            }
            if (loot != null) A("Cất vào " + loot.label, () => Quick(p, ctxSrc));
            if (cook != null && (cook.AcceptsFuel(d) || CanCookHere(s))) A("Đặt lên " + cook.Name, () => Quick(p, ctxSrc));
            if (s.q > 1) A("Thả 1 xuống đất", () => p.DropItem(s, 1));
            A(s.q > 1 ? "Thả hết xuống đất" : "Thả xuống đất", () => p.DropItem(s, s.q));
            return l;
        }

        bool CanCookHere(ItemStack s) { string w; return cook != null && cook.CanCook(s, out w); }

        SR ctxSrc;
        void ContextMenu(Player p)
        {
            if (ctx == null || ctx.item == null) { ctx = null; return; }
            ctxSrc = ctx;
            var acts = Actions(p, ctx.item, ctx.k);
            float w = 280, h = acts.Count * 34 + 36;
            var r = new Rect(Mathf.Min(ctxPos.x, W - w - 10), Mathf.Min(ctxPos.y, H - h - 10), w, h);
            Frame(r, tPanel, tLine);
            GUI.Label(new Rect(r.x + 10, r.y + 6, w - 20, 22), ctx.item.Def.name, sHead);
            for (int i = 0; i < acts.Count; i++)
                if (GUI.Button(new Rect(r.x + 6, r.y + 32 + i * 34, w - 12, 30), acts[i].Key, sBtn)) { var a = acts[i].Value; ctx = null; a(); return; }
            var e = Event.current;
            if (e.type == EventType.MouseDown && !r.Contains(e.mousePosition)) { ctx = null; }
        }

        void Tooltip(Player p)
        {
            if (hover == null || hover.item == null || ctx != null || (drag != null && dragMoved)) return;
            var s = hover.item;
            string body = s.Label + "\n" + CatVN[s.Def.cat] + " · " + (s.Def.w * s.q).ToString("0.0") + " kg\n" + Info(s);
            var c = new GUIContent(body.TrimEnd());
            float w = 320, h = sSmall.CalcHeight(c, w - 20) + 16;
            var mp = Event.current.mousePosition;
            var r = new Rect(Mathf.Min(mp.x + 18, W - w - 8), Mathf.Min(mp.y + 18, H - h - 8), w, h);
            Frame(r, tPanel, tLine);
            GUI.Label(new Rect(r.x + 10, r.y + 8, w - 20, h - 12), c, sSmall);
        }

        void DragLayer(Player p)
        {
            var e = Event.current;
            if (drag == null) return;
            if (e.type == EventType.MouseDrag && (e.mousePosition - dragStart).magnitude > 6) dragMoved = true;
            if (dragMoved && drag.item != null)
            {
                var ic = drag.item.Def.Icon;
                var r = new Rect(e.mousePosition.x - cs / 2, e.mousePosition.y - cs / 2, cs, cs);
                GUI.color = new Color(1, 1, 1, 0.85f);
                if (ic != null) GUI.DrawTexture(r, ic, ScaleMode.ScaleToFit); else { Frame(r, tCell, tOrange); GUI.Label(r, drag.item.Def.Short, sCellName); }
                GUI.color = Color.white;
            }
            if (e.type == EventType.MouseUp)
            {
                // released outside every panel: drop to the ground (only own items)
                bool inside = false; foreach (var pr in panelRects) if (pr.Contains(e.mousePosition)) inside = true;
                if (!inside && dragMoved && drag.item != null && (drag.k == 0 || drag.k == 1)) p.DropItem(drag.item, drag.item.q);
                drag = null;
            }
        }

        // ---------------- moving items ----------------
        bool Exists(Player p, SR s)
        {
            var it = s.item; if (it == null) return false;
            switch (s.k)
            {
                case 0: return p.inv.items.Contains(it);
                case 1: return p.inv.eq[s.eq] == it;
                case 2: return loot != null && loot.items.Contains(it);
                default: var arr = Arr(s.k); return arr != null && arr[s.idx] == it;
            }
        }

        ItemStack[] Arr(int k)
        {
            if (cook == null) return null;
            return k == 3 ? cook.fuel : k == 4 ? cook.input : k == 5 ? cook.output : k == 6 ? cook.tray : null;
        }

        void Remove(Player p, SR s)
        {
            switch (s.k)
            {
                case 0: p.inv.items.Remove(s.item); break;
                case 1: p.inv.eq[s.eq] = null; break;
                case 2: loot.items.Remove(s.item); break;
                default: Arr(s.k)[s.idx] = null; break;
            }
        }

        static bool SlotFits(Player p, string slot, ItemDef d)
        {
            if (p.inv.SlotOf(d) == slot) return true;
            if (slot == "weapon" && (d.IsWeapon || d.cat == Cat.Tool)) return true;
            if (slot == "offhand" && (d.light || d.cat == Cat.Tool || d.cat == Cat.Throw)) return true;
            return false;
        }

        /// <summary>Tries to put stack s into slot dst. Returns what is left over (null = all placed). 'src' is where it came from (for swaps).</summary>
        ItemStack Accept(Player p, SR dst, ItemStack s, SR src)
        {
            var inv = p.inv; var d = s.Def;
            switch (dst.k)
            {
                case 0:
                    {
                        if (dst.idx >= inv.SecSize(dst.sec)) return s;
                        var other = inv.At(dst.sec, dst.idx);
                        int max = d.MaxStack;
                        if (other == null)
                        {
                            ItemStack rest = null;
                            if (s.q > max) rest = s.Split(s.q - max);
                            s.sec = dst.sec; s.slot = dst.idx; inv.items.Add(s);
                            return rest;
                        }
                        if (other.id == s.id && max > 1 && other.q < max && d.waterCap <= 0)
                        {
                            int t = Mathf.Min(max - other.q, s.q); other.q += t; s.q -= t;
                            if (d.spoil > 0) other.age = Mathf.Max(other.age, s.age);
                            return s.q > 0 ? s : null;
                        }
                        // swap: the item in this cell goes back to where the dragged one came from
                        inv.items.Remove(other);
                        if (PutBack(p, src, other))
                        {
                            s.sec = dst.sec; s.slot = dst.idx; inv.items.Add(s);
                            return null;
                        }
                        inv.items.Add(other);
                        return s;
                    }
                case 1:
                    {
                        if (!SlotFits(p, dst.eq, d)) { p.Msg(d.name + " không mặc / cầm ở ô " + SlotName(dst.eq) + "."); return s; }
                        ItemStack rest = null;
                        if (s.q > 1 && d.cat != Cat.Throw && d.cat != Cat.Ammo) rest = s.Split(s.q - 1);
                        var cur = inv.eq[dst.eq];
                        inv.eq[dst.eq] = s;
                        if (cur != null && !PutBack(p, src, cur)) inv.Add(cur);
                        if (dst.eq == "back" || dst.eq == "hip") inv.Reflow();
                        p.Play(Act.Equip, 0.55f);
                        return rest;
                    }
                case 2:
                    {
                        foreach (var o in loot.items)
                            if (o.id == s.id && d.MaxStack > 1 && o.q < d.MaxStack && d.waterCap <= 0) { int t = Mathf.Min(d.MaxStack - o.q, s.q); o.q += t; s.q -= t; if (s.q <= 0) return null; }
                        if (loot.items.Count >= loot.Cap) { p.Msg(loot.label + " đã đầy."); return s; }
                        loot.items.Add(s);
                        return null;
                    }
                case 3:
                case 4:
                    {
                        var arr = Arr(dst.k);
                        string why = null;
                        if (dst.k == 3 && !cook.AcceptsFuel(d)) { p.Msg(cook.UsesFuel ? d.name + " không phải nhiên liệu (Củi / Than / Giấy / Vải)." : cook.Name + " không dùng củi."); return s; }
                        if (dst.k == 4 && !cook.CanCook(s, out why)) { p.Msg(why); return s; }
                        var cur = arr[dst.idx];
                        if (cur == null) { arr[dst.idx] = s; return null; }
                        if (cur.id == s.id && d.MaxStack > 1 && d.waterCap <= 0) { int t = Mathf.Min(d.MaxStack - cur.q, s.q); cur.q += t; s.q -= t; return s.q > 0 ? s : null; }
                        return s;
                    }
                default:
                    p.Msg("Ô này chỉ để lấy ra.");
                    return s;
            }
        }

        bool PutBack(Player p, SR src, ItemStack s)
        {
            var inv = p.inv;
            switch (src.k)
            {
                case 0:
                    if (inv.At(src.sec, src.idx) == null && src.idx < inv.SecSize(src.sec)) { s.sec = src.sec; s.slot = src.idx; inv.items.Add(s); return true; }
                    return false;
                case 1:
                    if (inv.eq[src.eq] == null && SlotFits(p, src.eq, s.Def)) { inv.eq[src.eq] = s; return true; }
                    return false;
                case 2:
                    if (loot != null && loot.items.Count < loot.Cap) { loot.items.Add(s); return true; }
                    return false;
                case 3: case 4:
                    {
                        var arr = Arr(src.k); string w;
                        if (arr != null && arr[src.idx] == null && (src.k == 3 ? cook.AcceptsFuel(s.Def) : cook.CanCook(s, out w))) { arr[src.idx] = s; return true; }
                        return false;
                    }
                default:
                    {
                        var arr = Arr(src.k);
                        if (arr != null && arr[src.idx] == null) { arr[src.idx] = s; return true; }
                        return false;
                    }
            }
        }

        void Transfer(Player p, SR src, SR dst)
        {
            if (!Exists(p, src)) return;
            var s = src.item;
            if (src.k == 0 && dst.k == 0) { p.inv.MoveTo(s, dst.sec, dst.idx); return; }
            if (dst.k == 2 && loot != null && src.k == 2) return;
            Remove(p, src);
            var left = Accept(p, dst, s, src);
            if (left != null && !PutBack(p, src, left))
            {
                if (!p.inv.Add(left)) { var rest = p.inv.spill[p.inv.spill.Count - 1]; p.inv.spill.RemoveAt(p.inv.spill.Count - 1); if (loot != null) loot.items.Add(rest); else GroundPile.Drop(p.Pos, rest); }
            }
            if (src.k == 1 && (src.eq == "back" || src.eq == "hip")) p.inv.Reflow();
            if (src.k >= 2 && dst.k <= 1) p.Play(Act.Loot, 0.5f);
        }

        /// <summary>Double-click: quick transfer between the bags and the open container / stove, or equip / unequip.</summary>
        void Quick(Player p, SR src)
        {
            if (src == null || !Exists(p, src)) return;
            var s = src.item; var d = s.Def; var inv = p.inv;
            if (src.k >= 2)
            {
                Remove(p, src);
                if (!inv.Add(s))
                {
                    var rest = inv.spill[inv.spill.Count - 1]; inv.spill.RemoveAt(inv.spill.Count - 1);
                    if (!PutBack(p, src, rest)) GroundPile.Drop(p.Pos, rest);
                    p.Msg("Túi đồ đã đầy.");
                }
                else p.Msg("Nhặt " + d.name + (s.q > 1 ? " x" + s.q : ""));
                p.Play(Act.Loot, 0.5f);
                return;
            }
            if (loot != null) { Transfer(p, src, new SR(2)); return; }
            if (cook != null)
            {
                int k = cook.AcceptsFuel(d) ? 3 : 4;
                var arr = k == 3 ? cook.fuel : cook.input;
                for (int i = 0; i < arr.Length; i++) if (arr[i] == null || (arr[i].id == s.id && d.MaxStack > 1)) { Transfer(p, src, new SR(k) { idx = i }); return; }
                p.Msg("Không còn ô trống trên bếp.");
                return;
            }
            if (src.k == 1) { inv.Unequip(src.eq); return; }
            if (inv.SlotOf(d) != null) p.Equip(s, null);
            else if (d.cat == Cat.Food || d.cat == Cat.Drink || d.cat == Cat.Med || d.waterCap > 0) p.UseItem(s);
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
                "WASD / phím mũi tên  di chuyển      Shift  chạy      C  ngồi / lom khom\n" +
                "Space  nhảy, vượt rào / leo lên bờ tường (khi đứng sát vật cản)\n" +
                "Chuột  nhìn      Chuột trái  đánh / bắn      Chuột phải  ngắm\n" +
                "V  xô ngã zombie      R  nạp đạn      Q  đổi vũ khí      F  đèn pin\n" +
                "E  tương tác / lục soát / mở bếp / lái xe      G  lấy nước, tình trạng xe\n" +
                "B  xây dựng (lửa trại, bếp nướng, rào chắn, thùng chứa)\n" +
                "Tab hoặc I  túi đồ (kéo thả, click đúp, chuột phải)      M  bản đồ      Esc  tạm dừng\n\n" +
                "Ban đêm zombie đông và nhanh hơn. Tiếng súng, tiếng chạy và xe thu hút chúng. Đánh zombie đang ngã gây x1.5 sát thương.\n\nLưu ý: tắt bộ gõ tiếng Việt (Unikey/EVKey) khi chơi, vì nó chặn phím W.", sLabel);
            if (GUI.Button(new Rect(x, 650, 260, 56), World.TestMap ? "  Bắt đầu (map thử nghiệm)" : "  Bắt đầu sinh tồn", sBtnSel)) Game.I.StartGame();
            if (GUI.Button(new Rect(x + 280, 650, 300, 56), World.TestMap ? "  Đổi sang map chính (1,5 km)" : "  Đổi sang map thử nghiệm (300 m)", sBtn))
            {
                PlayerPrefs.SetInt("MDW_TestMap", World.TestMap ? 0 : 1); PlayerPrefs.Save();
                Game.I.Restart(false);
            }
            GUI.Label(new Rect(x, 720, 900, 30), "Bản demo dựng hoàn toàn bằng code (không cần asset). Đồ họa low-poly, khí hậu ven biển California.", sSmall);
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
