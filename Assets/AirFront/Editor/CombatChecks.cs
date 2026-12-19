using AirFront.Combat;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Editor
{
    static class CombatChecks
    {
        static void Require(bool ok,string test)
        {
            if(!ok) throw new System.Exception("FAIL "+test);
        }

        public static void Run(PhysicsScene scene,SpearSetup setup)
        {
            Require(Mathf.Abs(Time.fixedDeltaTime-FireRange.Dt)<1e-6f,"50 Hz");
            var rounds=new[]{Round.AP203,Round.HE203,Round.HE20,Round.ReferenceAP120};
            int[] damage={300,500,5,80}, grade={4,2,1,3}, speed={900,900,1200,0};
            for(int i=0;i<rounds.Length;i++)
            {
                var ammo=Ammunition.For(rounds[i]);
                Require(ammo.damage==damage[i] && ammo.penetration==grade[i] && ammo.speed==speed[i],"round "+i);
                for(int armour=0;armour<=5;armour++)
                foreach(float angle in new[]{0f,69.9f,70f,80f})
                {
                    Vector3 v=Quaternion.Euler(0,angle,0)*Vector3.forward;
                    var expected=angle>=70?Result.Ricochet:armour<=grade[i]?Result.Penetrated:Result.Blocked;
                    Require(ammo.Resolve(armour,v,Vector3.back)==expected,"armour "+armour+" at "+angle);
                }
            }
            var gun=new Battery();
            PilotCommand input=new(){firing=true};
            for(int tick=0;tick<=1300;tick++)
            {
                int barrel=gun.Step(input,true,out _);
                Require(barrel==(tick%325==0?tick/325%2:-1),"barrel at "+tick);
            }
            input.gatling=true;
            for(int i=0;i<50;i++) gun.Step(input,true,out _);
            Require(gun.status.smallShots==50,"20 mm cadence");
            gun.Reset(0);
            Require(gun.Step(new PilotCommand {trigger=1},true,out _)==0,"short click");
            Vector3 p=Vector3.zero,velocity=Vector3.forward*900;
            for(int i=0;i<50;i++) Ballistics.Move(ref p,ref velocity,FireRange.Dt);
            Require(Mathf.Abs(p.z-900)<0.001f && Mathf.Abs(p.y-Physics.gravity.y/2)<0.001f,"gravity");
            Debug.Log("[AF CHECK] ammo, 96 armour cases, alternating barrels, 50 Hz, gravity");

            var group=new GameObject("Combat test");
            try
            {
                var range=new FireRange(scene,new SpearFlight[2],setup);
                void Plate(int id,float x,float z)
                {
                    var box=new GameObject("Test").AddComponent<BoxCollider>();
                    box.transform.SetParent(group.transform);
                    box.transform.position=new Vector3(x,217.56f,z);
                    box.size=new Vector3(2,5,0.125f);
                    box.isTrigger=true;
                    range.BindPlate(id,box);
                }
                Plate(4,-GunMount.HalfSpacing,80);
                Plate(2,30,80);
                Plate(1,49,80);   // ближайшая поверхность в 18 м
                Plate(0,10.9f,80); // 18,1 м
                Plate(3,30,88);
                Physics.SyncTransforms();
                var ship=new FlightState {position=Vector3.up*210,rotation=Quaternion.identity,hullHp=1500};
                range.Fire(0,new PilotCommand{firing=true},ship);
                ship.position.x=30+GunMount.HalfSpacing;
                range.Fire(1,new PilotCommand{firing=true,highExplosive=true},ship);
                for(int i=0;i<5;i++) range.Step();
                var hp=range.frame.hp;
                Require(hp[4]==700,"thin plate sweep");
                Require(hp[2]==500 && hp[1]==500 && hp[0]==1000 && hp[3]==1000,
                    $"blast HP {hp[2]}/{hp[1]}/{hp[0]}/{hp[3]}");
                Debug.Log("[AF CHECK] thin plate, single direct hit, 18 m full, 18.1 m clear, armour 3 blocked");
            }
            finally { Object.DestroyImmediate(group); }

            var target=new GameObject("Engine test");
            try
            {
                target.transform.position=new Vector3(13.5f-GunMount.HalfSpacing,218.56f,120);
                target.AddComponent<BoxCollider>().size=new Vector3(15,10,110);
                var victim=new SpearFlight(target.AddComponent<Rigidbody>(),setup);
                var range=new FireRange(scene,new SpearFlight[]{null,victim},setup);
                range.BindShip(1,target.transform);
                Physics.SyncTransforms();
                var ship=new FlightState {position=Vector3.up*210,rotation=Quaternion.identity,hullHp=1500};
                range.Fire(0,new PilotCommand{firing=true,highExplosive=true},ship);
                for(int i=0;i<6;i++) range.Step();
                victim.Step(new PilotCommand{throttle=1},FireRange.Dt);
                var state=victim.Read();
                Require(state.engineHp.x==0 && state.enginePower.x==0 && state.enginePower.z>0 &&
                    state.hullHp==setup.hullHp,"blast engine and armoured hull");
                Debug.Log("[AF CHECK] 203 HE disabled port engine, hull intact");
            }
            finally { Object.DestroyImmediate(target); }
        }
    }
}
