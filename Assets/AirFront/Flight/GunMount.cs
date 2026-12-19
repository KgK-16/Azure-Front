using UnityEngine;

namespace AirFront.Flight
{
    // Координаты в системе корпуса. X в паре углов — азимут, Y — возвышение.
    public readonly struct GunMount
    {
        public readonly Vector3 Axis;
        public readonly float Offset, Length, Radius, YawRate, ElevationRate, Ceiling;
        public const float HalfSpacing = 0.96f;
        readonly bool twin;
        public static readonly GunMount Main = new(new(0,7.56f,-1.68f),4.3f,11.1f,0.475f,20,40,45,true);
        public static readonly GunMount Defence = new(new(0,14.4f,-26.02f),1.75f,5.75f,0.345f,60,80,90);
        public static float SightRadius(float length) => 0.65f * length;

        GunMount(Vector3 axis,float offset,float length,float radius,float yaw,float pitch,float max,bool twin=false)
        {
            Axis = axis; Offset = offset; Length = length; Radius = radius;
            this.twin = twin;
            YawRate = yaw; ElevationRate = pitch; Ceiling = max;
        }

        // Верхние поверхности палубы, кормовой ступени, мостика, крыши и обтекателя.
        // В отличие от внешнего BoxCollider эта геометрия есть и у хоста без графики.
        static readonly Bounds[] Deck = {
            Slab(7.8f,-31,39,4.65f), Slab(7.8f,-54,-7.3f,6.45f),
            Slab(6.2f,-31.6f,-11.2f,10.12f), Slab(5.5f,-30.5f,-13.7f,12.7f),
            Slab(2.55f,-19.6f,-14.45f,20.1f)
        };

        static Bounds Slab(float halfWidth,float back,float front,float height) =>
            new(new Vector3(0,height/2,(back+front)/2),new Vector3(2*halfWidth,height,front-back));

        static bool Clip(float origin,float direction,float lo,float hi,ref float near,ref float far)
        {
            if (Mathf.Abs(direction)<0.00001f) return origin>=lo && origin<=hi;
            float a = (lo-origin)/direction, b = (hi-origin)/direction;
            near = Mathf.Max(near,Mathf.Min(a,b));
            far = Mathf.Min(far,Mathf.Max(a,b));
            return near <= far;
        }

        public float Floor(float yaw)
        {
            if (twin)
                return Mathf.Max(BarrelFloor(yaw,-HalfSpacing),BarrelFloor(yaw,HalfSpacing));
            return BarrelFloor(yaw,0);
        }

        float BarrelFloor(float yaw,float lateral)
        {
            Vector3 flat = Quaternion.Euler(0,yaw,0) * Vector3.forward;
            Vector3 pivot = Axis + Offset * flat + Vector3.Cross(Vector3.up,flat)*lateral;
            float floor = -90;
            foreach (var box in Deck)
            {
                float near = 0, far = Length;
                Vector3 lo = box.min - Vector3.one * Radius, hi = box.max + Vector3.one * Radius;
                if (!Clip(pivot.x,flat.x,lo.x,hi.x,ref near,ref far) ||
                    !Clip(pivot.z,flat.z,lo.z,hi.z,ref near,ref far)) continue;
                float height = hi.y - pivot.y;
                float limit;
                if (height >= 0)
                {
                    // Поднять ствол над кромкой или повернуть так, чтобы дуло до неё не дошло.
                    limit = Mathf.Min(Mathf.Atan2(height,near),Mathf.Acos(Mathf.Clamp01(near/Length)));
                }
                else
                {
                    if (near*near + height*height >= Length*Length) continue;
                    limit = Mathf.Min(Mathf.Atan2(height,far),Mathf.Asin(height/Length));
                }
                floor = Mathf.Max(floor,limit*Mathf.Rad2Deg);
            }
            return floor;
        }

        public Vector3 Joint(float yaw) => Axis + Quaternion.Euler(0,yaw,0)*Vector3.forward*Offset;
        public Vector3 Muzzle(Vector2 angles,int barrel) =>
            Joint(angles.x) + Direction(angles)*Length +
            Quaternion.Euler(0,angles.x,0)*Vector3.right*(barrel==2?0:barrel==0?-HalfSpacing:HalfSpacing);
        public static Vector3 Direction(Vector2 angles) =>
            Quaternion.Euler(-angles.y,angles.x,0)*Vector3.forward;

        public Vector2 Step(Vector2 current, Vector3 target, float dt)
        {
            Vector3 v = target - Axis;
            float yaw = Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(v.y,Mathf.Sqrt(v.x*v.x+v.z*v.z)-Offset)*Mathf.Rad2Deg;
            float next = Mathf.MoveTowardsAngle(current.x,yaw,YawRate*dt);
            float floor = Floor(next);
            // Если на пути надстройка, сначала поднимаем ствол. Угол никогда не меняется скачком.
            if (floor > current.y + ElevationRate*dt || floor > Ceiling)
            {
                next = current.x;
                floor = Mathf.Max(floor,Floor(next));
            }
            float elevation = Mathf.MoveTowards(current.y, Mathf.Min(Ceiling,Mathf.Max(pitch,floor)),ElevationRate*dt);
            return new Vector2(Mathf.DeltaAngle(0,next),elevation);
        }
    }
}
