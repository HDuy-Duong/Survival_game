using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Skinned characters from the asset packs (Floreswa males, Zombie City Streets SuitMan). The packs ship rigged
    /// models (Rigify "metarig" bones) but no animation clips, so the bones are driven every frame by the procedural
    /// joint skeleton of <see cref="Body"/>: the same animation set (walk, sprint, crouch, vault, aim, melee, zombie
    /// chase/attack/knock-back/burn...) plays on the real meshes.
    /// </summary>
    public partial class Body
    {
        // joint index for each driven bone; 16 = pelvis
        static readonly Dictionary<string, int> BoneMap = new Dictionary<string, int>
        {
            { "spine", 16 }, { "spine.001", (int)J.Spine }, { "spine.003", (int)J.Chest }, { "spine.004", (int)J.Neck }, { "spine.006", (int)J.Head },
            { "upper_arm.L", (int)J.UArmL }, { "forearm.L", (int)J.LArmL }, { "hand.L", (int)J.HandL },
            { "upper_arm.R", (int)J.UArmR }, { "forearm.R", (int)J.LArmR }, { "hand.R", (int)J.HandR },
            { "thigh.L", (int)J.ThighL }, { "shin.L", (int)J.ShinL }, { "foot.L", (int)J.FootL },
            { "thigh.R", (int)J.ThighR }, { "shin.R", (int)J.ShinR }, { "foot.R", (int)J.FootR },
        };
        // bones straightened to hang down at rest, like the procedural limbs (the models are in T / A pose)
        static readonly Dictionary<string, string> Straighten = new Dictionary<string, string>
        {
            { "upper_arm.L", "forearm.L" }, { "forearm.L", "hand.L" },
            { "upper_arm.R", "forearm.R" }, { "forearm.R", "hand.R" },
            { "thigh.L", "shin.L" }, { "shin.L", "foot.L" }, { "thigh.R", "shin.R" }, { "shin.R", "foot.R" },
        };

        public bool Skinned { get { return skin != null; } }
        public SkinnedMeshRenderer skinMesh;
        Transform skin;                  // identity child of the Body root: frame of the rest pose
        Transform[] bones; Quaternion[] rest; int[] src, par; float[] curl;
        Quaternion[] acc;
        Vector3[] restPos;
        Transform hips; Vector3 hipRest, pelvisRest; float hipRatio = 1f;
        bool dirty = true;
        public float headSize = 0.25f;   // model head height (body units), for hats / accessories
        public float gripR, gripL;       // 0 open hand .. 1 fist
        public Transform weaponGrip;     // ranged weapon holder (+Z muzzle, +Y top); null when not a long gun
        public int ikMode; float ikW;    // 1 rifle low-ready (both hands), 2 left hand on the forend only
        Transform ikUaR, ikFaR, ikHdR, ikUaL, ikFaL, ikHdL; Quaternion ikRestL; bool ikInit;
        string[] subName;

        void Skin(GameObject prefab, Outfit o)
        {
            skin = new GameObject("skin").transform;
            skin.SetParent(transform, false);
            var inst = Instantiate(prefab, skin, false);
            inst.name = "model";
            foreach (var an in inst.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            skinMesh = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var all = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (!all.ContainsKey(t.name)) all[t.name] = t;
            Transform hipsT; all.TryGetValue("spine", out hipsT);
            if (skinMesh == null || hipsT == null) { Destroy(skin.gameObject); skin = null; return; }

            // face +Z: toes in front of the heels
            Transform toe, foot;
            if (all.TryGetValue("toe.L", out toe) && all.TryGetValue("foot.L", out foot) && skin.InverseTransformPoint(toe.position).z < skin.InverseTransformPoint(foot.position).z - 0.001f)
                inst.transform.localRotation = Quaternion.Euler(0, 180, 0);

            // fit height (~1.8 m at scale 1) and stand on the ground
            Transform headT, headEnd;
            all.TryGetValue("spine.006", out headT); all.TryGetValue("spine.006_end", out headEnd);
            float top = headEnd != null ? skin.InverseTransformPoint(headEnd.position).y : skinMesh.bounds.max.y;
            float minY = float.MaxValue;
            foreach (var n in new[] { "toe.L", "toe.R", "heel.02.L", "heel.02.R", "foot.L", "foot.R" })
            { Transform f; if (all.TryGetValue(n, out f)) minY = Mathf.Min(minY, skin.InverseTransformPoint(f.position).y); }
            if (minY == float.MaxValue) minY = 0;
            float h = Mathf.Max(0.1f, top - Mathf.Min(0, minY));
            float k = 1.8f / h;
            inst.transform.localScale = Vector3.one * k;
            inst.transform.localPosition = new Vector3(0, -Mathf.Min(0, minY) * k, 0);
            if (headT != null && headEnd != null) headSize = (headEnd.position - headT.position).magnitude / transform.lossyScale.y;

            // bones in hierarchy order with their rest rotation in the skin frame
            var list = new List<Transform>();
            foreach (var t in hipsT.GetComponentsInChildren<Transform>(true)) list.Add(t);
            int n2 = list.Count;
            bones = list.ToArray(); restPos = new Vector3[n2]; rest = new Quaternion[n2]; src = new int[n2]; par = new int[n2]; curl = new float[n2]; acc = new Quaternion[n2]; origRest = new Quaternion[n2];
            var idx = new Dictionary<Transform, int>();
            Quaternion inv = Quaternion.Inverse(skin.rotation);
            var corr = new Dictionary<string, Quaternion>();
            for (int i = 0; i < n2; i++)
            {
                var b = bones[i]; idx[b] = i;
                par[i] = b.parent != null && idx.ContainsKey(b.parent) ? idx[b.parent] : -1;
                int j; src[i] = BoneMap.TryGetValue(b.name, out j) ? j : -1;
                rest[i] = inv * b.rotation; origRest[i] = rest[i]; restPos[i] = skin.InverseTransformPoint(b.position);
                string nm = b.name;
                if (Straighten.ContainsKey(nm))
                {
                    Transform child;
                    if (all.TryGetValue(Straighten[nm], out child))
                    {
                        Vector3 d = skin.InverseTransformDirection(child.position - b.position);
                        if (d.sqrMagnitude > 1e-8f) { var c = Quaternion.FromToRotation(d.normalized, Vector3.down); corr[nm] = c; rest[i] = c * rest[i]; }
                    }
                }
                else if (nm.StartsWith("hand.") && corr.ContainsKey("forearm" + nm.Substring(4)))
                    rest[i] = corr["forearm" + nm.Substring(4)] * rest[i]; // hand keeps its rest angle to the forearm (no 90° wrist bend)
                else if (nm.StartsWith("foot.") || nm.StartsWith("toe.") || nm.StartsWith("heel."))
                {
                    string side = nm.Contains(".L") ? ".L" : ".R";
                    if (corr.ContainsKey("shin" + side)) rest[i] = corr["shin" + side] * rest[i]; // feet keep their angle to the shin
                }
                else if (par[i] >= 0 && IsHandPart(nm))
                {
                    string side = nm.Contains(".L") ? ".L" : ".R";
                    if (corr.ContainsKey("forearm" + side)) rest[i] = corr["forearm" + side] * rest[i]; // fingers / palm follow the hand
                }
            }
            hips = hipsT;
            hipRest = skin.InverseTransformPoint(hips.position);
            pelvisRest = transform.InverseTransformPoint(pelvis.position);
            hipRatio = Mathf.Clamp(hipRest.y / Mathf.Max(0.3f, pelvisRest.y), 0.5f, 1.6f);

            // attachment points aligned like the procedural joints (weapons, backpack, hats)
            hand = Pivot(Proxy(all, "hand.R"), new Vector3(0, -0.075f, 0.02f), "grip");
            handL = Proxy(all, "hand.L");
            chest = Proxy(all, "spine.003");
            head = Proxy(all, "spine.006");

            Dress(o, all);
            handRP = all.ContainsKey("hand.R") ? hand.parent : null; handLP = handL != transform ? handL : null;
            Analyze(all);
            BuildHands(o);
            SetLook(Look.FromOutfit(o));
            skinMesh.updateWhenOffscreen = false;
            var bnd = skinMesh.localBounds; bnd.Expand(bnd.size.magnitude * 0.6f); skinMesh.localBounds = bnd;
            try { ClipSetup(); } catch (System.Exception e) { tmap = null; Debug.LogWarning("[MDW] clip setup: " + e.Message); }
            dirty = true;
            Drive();
        }

        static bool IsHandPart(string n) { return n.StartsWith("f_") || n.StartsWith("thumb") || n.StartsWith("palm") || n.StartsWith("hand."); }

        Transform Proxy(Dictionary<string, Transform> all, string bone)
        {
            Transform b; if (!all.TryGetValue(bone, out b)) return transform;
            var p = new GameObject("@" + bone).transform;
            p.SetParent(b, false);
            int i = System.Array.IndexOf(bones, b);
            p.localRotation = i >= 0 ? Quaternion.Inverse(rest[i]) : Quaternion.identity; // bone = skin * A * rest  =>  proxy = skin * A
            float ls = b.lossyScale.x; if (Mathf.Abs(ls) < 1e-5f) ls = 1;
            p.localScale = Vector3.one * (transform.lossyScale.x / Mathf.Abs(ls));
            return p;
        }

        /// <summary>Recolour the model's materials (named skin, tshirt, pants, shoes, hair, beard...) to the outfit.</summary>
        void Dress(Outfit o, Dictionary<string, Transform> all)
        {
            var src2 = skinMesh.sharedMaterials;
            var mats = new Material[src2.Length];
            for (int i = 0; i < src2.Length; i++)
            {
                string n = src2[i] != null ? src2[i].name.ToLowerInvariant() : "";
                Color c = src2[i] != null && src2[i].HasProperty("_Color") ? src2[i].color : Color.gray;
                switch (n.Replace(" (instance)", ""))
                {
                    case "skin": c = o.skin; break;
                    case "tshirt": c = o.shirt; break;
                    case "pants": c = o.pants; break;
                    case "shoes": c = o.shoeL; break;
                    case "hair": c = o.hair; break;
                    case "beard": case "mustache": case "goatee": c = o.beard ? o.hair * 0.92f : o.skin; break; // these faces ARE the lower face: shaved = skin colour, never hidden
                    case "eyes": mats[i] = o.zombie ? Mat.Emissive(o.eyes, o.eyes * 1.2f) : Mat.Get(o.eyes, 0.5f); continue;
                    case "eyes_white": c = o.eyeWhite; break;
                    case "mouth": c = o.mouth; break;
                    case "basematerial":
                        {
                            var tex = Resources.Load<Texture2D>("Characters/ZombiePalette");
                            if (tex != null) tex.filterMode = FilterMode.Point;
                            float v = Random.Range(0.86f, 1.04f);
                            mats[i] = Mat.Get(new Color(v, v * Random.Range(0.97f, 1.03f), v * Random.Range(0.95f, 1.02f)), 0.1f, tex);
                            continue;
                        }
                }
                mats[i] = Mat.Get(c, n.Contains("eye") ? 0.5f : 0.1f);
            }
            skinMesh.sharedMaterials = mats;

            subName = new string[src2.Length];
            for (int i = 0; i < src2.Length; i++) subName[i] = src2[i] != null ? src2[i].name.ToLowerInvariant().Replace(" (instance)", "") : "";
        }

        GameObject AccPart(Transform parent, Vector3 pos, Vector3 size, Color c, float taper, float smooth)
        {
            var go = new GameObject("acc"); go.transform.SetParent(parent, false); lookObjs.Add(go);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Prism(taper, 8, 1);
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat.Get(c, smooth);
            return go;
        }

        GameObject AccCube(Transform parent, Vector3 pos, Vector3 size, Color c, Vector3? euler = null)
        {
            var go = new GameObject("acc"); go.transform.SetParent(parent, false); lookObjs.Add(go);
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CubeMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat.Get(c, 0.1f);
            return go;
        }

        void LateUpdate()
        {
            if (skin == null || !dirty) return;
            if (skinMesh != null && !skinMesh.isVisible && Time.frameCount > 3 && (transform.position - (Camera.main != null ? Camera.main.transform.position : transform.position)).sqrMagnitude > 400f) return;
            Drive();
        }

        /// <summary>Copy the procedural joint rotations onto the model's bones (rest pose rotated by each joint's rotation in body space).</summary>
        void Drive()
        {
            dirty = false;
            Quaternion inv = Quaternion.Inverse(transform.rotation), sr = skin.rotation;
            bool useClip = clipOn && tmap != null && accP != null;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i]; if (b == null) continue;
                int s = src[i];
                Quaternion procA;
                if (s >= 0) { var jt2 = s == 16 ? pelvis : jt[s]; procA = jt2 != null ? inv * jt2.rotation : Quaternion.identity; }
                else procA = par[i] >= 0 ? (useClip ? accP[par[i]] : acc[par[i]]) : Quaternion.identity;
                Quaternion a = procA;
                if (useClip)
                {
                    accP[i] = procA;
                    int m = tmap[i];
                    if (m >= 0) { float w = gw[ClipData.Group[m]]; if (w > 0) a = Quaternion.Slerp(procA, clipA[m], w); }
                    else if (s < 0 && par[i] >= 0) a = acc[par[i]];
                }
                acc[i] = a;
                b.rotation = sr * a * rest[i];
            }
            if (hips != null)
            {
                Vector3 d = transform.InverseTransformPoint(pelvis.position) - pelvisRest;
                Vector3 hp = hipRest + d * hipRatio;
                if (useClip && gw[0] > 0) hp = Vector3.Lerp(hp, clipHip, gw[0]);
                hips.position = skin.TransformPoint(hp);
            }
            WeaponIK();
        }

        void WeaponIK()
        {
            float dt = Time.deltaTime;
            bool on = ikMode > 0 && weaponGrip != null;
            ikW = Mathf.MoveTowards(ikW, on ? 1f : 0f, dt * 5f);
            if (ikW <= 0.001f || weaponGrip == null) return;
            if (!ikInit)
            {
                ikInit = true;
                for (int i = 0; i < bones.Length; i++)
                {
                    var b = bones[i]; if (b == null) continue;
                    switch (b.name)
                    {
                        case "upper_arm.R": ikUaR = b; break; case "forearm.R": ikFaR = b; break; case "hand.R": ikHdR = b; break;
                        case "upper_arm.L": ikUaL = b; break; case "forearm.L": ikFaL = b; break; case "hand.L": ikHdL = b; ikRestL = rest[i]; break;
                    }
                }
            }
            if (ikUaR == null || ikFaR == null || ikHdR == null || ikUaL == null || ikFaL == null || ikHdL == null) return;
            var g = weaponGrip;
            float w = Mathf.SmoothStep(0, 1, ikW);
            if (ikMode == 1)
            {
                // right hand: hold the gun low across the body, muzzle forward-down to the left
                Vector3 P = ikUaR.position + transform.TransformVector(new Vector3(-0.06f, -0.27f, 0.2f));
                Vector3 muz = transform.TransformDirection(new Vector3(-0.32f, -0.22f, 1f).normalized);
                Quaternion qg = Quaternion.LookRotation(muz, Vector3.ProjectOnPlane(transform.up, muz));
                Quaternion lr = Quaternion.Inverse(ikHdR.rotation) * g.rotation;
                Vector3 off = Quaternion.Inverse(ikHdR.rotation) * (g.position - ikHdR.position);
                Quaternion hdF = qg * Quaternion.Inverse(lr);
                Vector3 wrist = P - hdF * off;
                Quaternion h0 = ikHdR.rotation;
                TwoBone(ikUaR, ikFaR, ikHdR, Vector3.Lerp(ikHdR.position, wrist, w), transform.right - transform.up * 0.6f);
                ikHdR.rotation = Quaternion.Slerp(h0, hdF, w);
            }
            // left hand under the forend, palm up, fingers wrapping to the right side
            Vector3 fw = g.position + g.forward * 0.28f * g.lossyScale.z;
            Vector3 fing = Vector3.ProjectOnPlane(g.right * 0.8f + g.forward * 0.45f, g.up).normalized;
            Quaternion hdL = Quaternion.LookRotation(Vector3.Cross(g.up, -fing), -fing) * ikRestL;
            Vector3 tgtL = fw - g.up * 0.05f - fing * 0.07f;
            Quaternion l0 = ikHdL.rotation;
            TwoBone(ikUaL, ikFaL, ikHdL, Vector3.Lerp(ikHdL.position, tgtL, w), -transform.right - transform.up * 0.6f);
            ikHdL.rotation = Quaternion.Slerp(l0, hdL, w);
        }

        /// <summary>Analytic two-bone IK: rotates upper arm and forearm so the wrist reaches t, keeping the current bend plane (pole as fallback).</summary>
        static void TwoBone(Transform ua, Transform fa, Transform hd, Vector3 t, Vector3 pole)
        {
            Vector3 a = ua.position, b = fa.position, c = hd.position;
            float lab = (b - a).magnitude, lcb = (c - b).magnitude;
            if (lab < 1e-4f || lcb < 1e-4f) return;
            float lat = Mathf.Clamp((t - a).magnitude, 0.01f, lab + lcb - 0.001f);
            float acab0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((c - a).normalized, (b - a).normalized), -1, 1));
            float babc0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((a - b).normalized, (c - b).normalized), -1, 1));
            float acat0 = Mathf.Acos(Mathf.Clamp(Vector3.Dot((c - a).normalized, (t - a).normalized), -1, 1));
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2 * lab * lat), -1, 1));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2 * lab * lcb), -1, 1));
            Vector3 ax0 = Vector3.Cross(c - a, b - a);
            if (ax0.sqrMagnitude < 1e-8f) ax0 = Vector3.Cross(c - a, pole);
            ax0.Normalize();
            Vector3 ax1 = Vector3.Cross(c - a, t - a);
            fa.rotation = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, ax0) * fa.rotation;
            ua.rotation = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, ax0) * ua.rotation;
            if (ax1.sqrMagnitude > 1e-8f) ua.rotation = Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, ax1.normalized) * ua.rotation;
        }
    }

    /// <summary>Showcase dummy on the test map: loops through every animation of its kind with a label.</summary>
    public class Mannequin : MonoBehaviour
    {
        Body rig; TextMesh label; string title; bool human;
        int idx; float t, phase; int weapon;
        static readonly Act[] HumanActs = { Act.Idle, Act.Walk, Act.Sprint, Act.Crouch, Act.CrouchWalk, Act.Jump, Act.Vault, Act.Climb, Act.Limp, Act.Equip, Act.Aim, Act.Fire, Act.Reload, Act.Melee, Act.Throw, Act.Use, Act.Eat, Act.Drink, Act.Loot, Act.Build, Act.Drive, Act.Dead };
        static readonly Act[] ZombieActs = { Act.ZIdle, Act.ZWalk, Act.ZRun, Act.ZChase, Act.ZAttack, Act.ZHit, Act.ZKnock, Act.ZBurn, Act.Dead };

        public static string Name(Act a, int weapon)
        {
            switch (a)
            {
                case Act.Idle: return "Đứng yên"; case Act.Walk: return "Đi bộ"; case Act.Sprint: return "Chạy"; case Act.Crouch: return "Ngồi xổm";
                case Act.CrouchWalk: return "Đi lom khom"; case Act.Jump: return "Nhảy"; case Act.Vault: return "Vượt rào"; case Act.Climb: return "Leo";
                case Act.Limp: return "Đi khập khiễng"; case Act.Equip: return "Rút vũ khí"; case Act.Reload: return "Nạp đạn"; case Act.Melee: return "Đánh cận chiến";
                case Act.Aim: return weapon == 3 ? "Ngắm súng trường" : "Ngắm súng ngắn"; case Act.Fire: return weapon == 3 ? "Bắn súng trường" : "Bắn súng ngắn";
                case Act.Throw: return "Ném"; case Act.Use: return "Sử dụng / sửa"; case Act.Eat: return "Ăn"; case Act.Drink: return "Uống"; case Act.Loot: return "Lục soát";
                case Act.Build: return "Xây dựng"; case Act.Drive: return "Lái xe (ngồi)"; case Act.Dead: return "Chết";
                case Act.ZIdle: return "Đứng lờ đờ"; case Act.ZWalk: return "Lê bước"; case Act.ZRun: return "Chạy"; case Act.ZChase: return "Đuổi theo";
                case Act.ZAttack: return "Tấn công"; case Act.ZHit: return "Trúng đòn"; case Act.ZKnock: return "Bị xô ngã"; case Act.ZBurn: return "Bốc cháy";
            }
            return a.ToString();
        }

        public void Init(Outfit o, string name, bool isHuman, Look look = null)
        {
            human = isHuman; title = name;
            rig = Body.Create(transform, o);
            if (look != null) rig.SetLook(look);
            label = Props.Label(transform, name, new Vector3(0, 2.25f, 0), 0.035f, Color.white);
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            idx = 0; t = 0; phase = Random.value * 3;
        }

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime;
            if (Player.I != null && (Player.I.Pos - transform.position).sqrMagnitude > 70f * 70f) return;
            var acts = human ? HumanActs : ZombieActs;
            var a = acts[idx % acts.Length];
            float dur = a == Act.Jump || a == Act.Vault || a == Act.ZHit ? 1.6f : a == Act.Dead || a == Act.ZKnock ? 3f : 3.2f;
            t += dt;
            if (t > dur) { t = 0; idx++; if (human && idx % acts.Length == 0) weapon = weapon == 2 ? 3 : 2; }
            float k = Mathf.Repeat(t / (a == Act.Melee || a == Act.Throw || a == Act.ZAttack || a == Act.Fire || a == Act.Reload || a == Act.Equip ? 1.0f : dur), 1f);
            bool moving = a == Act.Walk || a == Act.Sprint || a == Act.CrouchWalk || a == Act.Limp || a == Act.ZWalk || a == Act.ZRun || a == Act.ZChase || a == Act.ZBurn || a == Act.Climb;
            float speed = a == Act.Sprint || a == Act.ZRun ? 14f : a == Act.ZWalk ? 5f : 8f;
            phase += dt * (moving ? speed : 0);
            int w = a == Act.Aim || a == Act.Fire || a == Act.Reload ? weapon : a == Act.Melee ? 1 : a == Act.Throw ? 4 : 0;
            rig.Animate(a, moving ? 1f : 0f, phase, k, w, dt);
            string txt = title + "\n" + Name(a, weapon);
            if (label != null && label.text != txt) label.text = txt;
        }
    }
}
