using AirFront.Flight;
using UnityEngine;

namespace AirFront.Lab
{
    // Одна мировая сфера. Азимут 000° = +Z, 090° = +X, высота положительна вверх.
    public sealed class NavigationSphere : System.IDisposable
    {
        readonly Camera cam;
        readonly CompassInk ink;
        readonly float radius;
        Vector3 center;
        float px;
        static readonly Color32 White = new(244,251,255,255), Target = new(76,255,215,255),
            Path = new(67,255,105,255), Gun = new(222,198,255,255);
        static readonly string[] Labels = {"С 000","030","060","В 090","120","150","Ю 180","210","240","З 270","300","330"};

        public NavigationSphere(Camera camera, float length)
        {
            cam = camera;
            ink = new CompassInk(camera);
            radius = length * 0.65f;
        }

        public static Vector3 Bearing(float angle) => Quaternion.Euler(0,angle,0) * Vector3.forward;
        public static Vector3 Surface(Vector3 origin,float r,Vector3 direction) => origin + r * direction.normalized;
        Vector2 At(Vector3 direction, float factor = 1) =>
            cam.WorldToScreenPoint(Surface(center, radius * factor, direction));

        public void Draw(Transform ship, SpearModel model, FlightState state, bool visible)
        {
            center = ship.position;
            px = Mathf.Max(0.85f, Mathf.Min(cam.pixelHeight/900f,cam.pixelWidth/1440f));
            ink.Begin(px);
            if (visible)
            {
                Vector3 nose = ship.forward;
                Vector3 course = Bearing(state.heading);
                Ring(nose, course);
                Cross(model.MainBarrel.up,"120 мм");
                Cross(model.DefenceBarrel.up,"ПВО");
                Heading(nose,course);
                if (state.velocity.sqrMagnitude > 0.01f) Velocity(state.velocity.normalized);
            }
            ink.End();
        }

        void Ring(Vector3 nose,Vector3 course)
        {
            Vector2 previous = At(Vector3.forward);
            Vector2 last = new(-999,-999);
            for (int i=1; i<=180; i++)
            {
                Vector3 d = Bearing(i*2);
                Vector2 p = At(d);
                bool far = Vector3.Dot(cam.transform.forward,d) > 0;
                Color32 color = new(255,192,50,far ? (byte)155 : (byte)255);
                Arc(previous,p,d,color);
                previous = p;
                if (i%5 != 0) continue;
                bool major = i%15 == 0;
                Vector2 outwards = (At(d,1.04f)-p).normalized;
                ink.Line(p,p+outwards*(major ? 11 : 5)*px,(major ? 2 : 1)*px,color);
                if (!major) continue;
                Vector2 label = p + outwards * 32 * px;
                Vector2 diamond = At(course) + (At(course,1.04f)-At(course)).normalized*25*px;
                if ((label-diamond).magnitude < 39*px) label += outwards*39*px;
                if ((label-last).magnitude < 45*px || (label-At(nose)).magnitude < 24*px) continue;
                ink.Label(label, Labels[(i/15)%12], i == 180 ? Target : White);
                last = label;
            }
        }

        void Arc(Vector2 a,Vector2 b,Vector3 d,Color32 color)
        {
            float w = (2.1f - 1.05f * Vector3.Dot(cam.transform.forward,d))*px;
            Vector2 pad = (b-a).normalized * (0.32f*px);
            ink.Stroke(a-pad,b+pad,w+1.6f*px,new Color32(9,24,44,138));
            ink.Stroke(a-pad,b+pad,w,color);
        }

        void Heading(Vector3 nose,Vector3 course)
        {
            // Отдельные дорожки для совпадающих курсов и вектора скорости.
            Vector2 p = At(nose);
            Vector2 f = (p-At(nose,0.87f)).normalized;
            Vector2 side = Vector2.Perpendicular(f)*px;
            Vector2 tip = p-f*13*px;
            ink.Line(tip-f*24*px,tip,3*px,White);
            ink.Line(tip,tip-f*10*px+side*7,3*px,White);
            ink.Line(tip,tip-f*10*px-side*7,3*px,White);
            p = At(course);
            f = (At(course,1.04f)-p).normalized;
            side = Vector2.Perpendicular(f)*px;
            Vector2 a = p+f*14*px, b = p+f*36*px, m = (a+b)/2;
            ink.Line(a,m+side*8,2.7f*px,Target);
            ink.Line(a,m-side*8,2.7f*px,Target);
            ink.Line(b,m+side*8,2.7f*px,Target);
            ink.Line(b,m-side*8,2.7f*px,Target);
        }

        void Cross(Vector3 direction,string name)
        {
            Vector2 p = At(direction);
            for (int i=0; i<4; i++)
            {
                Vector2 arm = (Vector2)(Quaternion.Euler(0,0,i*90)*Vector3.up)*px;
                ink.Line(p+arm*3,p+arm*10,2*px,Gun);
            }
            ink.Label(p+Vector2.right*(name.Length > 3 ? 46 : 34)*px,name,Gun);
        }

        void Velocity(Vector3 v)
        {
            Vector2 p = At(v);
            ink.Stroke(p-Vector2.right*2*px,p+Vector2.right*2*px,4*px,Path);
            for (int i=0; i<24; i++)
            {
                float t = i*Mathf.PI/12, t1 = (i+1)*Mathf.PI/12;
                ink.Line(p+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*8*px,
                         p+new Vector2(Mathf.Cos(t1),Mathf.Sin(t1))*8*px,2.8f*px,Path);
            }
            ink.Line(p-Vector2.right*19*px,p-Vector2.right*9*px,2.8f*px,Path);
            ink.Line(p+Vector2.right*19*px,p+Vector2.right*9*px,2.8f*px,Path);
            ink.Line(p+Vector2.up*9*px,p+Vector2.up*16*px,2.8f*px,Path);
        }
        public void Dispose() => ink.Dispose();
    }
}
