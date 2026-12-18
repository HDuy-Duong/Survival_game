using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MDW
{
    /// <summary>
    /// Development helper: renders the player from fixed angles into PNG contact sheets (ProjectFolder/DebugShots),
    /// used to check animation poses and how weapons sit in the hand. Started from the menu Monterey > Debug.
    /// </summary>
    public class DebugShots : MonoBehaviour
    {
        static DebugShots inst;
        static DebugShots I { get { if (inst == null) { inst = new GameObject("~DebugShots").AddComponent<DebugShots>(); DontDestroyOnLoad(inst.gameObject); } return inst; } }
        public static string Dir { get { return System.IO.Path.GetFullPath(Application.dataPath + "/../DebugShots"); } }
        const int Cell = 360;

        /// <summary>While set, the player plays this action in place (debug captures only).</summary>
        public static Act? Force;
        public static void Gait(string tag, Act act, float span = 1.2f, int frames = 8) { if (Player.I != null) I.StartCoroutine(I.GaitCo(tag, act, span, frames)); }
        public static void Views(string tag) { if (Player.I != null) I.StartCoroutine(I.ViewsCo(tag)); }
        public static void Weapons() { if (Player.I != null) I.StartCoroutine(I.WeaponsCo()); }

        /// <summary>Writes each weapon model as OBJ in its prefab-root space (exactly as Unity imports it).</summary>
        public static void DumpWeaponMeshes()
        {
            System.IO.Directory.CreateDirectory(Dir);
            foreach (var id in AssetLib.WeaponIds)
            {
                string file = AssetLib.WeaponFile(id);
                var prefab = Resources.Load<GameObject>("Models/Weapons/" + file);
                if (prefab == null) continue;
                var go = Instantiate(prefab); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                var sb = new System.Text.StringBuilder(); int off = 1;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh; if (m == null) continue;
                    sb.AppendLine("o " + mf.name);
                    foreach (var v in m.vertices) { var w = go.transform.InverseTransformPoint(mf.transform.TransformPoint(v)); sb.AppendLine("v " + w.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + w.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " " + w.z.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); }
                    var t = m.triangles;
                    for (int i = 0; i < t.Length; i += 3) sb.AppendLine("f " + (t[i] + off) + " " + (t[i + 1] + off) + " " + (t[i + 2] + off));
                    off += m.vertexCount;
                }
                System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "w_" + file + ".obj"), sb.ToString());
                DestroyImmediate(go);
            }
            Debug.Log("[MDW] weapon meshes dumped to " + Dir);
        }

        // camera directions relative to the player: front, right side, back, left side, 3/4 front-right
        static readonly float[] Yaws = { 0, 90, 180, 270, 35 };

        Texture2D Shot(Transform who, Vector3 target, float yaw, float pitch, float dist, float fov)
        {
            var go = new GameObject("~cam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 60f; cam.cullingMask = ~0;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
            Quaternion q = Quaternion.Euler(pitch, who.eulerAngles.y + 180 + yaw, 0);
            go.transform.position = target - q * Vector3.forward * dist;
            go.transform.rotation = q;
            var rt = RenderTexture.GetTemporary(Cell, Cell, 24);
            cam.targetTexture = rt; cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            Destroy(go);
            return tex;
        }

        static void Save(string name, List<Texture2D> cells, int cols)
        {
            int rows = (cells.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * Cell, rows * Cell, TextureFormat.RGB24, false);
            for (int i = 0; i < cells.Count; i++)
            {
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels(cx * Cell, cy * Cell, Cell, Cell, cells[i].GetPixels());
                Destroy(cells[i]);
            }
            sheet.Apply();
            System.IO.Directory.CreateDirectory(Dir);
            string path = System.IO.Path.Combine(Dir, name + ".png");
            System.IO.File.WriteAllBytes(path, sheet.EncodeToPNG());
            Destroy(sheet);
            Debug.Log("[MDW] debug shot saved: " + path);
        }

        IEnumerator GaitCo(string tag, Act act, float span, int frames)
        {
            while (Time.timeScale == 0) yield return null;
            Force = act;
            for (int i = 0; i < 60; i++) yield return null;
            var p = Player.I; var rig = p.rig;
            var cells = new List<Texture2D>();
            var rows = new List<Texture2D>[3] { new List<Texture2D>(), new List<Texture2D>(), new List<Texture2D>() };
            for (int f = 0; f < frames; f++)
            {
                yield return new WaitForEndOfFrame();
                Vector3 c = rig.transform.position + Vector3.up * 0.95f;
                rows[0].Add(Shot(rig.transform, c, 0, 5, 2.8f, 45));
                rows[1].Add(Shot(rig.transform, c, 90, 5, 2.8f, 45));
                rows[2].Add(Shot(rig.transform, c, 180, 5, 2.8f, 45));
                for (float t = 0; t < span / frames; t += Time.unscaledDeltaTime) yield return null;
            }
            Force = null;
            foreach (var r in rows) cells.AddRange(r);
            Save("gait_" + act + "_" + tag, cells, frames);
        }

        IEnumerator ViewsCo(string tag)
        {
            while (Time.timeScale == 0) yield return null;
            yield return new WaitForEndOfFrame();
            var p = Player.I; var rig = p.rig;
            var cells = new List<Texture2D>();
            Vector3 c = rig.transform.position + Vector3.up * 0.95f;
            foreach (var y in Yaws) cells.Add(Shot(rig.transform, c, y, 5, 2.8f, 45));
            Vector3 h = rig.hand != null ? rig.hand.position : c;
            foreach (var y in Yaws) cells.Add(Shot(rig.transform, h, y, 10, 0.9f, 45));
            Vector3 hd = rig.head != null ? rig.head.position + Vector3.up * 0.08f : c + Vector3.up * 0.7f;
            foreach (var y in Yaws) cells.Add(Shot(rig.transform, hd, y, -25, 0.75f, 45));
            Vector3 ft = rig.transform.position + Vector3.up * 0.12f;
            foreach (var y in Yaws) cells.Add(Shot(rig.transform, ft, y, 2, 1.1f, 45));
            Body z = null; float bd = 1e9f;
            foreach (var b in FindObjectsByType<Body>(FindObjectsSortMode.None))
                if (b != rig && b.Skinned) { float d = (b.transform.position - rig.transform.position).sqrMagnitude; if (d < bd) { bd = d; z = b; } }
            if (z != null)
            {
                Vector3 zc = z.transform.position + Vector3.up * 0.95f;
                foreach (var y in Yaws) cells.Add(Shot(z.transform, zc, y, 5, 2.8f, 45));
                Vector3 zh = z.head != null ? z.head.position + Vector3.up * 0.08f : zc + Vector3.up * 0.7f;
                foreach (var y in Yaws) cells.Add(Shot(z.transform, zh, y, -25, 0.75f, 45));
            }
            Save("views_" + tag, cells, Yaws.Length);
        }

        IEnumerator WeaponsCo()
        {
            var p = Player.I; var rig = p.rig;
            var old = p.inv.Weapon; string oldId = old != null ? old.id : null;
            if (old != null) p.inv.Unequip("weapon");
            var ids = new List<string>(AssetLib.WeaponIds);
            var cells = new List<Texture2D>();
            while (Time.timeScale == 0) yield return null;
            Force = Act.Idle;
            foreach (var id in ids)
            {
                var s = ItemStack.New(id, 1);
                if (s == null || s.Def == null) continue;
                p.inv.Add(s);
                p.inv.Equip(s, "weapon");
                for (int i = 0; i < 50; i++) yield return null;
                yield return new WaitForEndOfFrame();
                Vector3 c = rig.transform.position + Vector3.up * 0.95f;
                Vector3 h = rig.hand != null ? rig.hand.position : c;
                cells.Add(Shot(rig.transform, c, 35, 5, 2.6f, 45));
                cells.Add(Shot(rig.transform, h, 0, 5, 1.1f, 45));
                cells.Add(Shot(rig.transform, h, 90, 5, 1.1f, 45));
                cells.Add(Shot(rig.transform, h, 270, 5, 1.1f, 45));
                p.inv.Unequip("weapon"); p.inv.Remove(id, 1);
            }
            Force = null;
            if (oldId != null) { var o = p.inv.Find(oldId); if (o != null) p.inv.Equip(o, "weapon"); }
            Save("weapons", cells, 8);
            var txt = new System.Text.StringBuilder();
            for (int i = 0; i < ids.Count; i++) txt.AppendLine((i / 2 + 1) + "." + (i % 2 == 0 ? "L" : "R") + " " + ids[i]);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Dir, "weapons.txt"), txt.ToString());
        }
    }
}
