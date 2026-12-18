using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Mixamo animation clips (Assets/Resources/Anims) retargeted at runtime onto the skinned models. Each clip is baked
    /// once on its own FBX (sampled at 30 fps into body-space rotation deltas from the source T-pose), then mapped onto
    /// the Rigify bones and blended per body group (legs / spine / left arm / right arm) with the procedural animation,
    /// which keeps doing what the clips don't cover: weapons, melee, throwing, vaulting, climbing, knock-backs...
    /// Any clip that fails to load or bake is skipped and the procedural animation plays instead.
    /// </summary>
    public class ClipData
    {
        public const int N = 22;
        public static readonly string[] Src =
        {
            "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head",
            "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase", "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase",
        };
        // bone whose rest direction (towards child) aligns source and target; -1 identity (upright bones), -2 inherit previous
        public static readonly int[] Child = { -1, -1, -1, -1, -1, -1, 7, 8, 9, -2, 11, 12, 13, -2, 15, 16, 17, -2, 19, 20, 21, -2 };
        public static readonly int[] Group = { 0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 0, 0, 0, 0, 0, 0, 0, 0 };

        public string name; public bool ok;
        public int S; public float len, speed; // speed: horizontal hips speed in "stand heights" per second
        public Quaternion[] D;  // S * N, source bone rotation relative to its rest (root space)
        public Vector3[] hip;   // S, hips position / stand height, linear XZ drift removed
        public Vector3[] dir = new Vector3[N]; // rest direction of each bone (root space)

        static readonly Dictionary<string, ClipData> cache = new Dictionary<string, ClipData>();
        public static bool Enabled = true;

        public static ClipData Get(string path)
        {
            if (!Enabled || string.IsNullOrEmpty(path)) return null;
            ClipData c;
            if (cache.TryGetValue(path, out c)) return c != null && c.ok ? c : null;
            c = null;
            try { c = Bake(path); }
            catch (System.Exception e) { Debug.LogWarning("[MDW] clip " + path + " not usable: " + e.Message); c = null; }
            cache[path] = c;
            return c != null && c.ok ? c : null;
        }

        static Transform Find(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string s = t.name;
                if (s == n || s.EndsWith(":" + n)) return t;
            }
            return null;
        }

        static ClipData Bake(string path)
        {
            var prefab = Resources.Load<GameObject>("Anims/" + path);
            AnimationClip clip = null;
            foreach (var cl in Resources.LoadAll<AnimationClip>("Anims/" + path))
                if (cl != null && !cl.name.StartsWith("__preview__") && (clip == null || cl.length > clip.length)) clip = cl;
            if (prefab == null || clip == null || clip.length < 0.05f) { Debug.LogWarning("[MDW] clip " + path + " missing"); return null; }

            var inst = Object.Instantiate(prefab, new Vector3(0, -500, 0), Quaternion.identity);
            inst.name = "~bake";
            try
            {
                foreach (var an in inst.GetComponentsInChildren<Animator>(true)) an.enabled = false;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                var root = inst.transform;
                var b = new Transform[N];
                for (int m = 0; m < N; m++) { b[m] = Find(root, Src[m]); if (b[m] == null) { Debug.LogWarning("[MDW] clip " + path + ": no bone " + Src[m]); return null; } }

                // rest pose (T-pose): bind poses of the skinned mesh if there is one, else the file's default pose
                var restR = new Quaternion[N]; var restP = new Vector3[N];
                Quaternion ir = Quaternion.Inverse(root.rotation);
                for (int m = 0; m < N; m++) { restR[m] = ir * b[m].rotation; restP[m] = root.InverseTransformPoint(b[m].position); }
                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null && smr.sharedMesh != null && smr.bones != null)
                {
                    var bp = smr.sharedMesh.bindposes;
                    for (int m = 0; m < N; m++)
                    {
                        int k = System.Array.IndexOf(smr.bones, b[m]);
                        if (k < 0 || k >= bp.Length) continue;
                        Matrix4x4 w = root.worldToLocalMatrix * smr.transform.localToWorldMatrix * bp[k].inverse;
                        Vector3 fz = w.GetColumn(2), fy = w.GetColumn(1);
                        if (fz.sqrMagnitude < 1e-10f || fy.sqrMagnitude < 1e-10f) continue;
                        restR[m] = Quaternion.LookRotation(fz, fy); restP[m] = w.GetColumn(3);
                    }
                }
                var c = new ClipData { name = path };
                for (int m = 0; m < N; m++)
                {
                    int ch = Child[m];
                    c.dir[m] = ch >= 0 ? (restP[ch] - restP[m]).normalized : ch == -2 ? c.dir[m - 1] : Vector3.up;
                }
                float stand = Mathf.Max(0.2f, ((restP[0].y - restP[17].y) + (restP[0].y - restP[21].y)) * 0.5f);

                c.len = clip.length;
                c.S = Mathf.Max(2, Mathf.RoundToInt(clip.length * 30f) + 1);
                c.D = new Quaternion[c.S * N]; c.hip = new Vector3[c.S];
                var invRest = new Quaternion[N];
                for (int m = 0; m < N; m++) invRest[m] = Quaternion.Inverse(restR[m]);
                float moved = 0;
                for (int s = 0; s < c.S; s++)
                {
                    clip.SampleAnimation(inst, clip.length * s / (c.S - 1));
                    ir = Quaternion.Inverse(root.rotation);
                    for (int m = 0; m < N; m++)
                    {
                        var q = ir * b[m].rotation * invRest[m];
                        c.D[s * N + m] = q;
                        if (s > 0) moved += Quaternion.Angle(q, c.D[m]);
                    }
                    c.hip[s] = root.InverseTransformPoint(b[0].position) / stand;
                }
                if (moved < 1f) { Debug.LogWarning("[MDW] clip " + path + " did not animate"); return null; }
                // remove linear horizontal drift (in-place loops); keep it as the natural speed
                Vector3 drift = c.hip[c.S - 1] - c.hip[0]; drift.y = 0;
                c.speed = drift.magnitude / c.len;
                for (int s = 0; s < c.S; s++) c.hip[s] -= drift * s / (c.S - 1);
                if (path.StartsWith("Player/")) Level(c, b, root, clip, stand);
                c.ok = true;
                return c;
            }
            finally { Object.Destroy(inst); }
        }

        /// <summary>
        /// Player clips: remove the average sideways lean of the spine, the average pelvis roll and the average sideways
        /// hips offset over the clip (Mixamo's Sprint Forward leans ~2.5° and drops one hip ~3.7° for its whole length).
        /// </summary>
        static void Level(ClipData c, Transform[] b, Transform root, AnimationClip clip, float stand)
        {
            float spine = 0, pelv = 0, hx = 0; int n = c.S;
            for (int s = 0; s < n; s++)
            {
                clip.SampleAnimation(root.gameObject, clip.length * s / (n - 1));
                Vector3 v = root.InverseTransformPoint(b[4].position) - root.InverseTransformPoint(b[0].position);
                Vector3 u = root.InverseTransformPoint(b[14].position) - root.InverseTransformPoint(b[18].position);
                spine += Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
                pelv += Mathf.Atan2(u.y, Mathf.Abs(u.x)) * Mathf.Rad2Deg * (u.x < 0 ? 1 : -1);
                hx += c.hip[s].x;
            }
            spine /= n; pelv /= n; hx /= n;
            spine = Mathf.Clamp(spine, -8, 8); pelv = Mathf.Clamp(pelv, -8, 8);
            var cs = Quaternion.AngleAxis(spine, Vector3.forward);
            var cp = Quaternion.AngleAxis(pelv, Vector3.forward);
            for (int s = 0; s < n; s++)
            {
                c.D[s * N] = cp * c.D[s * N];
                for (int m = 1; m <= 13; m++) c.D[s * N + m] = cs * c.D[s * N + m];
                c.hip[s].x -= hx;
            }
        }
    }

    public partial class Body
    {
        // Rigify bones in the order of ClipData.Src
        static readonly string[] ClipTgt =
        {
            "spine", "spine.001", "spine.002", "spine.003", "spine.004", "spine.006",
            "shoulder.L", "upper_arm.L", "forearm.L", "hand.L", "shoulder.R", "upper_arm.R", "forearm.R", "hand.R",
            "thigh.L", "shin.L", "foot.L", "toe.L", "thigh.R", "shin.R", "foot.R", "toe.R",
        };

        Quaternion[] origRest, accP, clipA;
        int[] tmap;                      // bone -> clip slot (-1 none)
        int[] slotBone;                  // clip slot -> bone index (-1 missing)
        Vector3[] tgtDir;                // straightened rest direction per slot (skin space)
        float tgtStand = 1f;
        readonly Dictionary<ClipData, Quaternion[]> aligns = new Dictionary<ClipData, Quaternion[]>();
        ClipData clipCur, clipPrev; float clipT, clipPrevT, clipFade = 1f;
        readonly float[] gw = new float[4], gwT = new float[4];
        Vector3 clipHip, lastPosC; bool clipOn, clipPosInit; float speedC; Vector3 velC;

        /// <summary>Called at the end of Skin(): maps the model's bones to the Mixamo slots.</summary>
        void ClipSetup()
        {
            int n = bones.Length;
            accP = new Quaternion[n]; tmap = new int[n]; clipA = new Quaternion[ClipData.N];
            slotBone = new int[ClipData.N]; tgtDir = new Vector3[ClipData.N];
            for (int i = 0; i < n; i++) tmap[i] = -1;
            for (int m = 0; m < ClipData.N; m++)
            {
                slotBone[m] = -1;
                for (int i = 0; i < n; i++) if (bones[i] != null && bones[i].name == ClipTgt[m]) { slotBone[m] = i; tmap[i] = m; break; }
            }
            for (int m = 0; m < ClipData.N; m++)
            {
                int ch = ClipData.Child[m], i = slotBone[m];
                if (ch == -2) { tgtDir[m] = tgtDir[m - 1]; continue; }
                if (ch < 0 || i < 0 || slotBone[ch] < 0) { tgtDir[m] = Vector3.up; continue; }
                Vector3 d = restPos[slotBone[ch]] - restPos[i];
                tgtDir[m] = (rest[i] * Quaternion.Inverse(origRest[i]) * d).normalized;
            }
            int hipI = slotBone[0], toeL = slotBone[17], toeR = slotBone[21];
            if (hipI >= 0 && toeL >= 0 && toeR >= 0) tgtStand = Mathf.Max(0.2f, hipRest.y - (restPos[toeL].y + restPos[toeR].y) * 0.5f);
            else tgtStand = Mathf.Max(0.2f, hipRest.y * 0.93f);
            // every mapped slot must exist, otherwise this model plays the procedural animation only
            for (int m = 0; m < ClipData.N; m++) if (slotBone[m] < 0) { tmap = null; return; }
        }

        Quaternion[] Align(ClipData c)
        {
            Quaternion[] al;
            if (aligns.TryGetValue(c, out al)) return al;
            al = new Quaternion[ClipData.N];
            for (int m = 0; m < ClipData.N; m++)
            {
                int ch = ClipData.Child[m];
                // feet: both rests stand flat on the ground, so keep the frames as they are (aligning the ankle->ball direction
                // tipped the model's flatter foot down onto its toes, heel in the air)
                bool foot = m == 16 || m == 20;
                al[m] = ch == -1 || foot ? Quaternion.identity : ch == -2 ? al[m - 1] : Quaternion.FromToRotation(tgtDir[m], c.dir[m]);
            }
            aligns[c] = al;
            return al;
        }

        static string ClipFor(Act a, bool zombie, float spd, Vector3 lv, int weapon, int hash, out float[] w, out int mode)
        {
            // w: clip weight of legs, spine, left arm, right arm; mode 0 loop, 1 one-shot hold, 2 driven by k
            mode = 0;
            float armL = weapon == 2 || weapon == 3 ? 0 : 1, armR = weapon > 0 ? 0 : 1;
            w = new float[] { 1, 1, armL, armR };
            switch (a)
            {
                case Act.Idle: return "Player/Breathing Idle";
                case Act.Walk: return spd > 2.9f ? "Player/Sprint Forward" : "Player/Walking";
                case Act.Sprint: return "Player/Sprint Forward";
                case Act.Crouch: return "Player/Crouching";
                case Act.CrouchWalk: return "Player/Crouched Walking";
                case Act.Aim: case Act.Fire: case Act.Reload:
                    w = new float[] { 1, 0, 0, 0 };
                    {
                        float h = new Vector2(lv.x, lv.z).magnitude;
                        if (h < 0.3f) return weapon == 3 && a == Act.Aim ? "Player/Rifle Aiming Idle" : "Player/pistol idle";
                        if (weapon == 3 && a == Act.Aim && h < 0.3f) return "Player/Rifle Aiming Idle";
                        bool run = h > 2.6f;
                        if (Mathf.Abs(lv.x) > Mathf.Abs(lv.z)) return lv.x > 0 ? "Player/pistol strafe (2)" : "Player/pistol strafe";
                        if (lv.z < 0) return run ? "Player/pistol run backward" : "Player/pistol walk backward";
                        return run ? "Player/pistol run" : "Player/pistol walk";
                    }
                case Act.Use: case Act.Eat: case Act.Drink: case Act.Equip:
                    w = new float[] { 1, 0, 0, 0 };
                    return spd > 0.3f ? "Player/Walking" : "Player/Breathing Idle";
                case Act.Dead:
                    w = new float[] { 1, 1, 1, 1 }; mode = 1;
                    return zombie && hash % 2 == 0 ? "Zombie/Zombie Death" : "Zombie/Zombie Dying";
                case Act.ZIdle: w = new float[] { 1, 1, 1, 1 }; return hash % 2 == 0 ? "Zombie/Zombie Idle" : "Zombie/Zombie Idle 2";
                case Act.ZWalk: w = new float[] { 1, 1, 1, 1 }; return spd > 2.2f ? "Zombie/Zombie Run" : "Zombie/Zombie Walk";
                case Act.ZRun: case Act.ZChase: w = new float[] { 1, 1, 1, 1 }; return spd > 1.4f || a == Act.ZRun ? "Zombie/Zombie Run" : "Zombie/Zombie Walk";
                case Act.ZAttack: w = new float[] { 1, 1, 1, 1 }; mode = 2; return hash % 3 == 0 ? "Zombie/Zombie Headbutt" : "Zombie/Zombie Attack";
            }
            w = new float[] { 0, 0, 0, 0 };
            return null;
        }

        /// <summary>Picks and advances the clip for this frame (end of Animate).</summary>
        void ClipUpdate(Act a, float move, float k, int weapon, float dt)
        {
            if (tmap == null || !ClipData.Enabled) { clipOn = false; return; }
            float sc = Mathf.Max(0.01f, transform.lossyScale.y);
            Vector3 p = transform.position;
            if (!clipPosInit || dt <= 0 || dt > 0.5f) { velC = Vector3.zero; clipPosInit = true; }
            else velC = Vector3.Lerp(velC, (p - lastPosC) / dt, 1 - Mathf.Exp(-10f * dt));
            lastPosC = p;
            Vector3 hv = velC; hv.y = 0;
            speedC = hv.magnitude / sc;
            Vector3 lv = transform.InverseTransformDirection(hv) / sc;

            int hash = Mathf.RoundToInt(GetInstanceIDHash());
            float[] w; int mode;
            string path = ClipFor(a, outfit != null && outfit.zombie, speedC, lv, weapon, hash, out w, out mode);
            var c = path != null ? ClipData.Get(path) : null;
            if (c == null) { for (int g = 0; g < 4; g++) gwT[g] = 0; }
            else
            {
                for (int g = 0; g < 4; g++) gwT[g] = w[g];
                if (c != clipCur)
                {
                    bool fromNothing = clipCur == null || (gw[0] + gw[1] + gw[2] + gw[3]) < 0.01f;
                    clipPrev = fromNothing ? null : clipCur; clipPrevT = clipT;
                    // gait clips keep their phase when switching between locomotion loops
                    clipT = mode == 0 && clipCur != null && clipCur.len > 0 ? Mathf.Repeat(clipT / clipCur.len, 1f) * c.len : 0;
                    if (mode != 0) clipT = 0;
                    clipCur = c; clipFade = fromNothing ? 1f : 0f;
                }
                float rate = 1f;
                if (mode == 0 && c.speed > 0.05f)
                {
                    float nat = c.speed * tgtStand;
                    rate = speedC > 0.1f ? Mathf.Clamp(speedC / nat, 0.5f, path.StartsWith("Zombie") ? 3f : 1.8f) : (move > 0.02f ? 1f : 0.5f);
                }
                if (mode == 2) clipT = Mathf.Clamp01(k) * c.len;
                else if (mode == 1) clipT = Mathf.Min(c.len, clipT + dt * c.len / 2.3f);
                else clipT = Mathf.Repeat(clipT + dt * rate, c.len);
            }
            if (clipPrev != null) clipPrevT = Mathf.Repeat(clipPrevT + dt, clipPrev.len);
            clipFade = Mathf.MoveTowards(clipFade, 1f, dt / 0.25f);
            if (clipFade >= 1f) clipPrev = null;
            float f = 1 - Mathf.Exp(-9f * dt);
            bool any = false;
            for (int g = 0; g < 4; g++) { gw[g] = Mathf.Lerp(gw[g], gwT[g], f); if (gw[g] < 0.002f && gwT[g] == 0) gw[g] = 0; any |= gw[g] > 0; }
            clipOn = any && clipCur != null;
            if (!clipOn) return;

            // evaluate (with crossfade) into body-space rotations per slot + hips position (skin space)
            Vector3 h1; Eval(clipCur, clipT, clipA, out h1);
            if (clipPrev != null && clipFade < 1f)
            {
                var tmp = tmpA ?? (tmpA = new Quaternion[ClipData.N]);
                Vector3 h0; Eval(clipPrev, clipPrevT, tmp, out h0);
                for (int m = 0; m < ClipData.N; m++) clipA[m] = Quaternion.Slerp(tmp[m], clipA[m], clipFade);
                h1 = Vector3.Lerp(h0, h1, clipFade);
            }
            clipHip = h1;
        }
        Quaternion[] tmpA;

        void Eval(ClipData c, float t, Quaternion[] outA, out Vector3 hipPos)
        {
            var al = Align(c);
            float x = Mathf.Clamp(t / c.len, 0, 1) * (c.S - 1);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, c.S - 1), i1 = Mathf.Min(i0 + 1, c.S - 1);
            float f = x - i0;
            int N = ClipData.N;
            for (int m = 0; m < N; m++) outA[m] = Quaternion.Slerp(c.D[i0 * N + m], c.D[i1 * N + m], f) * al[m];
            hipPos = Vector3.Lerp(c.hip[i0], c.hip[i1], f) * tgtStand;
        }
    }
}
