using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureFront.Lab
{
    // One bounded batch per effect material. Visibility never changes simulation lifetime.
    internal sealed class WorldBillboards : System.IDisposable
    {
        readonly Mesh mesh;
        readonly Material material;
        readonly List<Vector3> vertices;
        readonly List<Color32> colors;
        readonly List<Vector4> corners;
        readonly int[] indices;
        readonly Plane[] planes = new Plane[6];
        Camera camera;
        Bounds bounds;
        int count;

        internal WorldBillboards(string shader, int capacity)
        {
            if (capacity < 1 || capacity > 16383) throw new System.ArgumentOutOfRangeException(nameof(capacity));
            mesh = new Mesh { name = shader };
            mesh.MarkDynamic();
            material = new Material(Resources.Load<Shader>(shader));
            vertices = new(capacity*4);
            colors = new(capacity*4);
            corners = new(capacity*4);
            indices = new int[capacity*6];
            for (int i=0; i<capacity; i++)
            {
                int j = i*6, k = i*4;
                indices[j]=k; indices[j+1]=indices[j+3]=k+1;
                indices[j+2]=indices[j+5]=k+2; indices[j+4]=k+3;
            }
        }

        internal void Begin(Camera view)
        {
            count = 0;
            camera = view;
            vertices.Clear();
            corners.Clear();
            colors.Clear();
            if (camera) GeometryUtility.CalculateFrustumPlanes(camera,planes);
        }

        internal bool Add(Vector3 position, float radius, float phase, Color color, bool hot = false)
        {
            if (!camera || count*6 >= indices.Length || radius <= 0 || color.a < .002f) return false;
            // The shader expands a point to a camera-facing square.
            var extent = new Bounds(position, Vector3.one*(2.829f*radius));
            if (!GeometryUtility.TestPlanesAABB(planes,extent)) return false;
            if (count++ == 0) bounds = extent;
            else bounds.Encapsulate(extent);
            for (int j=0;j<4;j++)
            {
                vertices.Add(position);
                corners.Add(new Vector4((j&1)*2-1,(j>>1)*2-1,hot ? -radius : radius,phase));
                colors.Add(color);
            }
            return true;
        }

        internal void Submit()
        {
            if (count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,corners);
            mesh.SetTriangles(indices,0,count*6,0,false);
            mesh.bounds = bounds;
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,camera,0,null,ShadowCastingMode.Off,false);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
