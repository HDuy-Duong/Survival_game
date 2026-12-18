using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    public interface IDamageable
    {
        void Damage(float dmg, Vector3 from, bool head);
        bool Alive { get; }
    }

    public class Hitbox : MonoBehaviour { public bool head; }

    /// <summary>Blocky low-poly character rig built from cubes, with procedural walk animation.</summary>
    public class Rig : MonoBehaviour
    {
        public Transform body, head, armL, armR, legL, legR, hand;
        public bool zombie, quad, bird, snake;
        public Transform[] segs; public Transform tail;
        static Mesh cube;

        public static Mesh Cube()
        {
            if (cube == null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = g.GetComponent<MeshFilter>().sharedMesh;
                Destroy(g);
            }
            return cube;
        }

        public static Transform Part(Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var go = new GameObject("p");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Cube();
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat.Get(c, 0.1f);
            return go.transform;
        }

        public static Transform Pivot(Transform parent, Vector3 pos)
        {
            var go = new GameObject("pivot");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        public static Rig Humanoid(Transform parent, Color skin, Color shirt, Color pants, Color shoes, Color? hat, bool zombie, float scale = 1f)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            var r = root.AddComponent<Rig>();
            r.zombie = zombie;
            r.body = Pivot(root.transform, new Vector3(0, 0.95f, 0));
            Part(r.body, new Vector3(0, 0.33f, 0), new Vector3(0.5f, 0.66f, 0.28f), shirt);
            Part(r.body, new Vector3(0, 0.02f, 0), new Vector3(0.48f, 0.14f, 0.27f), pants);
            r.head = Pivot(r.body, new Vector3(0, 0.68f, 0));
            Part(r.head, new Vector3(0, 0.16f, 0), new Vector3(0.3f, 0.32f, 0.3f), skin);
            Part(r.head, new Vector3(0, 0.2f, 0.151f), new Vector3(0.2f, 0.05f, 0.01f), zombie ? new Color(0.55f, 0.1f, 0.08f) : new Color(0.15f, 0.15f, 0.15f));
            if (hat.HasValue) Part(r.head, new Vector3(0, 0.34f, 0), new Vector3(0.34f, 0.1f, 0.34f), hat.Value);
            r.armL = Pivot(r.body, new Vector3(-0.33f, 0.6f, 0));
            Part(r.armL, new Vector3(0, -0.3f, 0), new Vector3(0.15f, 0.6f, 0.17f), shirt);
            Part(r.armL, new Vector3(0, -0.66f, 0), new Vector3(0.13f, 0.13f, 0.13f), skin);
            r.armR = Pivot(r.body, new Vector3(0.33f, 0.6f, 0));
            Part(r.armR, new Vector3(0, -0.3f, 0), new Vector3(0.15f, 0.6f, 0.17f), shirt);
            Part(r.armR, new Vector3(0, -0.66f, 0), new Vector3(0.13f, 0.13f, 0.13f), skin);
            r.hand = Pivot(r.armR, new Vector3(0, -0.68f, 0.02f));
            r.legL = Pivot(root.transform, new Vector3(-0.13f, 0.95f, 0));
            Part(r.legL, new Vector3(0, -0.44f, 0), new Vector3(0.2f, 0.88f, 0.22f), pants);
            Part(r.legL, new Vector3(0, -0.89f, 0.05f), new Vector3(0.22f, 0.12f, 0.3f), shoes);
            r.legR = Pivot(root.transform, new Vector3(0.13f, 0.95f, 0));
            Part(r.legR, new Vector3(0, -0.44f, 0), new Vector3(0.2f, 0.88f, 0.22f), pants);
            Part(r.legR, new Vector3(0, -0.89f, 0.05f), new Vector3(0.22f, 0.12f, 0.3f), shoes);
            return r;
        }

        public static Rig Quadruped(Transform parent, Color body, Color headC, float len, float height, float width, bool antlers)
        {
            var r = Quadruped(parent, body, headC, len, height, width);
            if (antlers)
            {
                var c = N.Hex("#d9ccb0");
                var hl = Part(r.head, new Vector3(-width * 0.18f, width * 0.6f, width * 0.15f), new Vector3(0.04f, 0.45f, 0.04f), c); hl.localRotation = Quaternion.Euler(0, 0, 20);
                var hr = Part(r.head, new Vector3(width * 0.18f, width * 0.6f, width * 0.15f), new Vector3(0.04f, 0.45f, 0.04f), c); hr.localRotation = Quaternion.Euler(0, 0, -20);
                Part(r.head, new Vector3(-width * 0.3f, width * 0.75f, width * 0.15f), new Vector3(0.2f, 0.04f, 0.04f), c);
                Part(r.head, new Vector3(width * 0.3f, width * 0.75f, width * 0.15f), new Vector3(0.2f, 0.04f, 0.04f), c);
            }
            Part(r.body, new Vector3(0, height * 0.4f, -len * 0.5f), new Vector3(width * 0.2f, width * 0.2f, width * 0.3f), body);
            return r;
        }

        /// <summary>Low, long four-legged reptile with a tail (alligator, lizard).</summary>
        public static Rig Reptile(Transform parent, Color c, float len, float height, float width)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            var r = root.AddComponent<Rig>();
            r.quad = true;
            float legH = height * 0.55f;
            r.body = Pivot(root.transform, new Vector3(0, legH, 0));
            Part(r.body, new Vector3(0, height * 0.25f, len * 0.05f), new Vector3(width, height * 0.6f, len * 0.5f), c);
            r.head = Pivot(r.body, new Vector3(0, height * 0.2f, len * 0.3f));
            Part(r.head, new Vector3(0, 0, len * 0.1f), new Vector3(width * 0.6f, height * 0.4f, len * 0.22f), c * 0.9f);
            r.tail = Pivot(r.body, new Vector3(0, height * 0.15f, -len * 0.2f));
            Part(r.tail, new Vector3(0, 0, -len * 0.18f), new Vector3(width * 0.45f, height * 0.4f, len * 0.36f), c);
            Vector3[] lp = { new Vector3(-width * 0.55f, legH, len * 0.2f), new Vector3(width * 0.55f, legH, len * 0.2f), new Vector3(-width * 0.55f, legH, -len * 0.12f), new Vector3(width * 0.55f, legH, -len * 0.12f) };
            var legs = new Transform[4];
            for (int i = 0; i < 4; i++) { legs[i] = Pivot(root.transform, lp[i]); Part(legs[i], new Vector3(0, -legH / 2, 0), new Vector3(width * 0.25f, legH, width * 0.25f), c * 0.85f); }
            r.legL = legs[0]; r.legR = legs[1]; r.armL = legs[3]; r.armR = legs[2];
            return r;
        }

        /// <summary>Snake: a chain of segments that slither.</summary>
        public static Rig Snake(Transform parent, Color c, float len)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            var r = root.AddComponent<Rig>();
            r.snake = true;
            int n = 8; r.segs = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                float w = 0.09f * (i == 0 ? 1.2f : 1f - i * 0.07f);
                r.segs[i] = Part(root.transform, new Vector3(0, 0.05f, len * 0.5f - i * len / n), new Vector3(w, w * 0.8f, len / n * 1.05f), i == 0 ? c * 0.8f : c);
            }
            r.body = root.transform; r.head = r.segs[0];
            return r;
        }

        /// <summary>Small bird (crow, pigeon, seagull): flaps when flying, pecks on the ground.</summary>
        public static Rig Bird(Transform parent, Color body, Color wing, float size)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            var r = root.AddComponent<Rig>();
            r.bird = true;
            r.body = Pivot(root.transform, new Vector3(0, size * 0.35f, 0));
            Part(r.body, new Vector3(0, size * 0.2f, 0), new Vector3(size * 0.4f, size * 0.4f, size * 0.8f), body);
            Part(r.body, new Vector3(0, size * 0.25f, -size * 0.5f), new Vector3(size * 0.3f, size * 0.08f, size * 0.35f), wing);
            r.head = Pivot(r.body, new Vector3(0, size * 0.45f, size * 0.35f));
            Part(r.head, Vector3.zero, new Vector3(size * 0.28f, size * 0.28f, size * 0.3f), body);
            Part(r.head, new Vector3(0, -size * 0.03f, size * 0.22f), new Vector3(size * 0.08f, size * 0.06f, size * 0.18f), N.Hex("#d9a531"));
            r.armL = Pivot(r.body, new Vector3(-size * 0.2f, size * 0.32f, 0));
            Part(r.armL, new Vector3(-size * 0.3f, 0, 0), new Vector3(size * 0.6f, size * 0.04f, size * 0.45f), wing);
            r.armR = Pivot(r.body, new Vector3(size * 0.2f, size * 0.32f, 0));
            Part(r.armR, new Vector3(size * 0.3f, 0, 0), new Vector3(size * 0.6f, size * 0.04f, size * 0.45f), wing);
            r.legL = Pivot(root.transform, new Vector3(-size * 0.08f, size * 0.35f, 0)); Part(r.legL, new Vector3(0, -size * 0.17f, 0), new Vector3(0.02f, size * 0.35f, 0.02f), N.Hex("#c08a2e"));
            r.legR = Pivot(root.transform, new Vector3(size * 0.08f, size * 0.35f, 0)); Part(r.legR, new Vector3(0, -size * 0.17f, 0), new Vector3(0.02f, size * 0.35f, 0.02f), N.Hex("#c08a2e"));
            return r;
        }

        public static Rig Quadruped(Transform parent, Color body, Color headC, float len, float height, float width)
        {
            var root = new GameObject("Rig");
            root.transform.SetParent(parent, false);
            var r = root.AddComponent<Rig>();
            r.quad = true;
            float legH = height * 0.45f;
            r.body = Pivot(root.transform, new Vector3(0, legH, 0));
            Part(r.body, new Vector3(0, height * 0.28f, 0), new Vector3(width, height * 0.55f, len), body);
            r.head = Pivot(r.body, new Vector3(0, height * 0.45f, len * 0.5f));
            Part(r.head, new Vector3(0, 0.05f, width * 0.3f), new Vector3(width * 0.6f, width * 0.6f, width * 0.85f), headC);
            Vector3[] lp = { new Vector3(-width * 0.35f, legH, len * 0.38f), new Vector3(width * 0.35f, legH, len * 0.38f), new Vector3(-width * 0.35f, legH, -len * 0.38f), new Vector3(width * 0.35f, legH, -len * 0.38f) };
            var legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Pivot(root.transform, lp[i]);
                Part(legs[i], new Vector3(0, -legH / 2, 0), new Vector3(width * 0.22f, legH, width * 0.22f), headC);
            }
            r.legL = legs[0]; r.legR = legs[1]; r.armL = legs[3]; r.armR = legs[2];
            return r;
        }

        public float swing; // attack swing timer
        public void Animate(float move01, float t, float dt)
        {
            float a = Mathf.Sin(t) * 38f * move01;
            if (snake)
            {
                for (int i = 0; i < segs.Length; i++) { var lp = segs[i].localPosition; lp.x = Mathf.Sin(t * 2f - i * 0.9f) * 0.07f * (0.3f + move01); segs[i].localPosition = lp; }
                if (swing > 0) segs[0].localPosition += Vector3.forward * swing * 0.02f;
                swing = Mathf.Max(0, swing - dt * 3f);
                return;
            }
            if (bird)
            {
                float flap = move01 >= 1f ? Mathf.Sin(t) * 60f : 0f;
                armL.localRotation = Quaternion.Euler(0, 0, flap); armR.localRotation = Quaternion.Euler(0, 0, -flap);
                head.localRotation = move01 < 1f ? Quaternion.Euler(Mathf.Max(0, Mathf.Sin(t * 0.7f)) * 50f, 0, 0) : Quaternion.identity;
                return;
            }
            if (tail != null) tail.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 0.8f) * 18f, 0);
            if (quad)
            {
                legL.localRotation = Quaternion.Euler(a, 0, 0); armL.localRotation = Quaternion.Euler(a, 0, 0);
                legR.localRotation = Quaternion.Euler(-a, 0, 0); armR.localRotation = Quaternion.Euler(-a, 0, 0);
                return;
            }
            legL.localRotation = Quaternion.Euler(a, 0, 0);
            legR.localRotation = Quaternion.Euler(-a, 0, 0);
            if (zombie)
            {
                float s = Mathf.Sin(t * 0.5f) * 8f;
                armL.localRotation = Quaternion.Euler(-80 + s, 0, 6);
                armR.localRotation = Quaternion.Euler(-75 - s - swing * 40, 0, -6);
                body.localRotation = Quaternion.Euler(12 + swing * 15, Mathf.Sin(t * 0.5f) * 6, 0);
                head.localRotation = Quaternion.Euler(10, 0, 18);
            }
            else
            {
                armL.localRotation = Quaternion.Euler(-a * 0.8f, 0, 0);
                float atk = swing > 0 ? Mathf.Sin((1 - swing) * Mathf.PI) : 0;
                armR.localRotation = Quaternion.Euler(a * 0.8f - atk * 120f, 0, 0);
                body.localRotation = Quaternion.Euler(move01 > 0.9f ? 8 : 0, atk * 25f, 0);
            }
            swing = Mathf.Max(0, swing - dt * 3f);
        }
    }

    // ===================================================== ZOMBIES (Zomboid)
    // States from the design note: Idle, Wandering (walk), Alerted (walk/run to a noise), Chasing (run or walk), Attack,
    // Knocked back, Burning (HP drain), Horde, Take damage (HP), Random Item (carried, dropped on death).
    public enum ZState { Idle, Wander, Alerted, Chase, Attack, Knocked }

    public class Zombie : MonoBehaviour, IDamageable
    {
        CharacterController cc; Body rig;
        public float hp, maxHp, walk, run, dmg, headArmor;
        public int outfitType; float atkAnim, knockLen = 1;
        public ZState state = ZState.Idle;
        public bool runner, indoor;
        public Zombie leader; public Vector3 hordeOffset; public bool InHorde { get { return leader != null || isLeader; } }
        public bool isLeader;
        public List<ItemStack> carry = new List<ItemStack>();
        public float burnT; GameObject flames;
        float stateT, atkCd, windup, animT, vy, groanT, deadT, flinchT, sightT, avoidT, avoidSign = 1, stuckT, lastSeenT;
        public Vector3 target; Vector3 knock, lastPos;
        bool dead;
        public bool Alive { get { return !dead; } }
        public bool Burning { get { return burnT > 0; } }

        static readonly Color[] Shirts = { N.Hex("#4e5a63"), N.Hex("#6b4b3e"), N.Hex("#5d5d58"), N.Hex("#3f4a3c"), N.Hex("#7a6b55"), N.Hex("#2f3540"), N.Hex("#6e3530"), N.Hex("#8a8f96"), N.Hex("#a3864f"), N.Hex("#3b5e7a") };
        static readonly Color[] Pants = { N.Hex("#33383f"), N.Hex("#3c4552"), N.Hex("#4a4239"), N.Hex("#2b2b2b"), N.Hex("#5b5248") };

        public static Zombie Spawn(Vector3 pos, string zone, bool inside = false)
        {
            var go = new GameObject("Zombie");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            var z = go.AddComponent<Zombie>();
            bool night = DayNight.I != null && DayNight.I.IsNight;
            float r = Random.value;
            bool soldier = zone == "mil" && Random.value < 0.7f;
            bool doctor = zone == "hospital" && Random.value < 0.6f;
            bool brute = r < 0.07f;
            z.runner = !brute && r < (night ? 0.3f : 0.12f);
            // the five looks from the Zomboid sheets (office worker, construction worker, hoodie teen, nurse, old man) + soldiers at Fort Ord
            int type = soldier ? 5 : doctor ? 3 : zone == "industrial" && Random.value < 0.5f ? 1 : Random.Range(0, 5);
            if (brute && !soldier) type = 1;
            z.outfitType = type;
            float sc = brute ? 1.15f : Random.Range(0.94f, 1.04f);
            z.rig = Body.Create(go.transform, Outfit.Zombie(type), sc);
            z.maxHp = brute ? 170 : z.runner ? 45 : 70;
            if (soldier) z.maxHp += 20;
            z.hp = z.maxHp;
            z.walk = brute ? 1.2f : Random.Range(1.1f, 1.8f);
            z.run = z.runner ? Random.Range(4.4f, 5.4f) : brute ? 2.2f : Random.Range(2.4f, 3.1f);
            z.dmg = brute ? 16 : z.runner ? 6 : 8;
            z.headArmor = soldier ? 0.4f : 0;
            z.indoor = inside;
            z.cc = go.AddComponent<CharacterController>();
            z.cc.height = 1.5f; z.cc.radius = 0.3f; z.cc.center = new Vector3(0, 0.78f, 0); z.cc.stepOffset = 0.42f; z.cc.slopeLimit = 55;
            var hgo = new GameObject("Head");
            hgo.transform.SetParent(go.transform, false);
            hgo.transform.localPosition = new Vector3(0, 1.64f * sc, 0.2f * sc);
            var shc = hgo.AddComponent<SphereCollider>(); shc.radius = 0.24f; shc.isTrigger = true;
            hgo.AddComponent<Hitbox>().head = true;
            // Random Item: some zombies carry something, visible in hand, dropped in the corpse
            if (Random.value < 0.35f)
            {
                var it = DB.Roll(soldier ? "tent" : doctor ? "medical_bag" : "human", 1, 1);
                if (it.Count > 0)
                {
                    z.carry.AddRange(it);
                    var d = it[0].Def;
                    Color c = d.cat == Cat.Food ? N.Hex("#b5442e") : d.cat == Cat.Med ? N.Hex("#e8e8e8") : d.IsWeapon ? N.Hex("#555a5e") : N.Hex("#a08a5a");
                    Rig.Part(z.rig.hand, new Vector3(0, -0.02f, 0.06f), new Vector3(0.1f, 0.14f, 0.18f), c);
                }
            }
            z.state = Random.value < 0.5f ? ZState.Idle : ZState.Wander;
            z.target = pos; z.groanT = Random.Range(3f, 12f); z.stateT = Random.Range(2f, 8f); z.sightT = Random.value * 0.3f;
            z.lastPos = pos;
            Spawner.Z.Add(z);
            return z;
        }

        /// <summary>Heard a noise: walk (or run if close) to it.</summary>
        public void Investigate(Vector3 p)
        {
            if (dead || state == ZState.Chase || state == ZState.Attack || state == ZState.Knocked) return;
            target = p; state = ZState.Alerted; stateT = 15f;
        }

        public void JoinHorde(Zombie l, Vector3 offset) { leader = l; hordeOffset = offset; }

        Vector3 Eye { get { return transform.position + Vector3.up * 1.6f; } }

        /// <summary>Line of sight check (walls, floors and closed spaces block sight).</summary>
        public static bool Visible(Vector3 from, Vector3 to, Transform ignoreA, Transform ignoreB)
        {
            Vector3 d = to - from; float len = d.magnitude;
            if (len < 0.5f) return true;
            var hits = Physics.RaycastAll(from, d / len, len, ~(1 << 2), QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var t = h.collider.transform;
                if (ignoreA != null && t.IsChildOf(ignoreA)) continue;
                if (ignoreB != null && t.IsChildOf(ignoreB)) continue;
                if (h.collider is CharacterController) continue; // other zombies/animals
                return false;
            }
            return true;
        }

        bool SeesPlayer(Player p, float d)
        {
            bool night = DayNight.I != null && DayNight.I.IsNight;
            float sight = night ? 13f : 24f;
            if (p.lightOn && night) sight = 26f;
            if (p.running) sight *= 1.4f;
            if (p.InCar) sight *= 1.5f;
            if (DayNight.I != null && DayNight.I.Raining) sight *= 0.8f;
            if (d > sight) return false;
            // field of view: wide in front, only very close behind
            Vector3 to = p.Pos - transform.position; to.y = 0;
            if (d > 4f && Vector3.Angle(transform.forward, to) > 75f) return false;
            Vector3 pe = p.InCar ? p.car.transform.position + Vector3.up * 1.2f : p.transform.position + Vector3.up * 1.5f;
            return Visible(Eye, pe, transform, p.InCar ? p.car.transform : p.transform);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dead)
            {
                deadT += dt;
                if (burnT > 0) { burnT -= dt; if (burnT <= 0 && flames != null) Destroy(flames); }
                if (deadT < 2.5f) rig.Animate(Act.Dead, 0, 0, 1, 0, dt);
                if (deadT > 110) transform.position += Vector3.down * dt * 0.3f;
                if (deadT > 120) Destroy(gameObject);
                return;
            }
            var p = Player.I;
            if (p == null || Game.I == null || !Game.I.started) return;
            Vector3 pos = transform.position;
            Vector3 pp = p.Pos;
            float d = new Vector2(pp.x - pos.x, pp.z - pos.z).magnitude;
            float dy = Mathf.Abs(pp.y - pos.y);

            // ---- burning: HP drains, spreads to zombies that touch
            if (burnT > 0)
            {
                burnT -= dt;
                Damage(7f * dt, pos, false, true);
                if (Random.value < dt * 0.6f)
                    foreach (var o in Spawner.Z) if (o != null && o != this && !o.Burning && (o.transform.position - pos).sqrMagnitude < 2.2f) o.Ignite(6f);
                if (!p.InCar && d < 1.3f && dy < 1.5f) p.Hurt(5 * dt, "Lửa");
                if (burnT <= 0 && flames != null) Destroy(flames);
                if (dead) return;
            }

            // ---- senses (throttled)
            sightT -= dt;
            if (sightT <= 0)
            {
                sightT = 0.25f;
                if (!p.dead && dy < 3f && state != ZState.Knocked && SeesPlayer(p, d))
                {
                    if (state != ZState.Chase && state != ZState.Attack) { if (Random.value < 0.6f) SFX.Play("groan", pos); }
                    if (state != ZState.Attack) state = ZState.Chase;
                    lastSeenT = 0; target = pp;
                    if (InHorde && isLeader) foreach (var o in Spawner.Z) if (o != null && o.leader == this && o.state != ZState.Attack && o.state != ZState.Knocked) { o.state = ZState.Chase; o.target = pp; }
                }
                // a dog companion nearby is a target too
                if (state != ZState.Chase && state != ZState.Knocked && state != ZState.Attack && Spawner.Dog != null && Spawner.Dog.Alive && (Spawner.Dog.transform.position - pos).magnitude < 6f) { state = ZState.Alerted; target = Spawner.Dog.transform.position; stateT = 4; }
                if (state != ZState.Chase && state != ZState.Knocked && state != ZState.Attack && Flare.Active != null && (Flare.Active.transform.position - pos).magnitude < 50) { target = Flare.Active.transform.position; state = ZState.Alerted; stateT = 3; }
            }
            if (p.dead && (state == ZState.Chase || state == ZState.Attack)) { state = ZState.Wander; stateT = 3; }

            Vector3 move = Vector3.zero; float spd = 0; Vector3 face = transform.forward;
            stateT -= dt; flinchT -= dt; atkCd -= dt;
            switch (state)
            {
                case ZState.Idle:
                    if (stateT <= 0) { state = ZState.Wander; stateT = Random.Range(4f, 10f); PickWander(pos); }
                    if (leader != null) FollowLeader(pos, ref move, ref spd);
                    break;
                case ZState.Wander:
                    if (leader != null) FollowLeader(pos, ref move, ref spd);
                    else if (isLeader) { spd = walk * 0.8f; move = Steer(pos, target, spd); if ((target - pos).magnitude < 3) target = pp + new Vector3(Random.Range(-15f, 15f), 0, Random.Range(-15f, 15f)); }
                    else
                    {
                        spd = walk * 0.5f; move = Steer(pos, target, spd);
                        if (stateT <= 0 || move == Vector3.zero) { state = ZState.Idle; stateT = Random.Range(2f, 7f); }
                    }
                    break;
                case ZState.Alerted:
                    {
                        float dist = new Vector2(target.x - pos.x, target.z - pos.z).magnitude;
                        spd = dist < 15 ? run * 0.8f : walk;
                        move = Steer(pos, target, spd);
                        if (dist < 1.5f || stateT <= 0) { state = ZState.Idle; stateT = Random.Range(3f, 6f); }
                    }
                    break;
                case ZState.Chase:
                    {
                        lastSeenT += dt;
                        Vector3 tgt = lastSeenT < 0.4f ? pp : target;
                        bool canRun = runner || d < 9f || Burning;
                        spd = canRun ? run : walk * 1.3f;
                        if (p.InCar) spd = Mathf.Max(spd, walk * 1.5f);
                        move = Steer(pos, tgt, spd);
                        face = tgt - pos;
                        if (!p.InCar && !p.dead && d < 1.5f && dy < 1.4f && atkCd <= 0) { state = ZState.Attack; windup = 0.45f; rig.swing = 1f; atkAnim = 0.75f; move = Vector3.zero; }
                        else if (d < 1.15f) move = Vector3.zero;
                        // lost the player: go to last known position, then give up
                        if (lastSeenT > 6f || d > 60) { state = ZState.Alerted; target = tgt; stateT = 8f; }
                    }
                    break;
                case ZState.Attack:
                    face = pp - pos;
                    windup -= dt;
                    if (windup <= 0)
                    {
                        atkCd = runner ? 1.1f : 1.5f;
                        if (!p.InCar && !p.dead && d < 1.75f && dy < 1.4f) p.Hit(dmg + Random.Range(-2f, 3f), "Zombie");
                        else if (Spawner.Dog != null && Spawner.Dog.Alive && (Spawner.Dog.transform.position - pos).magnitude < 1.8f) Spawner.Dog.Damage(dmg, pos, false);
                        state = ZState.Chase;
                    }
                    break;
                case ZState.Knocked:
                    {
                        if (stateT <= 0) { state = ZState.Chase; lastSeenT = 1; target = pp; }
                    }
                    break;
            }
            if (flinchT > 0) move *= 0.2f;

            if (cc.isGrounded) vy = -1f; else vy -= 18f * dt;
            if (cc.enabled) cc.Move((move + knock) * dt + Vector3.up * vy * dt);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 12f * dt);
            if (state == ZState.Chase || state == ZState.Alerted) { face = move.sqrMagnitude > 0.01f && state != ZState.Chase ? move : face; }
            else if (move.sqrMagnitude > 0.01f) face = move;
            face.y = 0;
            if (state != ZState.Knocked && face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), dt * 6f);
            {
                // Zomboid animation states: idle, walk, run, chasing, attack, take damage, knocked back, burning
                float mv = move.magnitude;
                animT += dt * (spd * 2.2f + 1f);
                atkAnim -= dt;
                Act a; float k = 0;
                if (state == ZState.Knocked) { a = Act.ZKnock; k = 1 - Mathf.Clamp01(stateT / knockLen); if (stateT < 0.45f) a = Act.ZIdle; }
                else if (atkAnim > 0) { a = Act.ZAttack; k = 1 - atkAnim / 0.75f; }
                else if (flinchT > 0) a = Act.ZHit;
                else if (Burning) a = Act.ZBurn;
                else if (mv < 0.15f) a = Act.ZIdle;
                else if (state == ZState.Chase) a = spd > 3.5f ? Act.ZRun : Act.ZChase;
                else a = spd > 3.5f ? Act.ZRun : Act.ZWalk;
                rig.Animate(a, Mathf.Clamp01(mv / 3f), animT, k, 0, dt);
            }

            // stuck detection -> pick another way round
            stuckT += dt;
            if (stuckT > 1f)
            {
                if (move.magnitude > 0.5f && (transform.position - lastPos).magnitude < 0.25f) { avoidSign = -avoidSign; avoidT = 1.2f; if (state == ZState.Wander) PickWander(pos); }
                lastPos = transform.position; stuckT = 0;
            }
            avoidT -= dt;

            if (p.InCar && d < 2.8f && Mathf.Abs(p.car.speed) > 5f)
            {
                Damage(Mathf.Abs(p.car.speed) * 7f, p.car.transform.position - p.car.transform.forward * 3, false);
                knock = p.car.transform.forward * Mathf.Sign(p.car.speed) * 9f + Vector3.up;
                p.car.speed *= 0.8f;
                if (!dead) Knock(1.5f);
            }
            groanT -= dt;
            if (groanT <= 0) { groanT = Random.Range(6f, 16f); if (d < 30) SFX.Play("groan", pos); }
            if (pos.y < -20) Destroy(gameObject);
        }

        void PickWander(Vector3 pos)
        {
            float r = indoor ? 3f : 10f;
            target = pos + new Vector3(Random.Range(-r, r), 0, Random.Range(-r, r));
        }

        void FollowLeader(Vector3 pos, ref Vector3 move, ref float spd)
        {
            if (leader == null || !leader.Alive) { leader = null; return; }
            Vector3 slot = leader.transform.position + hordeOffset;
            float dist = (slot - pos).magnitude;
            spd = dist > 6 ? walk * 1.3f : walk * 0.8f;
            move = dist > 1.5f ? Steer(pos, slot, spd) : Vector3.zero;
            if (leader.state == ZState.Chase || leader.state == ZState.Alerted) { state = leader.state; target = leader.target; stateT = 8; }
        }

        /// <summary>Move towards a point, sidestepping walls / obstacles in front.</summary>
        Vector3 Steer(Vector3 pos, Vector3 to, float spd)
        {
            Vector3 dir = to - pos; dir.y = 0;
            if (dir.magnitude < 0.9f) return Vector3.zero;
            dir.Normalize();
            if (avoidT > 0) return (Quaternion.Euler(0, 70 * avoidSign, 0) * dir) * spd;
            Vector3 o = pos + Vector3.up * 1.3f; // chest height: stairs and kerbs don't count as walls
            RaycastHit h;
            if (Physics.SphereCast(o, 0.25f, dir, out h, 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !(h.collider is CharacterController))
            {
                // try both sides, keep the freer one
                Vector3 l = Quaternion.Euler(0, -55, 0) * dir, r = Quaternion.Euler(0, 55, 0) * dir;
                bool lb = Physics.Raycast(o, l, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore), rb = Physics.Raycast(o, r, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                if (!lb && rb) avoidSign = -1; else if (lb && !rb) avoidSign = 1;
                avoidT = 0.6f;
                return (Quaternion.Euler(0, 70 * avoidSign, 0) * dir) * spd;
            }
            return dir * spd;
        }

        /// <summary>Knocked back / knocked down (shove, heavy hit, car).</summary>
        public void Knock(float seconds)
        {
            if (dead) return;
            state = ZState.Knocked; stateT = seconds; knockLen = seconds;
        }

        public void Shove(Vector3 from, float power)
        {
            if (dead) return;
            var dir = transform.position - from; dir.y = 0;
            knock = dir.normalized * 6f * power;
            if (Random.value < 0.55f * power || runner) Knock(Random.Range(1.4f, 2.4f));
            else { flinchT = 0.8f; state = ZState.Chase; }
        }

        public void Ignite(float seconds)
        {
            if (dead && burnT <= 0) { }
            if (burnT <= 0 && flames == null)
            {
                flames = new GameObject("Flames");
                flames.transform.SetParent(transform, false);
                for (int i = 0; i < 4; i++)
                {
                    var f = Rig.Part(flames.transform, new Vector3(Random.Range(-0.2f, 0.2f), 0.6f + i * 0.3f, Random.Range(-0.1f, 0.1f)), new Vector3(0.28f, 0.35f, 0.28f), Color.white);
                    f.GetComponent<MeshRenderer>().sharedMaterial = Mat.Emissive(new Color(1f, 0.45f, 0.1f), new Color(1.6f, 0.5f, 0.05f));
                }
            }
            burnT = Mathf.Max(burnT, seconds);
            if (!dead && state != ZState.Knocked) { state = ZState.Chase; lastSeenT = 1; target = Player.I != null ? Player.I.Pos : transform.position; }
        }

        public void Damage(float amount, Vector3 from, bool head) { Damage(amount, from, head, false); }

        public void Damage(float amount, Vector3 from, bool head, bool dot)
        {
            if (dead) return;
            float m = head ? 2.5f * (1 - headArmor) : 1f;
            if (state == ZState.Knocked && !dot) m *= 1.5f; // finishing a downed zombie
            hp -= amount * m;
            if (!dot)
            {
                var dir = transform.position - from; dir.y = 0;
                knock = dir.normalized * (head ? 2f : 3.5f);
                flinchT = 0.3f;
                if (state != ZState.Knocked && state != ZState.Attack) { state = ZState.Chase; lastSeenT = 1; target = Player.I != null ? Player.I.Pos : from; }
                if (state != ZState.Knocked && amount * m >= 34 && hp > 0 && Random.value < 0.6f) Knock(Random.Range(1.2f, 2f));
                SFX.Play("hit", transform.position);
            }
            if (hp <= 0) Die();
        }

        void Die()
        {
            dead = true;
            cc.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Spawner.Z.Remove(this);
            if (isLeader) foreach (var o in Spawner.Z) if (o != null && o.leader == this) { o.leader = null; o.isLeader = false; }
            if (Game.I != null) Game.I.kills++;
            var l = gameObject.AddComponent<Lootable>();
            l.lootType = "zombie"; l.label = "Xác zombie (Zomboid corpse)"; l.radius = 1.6f;
            l.EnsureRolled(); l.items.AddRange(carry);
        }

        void OnDestroy() { Spawner.Z.Remove(this); }
    }

    // ===================================================== ANIMALS (Animal: HP)
    public class Animal : MonoBehaviour, IDamageable
    {
        public string kind;
        CharacterController cc; Rig rig;
        public float hp, speed; float fleeT, wanderT, animT, vy, atkCd, flyT;
        bool dead, angry, flying, follow;
        Vector3 target, flyDir;
        Zombie foe;
        public bool Alive { get { return !dead; } }
        public bool IsBird { get { return kind == "crow" || kind == "pigeon" || kind == "seagull"; } }
        public bool IsPet { get { return kind == "dog"; } }

        public static string Name(string k)
        {
            switch (k)
            {
                case "deer": return "Hươu"; case "rabbit": return "Thỏ"; case "squirrel": return "Sóc"; case "raccoon": return "Gấu mèo"; case "boar": return "Lợn rừng";
                case "snake": return "Rắn"; case "lizard": return "Thằn lằn"; case "crow": return "Quạ"; case "pigeon": return "Bồ câu"; case "seagull": return "Mòng biển";
                case "alligator": return "Cá sấu"; case "dog": return "Chó"; case "chicken": return "Gà"; case "cow": return "Bò"; case "sheep": return "Cừu";
            }
            return k;
        }

        public static Animal Spawn(Vector3 pos, string kind)
        {
            var go = new GameObject("Animal_" + kind);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            var a = go.AddComponent<Animal>();
            a.kind = kind;
            float h = 0.9f, rad = 0.4f;
            switch (kind)
            {
                case "deer": a.rig = Rig.Quadruped(go.transform, N.Hex("#8a6342"), N.Hex("#6e4e33"), 1.3f, 1.5f, 0.45f, true); a.hp = 45; a.speed = 7f; h = 1.4f; break;
                case "rabbit": a.rig = Rig.Quadruped(go.transform, N.Hex("#9a8a76"), N.Hex("#8a7a66"), 0.38f, 0.32f, 0.22f); a.hp = 8; a.speed = 6.5f; h = 0.4f; rad = 0.18f; break;
                case "squirrel": a.rig = Rig.Quadruped(go.transform, N.Hex("#7a5a3e"), N.Hex("#6a4a30"), 0.3f, 0.25f, 0.15f); a.hp = 5; a.speed = 6f; h = 0.3f; rad = 0.15f; Rig.Part(a.rig.body, new Vector3(0, 0.2f, -0.22f), new Vector3(0.12f, 0.3f, 0.1f), N.Hex("#8a6a4a")); break;
                case "raccoon": a.rig = Rig.Quadruped(go.transform, N.Hex("#7d7a76"), N.Hex("#3b3a38"), 0.6f, 0.45f, 0.3f); a.hp = 18; a.speed = 4.5f; h = 0.5f; rad = 0.22f; Rig.Part(a.rig.body, new Vector3(0, 0.12f, -0.4f), new Vector3(0.1f, 0.1f, 0.35f), N.Hex("#4a4846")); break;
                case "boar": a.rig = Rig.Quadruped(go.transform, N.Hex("#4a3a30"), N.Hex("#3a2d25"), 1.3f, 0.9f, 0.55f); a.hp = 60; a.speed = 5f; break;
                case "cow": a.rig = Rig.Quadruped(go.transform, N.Hex("#e2ddd2"), N.Hex("#2b2826"), 2.0f, 1.5f, 0.8f); a.hp = 90; a.speed = 3.5f; h = 1.5f; rad = 0.5f; break;
                case "sheep": a.rig = Rig.Quadruped(go.transform, N.Hex("#ddd8cc"), N.Hex("#2e2a27"), 1.1f, 0.9f, 0.6f); a.hp = 40; a.speed = 4f; break;
                case "dog": a.rig = Rig.Quadruped(go.transform, N.Hex("#a0743f"), N.Hex("#7a5530"), 0.8f, 0.7f, 0.32f); a.hp = 80; a.speed = 6.5f; h = 0.7f; rad = 0.25f; Rig.Part(a.rig.body, new Vector3(0, 0.3f, -0.45f), new Vector3(0.07f, 0.07f, 0.3f), N.Hex("#a0743f")); break;
                case "alligator": a.rig = Rig.Reptile(go.transform, N.Hex("#3e4a2e"), 3.2f, 0.42f, 0.7f); a.hp = 150; a.speed = 4.5f; h = 0.5f; rad = 0.45f; break;
                case "lizard": a.rig = Rig.Reptile(go.transform, N.Hex("#7a7a4a"), 0.35f, 0.06f, 0.09f); a.hp = 4; a.speed = 4f; h = 0.15f; rad = 0.1f; break;
                case "snake": a.rig = Rig.Snake(go.transform, Random.value < 0.5f ? N.Hex("#6b5a36") : N.Hex("#4b4a3a"), 1.4f); a.hp = 10; a.speed = 1.4f; h = 0.15f; rad = 0.12f; break;
                case "crow": a.rig = Rig.Bird(go.transform, N.Hex("#1d1e22"), N.Hex("#2a2b30"), 0.32f); a.hp = 4; a.speed = 2f; h = 0.3f; rad = 0.12f; break;
                case "pigeon": a.rig = Rig.Bird(go.transform, N.Hex("#8c939c"), N.Hex("#5d6b74"), 0.28f); a.hp = 4; a.speed = 2f; h = 0.3f; rad = 0.12f; break;
                case "seagull": a.rig = Rig.Bird(go.transform, N.Hex("#eeeeea"), N.Hex("#c9ccce"), 0.38f); a.hp = 5; a.speed = 2f; h = 0.3f; rad = 0.12f; break;
                default: a.rig = Rig.Quadruped(go.transform, N.Hex("#efe9dc"), N.Hex("#c4462e"), 0.4f, 0.45f, 0.3f); a.hp = 12; a.speed = 3.5f; h = 0.45f; rad = 0.2f; break;
            }
            a.cc = go.AddComponent<CharacterController>();
            a.cc.height = Mathf.Max(h, 2 * rad + 0.01f); a.cc.radius = rad; a.cc.center = new Vector3(0, a.cc.height / 2, 0); a.cc.stepOffset = Mathf.Min(0.3f, a.cc.height * 0.4f);
            a.target = pos;
            Spawner.A.Add(a);
            if (kind == "dog" && Spawner.Dog == null) Spawner.Dog = a;
            return a;
        }

        void Update()
        {
            if (dead || Game.I == null || !Game.I.started) return;
            float dt = Time.deltaTime;
            var p = Player.I; if (p == null) return;
            Vector3 pos = transform.position;
            float d = (p.Pos - pos).magnitude;
            fleeT -= dt; wanderT -= dt; atkCd -= dt;

            if (flying)
            {
                flyT -= dt;
                transform.position += (flyDir * 9f + Vector3.up * 3f) * dt;
                transform.rotation = Quaternion.LookRotation(flyDir);
                animT += dt * 25; rig.Animate(1, animT, dt);
                if (flyT <= 0) Destroy(gameObject);
                return;
            }

            Vector3 move = Vector3.zero;
            float scare = p.running ? 16 : 7;
            switch (kind)
            {
                case "dog": move = DogBrain(p, pos, d, dt); break;
                case "alligator":
                    if (!p.dead && !p.InCar && d < 9f) angry = true;
                    else if (d > 22f) angry = false;
                    if (angry)
                    {
                        Vector3 to = p.Pos - pos; to.y = 0;
                        move = to.normalized * speed;
                        if (d < 2.4f && atkCd <= 0) { atkCd = 1.8f; p.Hit(20, "Cá sấu"); rig.swing = 1; }
                    }
                    else move = Wander(pos, 0.25f, 10f);
                    break;
                case "snake":
                    if (!p.dead && !p.InCar && d < 1.8f && atkCd <= 0) { atkCd = 2.5f; p.Hit(8, "Rắn cắn"); rig.swing = 1; }
                    if (d < 4f) { Vector3 away = pos - p.Pos; away.y = 0; move = away.normalized * speed; }
                    else move = Wander(pos, 0.5f, 3f);
                    break;
                case "crow": case "pigeon": case "seagull":
                    if (d < (p.running ? 14 : 8) || fleeT > 0) { flying = true; flyT = 6; flyDir = (pos - p.Pos); flyDir.y = 0; flyDir = flyDir.normalized; SFX.Play("flap", pos); return; }
                    move = Wander(pos, 0.6f, 2.5f);
                    break;
                case "boar":
                    if (angry && !p.dead && !p.InCar)
                    {
                        Vector3 to = p.Pos - pos; to.y = 0;
                        move = to.normalized * speed;
                        if (d < 1.6f && atkCd <= 0) { atkCd = 1.5f; p.Hit(10, "Lợn rừng"); }
                        if (d > 40) angry = false;
                    }
                    else { if (d < scare) fleeT = 5f; move = fleeT > 0 ? Flee(p, pos) : Wander(pos, 0.25f, 8f); }
                    break;
                default:
                    if (d < scare && kind != "cow") fleeT = kind == "chicken" || kind == "sheep" ? 2.5f : 6f;
                    move = fleeT > 0 ? Flee(p, pos) : Wander(pos, 0.25f, 8f);
                    break;
            }
            if (kind != "alligator" && (World.IsSea(pos.x + move.x, pos.z + move.z) || World.InLake(pos.x + move.x, pos.z + move.z, 0))) move = -move;
            if (cc.isGrounded) vy = -1; else vy -= 18 * dt;
            cc.Move(move * dt + Vector3.up * vy * dt);
            if (move.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(move.x, 0, move.z)), dt * 6);
            animT += dt * (move.magnitude * 3 + 0.5f);
            rig.Animate(Mathf.Clamp01(move.magnitude / 2f), animT, dt);
            if (d > 190 && !(follow && IsPet)) Destroy(gameObject);
            if (pos.y < -20) Destroy(gameObject);
        }

        Vector3 Flee(Player p, Vector3 pos) { Vector3 away = pos - p.Pos; away.y = 0; return away.normalized * speed; }

        Vector3 Wander(Vector3 pos, float k, float r)
        {
            if (wanderT <= 0) { wanderT = Random.Range(3f, 9f); target = pos + new Vector3(Random.Range(-r, r), 0, Random.Range(-r, r)); }
            Vector3 to = target - pos; to.y = 0;
            return to.magnitude > 0.6f ? to.normalized * speed * k : Vector3.zero;
        }

        /// <summary>Pet dog: befriends the player, follows and attacks zombies close by.</summary>
        Vector3 DogBrain(Player p, Vector3 pos, float d, float dt)
        {
            if (!follow) { if (d < 4f && !p.dead) { follow = true; p.Msg("Một chú chó đã đi theo bạn! Nó sẽ tấn công zombie ở gần."); SFX.Play("bark", pos); } return Wander(pos, 0.3f, 6f); }
            if (foe == null || !foe.Alive || (foe.transform.position - pos).magnitude > 16f)
            {
                foe = null; float best = 12f;
                foreach (var z in Spawner.Z) if (z != null && z.Alive) { float zd = (z.transform.position - p.Pos).magnitude; if (zd < best) { best = zd; foe = z; } }
            }
            if (foe != null)
            {
                Vector3 to = foe.transform.position - pos; to.y = 0;
                if (to.magnitude < 1.4f) { if (atkCd <= 0) { atkCd = 0.9f; foe.Damage(12, pos, false); rig.swing = 1; if (Random.value < 0.15f) SFX.Play("bark", pos); } return Vector3.zero; }
                return to.normalized * speed;
            }
            Vector3 home = p.Pos - p.transform.forward * 2f + p.transform.right * 1.2f; Vector3 h = home - pos; h.y = 0;
            if (d > 60) { transform.position = new Vector3(home.x, World.H(home.x, home.z) + 0.3f, home.z); return Vector3.zero; }
            return h.magnitude > 2.5f ? h.normalized * (h.magnitude > 8 ? speed : speed * 0.5f) : Vector3.zero;
        }

        public void Damage(float amount, Vector3 from, bool head)
        {
            if (dead) return;
            hp -= amount * (head ? 2 : 1);
            fleeT = 8;
            if (kind == "boar" || kind == "alligator") angry = true;
            if (IsBird) { flying = true; flyT = 6; flyDir = (transform.position - from); flyDir.y = 0; flyDir.Normalize(); }
            SFX.Play("hit", transform.position);
            if (hp <= 0) Die();
        }

        void Die()
        {
            dead = true; flying = false;
            cc.enabled = false;
            if (IsBird) { float gy = World.H(transform.position.x, transform.position.z); RaycastHit gh; if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out gh, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) gy = gh.point.y; transform.position = new Vector3(transform.position.x, gy, transform.position.z); }
            rig.transform.localRotation = Quaternion.Euler(0, 0, 90);
            rig.transform.localPosition = new Vector3(0, 0.25f, 0);
            Spawner.A.Remove(this);
            if (Spawner.Dog == this) { Spawner.Dog = null; if (follow && Player.I != null) Player.I.Msg("Chú chó của bạn đã chết..."); }
            var l = gameObject.AddComponent<Lootable>();
            l.radius = kind == "alligator" || kind == "cow" ? 2.4f : 1.6f;
            l.lootType = "animal";
            l.items = new List<ItemStack>();
            l.label = "Xác " + Name(kind).ToLower() + " (Animal corpse)";
            switch (kind)
            {
                case "boar": l.items.Add(ItemStack.New("raw_pork", 2)); l.items.Add(ItemStack.New("leather")); break;
                case "cow": l.items.Add(ItemStack.New("raw_beef", 3)); l.items.Add(ItemStack.New("leather", 2)); break;
                case "sheep": l.items.Add(ItemStack.New("raw_lamb", 2)); l.items.Add(ItemStack.New("cloth", 2)); break;
                case "deer": l.items.Add(ItemStack.New("raw_venison", 3)); l.items.Add(ItemStack.New("leather", 2)); break;
                case "rabbit": l.items.Add(ItemStack.New("raw_rabbit", 1)); break;
                case "squirrel": case "raccoon": case "lizard": case "snake": l.items.Add(ItemStack.New("raw_game", 1)); if (kind == "raccoon") l.items.Add(ItemStack.New("leather")); break;
                case "crow": case "pigeon": case "seagull": l.items.Add(ItemStack.New("raw_bird", 1)); break;
                case "alligator": l.items.Add(ItemStack.New("raw_gator", 4)); l.items.Add(ItemStack.New("leather", 3)); break;
                case "dog": l.label = "Xác chó (Animal corpse)"; break;
                default: l.items.Add(ItemStack.New("raw_chicken", 1)); break;
            }
            foreach (var s in l.items) s.age = 0;
            Destroy(gameObject, 240f);
        }

        void OnDestroy() { Spawner.A.Remove(this); if (Spawner.Dog == this) Spawner.Dog = null; }
    }

    // ===================================================== SPAWNER (outdoor by zone, indoor per building, hordes, animals)
    public class Spawner : MonoBehaviour
    {
        public static readonly List<Zombie> Z = new List<Zombie>();
        public static readonly List<Animal> A = new List<Animal>();
        public static Animal Dog;
        static readonly HashSet<Bld> Rolled = new HashSet<Bld>();
        float t, hordeT = 240f, bt;

        public static void ResetAll() { Z.Clear(); A.Clear(); Dog = null; Rolled.Clear(); }

        public static void Noise(Vector3 pos, float radius)
        {
            foreach (var z in Z) if (z != null && (z.transform.position - pos).magnitude < radius) z.Investigate(pos);
        }

        static bool ValidSpot(Vector3 p)
        {
            if (World.IsSea(p.x, p.z) || World.InLake(p.x, p.z, 2) || Props.Blocked(p.x, p.z, 1.5f)) return false;
            if (Mathf.Abs(p.x) > World.Half - 10 || Mathf.Abs(p.z) > World.Half - 10) return false;
            return !Physics.CheckSphere(p + Vector3.up * 1.1f, 0.6f, ~0, QueryTriggerInteraction.Ignore);
        }

        static float IndoorChance(string type)
        {
            switch (type)
            {
                case "hospital": return 0.55f;
                case "barracks": case "armory": case "depot": case "canteen": return 0.5f;
                case "school": case "office": case "store": case "restaurant": case "bank": case "gas": case "hotel": return 0.4f;
                case "cabin": case "shack": case "keeper": return 0.25f;
                default: return 0.33f;
            }
        }

        int Outside()
        {
            int n = 0; foreach (var z in Z) if (z != null && !z.indoor && !z.InHorde) n++;
            return n;
        }

        void Update()
        {
            var p = Player.I;
            if (p == null || Game.I == null || !Game.I.started) return;
            Vector3 pp = p.Pos;

            // ---- indoor zombies: each spawn point of a building is rolled once, when its interior is built
            bt -= Time.deltaTime;
            if (bt <= 0)
            {
                bt = 0.5f;
                int indoorCount = 0; foreach (var z in Z) if (z != null && z.indoor) indoorCount++;
                foreach (var b in Bld.All)
                {
                    if (b == null || !b.Built || Rolled.Contains(b)) continue;
                    if ((b.transform.position - pp).magnitude - b.radius > 70) continue;
                    Rolled.Add(b);
                    if (b.type == "carpark" && Random.value < 0.5f) continue;
                    float ch = IndoorChance(b.type);
                    bool safe = (b.transform.position - new Vector3(World.Start.x, 0, World.Start.y)).magnitude < 40;
                    for (int i = 0; i < b.spawns.Count; i++)
                    {
                        if (b.used[i]) continue; b.used[i] = true;
                        if (safe || indoorCount > 40 || Random.value > ch) continue;
                        var sp = b.spawns[i] + Vector3.up * 0.1f;
                        if (Physics.CheckSphere(sp + Vector3.up * 1.0f, 0.35f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                        Zombie.Spawn(sp, b.type == "hospital" ? "hospital" : World.Zone(sp.x, sp.z), true);
                        indoorCount++;
                    }
                }
            }

            t -= Time.deltaTime;
            if (t > 0) return;
            t = 1f;
            string zone = World.Zone(pp.x, pp.z);
            bool night = DayNight.I != null && DayNight.I.IsNight;
            int want = zone == "town" ? 16 : zone == "city" ? 20 : zone == "mil" ? 24 : zone == "farm" ? 6 : zone == "beach" ? 6 : 5;
            if (Time.timeSinceLevelLoad < 60f && Game.I.kills == 0) want = Mathf.Min(want, 3);
            if (night) want = Mathf.RoundToInt(want * 1.5f);
            want = Mathf.Min(want, 40);
            // despawn far
            for (int i = Z.Count - 1; i >= 0; i--)
            {
                if (Z[i] == null) { Z.RemoveAt(i); continue; }
                float dd = (Z[i].transform.position - pp).magnitude;
                if (dd > (Z[i].InHorde ? 220 : 150)) Destroy(Z[i].gameObject);
            }
            for (int k = 0; k < 3 && Outside() < want; k++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(40f, 85f);
                float x = pp.x + Mathf.Cos(a) * r, z = pp.z + Mathf.Sin(a) * r;
                var sp = new Vector3(x, World.H(x, z) + 0.2f, z);
                if (ValidSpot(sp)) Zombie.Spawn(sp, World.Zone(x, z));
            }

            // ---- Horde event
            hordeT -= night ? 1.6f : 1f;
            if (hordeT <= 0 && Time.timeSinceLevelLoad > 180)
            {
                hordeT = Random.Range(300f, 480f);
                SpawnHorde(pp, Random.Range(10, 18) + (night ? 6 : 0));
            }

            // ---- animals by zone
            int wantA = zone == "forest" ? 6 : zone == "farm" ? 9 : zone == "grass" ? 7 : zone == "beach" ? 5 : 3;
            for (int i = A.Count - 1; i >= 0; i--) if (A[i] == null) A.RemoveAt(i);
            if (A.Count < wantA + (Dog != null ? 1 : 0))
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(30f, 70f);
                float x = pp.x + Mathf.Cos(a) * r, z = pp.z + Mathf.Sin(a) * r;
                var sp = new Vector3(x, World.H(x, z) + 0.2f, z);
                string az = World.Zone(x, z);
                var lake = World.NearLake(sp, 25);
                if (lake != null && lake.gators && !World.InLake(x, z, 0))
                {
                    int g = 0; foreach (var an in A) if (an != null && an.kind == "alligator") g++;
                    if (g < 3) { Animal.Spawn(sp, "alligator"); return; }
                }
                if (ValidSpot(sp))
                {
                    string k = PickAnimal(az, World.NearRoad(x, z, 6));
                    if (k != null && !(k == "dog" && Dog != null)) Animal.Spawn(sp, k);
                }
            }
        }

        static string Pick(params string[] o) { return o[Random.Range(0, o.Length)]; }

        static string PickAnimal(string zone, bool road)
        {
            float r = Random.value;
            switch (zone)
            {
                case "forest": return r < 0.22f ? "deer" : r < 0.38f ? "rabbit" : r < 0.54f ? "squirrel" : r < 0.64f ? "raccoon" : r < 0.76f ? "boar" : r < 0.84f ? "snake" : r < 0.9f ? "lizard" : "crow";
                case "grass": return r < 0.25f ? "rabbit" : r < 0.4f ? "crow" : r < 0.52f ? "pigeon" : r < 0.66f ? "snake" : r < 0.8f ? "lizard" : r < 0.92f ? "deer" : "dog";
                case "farm": return r < 0.25f ? "cow" : r < 0.5f ? "sheep" : r < 0.75f ? "chicken" : r < 0.88f ? "crow" : "dog";
                case "beach": case "sea": return r < 0.8f ? "seagull" : "lizard";
                case "town": case "city": return r < 0.4f ? "pigeon" : r < 0.6f ? "crow" : r < 0.78f ? "raccoon" : r < 0.9f ? "dog" : "squirrel";
                case "mil": return r < 0.5f ? "crow" : r < 0.8f ? "rabbit" : "dog";
            }
            return Pick("crow", "rabbit");
        }

        /// <summary>A horde: a pack of walkers following a leader, heading for the player's area.</summary>
        public static void SpawnHorde(Vector3 pp, int count)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(95f, 120f);
                float x = pp.x + Mathf.Cos(a) * r, z = pp.z + Mathf.Sin(a) * r;
                var sp = new Vector3(x, World.H(x, z) + 0.2f, z);
                if (!ValidSpot(sp)) continue;
                var lead = Zombie.Spawn(sp, World.Zone(x, z));
                lead.isLeader = true; lead.state = ZState.Wander; lead.target = pp + new Vector3(Random.Range(-10f, 10f), 0, Random.Range(-10f, 10f));
                for (int i = 1; i < count; i++)
                {
                    var off = new Vector3(Random.Range(-6f, 6f), 0, Random.Range(-6f, 6f));
                    var q = sp + off; q.y = World.H(q.x, q.z) + 0.2f;
                    if (World.IsSea(q.x, q.z) || World.InLake(q.x, q.z, 1)) continue;
                    var m = Zombie.Spawn(q, World.Zone(q.x, q.z));
                    m.JoinHorde(lead, off); m.state = ZState.Wander;
                }
                string dir = Compass(sp - pp);
                if (Player.I != null) Player.I.Msg("Một đàn zombie (Horde) ~" + count + " con đang kéo tới từ hướng " + dir + "!");
                SFX.Play("groan", pp + (sp - pp).normalized * 25);
                return;
            }
        }

        static string Compass(Vector3 v)
        {
            float ang = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; if (ang < 0) ang += 360;
            string[] n = { "Bắc", "Đông Bắc", "Đông", "Đông Nam", "Nam", "Tây Nam", "Tây", "Tây Bắc" };
            return n[Mathf.RoundToInt(ang / 45f) % 8];
        }
    }

    // ===================================================== THROWABLES
    public class Projectile : MonoBehaviour
    {
        public string kind; public float dmg, radius; float fuse = 2.2f; bool done;

        public static void Throw(string kind, float dmg, float radius, Vector3 pos, Vector3 vel)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (kind == "knife" ? 0.15f : 0.25f);
            go.layer = 2;
            Color c = kind == "grenade" ? N.Hex("#3d4632") : kind == "fire" ? N.Hex("#8a5a2a") : kind == "flare" ? N.Hex("#c0392b") : N.Hex("#9a9a9a");
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat.Get(c, 0.4f);
            var rb = go.AddComponent<Rigidbody>();
            
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = vel;
#else
            rb.velocity = vel;
#endif
            rb.mass = 0.5f; rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var p = go.AddComponent<Projectile>();
            p.kind = kind; p.dmg = dmg; p.radius = radius;
        }

        void Update()
        {
            fuse -= Time.deltaTime;
            if (!done && fuse <= 0 && (kind == "grenade" || kind == "flare")) Trigger();
            if (fuse < -10) Destroy(gameObject);
        }

        void OnCollisionEnter(Collision c)
        {
            if (done) return;
            if (kind == "knife")
            {
                var d = c.collider.GetComponentInParent<IDamageable>();
                if (d != null) d.Damage(dmg, transform.position - transform.forward, false);
                done = true;
                Destroy(gameObject, 0.1f);
            }
            else if (kind == "fire") Trigger();
            else if (kind == "flare" && fuse > 1.2f) fuse = 0.6f;
        }

        void Trigger()
        {
            done = true;
            Vector3 p = transform.position;
            if (kind == "grenade")
            {
                var seen = new HashSet<IDamageable>();
                foreach (var col in Physics.OverlapSphere(p, radius))
                {
                    var d = col.GetComponentInParent<IDamageable>();
                    if (d != null && seen.Add(d)) d.Damage(dmg * (1 - (col.transform.position - p).magnitude / (radius * 1.3f)), p, false);
                }
                if (Player.I != null && (Player.I.Pos - p).magnitude < radius) Player.I.Hurt(40 * (1 - (Player.I.Pos - p).magnitude / radius), "Lựu đạn");
                Spawner.Noise(p, 90);
                Fx.Burst(p, new Color(1f, 0.6f, 0.2f), 6f, 0.5f);
                SFX.Play("boom", p);
                Destroy(gameObject);
            }
            else if (kind == "fire")
            {
                var go = new GameObject("FireZone");
                go.transform.position = new Vector3(p.x, World.H(p.x, p.z) + 0.2f, p.z);
                var f = go.AddComponent<FireZone>(); f.dps = dmg; f.radius = radius;
                Spawner.Noise(p, 30);
                SFX.Play("boom", p);
                Destroy(gameObject);
            }
            else if (kind == "flare")
            {
                var rb = GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
                gameObject.AddComponent<Flare>();
            }
        }
    }

    public class FireZone : MonoBehaviour
    {
        public float dps = 14, radius = 5, life = 7; Light l;
        void Start()
        {
            l = gameObject.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, 0.5f, 0.2f); l.range = radius * 3; l.intensity = 3;
            for (int i = 0; i < 10; i++)
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(f.GetComponent<Collider>());
                f.transform.SetParent(transform, false);
                var o = Random.insideUnitCircle * radius * 0.8f;
                f.transform.localPosition = new Vector3(o.x, 0.4f, o.y);
                f.transform.localScale = new Vector3(0.5f, Random.Range(0.6f, 1.4f), 0.5f);
                f.GetComponent<MeshRenderer>().sharedMaterial = Mat.Emissive(new Color(1f, 0.45f, 0.1f), new Color(1.5f, 0.5f, 0.05f));
            }
        }
        void Update()
        {
            life -= Time.deltaTime;
            l.intensity = 3 * Mathf.Clamp01(life) * (0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 8, 1));
            foreach (var col in Physics.OverlapSphere(transform.position, radius))
            {
                var z = col.GetComponent<Zombie>();
                if (z != null) { if (z.Alive && !z.Burning) z.Ignite(Random.Range(8f, 12f)); continue; }
                var d = col.GetComponent<IDamageable>();
                if (d != null) d.Damage(dps * Time.deltaTime, transform.position, false);
            }
            if (Player.I != null && !Player.I.InCar && (Player.I.Pos - transform.position).magnitude < radius * 0.7f) { Player.I.Hurt(8 * Time.deltaTime, null); Player.I.SetOnFire(3); }
            if (life <= 0) Destroy(gameObject);
        }
    }

    public class Flare : MonoBehaviour
    {
        public static Flare Active;
        float life = 60; Light l;
        void Start()
        {
            Active = this;
            l = gameObject.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.2f, 0.15f); l.range = 22; l.intensity = 4;
            GetComponent<MeshRenderer>().sharedMaterial = Mat.Emissive(new Color(1, 0.2f, 0.1f), new Color(2f, 0.2f, 0.1f));
        }
        void Update()
        {
            life -= Time.deltaTime;
            l.intensity = 4 * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 10, 0)) * Mathf.Clamp01(life / 5);
            if (life <= 0) { if (Active == this) Active = null; Destroy(gameObject); }
        }
    }

    /// <summary>Tiny one-shot visual effects.</summary>
    public static class Fx
    {
        static Material tracerMat;
        public static void Burst(Vector3 p, Color c, float size, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = p;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat.Emissive(c, c * 2f);
            var l = go.AddComponent<Light>(); l.color = c; l.range = size * 4; l.intensity = 6;
            Object.Destroy(go, life);
        }

        public static void Tracer(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.startWidth = 0.03f; lr.endWidth = 0.015f;
            if (tracerMat == null) tracerMat = Mat.Unlit(new Color(1f, 0.9f, 0.6f, 0.8f));
            lr.material = tracerMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, 0.06f);
        }
    }
}
