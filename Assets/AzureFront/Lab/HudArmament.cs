using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Match;
using AzureFront.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments
    {
        Label inventory, ordnance;
        internal void Stores(HudArmament panel)
        {
            inventory??=Text(topLeft,0,57,530,15,TextAnchor.MiddleLeft);
            ordnance??=Text(topLeft,0,80,600,15,TextAnchor.MiddleLeft);
            inventory.text=panel.Inventory;
            ordnance.text=panel.ops.Status();
        }
    }

    // Local simulation adapter. Input requests are consumed only on the next physics step.
    internal sealed class HudArmament
    {
        readonly Shapes art;
        readonly FireRange world;
        readonly DetectionManager radar;
        readonly FjordDuel duel;
        readonly Transform[] decoys;
        readonly Collider[] volumes;
        readonly Transform trainer,proxy;
        bool service,change;
        readonly Vector3 home;
        readonly FjordMap map;
        readonly FlightState[] single=new FlightState[1];
        readonly FighterFlight aircraft;
        readonly Transform[] pylons;
        internal readonly CombatOperations ops;
        internal string Inventory=>$"AP {ops.Stock(Round.AP203)}   HE {ops.Stock(Round.HE203)}   CIWS {ops.Stock(Round.APDS20)}   N NEXT   K FIRE   Z FLARE";

        public HudArmament(Shapes art,FjordMap map,Vector3 start,FireRange range=null,
            FjordDuel duel=null,FighterFlight aircraft=null)
        {
            this.map=map; this.art=art; this.duel=duel; home=start; this.aircraft=aircraft;
            world=range??new FireRange(Physics.defaultPhysicsScene,null,null);
            if(map) world.Terrain=map.Ground;
            radar=duel?.detection??new DetectionManager(map,2,2,split:1,extra:48);
            int count=duel?.Count??1;
            if(duel==null)
            {
                var type=aircraft==null?ContactType.Spear:
                    aircraft.solver.systems.profile.prop?ContactType.Recon:ContactType.Seablade;
                radar.units[0]=DetectableComponent.Create(type,0);
                radar.units[1]=DetectableComponent.Create(ContactType.Spear,1);
                radar.units[1].alive=false;
                radar.sensors[0]=SensorComponent.Create(type);
                radar.sensors[1]=SensorComponent.Create(ContactType.Spear);
            }
            volumes=new Collider[radar.units.Length];
            decoys=new Transform[8*radar.sensors.Length];
            ops=new CombatOperations(world,radar,count,Volume,ShowFlare,aircraft?.solver.systems);
            if(duel!=null) { duel.operations=ops; return; }
            trainer=art.Part(null,"Target drone",default,new Vector3(14,6,12),"EA803E");
            var target=trainer.gameObject.AddComponent<BoxCollider>();
            target.isTrigger=true;
            world.BindActor(target,ops.trainer);
            trainer.gameObject.SetActive(false);
            if(aircraft==null) return;
            proxy=new GameObject("Airframe contact").transform;
            var hull=proxy.gameObject.AddComponent<BoxCollider>();
            hull.size=new Vector3(9,3,13);
            hull.isTrigger=true;
            world.BindActor(hull,ops.airframe);
            ops.airframe.damaged=LocalDamage;
            var sys=aircraft.solver.systems;
            if(sys.profile.prop)
            {
                pylons=new Transform[sys.racks.Length];
                for(int i=0;i<pylons.Length;i++) pylons[i]=art.Part(aircraft.body.transform,"Store",
                    sys.racks[i].position,new Vector3(.3f,.3f,2),"758391");
            }
        }

        void LocalDamage(int damage,Vector3 point)
        {
            // One proxy, one nearest surviving station. Never charge the same blast twice.
            var solver=aircraft.solver;
            var local=Quaternion.Inverse(aircraft.body.rotation)*(point-aircraft.body.position);
            float best=float.PositiveInfinity;
            int station=-1;
            for(int i=0;i<solver.state.Length;i++)
            {
                if(solver.state[i].detached) continue;
                float sq=(solver.data.stations[i].position-local).sqrMagnitude;
                if(sq>=best) continue;
                station=i;
                best=sq;
            }
            if(station>=0) solver.systems.Hit(station,damage/400f,solver.state);
        }

        Collider Volume(int index)
        {
            if(volumes[index]) return volumes[index];
            var root=new GameObject("Ordnance").transform;
            art.Part(root,"Body",default,new Vector3(.35f,.35f,2.4f),"E6EBF0");
            art.Part(root,"Tail",Vector3.back,new Vector3(1,.1f,.4f),"FD963F");
            var shape=root.gameObject.AddComponent<SphereCollider>();
            shape.radius=1;
            shape.isTrigger=true;
            return volumes[index]=shape;
        }

        void ShowFlare(int i,Vector3 position,bool active)
        {
            if(active && !decoys[i])
            {
                var obj=art.Part(null,"Flare",position,Vector3.one*1.4f,"FFF297",PrimitiveType.Sphere);
                var light=obj.gameObject.AddComponent<Light>();
                light.color=new Color(1,.48f,.12f); light.range=18; light.intensity=8;
                decoys[i]=obj;
            }
            if(!decoys[i]) return;
            decoys[i].position=position;
            decoys[i].gameObject.SetActive(active);
        }

        public void Input(Keyboard k,Vector3 origin,Quaternion rotation)
        {
            if(k==null) return;
            if(k.nKey.wasPressedThisFrame) ops.SelectNext();
            if(k.oKey.wasPressedThisFrame) ops.ToggleRadar();
            if(k.pKey.wasPressedThisFrame) { service=true; change=k.shiftKey.isPressed; }
            if(duel==null && k.yKey.wasPressedThisFrame && ops.Training)
                ops.trainer.hp=0;
            else if(duel==null && k.yKey.wasPressedThisFrame)
            {
                ops.beacon=origin+rotation*Vector3.forward*1500;
                ops.beacon.y=Mathf.Max(origin.y,ops.beacon.y,map?map.Height(ops.beacon)+60:60);
                trainer.position=ops.beacon;
                ops.trainer.hp=900;
                trainer.gameObject.SetActive(true);
                radar.BeginFlight(1,world.StepIndex);
            }
            if(duel!=null && k.uKey.wasPressedThisFrame)
            {
                var t=ops.Threat(0);
                if(t!=null) { duel.control[0].Select(1); duel.control[0].Lock(t); }
            }
            ops.Request(k.kKey.wasPressedThisFrame,k.zKey.wasPressedThisFrame,k.uKey.wasPressedThisFrame,k.shiftKey.isPressed);
        }

        // Match the rotated pavement extents used by FjordMap.Plane.
        bool AtBase(Vector3 position)
        {
            if(!map) return false;
            foreach(var site in map.Sites)
            {
                if(duel!=null && site.id[0]!='B') continue;
                var p=Quaternion.Euler(0,-site.yaw,0)*(position-site.Position);
                if(site.airfield ? p.x>=-34 && p.x<=460 && Mathf.Abs(p.z)<=1252 :
                    Mathf.Abs(p.x)<=170 && Mathf.Abs(p.z)<=135) return true;
            }
            return false;
        }

        public void Tick(FlightState[] states,int tick)
        {
            if(duel==null)
            {
                ops.Observe(states,tick);
                radar.Step(tick);
                trainer.gameObject.SetActive(ops.Training);
            }
            if(aircraft==null)
            {
                var offset=states[0].position-home;
                offset.y=0;
                float ground=map?Mathf.Max(0,map.Height(states[0].position)):0;
                float clearance=states[0].position.y-ground;
                ops.CanService=(offset.sqrMagnitude<=150*150 || AtBase(states[0].position)) &&
                    clearance>=3 && clearance<=12 && states[0].velocity.sqrMagnitude<4 && states[0].hullHp>0;
            }
            if(service) { ops.Service(change); service=false; }
            ops.Act(states,duel?.control,tick);
        }

        public void Draw(GunneryView effects)=>effects.Draw(world.frame,0,false,world.StepIndex);

        public bool AircraftTick(bool runway)
        {
            var body=aircraft.body;
            var sys=aircraft.solver.systems;
            ops.planeCenter=body.centerOfMass;
            proxy.SetPositionAndRotation(body.worldCenterOfMass,body.rotation);
            single[0]=new FlightState {position=body.worldCenterOfMass,rotation=body.rotation,
                velocity=body.linearVelocity,angularVelocity=body.angularVelocity,hullHp=ops.airframe.hp};
            bool pavement=runway && Mathf.Abs(body.position.x)<36 && Mathf.Abs(body.position.z)<2000;
            ops.CanService=(pavement || AtBase(body.position)) &&
                sys.Extended && sys.wheels[0].compression>0 && sys.wheels[1].compression>0 &&
                body.linearVelocity.sqrMagnitude<4 && !aircraft.solver.state[0].detached && !aircraft.solver.state[1].detached;
            Tick(single,world.StepIndex);
            world.Step(true);
            if(pylons!=null)
                for(int i=0;i<pylons.Length;i++) pylons[i].gameObject.SetActive(sys.racks[i].Loaded);
            return ops.airframe.hp>0;
        }
    }
}
