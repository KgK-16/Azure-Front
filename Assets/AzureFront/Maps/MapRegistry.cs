using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AzureFront
{
    [Serializable]
    public sealed class MapDefinition
    {
        public const int GridSamples = 4097;
        [Serializable] public sealed class Layout { public Site[] sites; }
        [Serializable]
        public struct Entry { public float x, y, z, yaw; }
        public string id, label, template;
        public string weather, grade;
        public int version, order;
        public bool templateForest, civil;
        public float span, margin;
        public Entry[] entries;
        [NonSerialized] internal string folder;
        public float Radius => span * .5f;
        public float SpawnLimit => Radius - margin;
        public bool Tiled => template == "archipelago";
        public bool Ocean => template == "ocean";
        public string Scene => Ocean ? "Sunrise Ocean" : "Fjord";
        public string SessionKey => id == MapRegistry.LandId || id == MapRegistry.SeaId ? Scene : "map/" + id;
        public Vector3 Start(int team, float altitude)
        {
            var e = entries[team];
            return new Vector3(e.x, Ocean ? altitude : e.y, e.z);
        }

        public string FilePath(string name) => Path.Combine(folder, name);

        internal void Validate()
        {
            if (version != (Tiled ? 2 : 1) || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label) ||
                id != id.ToLowerInvariant() || (!Ocean && !Tiled && template != "highlands") ||
                !((Tiled ? span == IslandTerrain.Count * IslandTerrain.Width : span > 0 && span <= 81920) && margin >= 0 && SpawnLimit >= 36500) ||
                entries?.Length != 2) throw new InvalidDataException("Invalid map metadata");
            foreach (var e in entries)
                if (!float.IsFinite(e.x + e.y + e.z + e.yaw) || Mathf.Max(Mathf.Abs(e.x),Mathf.Abs(e.z)) >
                    (Ocean || Tiled ? Radius : 40960)) throw new InvalidDataException("Invalid map entry");
            if (civil && (!Tiled || new FileInfo(FilePath("Civil.gz")).Length < 16))
                throw new InvalidDataException("Invalid civil layer");
            if (Ocean) return;
            if (Tiled)
            {
                foreach (string file in new[] { "Heights.gz", "Splits.gz", "Normals.png" })
                    if (new FileInfo(FilePath(file)).Length < 16) throw new InvalidDataException(file);
            }
            else
            {
                Check("Heights.bytes", GridSamples * GridSamples * 2);
                Check("Splits.bytes", GridSamples * GridSamples);
                ReadSites();
            }
            using (var chart = new BinaryReader(File.OpenRead(FilePath("Relief.png"))))
                if (chart.ReadUInt64() != 0x0A1A0A0D474E5089UL) throw new InvalidDataException("Expected PNG chart");
        }

        void Check(string name, int size)
        {
            var f = new FileInfo(FilePath(name));
            if (!f.Exists || f.Length != size)
                throw new InvalidDataException("Missing or invalid " + name);
        }

        public Site[] ReadSites()
        {
            var sites = JsonUtility.FromJson<Layout>(File.ReadAllText(FilePath("Sites.json")))?.sites;
            if (sites == null) throw new InvalidDataException("Missing sites array");
            var ids = new HashSet<string>();
            foreach (var s in sites)
                if (s == null || string.IsNullOrEmpty(s.id) || !ids.Add(s.id) ||
                    !float.IsFinite(s.x+s.y+s.z+s.yaw) || Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.z)) > Radius)
                    throw new InvalidDataException("Invalid or duplicate site");
            return sites;
        }
    }

    // Only metadata is resident before a session chooses a terrain package.
    public static class MapRegistry
    {
        public const string LandId = "fjord", SeaId = "sunrise";
        static MapDefinition[] maps;
        public static IReadOnlyList<MapDefinition> All => maps ??= Discover();
        public static MapDefinition Find(string id)
        {
            int index = Index(id);
            if (index >= 0) return All[index];
            throw new ArgumentException("Unknown map " + id);
        }
        public static int Index(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].id == id) return i;
            return -1;
        }
        public static MapDefinition Next(string id) => All[(Index(id)+1)%All.Count];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => maps = null;

        static MapDefinition[] Discover()
        {
            var found = new List<MapDefinition>();
            string root = Path.Combine(Application.streamingAssetsPath,"Maps");
            foreach (var folder in Directory.GetDirectories(root))
            {
                string file = Path.Combine(folder,"map.json");
                if (!File.Exists(file)) continue;
                try
                {
                    var m = JsonUtility.FromJson<MapDefinition>(File.ReadAllText(file));
                    if (m == null || m.id != Path.GetFileName(folder)) throw new InvalidDataException("Map ID must match folder");
                    m.folder = folder;

#if UNITY_EDITOR
                    if (Path.GetFileName(folder) == LandId && m.id == LandId) m.folder = Path.Combine(Application.dataPath,"AzureFront","Fjord");
#endif
                    m.Validate();
                    found.Add(m);
                }
                catch (Exception ex) { Debug.LogWarning($"Skipping map {file}: {ex.Message}"); }
            }
            found.Sort((a,b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.id,b.id));
            if (!found.Exists(m=>m.id == LandId && !m.Ocean) || !found.Exists(m=>m.id == SeaId && m.Ocean))
                throw new InvalidDataException("Missing built-in map package in " + root);
            return found.ToArray();
        }
    }
}
