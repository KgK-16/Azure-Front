using UnityEngine;

namespace AzureFront
{
    // One scene template can host multiple data packages.
    public abstract class MapView : MonoBehaviour
    {
        public MapDefinition Definition { get; private set; }
        public abstract bool OpenWater { get; }
        public abstract ITerrain Terrain { get; }
        public abstract Renderer Water { get; }
        public virtual Texture2D Chart => null;
        internal string Grade { get; private set; }
        public void Bind(MapDefinition definition, string missionGrade = null)
        {
            if (definition.Ocean != OpenWater) throw new System.InvalidOperationException("Wrong map template");
            Definition = definition;
            Grade = missionGrade ?? definition.grade;
        }
        public abstract System.Collections.IEnumerator Prepare(bool headless, System.Action<float> progress);

        internal virtual void PrepareView(Camera camera) { }

        public static Rect Bounds
        {
            get
            {
                float side = Mathf.Min(Screen.width - 24, Screen.height - 98);
                return new Rect((Screen.width - side) * .5f, 45, side, side);
            }
        }

        public Vector3 Point(Vector2 screen)
        {
            Vector3 p = SeaPoint(screen);
            p.y += Mathf.Max(0, Terrain?.Height(p) ?? 0);
            return p;
        }

        public Vector3 SeaPoint(Vector2 screen)
        {
            Rect r = Bounds;
            return new Vector3((screen.x - r.center.x) * Definition.span / r.width, 440, (r.center.y - screen.y) * Definition.span / r.height);
        }

    }
}
