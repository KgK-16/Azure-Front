using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments
    {
        Label inventory, ordnance;
        internal void Stores(IHudSource panel)
        {
            var snapshot = panel.Snapshot;
            inventory.text = snapshot.inventory;
            ordnance.text = snapshot.status;
        }
    }

    internal interface IHudSource
    {
        (string inventory, string status) Snapshot { get; }
        EventBuffer Events { get; }
        HudBattle Chart(FlightState[] view);
    }

    internal sealed class HudArmament : IHudSource, System.IDisposable
    {
        HudBattle chart;
        public HudBattle Chart(FlightState[] view)
        {
            var duel = simulation.duel;
            if (duel == null) return null;
            chart ??= new HudBattle(duel.Count);
            return chart.Capture(duel, view);
        }
        public EventBuffer Events => simulation.world.frame.events;
        internal bool sandboxMissiles;
        internal bool Missiles => simulation.duel?.control[0].Missiles ?? sandboxMissiles;
        internal string Status => ops.Status();
        public (string inventory, string status) Snapshot => (Inventory, Status);
        readonly Shapes art;
        readonly Transform[] decoys, models;
        readonly Transform[] pylons;
        readonly string[] modelKeys;
        readonly Camera camera;
        RocketSmoke smoke;
        readonly MissileTrace[] traces;

        // Opt-in diagnostic. Retain the last path per slot until it is reused.
        sealed class MissileTrace
        {
            readonly LineRenderer line;
            OrdnanceFlight owner;
            int tick;

            public MissileTrace(Shapes art)
            {
                line = new GameObject("Missile trace").AddComponent<LineRenderer>();
                line.sharedMaterial = art.Paint("35F6E5");
                line.useWorldSpace = true;
                line.widthMultiplier = .45f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
            }

            public void Sample(OrdnanceFlight flight)
            {
                if (owner != flight)
                {
                    owner = flight;
                    line.positionCount = 1;
                    line.SetPosition(0, flight.previous);
                    tick = -1;
                }
                if (flight.Age == tick || line.positionCount >= 4096) return;
                tick = flight.Age;
                int index = line.positionCount++;
                line.SetPosition(index, flight.Position);
            }
        }
        internal readonly LocalCombat simulation;
        internal CombatOperations ops => simulation.ops;
        internal string Inventory => $"{GunSet.Current.PrimaryLabel} {ops.Stock(GunSet.Current.Main)}   {GunSet.Current.AlternateLabel} {ops.Stock(GunSet.Current.Alternate)}   {GunSet.Current.DefenceLabel} {ops.Stock(GunSet.Current.Small)}   N NEXT   K FIRE   Z FLARE";

        public HudArmament(Shapes art, Camera camera, LocalCombat simulation, FighterFlight aircraft = null)
        {
            this.art = art;
            this.simulation = simulation;
            decoys = new Transform[8 * ops.radar.sensors.Length];
            models = new Transform[ops.Flights.Length];
            modelKeys = new string[models.Length];
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afMissileTrace") >= 0)
                traces = new MissileTrace[models.Length];
            this.camera = camera;
            ops.showFlare = ShowFlare;
            if (simulation.trainer)
                art.Part(simulation.trainer, "Body", default, VehicleRegistry.Trainer.target.modules[0].size, VehicleRegistry.Trainer.target.color);
            if (simulation.targets != null)
            {
                art.Part(null, "Target apron", new Vector3(0, -.6f, 650), new Vector3(650, 1, 440), "534F43");
                foreach (var target in simulation.targets)
                {
                    var def = target.state.definition;
                    foreach (var module in def.modules)
                        art.Part(target.root, module.id, module.box.center, module.box.size, target.layout.color);
                    foreach (var part in target.layout.details)
                        art.Part(target.root, part.id, part.center, part.size, part.color);
                }
            }
            if (aircraft == null) return;
            var sys = aircraft.solver.systems;
            if (sys.mechanism.externalPylons)
            {
                pylons = new Transform[sys.racks.Length];
                for (int i = 0; i < pylons.Length; i++) pylons[i] = art.Part(aircraft.body.transform, "Store",
                    sys.racks[i].position, new Vector3(.3f, .3f, 2), "758391");
            }
        }

        public void Dispose()
        {
            ops.showFlare -= ShowFlare;
            smoke?.Dispose();
        }

        internal void ClearEffects()
        {
            smoke?.Clear();
            foreach (var model in models) if (model) model.gameObject.SetActive(false);
            foreach (var flare in decoys) if (flare) flare.gameObject.SetActive(false);
        }

        public void DrawModels(bool frozen)
        {
            float alpha = frozen ? 1 : Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            for (int i = 0; i < models.Length; i++)
            {
                var flight = ops.Flights[i];
                if (flight == null || !flight.Active)
                {
                    if (models[i] && models[i].gameObject.activeSelf) models[i].gameObject.SetActive(false);
                    continue;
                }
                if (traces != null && flight.profile.kind == OrdnanceKind.Missile)
                    (traces[i] ??= new MissileTrace(art)).Sample(flight);
                var data = WeaponRegistry.Data(flight.load);
                if (!models[i] || modelKeys[i] != data.model)
                {
                    if (models[i]) Object.Destroy(models[i].gameObject);
                    modelKeys[i] = data.model;
                    if (string.IsNullOrEmpty(data.model))
                    {
                        var root = models[i] = new GameObject("Store model").transform;
                        art.Part(root, "Body", default, new Vector3(.35f, .35f, 2.4f), "E6EBF0");
                        art.Part(root, "Tail", Vector3.back, new Vector3(1, .1f, .4f), "FD963F");
                    }
                    else
                    {
                        if (!art.stores.TryGetValue(data.model, out var template))
                        {
                            template = new GameObject(data.model).transform;
                            template.gameObject.SetActive(false);
                            FighterModel.Load(template, art, data.model);
                            art.stores.Add(data.model, template);
                        }
                        models[i] = Object.Instantiate(template);
                    }
                }
                var model = models[i];
                if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
                Vector3 forward = flight.target.signature.forward;
                var rotation = forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward,
                    Mathf.Abs(forward.y) > .999f ? Vector3.right : Vector3.up) : Quaternion.identity;
                if (flight.departure != null)
                    rotation = Quaternion.Slerp(flight.previousPose, flight.pose, alpha);
                model.SetPositionAndRotation(Vector3.Lerp(flight.previous, flight.Position, alpha), rotation);
                if (!frozen && flight.profile.kind == OrdnanceKind.Missile)
                    (smoke ??= new RocketSmoke(models.Length)).Sample(i, flight, model, data.length > 0 ? data.length : 2.4f);
            }
            smoke?.Draw(camera, frozen ? 0 : Time.deltaTime);
            if (pylons != null)
                for (int i = 0; i < pylons.Length; i++) pylons[i].gameObject.SetActive(ops.Loaded(i));
        }

        void ShowFlare(int i, Vector3 position, bool active)
        {
            if (active && !decoys[i])
            {
                var obj = art.Part(null, "Flare", position, Vector3.one * 1.4f, "FFF297", PrimitiveType.Sphere);
                var light = obj.gameObject.AddComponent<Light>();
                light.color = new Color(1, .48f, .12f); light.range = 18; light.intensity = 8;
                decoys[i] = obj;
            }
            if (!decoys[i]) return;
            decoys[i].position = position;
            decoys[i].gameObject.SetActive(active);
        }

        public void Input(HudActions k, Vector3 origin, Quaternion rotation)
        {
            if (k == null) return;
            if (k.Pressed("Station")) ops.SelectNext();
            if (k.Pressed("Radar")) ops.ToggleRadar();
            if (k.Pressed("Service")) simulation.RequestService(k.Held("Alternate"));
            var duel = simulation.duel;
            if (k.Pressed("GroundTarget")) ops.CycleGround();
            if (duel == null && k.Pressed("Trainer")) simulation.ToggleTrainer(origin, rotation);
            if (duel != null && k.Pressed("Threat"))
            {
                var t = ops.Threat(0);
                if (t != null) { duel.control[0].Select(1); duel.control[0].Lock(t); }
            }
            ops.Request(k.Pressed("Launch"), k.Pressed("Decoy"), k.Pressed("Threat"), k.Held("Alternate"));
        }
    }
}
