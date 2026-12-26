using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // Batches are in aircraft meters, relative to their own hinge where applicable.
    internal sealed class FighterModel
    {
        public const string Recon = "XFA Recon";
        public const string Name = "XFA Seablade 6.1";
#pragma warning disable CS0649
        [Serializable] sealed class Model { public Batch[] batches; }
        [Serializable] sealed class Batch
        {
            public string color;
            public int joint;
            public float[] xyz, pivot, axis;
            public int[] indices;
        }

#pragma warning restore CS0649
        readonly Transform[] controls = new Transform[7];
        readonly Vector3[] axes = new Vector3[7];

        static Vector3 Read(float[] v,int n=0) => new(v[n],v[n+1],v[n+2]);

        public FighterModel(Transform root,Shapes art,string resource)
        {
            Load(root,art,resource,controls,axes);
        }

        public static void Load(Transform root,Shapes art,string resource,Transform[] joints=null,Vector3[] directions=null)
        {
            var model=JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(resource).text);
            foreach(var b in model.batches)
            {
                var vertices=new List<Vector3>(b.xyz.Length/3);
                for(int i=0;i<b.xyz.Length;i+=3) vertices.Add(Read(b.xyz,i));
                var mesh=art.Surface(root,b.joint<0 ? "Airframe" : "Control "+b.joint,
                    b.color,vertices,new List<int>(b.indices));
                mesh.localPosition=Read(b.pivot);
                if(b.color=="20394D") art.Paint(b.color).SetFloat("_Smoothness",.92f);
                if(b.joint<0) continue;
                joints[b.joint]=mesh;
                directions[b.joint]=Read(b.axis).normalized;
            }
        }

        public void Show(StationFlight.State[] state)
        {
            bool propeller = controls[6] != null;
            for(int i=0;i<(propeller ? 5 : 6);i++)
                controls[i].localRotation=Quaternion.AngleAxis(state[i].deflection,axes[i]);
            if(!propeller) return;
            // Both rows share the thrust station, with opposite blade pitch and spin.
            float step=Time.deltaTime*state[5].spool*3600;
            controls[5].Rotate(axes[5],step);
            controls[6].Rotate(axes[6],-step);
        }
    }
}
