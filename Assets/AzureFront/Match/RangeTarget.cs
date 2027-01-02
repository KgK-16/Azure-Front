using AzureFront.Combat;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Match
{
    internal sealed class RangeTarget
    {
        internal readonly Transform root;
        internal readonly UnitState state;
        internal readonly RangeUnits layout;
        readonly int engine;
        readonly Vector3 home;
        internal readonly int slot;
        readonly DetectionManager radar;
        internal RangeTarget(Flight.VehicleSpec spec, int index, int count, FireRange world, DetectionManager radar)
        {
            this.radar = radar;
            layout = spec.target;
            var definition = layout.Create(spec.kind == "tank" ? UnitClass.Tank : UnitClass.Building, spec.signature, spec.visual);
            engine = System.Array.FindIndex(definition.modules, x => x.kind == ModuleKind.Engine);
            state = new UnitState(definition);
            root = new GameObject(spec.label).transform;
            home = root.position = layout.home;
            slot = radar.units.Length - count + index;
            world.BindUnit(index + 2, root, state);
            Reset(0);
        }

        internal void Reset(int tick)
        {
            state.Restore();
            root.SetPositionAndRotation(home, Quaternion.identity);
            root.gameObject.SetActive(true);
            radar.BeginFlight(slot, tick);
            ref var u = ref radar.units[slot];
            u = new DetectableComponent { team = 1, alive = true, camouflage = 1, ecm = 1, jammerFactor = 1 };
            u.baseline = state.definition.signature;
            u.visual = state.definition.visual;
            u.heat = .7f;
            u.radius = state.definition.modules[0].box.extents.magnitude;
        }

        internal void Observe(int tick)
        {
            ref var u = ref radar.units[slot];
            u.alive = state.Health(0) > 0;
            if (!u.alive) { root.gameObject.SetActive(false); return; }
            var p = root.position;
            if (state.definition.motion == MotionKind.Ground && (engine < 0 || state.Health(engine) > 0))
            {
                float phase = tick * SimulationTime.Step * layout.path.y;
                root.position = home + new Vector3(layout.path.x * Mathf.Sin(phase), 0, layout.path.z * (Mathf.Cos(phase) - 1));
                root.rotation = Quaternion.LookRotation(new Vector3(layout.path.x * Mathf.Cos(phase), 0, -layout.path.z * Mathf.Sin(phase)));
            }
            u.position = root.TransformPoint(state.definition.modules[0].box.center);
            u.velocity = tick == 0 ? Vector3.zero : (root.position - p) / SimulationTime.Step;
            u.forward = root.forward;
        }
    }
}
