using System;
using UnityEngine;
using AzureFront.Lab;

namespace AzureFront
{
    public sealed class FjordMap : MonoBehaviour
    {
        public TextAsset heights,layout;
        public Texture2D relief,pineAtlas,stands;
        public Material alpine;
        public Shader seaShader,skyShader,forestShader;
        Mesh forestGrid;
        Material forest;
        Terrain land;
        TerrainData data;
        Material sea,sky;
        public Renderer Water { get; private set; }

        [Serializable] public class Site
        {
            public string id;
            public float x,z,y,yaw;
            public bool airfield;
            public Vector3 Position => new(x,y,z);
        }
        [Serializable] public class Layout { public Site[] sites; }
        public Site[] Sites { get; private set; }
        public TerrainCollider Ground => land.GetComponent<TerrainCollider>();
        public float Height(Vector3 p) => land.SampleHeight(p)+land.transform.position.y;
        public const int N=4097;
        public const float Radius=37500;
        public static Vector3 StartPoint(int team) => team==0 ? new Vector3(-37800,1450,-37800) : new Vector3(37800,2050,37800);
        public static float Bearing(int team) => team==0 ? 45 : 225;

        public void Build(Shapes art,bool headless)
        {
            Sites=JsonUtility.FromJson<Layout>(layout.text).sites;
            var raw=heights.bytes;
            if(raw.Length!=N*N*2) throw new InvalidOperationException("Expected 4097 x 4097 R16 LE");
            var elevation=new float[N,N];
            int i=0;
            for(int z=0;z<N;z++)
            for(int x=0;x<N;x++,i+=2)
                elevation[z,x]=(raw[i]+256*raw[i+1])/65535f;
            CachePeaks(elevation);
            data=new TerrainData { heightmapResolution=N, size=new Vector3(81920,5000,81920) };
            data.SetHeights(0,0,elevation);
            var obj=Terrain.CreateTerrainGameObject(data);
            obj.name="Fjord   /   20 m";
            obj.transform.position=new Vector3(-40960,-1000,-40960);
            land=obj.GetComponent<Terrain>();
            if(!Ground) obj.AddComponent<TerrainCollider>().terrainData=data;
            land.heightmapPixelError=3;
            land.basemapDistance=150000;
            land.drawInstanced=true;
            land.materialTemplate=alpine;
            if(headless) return;
            BuildForest();
            sky=new Material(skyShader);
            RenderSettings.skybox=sky;
            sea=new Material(seaShader);
            Water=art.Part(null,"Fjord sea",Vector3.down,new Vector3(81920,2,81920),"295976").GetComponent<Renderer>();
            Water.sharedMaterial=sea;
            Water.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach(var site in Sites) BuildSite(site,art);
        }

        // The shader anchors these crown slots to world cells. See Docs/Decisions/Alpine.md.
        void BuildForest()
        {
            // One shuffled rank per 40 m block. Pad by the block diagonal for camera snapping.
            int[] ranges={1900,1640,1300,1100,970,890,790,740,670,640,600,550,520,490,450,420};
            var vertices=new System.Collections.Generic.List<Vector3>(128000);
            // Near blocks first so their opaque pixels can reject more distant foliage.
            int extent=(ranges[0]+57)/40;
            for(int ring=0;ring<=extent;ring++)
            for(int z=-ring;z<=ring;z++)
            for(int x=-ring;x<=ring;x++)
            {
                if(Mathf.Abs(x)!=ring && Mathf.Abs(z)!=ring) continue;
                int distanceSquared=(x*x+z*z)*1600;
                for(int rank=0;rank<ranges.Length;rank++)
                {
                    int radius=ranges[rank]+57;
                    if(distanceSquared>radius*radius) break;
                    for(int k=0;k<4;k++)
                        vertices.Add(new Vector3(x,64*ranges[rank]+4*rank+k,z));
                }
            }
            var indices=new int[vertices.Count/4*6];
            int cursor=0;
            for(int start=0;start<vertices.Count;start+=4)
            {
                indices[cursor++]=start; indices[cursor++]=start+2; indices[cursor++]=start+1;
                indices[cursor++]=start+1; indices[cursor++]=start+2; indices[cursor++]=start+3;
            }
            forestGrid=new Mesh {name="Fjord crowns",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            forestGrid.SetVertices(vertices);
            forestGrid.SetIndices(indices,MeshTopology.Triangles,0,false);
            forestGrid.bounds=new Bounds(Vector3.zero,new Vector3(83000,8000,83000));
            forestGrid.UploadMeshData(true);
            forest=new Material(forestShader);
            forest.SetTexture("_Stand",stands);
            forest.SetTexture("_Pines",pineAtlas);
            forest.SetTexture("_Ground",data.heightmapTexture);
            forest.SetTexture("_Catchments",alpine.GetTexture("_Catchments"));
            forest.SetTexture("_Massif",alpine.GetTexture("_Massif"));
            var obj=new GameObject("Fjord woodland");
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=forestGrid;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=forest;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        // Full-resolution collision is needed only below the highest point in the crossed blocks.
        // Each 320 m block includes the outer row and column of its neighbours.
        readonly float[,] peaks=new float[256,256];
        void CachePeaks(float[,] samples)
        {
            for(int z=0;z<256;z++)
            for(int x=0;x<256;x++)
            {
                float high=0;
                for(int v=0;v<=16;v++)
                for(int u=0;u<=16;u++)
                    high=Mathf.Max(high,samples[16*z+v,16*x+u]);
                peaks[z,x]=high*5000-999;
            }
        }

        static int Block(float v)=>Mathf.Clamp(Mathf.FloorToInt((v+40960)/320),0,255);
        public bool NearGround(Vector3 a,Vector3 b)
        {
            float low=Mathf.Min(a.y,b.y);
            int x0=Block(Mathf.Min(a.x,b.x)),x1=Block(Mathf.Max(a.x,b.x));
            int z0=Block(Mathf.Min(a.z,b.z)),z1=Block(Mathf.Max(a.z,b.z));
            for(int z=z0;z<=z1;z++)
            for(int x=x0;x<=x1;x++)
                if(low<=peaks[z,x]) return true;
            return false;
        }

        // All pads sit on level terrain. The markings have no separate collision surface.
        void BuildSite(Site s,Shapes art)
        {
            var root=new GameObject(s.id).transform;
            root.SetPositionAndRotation(s.Position,Quaternion.Euler(0,s.yaw,0));
            string tint=s.id[0]=='B'?"3AA7EC":"EF6444";
            void Slab(float x,float z,float w,float l,string paint,float h=.12f)
            {
                var t=art.Part(root,"Pavement",new Vector3(x,h-.04f,z),new Vector3(w,.08f,l),paint);
                t.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(s.airfield)
            {
                Slab(0,0,60,2500,"41494C");
                Slab(218,0,34,2170,"667072");
                Slab(335,0,200,720,"697375");
                for(int end=-1;end<=1;end+=2)
                {
                    Slab(115,end*1068,170,34,"667072");
                    Slab(end*28,0,1.4f,2480,"E7E5D6",.22f);
                    for(int i=-5;i<=5;i++)
                        Slab(i*4.6f,end*1210,2.4f,42,"E7E5D6",.22f);
                    Slab(0,end*1160,52,6,tint,.22f);
                    for(int i=0;i<3;i++)
                        Slab(335,end*(65+110*i),158,4,"E7B948",.22f);
                }
                for(int i=-18;i<=18;i++) Slab(0,62*i,2,32,"E7E5D6",.22f);
            }
            else
            {
                Slab(0,0,340,270,"646D6C");
                Slab(0,0,120,120,"41494C",.20f);
                Slab(0,0,44,7,"EFE7CC",.28f);
                for(int j=-1;j<=1;j+=2)
                {
                    Slab(21*j,0,7,60,"EFE7CC",.28f);
                    Slab(0,112*j,300,9,tint,.22f);
                }
            }
        }

        public static Rect Bounds
        {
            get {
                float side=Mathf.Min(Screen.width-24,Screen.height-98);
                return new Rect((Screen.width-side)*.5f,45,side,side);
            }
        }

        public Vector3 Point(Vector2 screen)
        {
            Vector3 p=SeaPoint(screen);
            p.y+=Mathf.Max(0,Height(p));
            return p;
        }

        public static Vector3 SeaPoint(Vector2 screen)
        {
            Rect r=Bounds;
            return new Vector3((screen.x-r.center.x)*75000/r.width,440,(r.center.y-screen.y)*75000/r.height);
        }

        void OnDestroy()
        {
            if(forestGrid) Destroy(forestGrid);
            if(forest) Destroy(forest);
            if(data) Destroy(data);
            if(sea) Destroy(sea);
            if(sky) Destroy(sky);
        }
    }
}
