using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpeechBubble
{
    // ---- Layout file contract (Jules' generator writes this; see README) ----
    // Positions are ANGULAR (degrees, seen from the participant's head), so ring distances are exact.
    [Serializable] public class LayoutObject { public string shape; public string color; public float az; public float el; public float size; }   // size in degrees, 0 = default
    [Serializable] public class HomeSpot { public float az; public float el; public float size = 2f; }
    // rho, ID, A: the Fitts parameters of the layout (informative, also written to the log). A > 0 means "show the home spot".
    [Serializable] public class Layout { public string id; public string condition; public float rho; public int ID; public float A; public int target; public HomeSpot home; public LayoutObject[] objects; }
    [Serializable] public class LayoutSet { public float radius = 2f; public float sizeDeg = 2f; public Layout[] layouts; }

    /// <summary>The "wall": objects placed on a sphere around the participant's head, grey background, target cue.</summary>
    public class StudyEnvironment : MonoBehaviour
    {
        [Header("Geometry")]
        public float radius = 2f;            // distance head -> objects (m)
        public float objectSizeDeg = 2f;     // default angular width (used when a layout object has no size)
        public float cueScale = 1.3f;        // cue ring diameter / target size
        public Color background = new Color(0.62f, 0.62f, 0.62f);   // grey (white = Color.white)

        [Header("Layouts")]
        public string layoutFile = "layouts.json";   // in Assets/StreamingAssets

        public readonly List<StudyObject> Objects = new List<StudyObject>();
        public StudyObject Target { get; private set; }
        public Layout[] Layouts { get; private set; }
        public Vector3 Center { get; private set; }
        public Quaternion Frame { get; private set; } = Quaternion.identity;

        Transform _root;
        GameObject _cue, _home;

        void Awake()
        {
            _root = new GameObject("Objects").transform;
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background; }
            LoadLayouts();
        }

        /// <summary>Puts the sphere center at the current head position and aligns the wall with where the head looks.</summary>
        public void Recenter()
        {
            var cam = Camera.main.transform;
            Center = cam.position;
            Frame = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);
        }

        public void LoadLayouts()
        {
            string path = Path.Combine(Application.streamingAssetsPath, layoutFile);
            if (File.Exists(path))
            {
                var set = JsonUtility.FromJson<LayoutSet>(File.ReadAllText(path));
                if (set.radius > 0f) radius = set.radius;
                if (set.sizeDeg > 0f) objectSizeDeg = set.sizeDeg;
                Layouts = set.layouts;
                Debug.Log($"[Env] {Layouts.Length} layouts loaded from {path}");
            }
            else
            {
                Debug.LogWarning($"[Env] {path} not found: using random placeholder layouts (no ring control).");
                Layouts = new Layout[5];
                for (int i = 0; i < Layouts.Length; i++) Layouts[i] = Placeholder(i);
            }
        }

        public void Build(Layout layout)
        {
            Clear();
            Recenter();
            for (int i = 0; i < layout.objects.Length; i++)
            {
                var lo = layout.objects[i];
                float size = AngleToSize(lo.size > 0f ? lo.size : objectSizeDeg);
                var color = ParseColor(lo.color);
                var shape = ParseShape(lo.shape);
                Vector3 dir = Frame * Quaternion.Euler(-lo.el, lo.az, 0f) * Vector3.forward;

                var go = new GameObject($"Obj{i}_{color}{shape}");
                go.transform.SetParent(_root, false);
                go.transform.position = Center + dir * radius;
                go.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);   // local +Z faces the participant
                var so = go.AddComponent<StudyObject>();
                so.Init(i, color, shape, size, background);
                so.AzimuthDeg = lo.az; so.ElevationDeg = lo.el;
                Objects.Add(so);
            }
            Target = Objects[Mathf.Clamp(layout.target, 0, Objects.Count - 1)];
            ShowCue(Target, Target.transform.localScale.x);
            if (layout.A > 0f && layout.home != null) ShowHome(layout.home);
        }

        float AngleToSize(float deg) { return 2f * radius * Mathf.Tan(deg * 0.5f * Mathf.Deg2Rad); }

        Vector3 WallPoint(float az, float el)
        {
            return Center + Frame * Quaternion.Euler(-el, az, 0f) * Vector3.forward * radius;
        }

        public void Clear()
        {
            foreach (var o in Objects) if (o != null) Destroy(o.gameObject);
            Objects.Clear();
            Target = null;
            if (_cue != null) Destroy(_cue);
            if (_home != null) Destroy(_home);
        }

        // White disc where the ray rests before a trial (the Fitts "home" position). Not selectable.
        void ShowHome(HomeSpot h)
        {
            _home = new GameObject("Home");
            Vector3 p = WallPoint(h.az, h.el);
            _home.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Center - p, Vector3.up));
            _home.AddComponent<MeshFilter>().sharedMesh = ShapeFactory.Get(ObjShape.Sphere);
            _home.AddComponent<MeshRenderer>().sharedMaterial = ShapeFactory.MakeMaterial(Color.white);
            float s = AngleToSize(h.size > 0f ? h.size : 2f);
            _home.transform.localScale = new Vector3(s, s, s * 0.05f);
        }

        // Thin black ring around the target (smaller than the gap to the closest neighbours).
        void ShowCue(StudyObject t, float size)
        {
            _cue = new GameObject("TargetCue");
            // slightly behind the objects, so close neighbours are drawn over it instead of clashing with it
            Vector3 behind = (t.transform.position - Center).normalized * 0.01f;
            _cue.transform.SetPositionAndRotation(t.transform.position + behind, t.transform.rotation);
            _cue.AddComponent<MeshFilter>().sharedMesh = ShapeFactory.Ring;
            _cue.AddComponent<MeshRenderer>().sharedMaterial = ShapeFactory.MakeMaterial(Color.black);
            _cue.transform.localScale = Vector3.one * size * cueScale;
        }

        // ------------------------------------------------------------------ parsing
        public static ObjColor ParseColor(string s)
        {
            ObjColor c;
            if (Enum.TryParse(s, true, out c)) return c;
            throw new ArgumentException("Unknown color: " + s);
        }

        public static ObjShape ParseShape(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "sphere": case "circle":   return ObjShape.Sphere;
                case "cube":   case "square":   return ObjShape.Cube;
                case "pyramid": case "triangle": return ObjShape.Pyramid;
                case "torus":  case "donut":    return ObjShape.Torus;
            }
            throw new ArgumentException("Unknown shape: " + s);
        }

        // ------------------------------------------------------------------ placeholder layout
        // ONLY so the scene shows something before the real generator exists.
        static Layout Placeholder(int seed)
        {
            var rng = new System.Random(seed);
            var list = new List<LayoutObject>();
            var tc = rng.Next(4); var ts = rng.Next(4);
            list.Add(new LayoutObject { color = ((ObjColor)tc).ToString(), shape = ((ObjShape)ts).ToString(), az = 0f, el = 0f });
            int guard = 0;
            while (list.Count < 30 && guard++ < 5000)
            {
                float az = (float)(rng.NextDouble() * 70 - 35), el = (float)(rng.NextDouble() * 40 - 20);
                bool ok = true;
                foreach (var o in list)
                    if (Mathf.Sqrt((o.az - az) * (o.az - az) + (o.el - el) * (o.el - el)) < 4f) { ok = false; break; }
                if (!ok) continue;
                int c = rng.Next(4), s = rng.Next(4);
                if (c == tc && s == ts) continue;   // nothing identical to the target
                list.Add(new LayoutObject { color = ((ObjColor)c).ToString(), shape = ((ObjShape)s).ToString(), az = az, el = el });
            }
            return new Layout { id = "placeholder" + seed, condition = "random", target = 0, objects = list.ToArray() };
        }
    }
}
