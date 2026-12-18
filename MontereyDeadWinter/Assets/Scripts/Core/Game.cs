using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MDW
{
    public static class Compat
    {
        public static T[] FindAll<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            return Object.FindObjectsOfType<T>();
#endif
        }
    }

    /// <summary>Creates the whole demo at runtime: just press Play in any scene.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Go()
        {
            if (Compat.FindAll<Game>().Length == 0) new GameObject("MontereyGame").AddComponent<Game>();
        }
    }

    public class Game : MonoBehaviour
    {
        public static Game I;
        public bool started;
        public int kills;
        public Player player;

        void Awake()
        {
            I = this;
            World.TestMap = PlayerPrefs.GetInt("MDW_TestMap", 0) == 1;
            Interactable.All.Clear(); Spawner.ResetAll(); Bld.All.Clear(); Props.Footprints.Clear(); Props.Statics.Clear(); Flare.Active = null;
            Application.targetFrameRate = 120;
            QualitySettings.shadowDistance = 80;
            QualitySettings.shadows = ShadowQuality.All;

            Light sun = null;
            foreach (var l in Compat.FindAll<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null) { sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; }
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.6f;

            var cam = Camera.main;
            if (cam == null) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            cam.clearFlags = CameraClearFlags.SolidColor;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.skybox = null;

            var worldRoot = new GameObject("World").transform;
            worldRoot.SetParent(transform, false);
            World.Build(worldRoot);
            var veg = new GameObject("Vegetation").AddComponent<Vegetation>();
            veg.transform.SetParent(transform, false);
            veg.Build();

            var dn = gameObject.AddComponent<DayNight>();
            dn.sun = sun; dn.cam = cam;
            gameObject.AddComponent<Spawner>();
            gameObject.AddComponent<GameUI>();
            var sg = new GameObject("Rain"); sg.transform.SetParent(transform, false); sg.AddComponent<Rain>();
            SFX.Init();
            var wind = new GameObject("Wind").AddComponent<AudioSource>();
            wind.transform.SetParent(transform, false);
            wind.clip = SFX.Wind(); wind.loop = true; wind.volume = 0.12f; wind.spatialBlend = 0; wind.Play();

            var pg = new GameObject("Player");
            pg.transform.SetParent(transform, false);
            player = pg.AddComponent<Player>();
            var s = World.Start;
            player.Init(new Vector3(s.x, World.H(s.x, s.y) + 0.6f, s.y - 1.5f));
        }

        public void StartGame() { started = true; }

        public void Restart(bool start = true)
        {
            foreach (var z in Spawner.Z.ToArray()) if (z != null) Destroy(z.gameObject);
            foreach (var a in Spawner.A.ToArray()) if (a != null) Destroy(a.gameObject);
            foreach (var i in Interactable.All.ToArray()) if (i != null) Destroy(i.gameObject);
            foreach (var p in Compat.FindAll<Projectile>()) Destroy(p.gameObject);
            foreach (var f in Compat.FindAll<FireZone>()) Destroy(f.gameObject);
            foreach (var f in Compat.FindAll<Flare>()) Destroy(f.gameObject);
            foreach (var z in Compat.FindAll<Zombie>()) Destroy(z.gameObject);
            var cam = Camera.main;
            if (cam != null) foreach (var l in cam.GetComponentsInChildren<Light>()) Destroy(l.gameObject);
            Destroy(gameObject);
            var g = new GameObject("MontereyGame").AddComponent<Game>();
            g.started = start;
        }
    }

    /// <summary>Day/night cycle for the normal coastal climate: blue sky, warm sun, morning marine fog, passing rain showers.</summary>
    public class DayNight : MonoBehaviour
    {
        public static DayNight I;
        public const float DayLengthSec = 720f;
        public static float HoursPerSecond { get { return 24f / DayLengthSec; } }
        public float hours = 8.5f; public int day = 1;
        public void Skip(float h) { hours += h; while (hours >= 24) { hours -= 24; day++; } }
        public Light sun; public Camera cam;
        public float Rain { get; private set; }
        public float Storm { get { return Rain; } }
        public bool Raining { get { return Rain > 0.25f; } }
        /// <summary>Mist (Gameplay note: -25% vision): the Monterey morning marine fog and drifting fog banks.</summary>
        public bool Mist { get { return marineNow > 0.45f || fogBank > 0.45f; } }
        float marineNow, fogBank, fogTarget, fogT = 300f;
        public bool IsNight { get { return hours < 6.2f || hours > 19.3f; } }
        public float Night01 { get { return 1f - Mathf.Clamp01(Mathf.Min(N.SStep(5.5f, 7.8f, hours), 1f - N.SStep(17.2f, 19.8f, hours))); } }
        Material sky; float rainTarget, rainT = 200f;

        void Awake()
        {
            I = this;
            var sh = Shader.Find("Skybox/Procedural");
            if (sh != null)
            {
                sky = new Material(sh);
                sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_AtmosphereThickness", 0.85f);
                RenderSettings.skybox = sky;
            }
        }

        void Update()
        {
            if (Game.I != null && Game.I.started)
            {
                hours += Time.deltaTime * HoursPerSecond;
                if (hours >= 24) { hours -= 24; day++; if (GameUI.I != null) GameUI.I.Msg("Ngày " + day + " bắt đầu. Bạn vẫn còn sống."); }
                // passing showers: dry most of the time, a rain spell every few in-game hours
                rainT -= Time.deltaTime;
                if (rainT <= 0)
                {
                    bool start = rainTarget <= 0 && Random.value < 0.45f;
                    rainTarget = start ? Random.Range(0.45f, 1f) : 0f;
                    rainT = start ? Random.Range(90f, 200f) : Random.Range(150f, 320f);
                    if (start && GameUI.I != null) GameUI.I.Msg("Trời bắt đầu mưa. Trải Plastic sheeting ngoài trời để hứng nước sạch.");
                }
            }
            Rain = Mathf.MoveTowards(Rain, rainTarget, Time.deltaTime * 0.03f);
            float n = Night01;
            float marine = N.SStep(4.5f, 6.5f, hours) * (1 - N.SStep(8.5f, 11f, hours)); // Monterey morning fog
            if (Game.I != null && Game.I.started)
            {
                fogT -= Time.deltaTime;
                if (fogT <= 0) { bool start = fogTarget <= 0 && Random.value < 0.35f; fogTarget = start ? Random.Range(0.6f, 1f) : 0; fogT = start ? Random.Range(60f, 150f) : Random.Range(200f, 400f); if (start && GameUI.I != null) GameUI.I.Msg("Sương mù kéo đến: tầm nhìn giảm."); }
            }
            fogBank = Mathf.MoveTowards(fogBank, fogTarget, Time.deltaTime * 0.02f);
            marine = Mathf.Max(marine, fogBank);
            marineNow = marine;
            if (sun != null)
            {
                float az = Mathf.Lerp(100f, 260f, Mathf.Repeat((hours - 6f) / 12f, 1f));
                float el = Mathf.Lerp(48f, 6f, Mathf.Abs(hours - 13f) / 7f);
                sun.transform.rotation = Quaternion.Euler(n > 0.5f ? 40f : Mathf.Max(8f, el), az, 0);
                sun.intensity = Mathf.Lerp(1.15f, 0.12f, n) * (1 - Rain * 0.45f) * (1 - marine * 0.25f);
                float golden = 1 - Mathf.Clamp01(Mathf.Min(Mathf.Abs(hours - 7.2f), Mathf.Abs(hours - 18.3f)) / 1.6f);
                Color day = Color.Lerp(new Color(1f, 0.96f, 0.86f), new Color(1f, 0.74f, 0.5f), golden);
                sun.color = Color.Lerp(day, new Color(0.55f, 0.65f, 0.95f), n);
            }
            Color skyC = Color.Lerp(new Color(0.6f, 0.72f, 0.86f), new Color(0.07f, 0.09f, 0.14f), n);
            skyC = Color.Lerp(skyC, new Color(0.5f, 0.53f, 0.57f) * (1 - n * 0.8f), Rain * 0.7f);
            RenderSettings.ambientSkyColor = skyC;
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.55f, 0.58f, 0.56f), new Color(0.05f, 0.06f, 0.09f), n);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.42f, 0.4f, 0.34f), new Color(0.04f, 0.05f, 0.06f), n);
            Color fog = Color.Lerp(new Color(0.72f, 0.8f, 0.88f), new Color(0.07f, 0.09f, 0.12f), n);
            fog = Color.Lerp(fog, new Color(0.78f, 0.8f, 0.82f) * (1 - n * 0.85f), Mathf.Max(marine, Rain * 0.8f));
            RenderSettings.fogColor = fog;
            float vis = Player.I != null && !Player.I.dead ? Player.I.Vision : 1f;
            // Vision: being stunned or in the mist closes the view in (denser fog)
            RenderSettings.fogDensity = (Mathf.Lerp(0.0042f, 0.012f, n) + marine * 0.012f + Rain * 0.008f) / (vis * vis);
            if (cam != null)
            {
                cam.backgroundColor = fog;
                cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            }
            if (sky != null)
            {
                sky.SetColor("_SkyTint", Color.Lerp(new Color(0.45f, 0.55f, 0.7f), new Color(0.5f, 0.5f, 0.5f), Rain));
                sky.SetColor("_GroundColor", fog);
                sky.SetFloat("_Exposure", Mathf.Lerp(1.25f, 0.08f, n) * (1 - Rain * 0.45f));
            }
        }

        public string TimeText(bool exact)
        {
            if (exact) { int h = (int)hours, m = (int)((hours - h) * 60); return h.ToString("00") + ":" + m.ToString("00"); }
            if (hours < 5) return "Nửa đêm"; if (hours < 8) return "Rạng sáng"; if (hours < 11) return "Buổi sáng"; if (hours < 14) return "Buổi trưa";
            if (hours < 17) return "Buổi chiều"; if (hours < 20) return "Chạng vạng"; return "Ban đêm";
        }
    }

    /// <summary>Rain showers that follow the camera, with a rain sound.</summary>
    public class Rain : MonoBehaviour
    {
        ParticleSystem ps; AudioSource au;
        void Start()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 1.4f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            main.maxParticles = 9000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.55f);
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50, 1, 50);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.8f); vel.y = new ParticleSystem.MinMaxCurve(-17f, -14f); vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Low;
            var r = GetComponent<ParticleSystemRenderer>();
            r.material = Mat.Unlit(new Color(0.75f, 0.8f, 0.9f, 0.55f));
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            au = gameObject.AddComponent<AudioSource>();
            au.clip = SFX.RainLoop(); au.loop = true; au.volume = 0; au.spatialBlend = 0; au.Play();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || ps == null) return;
            transform.position = cam.transform.position + Vector3.up * 16f + cam.transform.forward * 8f;
            float rain = DayNight.I != null ? DayNight.I.Rain : 0;
            var em = ps.emission; em.rateOverTime = rain < 0.05f ? 0 : 1200 + rain * 4500;
            au.volume = rain * 0.45f;
        }
    }

    /// <summary>Procedurally synthesized sound effects (no audio assets needed).</summary>
    public static class SFX
    {
        static Dictionary<string, AudioClip> clips;
        const int SR = 22050;
        static System.Random rnd = new System.Random(5);

        static float Noise() { return (float)rnd.NextDouble() * 2f - 1f; }

        static AudioClip Make(string name, float len, System.Func<float, float, float> f)
        {
            int n = (int)(len * SR);
            var data = new float[n];
            float lp = 0;
            for (int i = 0; i < n; i++) { float t = i / (float)SR; lp = f(t, lp); data[i] = Mathf.Clamp(lp, -1, 1); }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        public static void Init()
        {
            if (clips != null) return;
            clips = new Dictionary<string, AudioClip>();
            clips["gun"] = Make("gun", 0.45f, (t, y) => y + (Noise() * Mathf.Exp(-t * 14f) - y) * 0.55f);
            clips["boom"] = Make("boom", 1.4f, (t, y) => y + (Noise() * Mathf.Exp(-t * 3.5f) * 1.4f - y) * 0.08f);
            clips["hit"] = Make("hit", 0.18f, (t, y) => (Mathf.Sin(t * 2 * Mathf.PI * 85f) * 0.8f + Noise() * 0.35f) * Mathf.Exp(-t * 28f));
            clips["swing"] = Make("swing", 0.22f, (t, y) => y + (Noise() * Mathf.Sin(t / 0.22f * Mathf.PI) * 0.4f - y) * 0.2f);
            clips["groan"] = Make("groan", 1.3f, (t, y) => y + ((Mathf.Repeat(t * (70f + 8f * Mathf.Sin(t * 9f)), 1f) * 2f - 1f) * 0.35f * Mathf.Sin(t / 1.3f * Mathf.PI) - y) * 0.12f);
            clips["hurt"] = Make("hurt", 0.3f, (t, y) => Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(220f, 120f, t / 0.3f)) * 0.5f * Mathf.Exp(-t * 9f));
            clips["click"] = Make("click", 0.05f, (t, y) => Noise() * Mathf.Exp(-t * 120f) * 0.6f);
            clips["eat"] = Make("eat", 0.4f, (t, y) => Noise() * 0.25f * Mathf.Abs(Mathf.Sin(t * 40f)) * Mathf.Exp(-t * 4f));
            clips["step"] = Make("step", 0.12f, (t, y) => y + (Noise() * Mathf.Exp(-t * 35f) * 0.6f - y) * 0.35f);
            clips["chop"] = Make("chop", 0.25f, (t, y) => (Noise() * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * 140f) * 0.5f) * Mathf.Exp(-t * 20f));
            clips["flap"] = Make("flap", 0.5f, (t, y) => Noise() * 0.35f * Mathf.Abs(Mathf.Sin(t * 45f)) * Mathf.Exp(-t * 5f));
            clips["bark"] = Make("bark", 0.35f, (t, y) => (Mathf.Repeat(t * Mathf.Lerp(420f, 260f, t / 0.15f), 1f) * 2f - 1f) * 0.45f * (t < 0.15f ? 1f : t > 0.2f && t < 0.33f ? 0.8f : 0f) * Mathf.Exp(-t * 3f));
            clips["bow"] = Make("bow", 0.3f, (t, y) => Mathf.Sin(t * 2 * Mathf.PI * 260f) * 0.4f * Mathf.Exp(-t * 14f));
        }

        public static AudioClip Wind()
        {
            float len = 8f;
            return Make("wind", len, (t, y) => y + (Noise() * (0.35f + 0.25f * Mathf.Sin(t / len * Mathf.PI * 2f * 2f)) * Mathf.Min(1f, Mathf.Min(t, len - t) * 2f) - y) * 0.025f);
        }

        public static AudioClip RainLoop()
        {
            float len = 6f;
            return Make("rain", len, (t, y) => y + (Noise() * 0.5f * Mathf.Min(1f, Mathf.Min(t, len - t) * 3f) - y) * 0.45f);
        }

        public static void Play(string name, Vector3 pos, float vol = 1f)
        {
            if (clips == null) Init();
            AudioClip c;
            if (clips.TryGetValue(name, out c)) AudioSource.PlayClipAtPoint(c, pos, vol * 0.7f);
        }
    }
}
