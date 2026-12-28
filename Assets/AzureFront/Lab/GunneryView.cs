using System.Collections.Generic;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Lab
{
    // Presentation only. The host resolves impacts and damage.
    public sealed class GunneryView
    {
        readonly GameObject[] plates;
        readonly Transform[] health=new Transform[6];
        readonly Transform eye;
        readonly List<Vector3> vertices=new(8192);
        readonly List<Vector2> coords=new(8192);
        readonly List<Color> colors=new(8192);
        readonly List<int> indices=new(8192);
        readonly Mesh mesh=new() {name="Shot effects"};
        readonly Material mat=new(Resources.Load<Shader>("AzureFrontTracer"));
        readonly AudioSource sound;
        readonly AudioClip heavy, light;
        GunStatus last;

        public GunneryView(Shapes art,Camera camera,bool showTargets)
        {
            eye=camera.transform;
            plates=new GameObject[showTargets ? 6 : 0];
            for(int i=0;i<plates.Length;i++) plates[i]=Target(art,i);
            var obj=new GameObject("Tracers",typeof(MeshFilter),typeof(MeshRenderer));
            mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
            camera.gameObject.AddComponent<AudioListener>();
            sound=camera.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            heavy=Shot(true);
            light=Shot(false);
        }

        static AudioClip Shot(bool large)
        {
            const int rate=24000;
            var samples=new float[large?21600:1680];
            var rng=new System.Random(large?203:20);
            float rumble=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float crack=(float)rng.NextDouble()*2-1;
                rumble=Mathf.Lerp(rumble,crack,large?0.065f:0.31f);
                float tone=Mathf.Sin(2*Mathf.PI*((large?48:145)*t+1.4f*(1-Mathf.Exp(-85*t))));
                samples[i]=(crack*0.28f*Mathf.Exp(-115*t)+(tone*0.28f+rumble*0.68f)*
                    Mathf.Exp(-(large?6:70)*t))*Mathf.Min(1,1500*t);
            }
            var clip=AudioClip.Create(large?"203 mm":"20 mm",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        GameObject Target(Shapes art,int id)
        {
            var obj=new GameObject("Plate "+id);
            Transform t=obj.transform;
            t.SetPositionAndRotation(Plates.Position(id),Plates.Rotation(id));
            const string white="F5EDCF", red="F35326", dark="203540";
            art.Part(t,"Plate",Vector3.zero,Plates.Size,dark);
            void Bar(float x,float y,float w,float h,string color) =>
                art.Part(t,"Mark",new Vector3(x,y,-1.06f),new Vector3(w,h,0.1f),color);
            for(int side=-1;side<=1;side+=2)
            {
                art.Part(t,"Pylon",new Vector3(17*side,-54,0),new Vector3(4,26,4),dark);
                Bar(26*side,0,1.3f,76,white);
                Bar(0,39*side,53,1.3f,white);
                Bar(19*side,-4,9,3,red);
            }
            health[id]=art.Part(t,"HP",new Vector3(0,-29,-1.06f),new Vector3(42,6,0.1f),red);
            int mask=new[]{63,6,91,79,102,109}[id];
            for(int i=0;i<7;i++)
            {
                if((mask&(1<<i))==0) continue;
                if(i==0 || i==3 || i==6) Bar(0,i==0?25:i==3?-11:7,21,4,white);
                else Bar(i<3?9:-9,i==1||i==5?16:-2,4,16,white);
            }
            return obj;
        }

        void Glow(Vector3 center,Vector3 x,Vector3 y,Color color)
        {
            int v=vertices.Count;
            vertices.Add(center-x-y); vertices.Add(center+x-y);
            vertices.Add(center+x+y); vertices.Add(center-x+y);
            coords.Add(new(-1,-1)); coords.Add(new(1,-1)); coords.Add(new(1,1)); coords.Add(new(-1,1));
            for(int i=0;i<4;i++) colors.Add(color);
            indices.Add(v); indices.Add(v+1); indices.Add(v+2);
            indices.Add(v); indices.Add(v+2); indices.Add(v+3);
        }

        CombatFrame drawn;
        int drawnStep,drawnCount;
        Vector3 drawnPosition;
        Quaternion drawnRotation;

        public void Draw(CombatFrame frame,int local,bool hidden,int step)
        {
            var current=frame.guns[local];
            if(current.mainShots>last.mainShots) sound.PlayOneShot(heavy,0.65f);
            if(current.smallShots>last.smallShots) sound.PlayOneShot(light,0.22f);
            last=current;
            if(hidden) { drawn=null; return; }
            if(drawn==frame && drawnStep==step && drawnCount==frame.traces.Count &&
                drawnPosition.Equals(eye.position) && drawnRotation.Equals(eye.rotation)) return;
            drawn=frame;
            drawnStep=step;
            drawnCount=frame.traces.Count;
            drawnPosition=eye.position;
            drawnRotation=eye.rotation;
            for(int i=0;i<plates.Length;i++)
            {
                if(plates[i].activeSelf!=(frame.hp[i]>0)) plates[i].SetActive(frame.hp[i]>0);
                float width=42f*frame.hp[i]/Plates.MaxHp;
                health[i].localScale=new Vector3(width,6,0.1f);
                health[i].localPosition=new Vector3((width-42)*0.5f,-29,-1.06f);
            }
            vertices.Clear(); colors.Clear(); indices.Clear(); coords.Clear();
            Vector3 right=eye.right, up=eye.up;
            foreach(var fx in frame.traces)
            {
                Vector3 p=fx.a;
                float size=fx.size;
                Color orange=new(1,0.21f,0.012f,1);
                if(fx.kind<=2 || fx.kind==Trace.Ricochet)
                {
                    orange.a=size;
                    float width=Mathf.Max(0.24f,Vector3.Distance(p,eye.position)*0.00155f);
                    Vector3 path=fx.b-p;
                    Vector3 side=Vector3.Cross(eye.forward,path).normalized;
                    if(side.sqrMagnitude==0) side=right;
                    Glow(p+path*0.5f,path*0.59f,side*width,orange);
                    Glow(fx.b,right*width*1.6f,up*width*1.6f,new Color(1,0.66f,0.13f,size));
                    continue;
                }
                if(fx.kind==3) p+=fx.b*4*size;
                if(fx.kind==5)
                {
                    Glow(p+Vector3.up*6*size,right*4*size,Vector3.up*10*size,new Color(0.76f,0.96f,1,0.86f));
                    continue;
                }
                if(fx.kind==6)
                {
                    float radius=fx.b.y*(1-size*size*0.7f);
                    for(int i=0;i<13;i++)
                    {
                        float a=i*2.4f;
                        Vector3 offset=(right*Mathf.Cos(a)+up*Mathf.Sin(a))*radius*(i/19f);
                        Glow(p+offset,right*radius*0.59f,up*radius*0.59f,new Color(1,0.085f,0.003f,size));
                    }
                }
                float r=9*size;
                Glow(p,right*r,up*r,orange);
                Glow(p,right*r*2,up*r*0.18f,new Color(1,0.68f,0.19f));
            }
            mesh.Clear();
            if(vertices.Count==0) return;
            if(vertices.Count>65535 && mesh.indexFormat!=UnityEngine.Rendering.IndexFormat.UInt32) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,coords);
            mesh.SetTriangles(indices,0);
        }

        public void Dispose()
        {
            Object.Destroy(mesh); Object.Destroy(mat);
            Object.Destroy(heavy); Object.Destroy(light);
        }
    }
}
