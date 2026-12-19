using UnityEngine;

namespace AirFront.Combat
{
    public enum Round : byte { AP203, HE203, APDS20, ReferenceAP120 }
    public enum Result { None, Water, Penetrated, Blocked, Ricochet }

    public readonly struct Ammunition
    {
        public readonly int damage, penetration;
        // Сопротивление сохранено по исходным замерам Docs/Ballistics-reference.csv.
        const float Drag203=0.00004538f, Drag20=0.00032466f;
        public readonly float speed, drag, blastRadius;
        public readonly ushort lifeTicks;
        Ammunition(int damage,int penetration,float speed,float drag,ushort lifeTicks,float blastRadius=0)
        {
            this.damage=damage; this.penetration=penetration; this.speed=speed;
            this.drag=drag; this.blastRadius=blastRadius;
            this.lifeTicks=lifeTicks;
        }

        // Один раз рассчитано по длине горизонтальной эталонной траектории до 40 и 3 км.
        // Проверка в SegmentChecks. В бою сравниваем только возраст с лимитом.
        const ushort Life203=4304, Life20=254;
        static readonly Ammunition[] Profiles = {
            new(300,4,800,Drag203,Life203),
            new(500,2,800,Drag203,Life203,18),
            new(5,1,1000,Drag20,Life20),
            new(80,3,0,0,0) // только эталон сравнения урона
        };

        public static ref readonly Ammunition For(Round round) => ref Profiles[(int)round];

        public Result Resolve(int armour,Vector3 velocity,Vector3 normal)
        {
            // Отсчёт от нормали, равенство на 70° относится к рикошету.
            float cosine = Mathf.Abs(Vector3.Dot(velocity.normalized,normal.normalized));
            if(cosine <= Mathf.Cos(70*Mathf.Deg2Rad)+0.000001f) return Result.Ricochet;
            return penetration>=armour ? Result.Penetrated : Result.Blocked;
        }
    }

    public static class Ballistics
    {
        // Скорость относительно неподвижного воздуха. Оцениваем ускорение в середине шага.
        public static void Move(ref Vector3 position,ref Vector3 velocity,float seconds,Vector3 gravity,float drag)
        {
            float dt=seconds*0.5f;
            float scale=1-drag*velocity.magnitude*dt;
            float x=velocity.x*scale+gravity.x*dt;
            float y=velocity.y*scale+gravity.y*dt;
            float z=velocity.z*scale+gravity.z*dt;
            float k=drag*Mathf.Sqrt(x*x+y*y+z*z);
            float dx=(gravity.x-k*x)*seconds;
            float dy=(gravity.y-k*y)*seconds;
            float dz=(gravity.z-k*z)*seconds;
            position.x+=(velocity.x+dx*0.5f)*seconds;
            position.y+=(velocity.y+dy*0.5f)*seconds;
            position.z+=(velocity.z+dz*0.5f)*seconds;
            velocity.x+=dx;
            velocity.y+=dy;
            velocity.z+=dz;
        }
    }
}
