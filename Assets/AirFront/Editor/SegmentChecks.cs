using AirFront.Combat;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Editor
{
    static class SegmentChecks
    {
        static void Check(bool ok,string name)
        {
            if(!ok) throw new System.Exception("FAIL segment "+name);
        }

        static void Lifetime(PhysicsScene scene,SpearSetup setup,Round type)
        {
            var profile=Ammunition.For(type);
            bool small=type==Round.APDS20;
            // Только в проверке считаем длину пути, чтобы подтвердить заданный лимит.
            double length=0;
            Vector3 v=Vector3.forward*profile.speed;
            double target=small?3000:40000;
            for(int i=1;i<=profile.lifeTicks;i++)
            {
                Vector3 step=Vector3.zero;
                Ballistics.Move(ref step,ref v,FireRange.Dt,Physics.gravity,profile.drag);
                length+=step.magnitude;
                Check((length>=target)==(i==profile.lifeTicks),"calibration "+type);
            }

            // Далеко за старой границей карты. Дополнительная скорость не меняет момент удаления.
            var ship=new FlightState {position=new Vector3(38000,30000,0),rotation=Quaternion.identity,
                velocity=new Vector3(45,0,20),hullHp=1500};
            var range=new FireRange(scene,null,setup);
            range.Fire(0,new PilotCommand{firing=true,gatling=small,highExplosive=type==Round.HE203},ship);
            for(int i=1;i<profile.lifeTicks;i++) range.Step();
            Check(range.ActiveShellCount==1,"alive before deadline "+type);
            range.Step();
            Check(range.ActiveShellCount==0 && range.frame.guns[0].result==Result.None &&
                  !range.frame.traces.Exists(t=>t.kind>=3),"silent expiry "+type);
            Debug.Log($"[AF CHECK] {type} expired on tick {profile.lifeTicks}, reference path {length:F2} m");
        }

        public static void Run(PhysicsScene scene,SpearSetup setup)
        {
            foreach(var type in new[]{Round.AP203,Round.HE203,Round.APDS20}) Lifetime(scene,setup,type);

            var group=new GameObject("Segment tests");
            BoxCollider Shape(string name)
            {
                var obj=new GameObject(name);
                obj.transform.SetParent(group.transform);
                var shape=obj.AddComponent<BoxCollider>();
                shape.isTrigger=true;
                return shape;
            }
            var box=Shape("Shield");
            var second=Shape("Behind");
            var ship=new FlightState {position=new Vector3(0,200,0),rotation=Quaternion.identity,hullHp=1500};
            try
            {
                foreach(ContactSearch mode in System.Enum.GetValues(typeof(ContactSearch)))
                {
                    FireRange NewRange()=>new FireRange(scene,null,setup){Search=mode};
                    foreach(bool small in new[]{false,true})
                    {
                        var mount=small?GunMount.Defence:GunMount.Main;
                        var muzzle=ship.position+mount.Muzzle(Vector2.zero,small?2:0);
                        var profile=Ammunition.For(small?Round.APDS20:Round.AP203);
                        var shot=new PilotCommand{firing=true,gatling=small};
                        box.size=new Vector3(1,2,0.02f);
                        box.transform.SetPositionAndRotation(muzzle+new Vector3(0.502f,0,42),Quaternion.identity);
                        second.transform.SetPositionAndRotation(muzzle+Vector3.forward*45,Quaternion.identity);
                        second.size=new Vector3(1,2,0.02f);
                        Physics.SyncTransforms();
                        var range=NewRange();
                        range.BindPlate(0,box);
                        range.BindPlate(1,second);
                        range.Fire(0,shot,ship);
                        for(int i=0;i<5;i++) range.Step();
                        Check(range.frame.hp[0]==1000 && range.frame.hp[1]==1000-profile.damage,
                            $"zero width and thin target {mode} {small}");

                        foreach(var kind in new[]{OrdnanceKind.Missile,OrdnanceKind.Bomb})
                        {
                            range=NewRange();
                            box.transform.position=muzzle+new Vector3(500,0,42);
                            Physics.SyncTransforms();
                            var volume=range.BindOrdnance(box,kind,profile.damage);
                            range.BindPlate(1,second);
                            range.Fire(0,shot,ship);
                            range.Step();
                            range.Step();
                            box.transform.position=muzzle+Vector3.forward*42;
                            Physics.SyncTransforms();
                            range.Step();
                            Check(volume.Hp==0 && range.frame.hp[1]==1000 && range.ActiveShellCount==0,
                                $"nearest volume {kind} {mode} {small}");
                            range.UnbindOrdnance(box);
                        }
                    }

                    var origin=ship.position+GunMount.Main.Muzzle(Vector2.zero,0);
                    box.size=new Vector3(10,8,0.1f);
                    box.transform.SetPositionAndRotation(origin+Vector3.forward*40,Quaternion.Euler(0,80,0));
                    second.transform.position=origin+new Vector3(-11,0,70);
                    second.size=new Vector3(8,8,1);
                    Physics.SyncTransforms();
                    var bounce=NewRange();
                    bounce.BindPlate(0,box);
                    bounce.BindPlate(1,second);
                    bounce.Fire(0,new PilotCommand{firing=true,highExplosive=true},ship);
                    for(int i=0;i<3;i++) bounce.Step();
                    Check(bounce.ActiveShellCount==0 && bounce.frame.guns[0].result==Result.Ricochet,
                        "instant removal "+mode);
                    bool crossed=false;
                    for(int i=0;i<24;i++)
                    {
                        foreach(var fx in bounce.frame.traces)
                        {
                            Check(fx.kind!=6,"no blast");
                            if(fx.kind==Trace.Ricochet && fx.a.z<=second.transform.position.z &&
                                fx.b.z>=second.transform.position.z && fx.b.x<fx.a.x) crossed=true;
                        }
                        bounce.Step();
                    }
                    Check(crossed && bounce.frame.hp[0]==1000 && bounce.frame.hp[1]==1000 &&
                          bounce.frame.traces.Count==0,"reflected visual only "+mode);
                    Debug.Log($"[AF CHECK] {mode} segments, volumes, harmless reflected tracer PASS");
                }
            }
            finally { Object.DestroyImmediate(group); }
        }
    }
}
