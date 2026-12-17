using System.Collections;
using UnityEngine;
using UnityEngine.XR;

namespace SpeechBubble
{
    /// <summary>Wires environment + speech + Fabiola's BubbleRaySelector so the whole thing can be tried.
    /// Keys: T = technique A (all objects) / B (speech-filtered), N = next layout, C = recenter,
    /// speech keys: see SpeechReceiver. Confirm: left trigger (headset) or left mouse click.
    /// This is NOT the trial manager: it only logs each selection to the console.</summary>
    [RequireComponent(typeof(StudyEnvironment), typeof(SpeechReceiver))]
    public class DemoRig : MonoBehaviour
    {
        public bool speechFilterOn = false;   // false = technique A, true = technique B

        StudyEnvironment _env;
        SpeechReceiver _speech;
        BubbleRaySelector _sel;
        int _layoutIdx = -1;
        float _trialStart;

        IEnumerator Start()
        {
            _env = GetComponent<StudyEnvironment>();
            _speech = GetComponent<SpeechReceiver>();

            yield return new WaitForSeconds(1f);   // let the headset pose settle (and XR report itself active)

            bool headset = XRSettings.isDeviceActive;
            _sel = gameObject.AddComponent<BubbleRaySelector>();
            _sel.useMouse = !headset;
            _sel.aimDistance = _env.radius;        // mouse mode: aim at the wall, not 15 m behind it
            if (headset)
            {
                // OVRCameraRig names its controller anchor "RightHandAnchor"; no Meta SDK type needed here.
                var anchor = GameObject.Find("RightHandAnchor");
                if (anchor != null) _sel.rayOrigin = anchor.transform;
                else Debug.LogWarning("[Demo] RightHandAnchor not found: add the Camera Rig (Meta XR Building Blocks).");
            }
            _sel.CandidateFilter = IsCandidate;
            _sel.Selected += OnSelected;

            NextTrial();
        }

        // Technique B: only objects matching the spoken word can be captured. Technique A: everything.
        bool IsCandidate(Selectable s)
        {
            if (!speechFilterOn || !_speech.FilterActive) return true;
            var so = s.GetComponent<StudyObject>();
            return so != null && _speech.Matches(so);
        }

        void NextTrial()
        {
            _layoutIdx = (_layoutIdx + 1) % _env.Layouts.Length;
            LoadCurrent();
        }

        void LoadCurrent()
        {
            _env.Build(_env.Layouts[_layoutIdx]);
            _speech.ClearFilter();
            _trialStart = Time.realtimeSinceStartup;
        }

        void OnSelected(Selectable s)
        {
            var so = s.GetComponent<StudyObject>();
            float t = Time.realtimeSinceStartup - _trialStart;
            Debug.Log($"[Demo] {(speechFilterOn ? "B" : "A")} {_env.Layouts[_layoutIdx].condition}: selected {s.name}, correct={so == _env.Target}, time={t:F2}s");
            NextTrial();
        }

        void Update()
        {
            if (_sel == null || _env.Objects.Count == 0) return;

            if (Input.GetKeyDown(KeyCode.T)) { speechFilterOn = !speechFilterOn; Debug.Log("[Demo] technique " + (speechFilterOn ? "B (speech filter)" : "A (no filter)")); }
            if (Input.GetKeyDown(KeyCode.N)) NextTrial();
            if (Input.GetKeyDown(KeyCode.C)) LoadCurrent();   // rebuilds around the current head pose

            var cur = _sel.Current;
            foreach (var o in _env.Objects)
                o.SetState(cur != null && o.Sel == cur ? ObjState.Captured
                         : IsCandidate(o.Sel) ? ObjState.Normal : ObjState.Dimmed);
        }

        // Status line visible in the editor's Game view (not in the headset).
        void OnGUI()
        {
            if (_speech == null) return;
            GUI.Label(new Rect(10, 10, 700, 24),
                $"Technique {(speechFilterOn ? "B speech filter" : "A no filter")} | filter: color={_speech.FilterColor} shape={_speech.FilterShape} | T switch, N next, C recenter");
        }
    }
}
