using System;
using System.Collections.Generic;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Lab
{
    internal sealed class DeckHatches
    {
        readonly Transform[] lids;
        readonly float[] angles;

        // Separate the exported covers. Two source covers were already standing upright.
        internal static void Split(Shapes art, HardpointData[] cells, string color, List<Vector3> v, List<int> faces)
        {
            foreach (var cell in cells)
            {
                if (cell.doorTicks == 0) continue;
                var box = new Bounds(cell.position + Vector3.up * (cell.hatchWidth * .5f - .1f),
                    new Vector3(cell.hatchWidth + .01f, cell.hatchWidth + .2f, cell.hatchLength + .01f));
                var lid = new List<int>();
                int write = 0;
                for (int j = 0; j < faces.Count; j += 3)
                {
                    if (box.Contains(v[faces[j]]) && box.Contains(v[faces[j+1]]) && box.Contains(v[faces[j+2]]))
                    {
                        if (!art.cover) for (int k = 0; k < 3; k++) lid.Add(faces[j+k]);
                    }
                    else for (int k = 0; k < 3; k++) faces[write++] = faces[j+k];
                }
                faces.RemoveRange(write, faces.Count - write);
                if (art.cover || lid.Count == 0 || !lid.TrueForAll(i => Mathf.Abs(v[i].y - cell.position.y) < .15f)) continue;
                var points = new List<Vector3>();
                var map = new Dictionary<int,int>();
                for (int j = 0; j < lid.Count; j++)
                {
                    int old = lid[j];
                    if (!map.TryGetValue(old, out int index))
                    {
                        map[old] = index = points.Count;
                        points.Add(v[old] - cell.position);
                    }
                    lid[j] = index;
                }
                var source = art.Surface(null, "Cell cover", color, points, lid);
                art.cover = source.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(source.gameObject);
            }
        }

        internal DeckHatches(Transform root, Shapes art, HardpointData[] cells)
        {
            lids = new Transform[cells.Length];
            angles = new float[cells.Length];
            for (int i = 0; i < lids.Length; i++)
            {
                var cell = cells[i];
                if (cell.doorTicks == 0) continue;
                var hinge = lids[i] = new GameObject("Cell " + (i+1)).transform;
                hinge.SetParent(root, false);
                float sign = i % 2 == 0 ? -1 : 1;
                Vector3 side = Vector3.right * (sign * cell.hatchWidth * .5f);
                hinge.localPosition = cell.position + side;
                angles[i] = -sign * 90;
                if (art.cover) art.Visual(hinge, "Cover", "87999F", art.cover).localPosition = -side;
                else art.Part(hinge, "Cover", -side, new Vector3(cell.hatchWidth,.2f,cell.hatchLength), "87999F");
                art.Part(root, "Cell rim", cell.position + Vector3.up * .003f,
                    new Vector3(cell.hatchWidth-.02f,.02f,cell.hatchLength-.02f), "172431");
                art.Part(root, "Tube", cell.position + Vector3.up * .021f,
                    new Vector3(1.7f,.01f,1.7f), "090F17", PrimitiveType.Cylinder);
            }
        }

        internal void Draw(ReadOnlySpan<Hardpoint> rack, int tick)
        {
            for (int i = 0; i < lids.Length; i++)
                if (lids[i]) lids[i].localRotation = Quaternion.Euler(0,0,angles[i]*rack[i].Door(tick));
        }
    }
}
