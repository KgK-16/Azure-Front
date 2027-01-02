using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Design;
using UnityEngine;

// Read the designer's completed procedural surfaces. Never edit a game mesh.
public sealed class GeometryExport : MonoBehaviour
{
    string dir;
    float start, ready;
    bool launched;
    BinaryWriter output;
    StreamWriter audit;
    void Start()
    {
        Application.runInBackground=true;
        var args=Environment.GetCommandLineArgs();
        dir=args[Array.IndexOf(args,"-afGeometry")+1];
        start=Time.realtimeSinceStartup;
    }

    void Update()
    {
        try
        {
            var scene=Assets.Scripts.Game.Instance.SceneManager;
            if(!launched && Time.realtimeSinceStartup-start>4 && scene.InMenuScene && !scene.SceneTransitionInProgress)
            {
                launched=true;
                scene.LoadDesigner(null);
            }
            if(!launched || !scene.InDesignerScene || scene.SceneTransitionInProgress)return;
            var designer=FindFirstObjectByType<DesignerScript>();
            if(!designer || !designer.Aircraft)return;
            if(ready==0)ready=Time.realtimeSinceStartup;
            if(Time.realtimeSinceStartup-ready<3)return;
            enabled=false;
            Save(designer.Aircraft);
            File.WriteAllText(Path.Combine(dir,"complete"),"ok");
            Application.Quit();
        }
        catch(Exception ex){enabled=false;Debug.LogException(ex);Application.Quit();}
    }

    void Vector(Vector3 v){output.Write(v.x);output.Write(v.y);output.Write(v.z);}
    void Begin(int id,string kind,Matrix4x4 mat,int count)
    {
        output.Write(id);output.Write(kind);
        for(int i=0;i<16;i++)output.Write(mat[i]);
        output.Write(count);
    }

    void Save(AircraftScript craft)
    {
        if(craft.Aircraft.Name!=File.ReadAllText(Path.Combine(dir,"request.txt")).Trim())
            throw new InvalidDataException("Designer aircraft mismatch");
        using(audit=new StreamWriter(Path.Combine(dir,"audit.txt")))
        using(output=new BinaryWriter(File.Create(Path.Combine(dir,"geometry.bin"))))
        {
            var root=craft.transform.worldToLocalMatrix;
            foreach(var part in craft.Parts)
            {
                var ps=part.PartScript;
                string type=part.PartType.PartTypeId;
                if(!ps){audit.WriteLine($"Missing {part.Id}");continue;}
                var mat=root*ps.transform.localToWorldMatrix;
                Begin(part.Id,"anchor",mat,0);
                audit.WriteLine($"{part.Id} {type} {mat.GetColumn(3)}");
                var fus=ps.GetModifier<JFuselageScript>();
                if(fus!=null)
                {
                    fus.ReadFinalMesh(m=>{
                        audit.WriteLine($" native {m.Vertices.Length} {m.Triangles.Length} {m.Runs.Length}");
                        if(m.Vertices.Length==0)return;
                        Begin(part.Id,"native",mat,m.Vertices.Length);
                        for(int i=0;i<m.Vertices.Length;i++){
                            Vector(m.Vertices[i].position);Vector(m.Vertices[i].normal);
                        }
                        output.Write(m.Triangles.Length);
                        for(int i=0;i<m.Triangles.Length;i++){
                            var t=m.Triangles[i];output.Write(t.x);output.Write(t.y);output.Write(t.z);
                        }
                        output.Write(m.Runs.Length);
                        for(int i=0;i<m.Runs.Length;i++){
                            output.Write(m.Runs[i].StartTriangles);output.Write(m.Runs[i].MaterialId);
                        }
                    });
                }
                bool procedural=fus!=null || type.StartsWith("JWing") || type.StartsWith("ControlSurface") ||
                    type.StartsWith("ModifierWindow") || type.StartsWith("GearBay");
                foreach(var filter in ps.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(filter.GetComponentInParent<PartScript>()!=ps)continue;
                    var m=filter.sharedMesh;
                    var renderer=filter.GetComponent<MeshRenderer>();
                    bool visible=renderer && renderer.enabled && filter.gameObject.activeInHierarchy;
                    if(!m)continue;
                    audit.WriteLine($" render {filter.name} / {m.name} v={m.vertexCount} read={m.isReadable} on={visible}");
                    if(!visible || m.vertexCount==0)continue;
                    // Stock components retain placement and dimensions only.
                    if(!procedural || !m.isReadable)
                    {
                        var bounds=m.bounds;
                        Begin(part.Id,"bounds",root*filter.transform.localToWorldMatrix*
                            Matrix4x4.TRS(bounds.center,Quaternion.identity,bounds.size),0);
                        continue;
                    }
                    var normals=m.normals;
                    if(normals.Length!=m.vertexCount)
                    {
                        audit.WriteLine($" Missing normals for {part.Id}");
                        continue;
                    }
                    Begin(part.Id,"render",root*filter.transform.localToWorldMatrix,m.vertexCount);
                    var vertices=m.vertices;
                    for(int i=0;i<vertices.Length;i++){Vector(vertices[i]);Vector(normals[i]);}
                    int[] indices=m.triangles;
                    output.Write(indices.Length/3);
                    foreach(var j in indices)output.Write(j);
                    output.Write(m.subMeshCount);
                    int offset=0;
                    for(int i=0;i<m.subMeshCount;i++){
                        output.Write(offset);output.Write(i);offset+=(int)m.GetIndexCount(i)/3;
                    }
                }
            }
            output.Write(-1);
        }
    }
}
