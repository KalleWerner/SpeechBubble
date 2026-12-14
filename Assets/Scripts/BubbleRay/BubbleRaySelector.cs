using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;

// Bubble-cursor style selection. Everything it needs (ray, bubble, input) is
// created automatically when the optional fields are left empty.
public class BubbleRaySelector : MonoBehaviour
{
    [Header("Optional: created automatically when empty")]
    public Transform rayOrigin;              //  VR controller
    public Transform bubble;                 // sphere WITHOUT a collider
    public InputActionReference selectAction;

    [Header("Selection")]
    public LayerMask selectableLayer = ~0;
    public float maxDistance = 30f;
    public float maxBubbleRadius = 2f;
    public float startQueryRadius = 0.25f;

    [Header("Mouse simulation of a controller")]
    public bool useMouse = true;
    public float aimDistance = 15f;
    public Vector3 handOffset = new Vector3(0.35f, -0.3f, 0.4f); // camera space

    [Header("Visuals")]
    public Color rayColor = new Color(1f, 1f, 1f, 0.8f);
    public Color rayHitColor = new Color(0.3f, 1f, 0.4f, 1f);
    public Color bubbleColor = new Color(0.3f, 0.6f, 1f, 0.25f);

    [Header("Debug")]
    public bool verifyWithBruteForce;        // slow, for testing only

    public Selectable Current => current;

    // INTEGRATION: speech filter hook. When set, objects for which it returns false are ignored.
    public Func<Selectable, bool> CandidateFilter;
    // INTEGRATION: raised when the user confirms the captured object.
    public event Action<Selectable> Selected;

    Collider[] hits = new Collider[256];
    Selectable current;
    LineRenderer line;
    InputAction action;
    bool ownsAction, ready;
    Camera cam;

    void Start()
    {
        if (rayOrigin == null) rayOrigin = new GameObject("RayOrigin").transform;
        if (bubble == null) bubble = CreateBubble();

        line = rayOrigin.gameObject.AddComponent<LineRenderer>();
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.widthMultiplier = 0.02f;
        line.material = MakeMaterial(Color.white);

        if (selectAction != null) action = selectAction.action;
        else
        {
            action = new InputAction("Select", InputActionType.Button);
            action.AddBinding("<Mouse>/leftButton");
            action.AddBinding("<XRController>{LeftHand}/triggerPressed"); // INTEGRATION: point with the right hand, confirm with the left trigger
            ownsAction = true;
        }
        action.Enable();
        ready = true;
    }

    void OnEnable() { if (ready) action.Enable(); }

    void OnDisable()
    {
        if (!ready) return;
        SetCurrent(null);
        bubble.gameObject.SetActive(false);
        if (ownsAction) action.Disable();
    }

    Transform CreateBubble()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Bubble";
        go.layer = 2; // Ignore Raycast
        Destroy(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = MakeMaterial(bubbleColor);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    static Material MakeMaterial(Color c)
    {
        // Sprites/Default is unlit, transparent and works in every render pipeline.
        Shader s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
        return new Material(s) { color = c };
    }

    void AimWithMouse()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || Mouse.current == null) return;
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        Vector3 target = ray.GetPoint(aimDistance);
        Vector3 hand = cam.transform.TransformPoint(handOffset); // virtual controller
        rayOrigin.SetPositionAndRotation(hand, Quaternion.LookRotation(target - hand));
    }

    void Update()
    {
        if (!ready) return;
        if (useMouse) AimWithMouse();

        Vector3 o = rayOrigin.position;
        Vector3 d = rayOrigin.forward;

        Profiler.BeginSample("BubbleQuery");
        Selectable best = FindBest(o, d, out float dist, out float perp, out float t);
        Profiler.EndSample();

        if (verifyWithBruteForce) Verify(o, d, best, dist);

        bubble.gameObject.SetActive(best != null);
        Vector3 end = o + d * maxDistance;
        if (best != null)
        {
            end = o + d * t;
            bubble.position = end;
            bubble.localScale = Vector3.one * (Mathf.Max(perp + best.Radius, 0.05f) * 2f);
        }

        line.SetPosition(0, o);
        line.SetPosition(1, end);
        line.startColor = line.endColor = best != null ? rayHitColor : rayColor;

        SetCurrent(best);

        if (current != null && action.WasPressedThisFrame())
        {
            current.OnSelected();
            Selected?.Invoke(current); // INTEGRATION
        }
    }

    // Search a thin capsule first and widen it only if nothing is close enough.
    Selectable FindBest(Vector3 o, Vector3 d, out float bestDist, out float bestPerp, out float bestT)
    {
        Vector3 end = o + d * maxDistance;
        float q = Mathf.Clamp(startQueryRadius, 0.01f, Mathf.Max(maxBubbleRadius, 0.01f));

        while (true)
        {
            int count = Query(o, end, q);
            Selectable best = null;
            bestDist = float.MaxValue;
            bestPerp = bestT = 0f;

            for (int i = 0; i < count; i++)
            {
                if (!Selectable.ByCollider.TryGetValue(hits[i], out Selectable s)) continue;
                if (CandidateFilter != null && !CandidateFilter(s)) continue; // INTEGRATION

                Vector3 toObj = s.transform.position - o;
                float t = Vector3.Dot(toObj, d);
                if (t < 0f || t > maxDistance) continue;

                float perp = Vector3.Cross(d, toObj).magnitude;
                float dist = perp - s.Radius;
                if (dist < bestDist) { best = s; bestDist = dist; bestPerp = perp; bestT = t; }
            }

            // Anything outside the capsule is farther than q, so this winner is final.
            if (best != null && bestDist <= q) return best;
            if (q >= maxBubbleRadius) { bestDist = float.MaxValue; return null; }
            q = Mathf.Min(q * 2f, maxBubbleRadius);
        }
    }

    int Query(Vector3 a, Vector3 b, float radius)
    {
        while (true)
        {
            int count = Physics.OverlapCapsuleNonAlloc(
                a, b, radius, hits, selectableLayer, QueryTriggerInteraction.Collide);
            if (count < hits.Length) return count;
            Array.Resize(ref hits, hits.Length * 2); // buffer was full: grow and retry
        }
    }

    void SetCurrent(Selectable next)
    {
        if (next == current) return;
        if (current != null) current.SetHighlighted(false);
        if (next != null) next.SetHighlighted(true);
        current = next;
    }

    void Verify(Vector3 o, Vector3 d, Selectable fast, float fastDist)
    {
        float slow = float.MaxValue;
        foreach (Selectable s in Selectable.ByCollider.Values)
        {
            if (((1 << s.gameObject.layer) & selectableLayer.value) == 0) continue;
            if (CandidateFilter != null && !CandidateFilter(s)) continue; // INTEGRATION
            Vector3 toObj = s.transform.position - o;
            float t = Vector3.Dot(toObj, d);
            if (t < 0f || t > maxDistance) continue;
            slow = Mathf.Min(slow, Vector3.Cross(d, toObj).magnitude - s.Radius);
        }

        bool expected = slow <= maxBubbleRadius;
        if (expected != (fast != null) || (expected && Mathf.Abs(slow - fastDist) > 0.001f))
            Debug.LogWarning($"Mismatch: brute force {slow}, optimized {(fast != null ? fastDist : -999f)}");
    }
}
