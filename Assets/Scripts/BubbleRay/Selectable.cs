using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SphereCollider), typeof(Renderer))]
public class Selectable : MonoBehaviour
{
    public static readonly Dictionary<Collider, Selectable> ByCollider = new();
    static Material sharedHighlight;

    public bool autoHighlight = true;        // INTEGRATION: false = the study code draws the highlight itself
    public Material highlightMaterial;       // optional: a yellow one is made if empty
    public float Radius { get; private set; }

    SphereCollider col;
    Renderer rend;
    Material normalMaterial;

    void Awake()
    {
        col = GetComponent<SphereCollider>();
        rend = GetComponent<Renderer>();
        normalMaterial = rend.sharedMaterial;

        if (highlightMaterial == null)
        {
            if (sharedHighlight == null)
            {
                sharedHighlight = new Material(normalMaterial);
                if (sharedHighlight.HasProperty("_BaseColor")) sharedHighlight.SetColor("_BaseColor", Color.yellow);
                if (sharedHighlight.HasProperty("_Color")) sharedHighlight.SetColor("_Color", Color.yellow);
            }
            highlightMaterial = sharedHighlight;
        }
    }

    void OnEnable()
    {
        // Assumes a centred collider and a scale that does not change at runtime.
        Vector3 s = transform.lossyScale;
        Radius = col.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        ByCollider[col] = this;
    }

    void OnDisable() => ByCollider.Remove(col);

    public void SetHighlighted(bool on)
    {
        if (!autoHighlight) return; // INTEGRATION
        rend.sharedMaterial = on ? highlightMaterial : normalMaterial;
    }

    public void OnSelected() => Debug.Log($"Selected {name}", this);
}
