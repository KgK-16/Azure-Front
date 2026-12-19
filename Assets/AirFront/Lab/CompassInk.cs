using System.Collections.Generic;
using UnityEngine;

namespace AirFront.Lab
{
    // Одна динамическая сетка в экранных пикселях. Знаки читаются на фоне воды и корпуса.
    sealed class CompassInk : System.IDisposable
    {
        readonly Mesh mesh = new() { name = "Compass" };
        readonly Material material;
        readonly Font font = Font.CreateDynamicFontFromOSFont("Segoe UI", 18);
        readonly List<Vector3> points = new(4096);
        readonly List<Vector2> uv = new(4096);
        readonly List<Color32> colors = new(4096);
        readonly List<int> indices = new(6144);
        readonly Color32 ink = new(6,23,37,220);
        readonly Vector2 solid = new(-1,-1);
        int size;

        public CompassInk(Camera camera)
        {
            var obj = new GameObject("Compass", typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(camera.transform,false);
            material = new Material(Resources.Load<Shader>("AirFrontCompass"));
            mesh.MarkDynamic();
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.allowOcclusionWhenDynamic = false;
        }

        public void Begin(float scale)
        {
            points.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            size = Mathf.RoundToInt(15 * scale);
            font.RequestCharactersInTexture("0123456789 СЮЗВПОм",size,FontStyle.Bold);
            material.mainTexture = font.material.mainTexture;
        }

        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 color)
        {
            int n = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int j=0; j<4; j++) colors.Add(color);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n+2); indices.Add(n+3); indices.Add(n);
        }

        public void Stroke(Vector2 a,Vector2 b,float width,Color32 color)
        {
            Vector2 v = Vector2.Perpendicular(b-a).normalized * (width/2);
            Quad(a+v,b+v,b-v,a-v,color);
            for (int i=0; i<4; i++) uv.Add(solid);
        }

        public void Line(Vector2 a,Vector2 b,float width,Color32 color)
        {
            Stroke(a,b,width+2,ink);
            Stroke(a,b,width,color);
        }

        public void Label(Vector2 pos,string text,Color32 color)
        {
            float width = 0;
            foreach(char ch in text)
                if (font.GetCharacterInfo(ch,out var g,size,FontStyle.Bold)) width += g.advance;
            float x = Mathf.Round(pos.x - width/2);
            float y = Mathf.Round(pos.y - size*0.36f);
            Stroke(pos - Vector2.right*(width/2+4),pos + Vector2.right*(width/2+4),size+5,ink);
            foreach(char ch in text)
            {
                if (!font.GetCharacterInfo(ch,out var g,size,FontStyle.Bold)) continue;
                Quad(new(x+g.minX,y+g.minY),new(x+g.maxX,y+g.minY),
                    new(x+g.maxX,y+g.maxY),new(x+g.minX,y+g.maxY),color);
                uv.Add(g.uvBottomLeft); uv.Add(g.uvBottomRight); uv.Add(g.uvTopRight); uv.Add(g.uvTopLeft);
                x += g.advance;
            }
        }

        public void End()
        {
            mesh.Clear();
            mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,false);
            mesh.bounds = new Bounds(Vector3.forward*3,Vector3.one*4);
        }

        public void Dispose()
        {
            Object.Destroy(mesh); Object.Destroy(material); Object.Destroy(font);
        }
    }
}
