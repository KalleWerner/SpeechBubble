using UnityEngine;

namespace SpeechBubble
{
    public enum ObjColor { Red, Blue, Green, Yellow }
    public enum ObjShape { Sphere, Cube, Pyramid, Torus }   // circle, square, triangle, donut
    public enum ObjState { Normal, Captured, Dimmed }

    /// <summary>One selectable object on the wall. Carries its attributes and its visual state.</summary>
    public class StudyObject : MonoBehaviour
    {
        public int Index;
        public ObjColor ColorId;
        public ObjShape ShapeId;
        public float AzimuthDeg, ElevationDeg;
        public ObjState State { get; private set; } = ObjState.Normal;
        public Selectable Sel { get; private set; }   // Fabiola's component

        Material _mat;
        Color _base, _dim;
        Vector3 _baseScale;

        public static Color ToUnity(ObjColor c)
        {
            switch (c)
            {
                case ObjColor.Red:    return new Color(0.86f, 0.15f, 0.15f);
                case ObjColor.Blue:   return new Color(0.12f, 0.33f, 0.85f);
                case ObjColor.Green:  return new Color(0.12f, 0.65f, 0.25f);
                default:              return new Color(0.98f, 0.85f, 0.10f);
            }
        }

        public void Init(int index, ObjColor color, ObjShape shape, float sizeMeters, Color background)
        {
            Index = index; ColorId = color; ShapeId = shape;
            _base = ToUnity(color);
            _dim = Color.Lerp(_base, background, 0.8f);   // "faded out" = close to the background
            _mat = ShapeFactory.MakeMaterial(_base);
            _baseScale = Vector3.one * sizeMeters;

            // Order matters: Selectable (bubble ray) needs the renderer + material and the final scale when it starts.
            gameObject.AddComponent<MeshFilter>().sharedMesh = ShapeFactory.Get(shape);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = _mat;
            transform.localScale = _baseScale;
            gameObject.AddComponent<SphereCollider>().radius = 0.5f;   // bounding sphere used by the bubble ray
            Sel = gameObject.AddComponent<Selectable>();
            Sel.autoHighlight = false;                                  // highlight is drawn by SetState below
        }

        public void SetState(ObjState s)
        {
            if (s == State) return;
            State = s;
            switch (s)
            {
                case ObjState.Normal:
                    _mat.color = _base; transform.localScale = _baseScale; break;
                case ObjState.Captured:
                    _mat.color = Color.Lerp(_base, Color.white, 0.5f); transform.localScale = _baseScale * 1.25f; break;
                case ObjState.Dimmed:
                    _mat.color = _dim; transform.localScale = _baseScale; break;
            }
        }
    }
}
