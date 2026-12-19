using UnityEngine;

namespace AirFront.Combat
{
    // Консервативная сетка. Совпадение хешей разных ячеек добавляет лишний BoxCast,
    // но никогда не исключает занятую ячейку. На снаряд ничего не выделяется.
    sealed class TargetGrid
    {
        const float CellScale=1f/64f;
        const float Margin=32f;
        readonly ushort[] marks=new ushort[32768];
        ushort epoch;
        Vector3 min,max;

        public void Clear()
        {
            if(epoch==ushort.MaxValue)
            {
                System.Array.Clear(marks,0,marks.Length);
                epoch=0;
            }
            epoch++;
            min=Vector3.positiveInfinity;
            max=Vector3.negativeInfinity;
        }

        static int Cell(float metres) => Mathf.FloorToInt(metres*CellScale);
        static int Index(int x,int y,int z) =>
            unchecked((x*73856093 ^ y*19349663 ^ z*83492791)&32767);

        public void Mark(Bounds bounds)
        {
            Vector3 a=bounds.min-Vector3.one*Margin;
            Vector3 b=bounds.max+Vector3.one*Margin;
            min=Vector3.Min(min,a);
            max=Vector3.Max(max,b);
            int x1=Cell(b.x), y1=Cell(b.y), z1=Cell(b.z);
            for(int x=Cell(a.x);x<=x1;x++)
            for(int y=Cell(a.y);y<=y1;y++)
            for(int z=Cell(a.z);z<=z1;z++)
                marks[Index(x,y,z)]=epoch;
        }

        public bool MayHit(Vector3 start,Vector3 path,float radius)
        {
            // Если призма может выйти за запас за один шаг, проверяем без отсечения.
            float safe=Margin-radius;
            if(safe<=0 || path.sqrMagnitude>=safe*safe) return true;
            if(start.y<min.y || start.y>max.y || start.x<min.x || start.x>max.x ||
               start.z<min.z || start.z>max.z) return false;
            return marks[Index(Cell(start.x),Cell(start.y),Cell(start.z))]==epoch;
        }
    }
}
