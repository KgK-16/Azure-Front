using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureFront
{
    // Districts share a material. Contact geometry also loads on the server.
    // File format and surface codes are in Docs/Decisions/Straits.md.
    internal sealed class CivilWorks : IDisposable
    {
        readonly List<(bool solid, byte[] vertices, int[] indices, Bounds bounds)> parts = new();
        readonly List<Mesh> meshes = new();
        GameObject root;
        static readonly VertexAttributeDescriptor[] Layout = {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3)
        };

        public CivilWorks(string path, bool headless, Action<Vector3, Vector3, Vector3> include)
        {
            using var file = File.OpenRead(path);
            using var stream = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 0x31434641) throw new InvalidDataException("Expected AFC1");
            int count = reader.ReadInt32();
            if (count < 1 || count > 10000) throw new InvalidDataException("Invalid district count");
            int remaining = 128 * 1024 * 1024;
            for (int n = 0; n < count; n++)
            {
                bool solid = reader.ReadBoolean();
                int size = reader.ReadInt32(), length = reader.ReadInt32();
                if (size < 3 || size > 1000000 || length < 3 || length > 6000000 || length % 3 != 0 ||
                    (remaining -= size * 24 + length * 4) < 0)
                    throw new InvalidDataException("Invalid district size");
                byte[] data = reader.ReadBytes(size * 24);
                byte[] raw = reader.ReadBytes(length * 4);
                if (data.Length != size * 24 || raw.Length != length * 4) throw new EndOfStreamException(path);
                if (!solid && headless) continue;
                var indices = new int[length];
                Buffer.BlockCopy(raw, 0, indices, 0, raw.Length);
                foreach (int i in indices)
                    if ((uint)i >= size) throw new InvalidDataException("Invalid district index");
                Vector3 Point(int i) => new(BitConverter.ToSingle(data,i*24),
                    BitConverter.ToSingle(data,i*24+4), BitConverter.ToSingle(data,i*24+8));
                var bounds = new Bounds(Point(0), Vector3.zero);
                for (int i = 0; i < size; i++)
                {
                    Vector3 p = Point(i);
                    bounds.Encapsulate(p);
                    if (!float.IsFinite(p.x+p.y+p.z) || Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 250000 ||
                        p.y < -1000 || p.y > 4000) throw new InvalidDataException("Invalid civil vertex");
                }
                if (solid)
                    for (int i = 0; i < length; i += 3)
                        include(Point(indices[i]), Point(indices[i+1]), Point(indices[i+2]));
                // Flat decks need a nonzero culling volume. See Docs/Decisions/Rendering.md.
                bounds.Expand(1f);
                parts.Add((solid, data, indices, bounds));
            }
            if (stream.ReadByte() != -1) throw new InvalidDataException("Trailing district data");
        }

        public IEnumerator Prepare(Material material)
        {
            root = new GameObject("Civil works");
            int batch = 0;
            foreach (var (solid, vertices, indices, bounds) in parts)
            {
                var obj = new GameObject(solid ? "Structure" : "Pavement") { layer = 30 };
                obj.transform.SetParent(root.transform, false);
                var mesh = new Mesh { name = obj.name, indexFormat = IndexFormat.UInt32 };
                meshes.Add(mesh);
                mesh.SetVertexBufferParams(vertices.Length / 24, Layout);
                mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length);
                mesh.SetTriangles(indices, 0, false);
                mesh.bounds = bounds;
                if (solid) obj.AddComponent<MeshCollider>().sharedMesh = mesh;
                if (material)
                {
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = obj.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                }
                mesh.UploadMeshData(true);
                if (material && ++batch % 24 == 0) yield return null;
            }
            parts.Clear();
            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
            foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh);
        }
    }
}
