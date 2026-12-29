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
            inventory ??= Text(topLeft, 0, 57, 530, 15, TextAnchor.MiddleLeft);
            ordnance ??= Text(topLeft, 0, 80, 600, 15, TextAnchor.MiddleLeft);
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

    internal sealed class HudArmament : IHudSource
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
        internal string Status => ops.Status();
        public (string inventory, string status) Snapshot => (Inventory, Status);
        readonly Shapes art;
        readonly Transform[] decoys, models;
        readonly Transform[] pylons;
        internal readonly LocalCombat simulation;
        internal CombatOperations ops => simulation.ops;
        internal string Inventory => $"AP {ops.Stock(Round.AP203)}   HE {ops.Stock(Round.HE203)}   CIWS {ops.Stock(Round.APDS20)}   N NEXT   K FIRE   Z FLARE";

        public HudArmament(Shapes art, LocalCombat simulation, FighterFlight aircraft = null)
        {
            this.art = art;
            this.simulation = simulation;
            decoys = new Transform[8 * ops.radar.sensors.Length];
            models = new Transform[ops.Flights.Length];
            ops.showFlare = ShowFlare;
            if (simulation.trainer)
                art.Part(simulation.trainer, "Body", default, new Vector3(14, 6, 12), "EA803E");
            if (simulation.targets != null)
            {
                art.Part(null, "Target apron", new Vector3(0, -.6f, 650), new Vector3(650, 1, 440), "534F43");
                foreach (var target in simulation.targets)
                {
                    var def = target.state.definition;
                    bool tank = def.kind == UnitClass.Tank;
                    var root = target.root;
                    foreach (var module in def.modules)
                        art.Part(root, module.id, module.box.center, module.box.size, tank ? "6D7750" : "A08767");
                    if (tank)
                    {
                        art.Part(root, "Barrel", def.mounts[0].axis + Vector3.forward * 2, new Vector3(.28f, .28f, 4), "323632");
                        for (int i = -1; i <= 1; i += 2)
                            art.Part(root, "Track", new Vector3(i * 2, .68f, 0), new Vector3(.74f, 1.35f, 8.2f), "323632");
                    }
                    else
                    {
                        art.Part(root, "Roof", Vector3.up * 10, new Vector3(31, .5f, 19), "584E47");
                        for (int i = -1; i <= 1; i++)
                            art.Part(root, "Door", new Vector3(i * 9, 3, -9.1f), new Vector3(7, 6, .25f), "363D42");
                    }
                }
            }
            if (aircraft == null) return;
            var sys = aircraft.solver.systems;
            if (sys.profile.prop)
            {
                pylons = new Transform[sys.racks.Length];
                for (int i = 0; i < pylons.Length; i++) pylons[i] = art.Part(aircraft.body.transform, "Store",
                    sys.racks[i].position, new Vector3(.3f, .3f, 2), "758391");
            }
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
                if (!models[i])
                {
                    var root = models[i] = new GameObject("Store model").transform;
                    art.Part(root, "Body", default, new Vector3(.35f, .35f, 2.4f), "E6EBF0");
                    art.Part(root, "Tail", Vector3.back, new Vector3(1, .1f, .4f), "FD963F");
                }
                var model = models[i];
                if (!model.gameObject.activeSelf) model.gameObject.SetActive(true);
                model.SetPositionAndRotation(Vector3.Lerp(flight.previous, flight.Position, alpha),
                    flight.shape ? flight.shape.transform.rotation : flight.Velocity.sqrMagnitude > .001f ? Quaternion.LookRotation(flight.Velocity) : Quaternion.identity);
            }
            if (pylons != null)
                for (int i = 0; i < pylons.Length; i++) pylons[i].gameObject.SetActive(ops.Loaded(i));
        }

        public void Draw(GunneryView effects, bool frozen)
        {
            DrawModels(frozen);
            var world = simulation.world;
            effects.Draw(world.frame, 0, false, world.StepIndex);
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
