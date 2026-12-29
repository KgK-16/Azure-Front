using UnityEngine;

namespace AzureFront.Combat
{
    // Hash collisions can add raycasts but cannot hide occupied cells.
    // See Docs/Decisions/Projectiles.md for the padding rule.
    sealed class TargetGrid
    {
        readonly float cellScale;
        public TargetGrid(float cellSize) => cellScale = 1f / cellSize;
        const float Margin = 32f;
        readonly ushort[] marks = new ushort[32768];
        ushort epoch;
        Vector3 min, max;

        internal float OccupiedFraction()
        {
            int count = 0;
            foreach (ushort stamp in marks) if (stamp == epoch) count++;
            return (float)count / marks.Length;
        }

        public void Clear()
        {
            if (epoch == ushort.MaxValue)
            {
                System.Array.Clear(marks, 0, marks.Length);
                epoch = 0;
            }
            epoch++;
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
        }

        int Cell(float metres) => Mathf.FloorToInt(metres * cellScale);
        static int Index(int x, int y, int z) =>
            unchecked((x * 73856093 ^ y * 19349663 ^ z * 83492791) & 32767);

        public void Mark(Bounds bounds)
        {
            Vector3 a = bounds.min - Vector3.one * Margin;
            Vector3 b = bounds.max + Vector3.one * Margin;
            min = Vector3.Min(min, a);
            max = Vector3.Max(max, b);
            int x1 = Cell(b.x), y1 = Cell(b.y), z1 = Cell(b.z);
            for (int x = Cell(a.x); x <= x1; x++)
                for (int y = Cell(a.y); y <= y1; y++)
                    for (int z = Cell(a.z); z <= z1; z++)
                        marks[Index(x, y, z)] = epoch;
        }

        public bool MayHit(Vector3 start, Vector3 path)
        {
            // Long segments can leave the padded cell coverage. Always cast them.
            if (path.sqrMagnitude >= Margin * Margin) return true;
            if (start.y < min.y || start.y > max.y || start.x < min.x || start.x > max.x ||
               start.z < min.z || start.z > max.z) return false;
            return marks[Index(Cell(start.x), Cell(start.y), Cell(start.z))] == epoch;
        }
    }
}
