using UnityEngine;

namespace AzureFront.Match
{
    internal enum Formation { Line, Wedge, Column }
    internal enum TargetPriority { Attacker, Nearest }

    [System.Serializable]
    internal sealed class FleetRules
    {
        public int hull = 9000, engine = 100, speed = 275, armor = 4, damage = 100, reload = 100;
        public int radar = 100, optics = 12, signature = 100, standoff = 8500, evasion = 100, reaction = 5;
        public TargetPriority priority;
        public void Validate()
        {
            hull = Mathf.Clamp(hull, 1500, 30000);
            engine = Mathf.Clamp(engine, 50, 1000);
            speed = Mathf.Clamp(speed, 150, 400);
            armor = Mathf.Clamp(armor, 1, 4);
            damage = Mathf.Clamp(damage, 25, 300);
            reload = Mathf.Clamp(reload, 25, 200);
            radar = Mathf.Clamp(radar, 0, 150);
            optics = Mathf.Clamp(optics, 0, 30);
            signature = Mathf.Clamp(signature, 10, 100);
            standoff = Mathf.Clamp(standoff, 1000, 15000);
            evasion = Mathf.Clamp(evasion, 0, 150);
            priority = (TargetPriority)Mathf.Clamp((int)priority, 0, 1);
            reaction = Mathf.Clamp(reaction, 5, 50);
        }
    }

    [System.Serializable]
    internal sealed class SkirmishRules
    {
        const string Key = "AzureFront.Skirmish.v1";
        public FleetRules blue = new(), red = new();
        public int allies = 2, opponents = 3, gap = 15, spacing = 2600, clearance = 650, heading;
        [SerializeField] int arena; // Read legacy v1 presets by their old numeric selection.
        public string mapId;
        public MapDefinition Map => MapRegistry.Find(mapId ?? (arena == 1 ? MapRegistry.SeaId : MapRegistry.LandId));
        public Formation formation;
        public int minutes, friendlyFire = 1, proximity = 5, clutter = 45;
        public int Count => allies + 1 + opponents;
        public int Side => allies + 1;
        public FleetRules Fleet(int id) => id < Side ? blue : red;

        public void Validate()
        {
            blue ??= new FleetRules();
            red ??= new FleetRules();
            blue.Validate();
            red.Validate();
            allies = Mathf.Clamp(allies, 0, 7);
            opponents = Mathf.Clamp(opponents, 1, 8);
            if (string.IsNullOrEmpty(mapId)) mapId = arena == 1 ? MapRegistry.SeaId : MapRegistry.LandId;
            if (MapRegistry.Index(mapId) < 0) mapId = MapRegistry.LandId;
            gap = Mathf.Clamp(gap, 2, 40);
            spacing = Mathf.Clamp(spacing, 600, 4000);
            clearance = Mathf.Clamp(clearance, 150, 3000);
            formation = (Formation)Mathf.Clamp((int)formation, 0, 2);
            if (formation == Formation.Column) spacing = Mathf.Min(spacing, 200 * (((int)(Map.SpawnLimit * 2) - gap * 1000) / (200 * Mathf.Max(1, Count - 2))));
            heading = Mathf.Clamp(heading, 0, 8);
            minutes = Mathf.Clamp(minutes, 0, 60);
            friendlyFire = Mathf.Clamp(friendlyFire, 0, 1);
            proximity = Mathf.Clamp(proximity, 1, 10);
            clutter = Mathf.Clamp(clutter, 10, 100);
        }

        // Both preview and world use the same local formation offsets.
        public Vector3 Offset(int id)
        {
            bool ally = id < Side;
            int n = ally ? id : id - Side;
            int rank = (n + 1) / 2;
            float lateral = formation == Formation.Column ? 0 : rank * (n % 2 == 1 ? -1 : 1) * spacing;
            float depth = formation == Formation.Wedge ? rank * .55f * spacing : formation == Formation.Column ? n * spacing : 0;
            return new Vector3(lateral, 0, (ally ? -1 : 1) * (gap * 500 + depth));
        }

        public static SkirmishRules Load()
        {
            var rules = new SkirmishRules();
            if (PlayerPrefs.HasKey(Key))
            {
                try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), rules); }
                catch (System.ArgumentException) { return new SkirmishRules(); }
            }
            rules.Validate();
            return rules;
        }

        public void Save()
        {
            Validate();
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }
}
