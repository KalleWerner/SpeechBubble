using UnityEngine;

// Drop this on ONE empty GameObject in an empty scene and press Play.
// It builds the camera, light, thousands of targets and the selector.
public class BubbleDemo : MonoBehaviour
{
    public int count = 1000;
    public Vector3 area = new Vector3(25f, 12f, 20f);
    public float distanceFromCamera = 15f;

    BubbleRaySelector selector;

    void Start()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            camGo.transform.position = new Vector3(0f, 1f, 0f);
        }
        if (FindFirstObjectByType<Light>() == null)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.type = LightType.Directional;
            l.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        Vector3 center = cam.transform.position + cam.transform.forward * distanceFromCamera;
        Random.InitState(42); // same layout on every run

        // ! Here is were the objects are spawned
        // Just random spheres everywhere
        for (int i = 0; i < count; i++)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = $"Target {i}";
            go.transform.SetParent(transform, false);
            go.transform.position = center + new Vector3(
                Random.Range(-0.5f, 0.5f) * area.x,
                Random.Range(-0.5f, 0.5f) * area.y,
                Random.Range(-0.5f, 0.5f) * area.z);
            go.transform.localScale = Vector3.one * Random.Range(0.15f, 0.4f);
            go.AddComponent<Selectable>();
        }

        selector = gameObject.AddComponent<BubbleRaySelector>();
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 18;
        string sel = selector != null && selector.Current != null ? selector.Current.name : "none";
        GUI.Label(new Rect(10, 10, 700, 30),
            $"Targets: {count}   FPS: {1f / Time.smoothDeltaTime:0}   Selected: {sel}");
    }
}
