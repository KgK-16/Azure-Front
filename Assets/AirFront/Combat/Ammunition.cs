using UnityEngine;

namespace AirFront.Combat
{
    public enum Round { AP203, HE203, HE20, ReferenceAP120 }
    public enum Result { None, Water, Penetrated, Blocked, Ricochet }

    public readonly struct Ammunition
    {
        public readonly int damage, penetration;
        public readonly float speed, blastRadius;
        Ammunition(int damage,int penetration,float speed,float blastRadius=0)
        {
            this.damage=damage; this.penetration=penetration; this.speed=speed;
            this.blastRadius=blastRadius;
        }

        public static Ammunition For(Round round) => round switch {
            Round.AP203 => new(300,4,900),
            Round.HE203 => new(500,2,900,18),
            Round.HE20 => new(5,1,1200),
            Round.ReferenceAP120 => new(80,3,0), // только эталон сравнения урона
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
        // Шаг в мировых метрах, время в секундах. Сопротивление пока не задано.
        public static void Move(ref Vector3 position,ref Vector3 velocity,float seconds)
        {
            Vector3 delta=Physics.gravity*seconds;
            position+=(velocity+delta*0.5f)*seconds;
            velocity+=delta;
        }
    }
}
