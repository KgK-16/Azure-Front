using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // Batches are in aircraft meters, relative to their own hinge where applicable.
    internal sealed class FighterModel
    {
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
        readonly Transform[] controls = new Transform[6];
        readonly Vector3[] axes = new Vector3[6];

        static Vector3 Read(float[] v,int n=0) => new(v[n],v[n+1],v[n+2]);

        public FighterModel(Transform root,Shapes art)
        {
            var model=JsonUtility.FromJson<Model>(Resources.Load<TextAsset>("Seablade").text);
            foreach(var b in model.batches)
            {
                var vertices=new List<Vector3>(b.xyz.Length/3);
                for(int i=0;i<b.xyz.Length;i+=3) vertices.Add(Read(b.xyz,i));
                var mesh=art.Surface(root,b.joint<0 ? "Airframe" : "Control "+b.joint,
                    b.color,vertices,new List<int>(b.indices));
                mesh.localPosition=Read(b.pivot);
                if(b.color=="20394D") art.Paint(b.color).SetFloat("_Smoothness",.92f);
                if(b.joint<0) continue;
                controls[b.joint]=mesh;
                axes[b.joint]=Read(b.axis).normalized;
            }
        }

        public void Show(StationFlight.State[] state)
        {
            for(int i=0;i<controls.Length;i++)
                controls[i].localRotation=Quaternion.AngleAxis(state[i].deflection,axes[i]);
        }
    }
}
