using AirFront.Combat;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Editor
{
    static class PrismChecks
    {
        public static void Run(PhysicsScene scene,SpearSetup setup)
        {
            var obj=new GameObject("Prism edge test");
            var box=obj.AddComponent<BoxCollider>();
            box.isTrigger=true;
            var ship=new FlightState {position=new Vector3(0,200,0),rotation=Quaternion.identity,hullHp=1500};
            try
            {
                foreach(bool small in new[]{false,true})
                {
                    var mount=small?GunMount.Defence:GunMount.Main;
                    var muzzle=ship.position+mount.Muzzle(Vector2.zero,small?2:0);
                    var profile=Ammunition.For(small?Round.APDS20:Round.AP203);
                    void Check(float side,float front,int steps,bool hit,string description)
                    {
                        box.size=new Vector3(1,2,0.02f);
                        box.transform.position=muzzle+new Vector3(side+0.5f,0,front+0.01f);
                        Physics.SyncTransforms();
                        var range=new FireRange(scene,null,setup);
                        range.BindPlate(0,box);
                        range.Fire(0,new PilotCommand{gatling=small,firing=true},ship);
                        for(int i=0;i<steps;i++) range.Step();
                        int hp=range.frame.hp[0];
                        if(hp!=Plates.MaxHp-(hit?profile.damage:0))
                            throw new System.Exception($"FAIL prism {description}, small={small} HP={hp}");
                    }
                    Check(profile.halfSize.x*0.65f,98,8,true,"edge");
                    Check(profile.halfSize.x+0.01f,98,8,false,"clear");
                    Vector3 p=Vector3.zero,v=Vector3.forward*profile.speed;
                    Ballistics.Move(ref p,ref v,FireRange.Dt,Physics.gravity,profile.drag);
                    Check(-0.5f,p.z+profile.halfSize.z*0.55f,1,true,"nose");
                    Check(-0.5f,p.z+profile.halfSize.z+0.02f,1,false,"short");
                }
                // Щит пересекает границу ячейки между двумя шагами.
                var moving=new FireRange(scene,null,setup);
                moving.BindPlate(0,box);
                var start=ship.position+GunMount.Main.Muzzle(Vector2.zero,0);
                box.transform.position=start+new Vector3(500,0,100);
                Physics.SyncTransforms();
                moving.Fire(0,new PilotCommand{firing=true},ship);
                for(int i=0;i<6;i++) moving.Step();
                box.transform.position=start+Vector3.forward*100;
                Physics.SyncTransforms();
                moving.Step();
                if(moving.frame.hp[0]!=700) throw new System.Exception("FAIL moving plate");
                Debug.Log("[AF CHECK] 2 prism widths and lengths, thin edge, near miss, moving target");
            }
            finally { Object.DestroyImmediate(obj); }
        }
    }
}
