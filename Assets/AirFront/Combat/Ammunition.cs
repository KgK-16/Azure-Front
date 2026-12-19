using UnityEngine;

namespace AirFront.Combat
{
    public enum Round { AP203, HE203, APDS20, ReferenceAP120 }
    public enum Result { None, Water, Penetrated, Blocked, Ricochet }

    public readonly struct Ammunition
    {
        public readonly int damage, penetration;
        // Эффективные коэффициенты сопротивления для игровых траекторий из Docs/Ballistics.csv.
        const float Drag203=0.00004538f, Drag20=0.00032466f;
        public readonly float speed, drag, blastRadius;
        Ammunition(int damage,int penetration,float speed,float drag,float blastRadius=0)
        {
            this.damage=damage; this.penetration=penetration; this.speed=speed;
            this.drag=drag; this.blastRadius=blastRadius;
        }

        public static Ammunition For(Round round) => round switch {
            Round.AP203 => new(300,4,900,Drag203),
            Round.HE203 => new(500,2,900,Drag203,18),
            Round.APDS20 => new(5,1,1113,Drag20),
            Round.ReferenceAP120 => new(80,3,0,0), // только эталон сравнения урона
            _ => throw new System.ArgumentOutOfRangeException(nameof(round))
        };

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
            Vector3 half=velocity+(gravity-velocity*(drag*velocity.magnitude))*(seconds*0.5f);
            Vector3 delta=(gravity-half*(drag*half.magnitude))*seconds;
            position+=(velocity+delta*0.5f)*seconds;
            velocity+=delta;
        }
    }
}
