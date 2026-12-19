using AirFront.Flight;
using AirFront.Combat;
using UnityEngine;

namespace AirFront.Lab
{
    public sealed class Instruments
    {
        static readonly Color Ink = new Color32(11,26,38,227);
        static readonly Color Teal = new Color32(104,232,208,255);
        static readonly Color Dim = new Color32(182,204,217,255);
        static readonly Color Red = new Color32(255,131,105,255);
        GUIStyle style;

        void Label(float x, float y, string value, int size, Color color, bool bold = false)
        {
            style.fontSize = size;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, 600, size + 12), value, style);
        }

        static void Rect(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x,y,w,h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static string Reload(int ticks) => ticks==0 ? "ГОТОВ" : $"{ticks*FireRange.Dt:F1} с";

        void Weapons(float x, PilotCommand pilot, GunStatus gun, int hp)
        {
            Rect(x,110,284,140,Ink);
            Label(x+20,120,pilot.gatling ? "ПВО    /    20 мм    APDS" :
                "ГК    /    2 × 203 мм    "+(pilot.highExplosive?"ОФ":"ББ"),17,Teal,true);
            if(pilot.gatling)
                Label(x+20,151,$"50 выстр./с     •     Выпущено  {gun.smallShots}",15,Color.white);
            else
            {
                Label(x+20,151,"Л   "+Reload(gun.left),15,gun.next==0?Teal:Dim,true);
                Label(x+151,151,"П   "+Reload(gun.right),15,gun.next==1?Teal:Dim,true);
            }
            Label(x+20,181,hp==0?"КОРПУС РАЗРУШЕН   /   R":$"Корпус   {hp} HP",15,hp==0?Red:Color.white,true);
            if(!pilot.gatling && gun.delay>0 && hp>0)
                Label(x+165,181,$"Огонь   {gun.delay*FireRange.Dt:F1} с",14,Dim);
            Label(x+20,215,"ЛКМ  Огонь     F  ГК / ПВО     B  ББ / ОФ",13,Dim,true);
            if(gun.reportTicks<=0) return;
            Rect(x,256,284,70,Ink);
            string target=gun.target switch {
                <6 => "ЩИТ "+gun.target, 6 => "КОРПУС", 11 => "РАКЕТА", 12 => "БОМБА",
                _ => "ТУРБИНА "+(gun.target-6)
            };
            Label(x+20,264,$"{target}    /    БРОНЯ {gun.armour}",14,Dim,true);
            bool hit=gun.result==Result.Penetrated;
            string result=hit?$"−{gun.damage} HP":gun.result==Result.Ricochet?"Рикошет":"Непробитие";
            Label(x+20,290,$"{result}    •    Осталось {gun.remaining}",15,hit?Teal:Red,true);
        }

        public void Draw(FlightState s, string mode, bool help, SpearSetup ship, PilotCommand pilot, GunStatus gun)
        {
            style ??= new GUIStyle(GUI.skin.label) {
                font = Font.CreateDynamicFontFromOSFont("Segoe UI", 18), padding = new RectOffset()
            };
            var old = GUI.matrix;
            float zoom = Mathf.Min(Screen.width / 1360f, Screen.height / 760f);
            float w = Screen.width / zoom, h = Screen.height / zoom;
            GUI.matrix = Matrix4x4.Scale(new Vector3(zoom,zoom,1));
            Rect(26,24,333,80,Ink);
            Rect(26,24,4,80,Teal);
            Label(49,33,"AIR FRONT    /    КОПЬЁ",22,Color.white,true);
            Label(49,69,"01    •    " + mode,14,Teal,true);
            if (pilot.freeLook)
            {
                Rect(26,108,333,35,Ink);
                Label(49,114,"СВОБОДНЫЙ ОБЗОР   •   ОРУДИЯ ЗАКРЕПЛЕНЫ",13,Teal,true);
            }
            float x = w - 310;
            Weapons(x,pilot,gun,s.hullHp);
            Rect(x,24,284,80,Ink);
            Label(x+20,34,"ИНСТРУКТОР",14,Dim,true);
            Label(x+20,57,s.assist ? "Стабилизация" : "Ручной режим",22,s.assist ? Teal : Red,true);
            float mid = w/2;
            Rect(mid-175,24,350,80,Ink);
            Label(mid-155,34,$"РАЗГОН   /   {ship.cruiseKmh:F0} КМ/Ч",14,Dim,true);
            Label(mid-155,55,$"{s.accelerationTime:F2} с",24,s.cruiseReached ? Teal : Color.white,true);
            Label(mid+40,34,"МАССА",14,Dim,true);
            Label(mid+40,55,$"{ship.mass.Tonnes:F0} т",24,Color.white,true);
            if (help)
            {
                Rect(26,h-212,380,183,Ink);
                Label(44,h-199,"ПКМ   Удерживать для свободного обзора",14,Teal,true);
                Label(44,h-174,"Стрелки    Поворот сопел       Esc    Выход",16,Color.white);
                Label(44,h-147,"W / S    Высота       A / D    Курс       Q / E    Крен",15,Color.white);
                Label(44,h-120,"Shift / Ctrl    Тяга       I    Инструктор",16,Color.white);
                Label(44,h-93,"1–4    Отказ двигателя       R    Сброс",16,Color.white);
                Label(44,h-66,"Мышь   Обзор    C   Шкала    V   Борт    H   Скрыть",15,Dim);
            }
            x = w - 398;
            Rect(x,h-186,372,157,Ink);
            Label(x+18,h-173,"ДВИГАТЕЛИ    /    ТЯГА",13,Teal,true);
            Label(x+222,h-173,"НАКЛОН      БОК",13,Teal,true);
            for (int i = 0; i < 4; i++)
            {
                float y = h - 144 + i*26;
                bool off = s.engineHp[i] <= 0;
                Label(x+18,y,$"{i+1}    " + (i < 2 ? "Л" : "П"),14,Dim,true);
                Rect(x+65,y+7,80,6,new Color32(68,86,99,255));
                if (!off) Rect(x+65,y+7,80*s.enginePower[i],6,Teal);
                Label(x+155,y,off ? "ОТКАЗ" : $"{s.enginePower[i]*100:F0} %",14,off?Red:Color.white,true);
                Label(x+222,y,$"{s.tilt[i]:F1}°",14,Dim);
                Label(x+302,y,$"{s.swivel[i]:+0.0;-0.0;0}°",14,Dim);
            }
            x = mid - 263;
            float top = h-140;
            Rect(x,top,526,111,Ink);
            string[] labels = {"КМ/Ч","ВЫСОТА, М","КУРС","ГАЗ"};
            string[] values = {$"{s.velocity.magnitude*3.6f:F1}",$"{s.position.y:F0}",$"{Mathf.RoundToInt(s.rotation.eulerAngles.y)%360:000}°",$"{s.throttle*100:F0}%"};
            for (int i = 0; i < 4; i++)
            {
                float px = x + 19 + i*129;
                Label(px,top+9,labels[i],13,Dim,true);
                Label(px,top+29,values[i],30,Color.white,true);
            }
            Label(x+19,top+77,$"Крен   {Mathf.DeltaAngle(0,s.rotation.eulerAngles.z):+0.0;-0.0;0}°",14,Teal);
            Label(x+148,top+77,$"Цель   {s.altitude:F0}",14,Teal);
            Label(x+277,top+77,$"Цель   {s.heading:F0}°",14,Teal);
            Label(x+406,top+77,$"Подъём  {s.lift*100:F0}%",13,Teal);
            GUI.matrix = old;
        }
    }
}
