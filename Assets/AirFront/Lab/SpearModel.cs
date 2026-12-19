using System.Collections.Generic;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Lab
{
    // Черновой объём по Docs/References/Spear-Profile.png. X рисунка направлена к носу.
    public sealed class SpearModel
    {
        const string Hull = "596E7B", Dark = "233542", Steel = "87999F", Red = "AA4039", White = "DADFD9";
        readonly Shapes art;
        readonly Transform root;
        readonly float scale;
        readonly Renderer[] exhausts = new Renderer[4];
        readonly Transform[] plumes = new Transform[4];
        readonly Transform[] pivots = new Transform[4];
        public Transform MainBarrel { get; private set; }
        public Transform DefenceBarrel { get; private set; }
        Transform mainBase, mainJoint, defenceBase, defenceJoint;

        public SpearModel(Transform root, Shapes art, SpearSetup setup)
        {
            this.root = root;
            this.art = art;
            scale = setup.length / (1206 - 94);
            Loft("Hull", Hull,
                (94,309,332,4), (132,309,352,6), (160,309,378,7), (340,309,378,7.8f),
                (412,309,382,7.8f), (425,309,440,7.8f), (564,309,440,7.8f),
                (576,327,440,7.8f), (762,327,440,7.8f), (793,327,422,7.6f),
                (866,327,402,7), (1040,327,399,4.6f), (1108,327,399,2.4f), (1136,392,398,1.3f));
            Loft("Prow", Steel, (1065,396,398,2.5f), (1085,366,414,3.8f),
                (1100,370,420,4.2f), (1175,395,403,1.4f), (1206,397,398,0.12f));
            Loft("Keel", Hull, (583,436,512,1), (604,436,528,1), (706,436,438,1));
            Loft("Keel band", White, (586,438,518,1.03f), (602,438,526,1.03f));
            Loft("Bridge", Hull, (329,309,310,5.8f), (342,272,310,6.1f), (519,272,310,6.1f), (538,309,310,5.8f));
            Loft("Glass", "192F3B", (455,278,289,6.18f), (521,278,289,6.18f), (530,287,289,5.7f));
            Loft("Bridge roof", Hull, (342,246,273,5.4f), (511,246,273,5.4f));
            Loft("Foredeck", Dark, (864,323,328,4), (868,323,336,4), (1010,323,336,3.4f), (1015,323,328,3.4f));
            Loft("Bow plate", Dark, (1044,323,330,3), (1111,323,336,2), (1118,334,336,2));
            for (int side = -1; side <= 1; side += 2)
            {
                var fin = Loft("Tail plane", Hull, (227,405,407,0.2f), (255,366,414,1.6f), (356,366,369,1.6f));
                fin.localPosition = Vector3.right * (side * 7.1f);
                for (int j = 0; j < 5; j++)
                    Box("Window rib", 460 + j * 13, 284, side * 6.2f, 0.1f, 1.15f, 0.13f, Hull);
                for (int j = 0; j < 4; j++)
                    Box("Hull band", 461 + j * 14, 428, side * 7.82f, 0.1f, 1.8f, 0.8f, j == 0 ? White : Dark);
                Box("Stripe", 201, 368, side * 7.25f, 0.12f, 1.2f, 3.2f, White);
                Box("Stripe", 227, 368, side * 7.4f, 0.12f, 1.2f, 1.5f, Red);
            }
            Deck();
            for (int i = 0; i < 4; i++) Engine(i, setup);
        }

        void Deck()
        {
            Box("VLS", 262, 303, 0, 10.1f, 1.4f, 12.8f, Dark);
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
                Box($"Cell {4 * row + col + 1:00}", 217 + row * 30, 294, (col - 1.5f) * 2.4f, 2.1f, 0.6f, 2.65f, Steel);
            Box("203 mm ring", 633, 320, 0, 8.6f, 0.82f, 8.6f, Dark, PrimitiveType.Cylinder);
            mainBase = Pivot(root,"Main traverse",GunMount.Main.Axis);
            Loft("Twin 203 mm", "6E838C", (568,282,285,3.7f), (584,282,314,4.1f), (665,287,317,4.1f), (683,295,316,3.2f)).SetParent(mainBase,true);
            mainJoint = Pivot(mainBase,"Elevation",Vector3.forward*GunMount.Main.Offset);
            MainBarrel = Pivot(mainJoint,"Common sight",Vector3.zero);
            MainBarrel.localRotation = Quaternion.Euler(90,0,0);
            for(int side=-1;side<=1;side+=2)
            {
                var axis = Pivot(mainJoint,"203 mm",Vector3.right*(side*GunMount.HalfSpacing));
                Barrel(axis,GunMount.Main);
                art.Part(axis,"Mantlet",Vector3.forward*1.35f,new Vector3(1.4f,1.55f,1.4f),Steel,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
                art.Part(axis,"Muzzle ring",Vector3.forward*(GunMount.Main.Length-0.36f),new Vector3(0.95f,0.35f,0.95f),Steel,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
            }
            Box("Radome", 478, 208, 0, 5, 3.65f, 5, White, PrimitiveType.Capsule);
            Box("Radar base", 478, 242, 0, 6, 0.44f, 6, Dark, PrimitiveType.Cylinder);
            Box("CIWS base", 387, 242, 0, 4.9f, 0.43f, 4.9f, Dark, PrimitiveType.Cylinder);
            defenceBase = Pivot(root,"CIWS traverse",GunMount.Defence.Axis);
            art.Part(defenceBase,"CIWS",Vector3.zero,new Vector3(3.4f,2.2f,4.4f),Hull);
            art.Part(defenceBase,"CIWS sight",new Vector3(0,1.25f,-1.4f),new Vector3(2.9f,0.53f,2.8f),Steel).localRotation = Quaternion.Euler(-22,0,0);
            defenceJoint = Pivot(defenceBase,"Elevation",Vector3.forward*GunMount.Defence.Offset);
            DefenceBarrel = Pivot(defenceJoint,"20 mm Gatling",Vector3.zero);
            DefenceBarrel.localRotation=Quaternion.Euler(90,0,0);
            float length=GunMount.Defence.Length;
            for(int i=0;i<6;i++)
            {
                var radial=Quaternion.Euler(0,60*i,0)*Vector3.right*0.215f;
                art.Part(DefenceBarrel,"Tube",radial+Vector3.up*(length/2),
                    new Vector3(0.165f,length/2,0.165f),Dark,PrimitiveType.Cylinder);
            }
            foreach(float y in new[]{0.9f,length*0.6f,length-0.44f})
                art.Part(DefenceBarrel,"Band",Vector3.up*y,new Vector3(0.69f,0.16f,0.69f),Steel,PrimitiveType.Cylinder);
        }

        static Transform Pivot(Transform parent,string name,Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent,false);
            joint.localPosition = position;
            return joint;
        }

        Transform Barrel(Transform joint,GunMount gun)
        {
            var barrel = art.Part(joint,"Barrel",Vector3.forward*(gun.Length/2),
                new Vector3(gun.Radius*2,gun.Length/2,gun.Radius*2),Dark,PrimitiveType.Cylinder);
            barrel.localRotation = Quaternion.Euler(90,0,0);
            return barrel;
        }

        void Engine(int index, SpearSetup setup)
        {
            var frame = new GameObject("Engine " + (index + 1)).transform;
            pivots[index] = frame;
            frame.SetParent(root, false);
            frame.localPosition = setup.Mount(index);
            frame.localRotation = Quaternion.identity;
            Vector3 hub = frame.localPosition;
            hub.x *= 0.5f;
            art.Part(root, "Trunnion", hub, new Vector3(Mathf.Abs(hub.x)*2, 2.4f, 3.2f), Dark);
            art.Part(root, "Pivot", frame.localPosition, new Vector3(3.2f, 2.6f, 3.2f), Steel, PrimitiveType.Cylinder).localEulerAngles = Vector3.forward * 90;
            void Ring(string name, float z, float diameter, float depth, string color)
            {
                var piece = art.Part(frame, name, Vector3.forward * z, new Vector3(diameter, depth * 0.5f, diameter), color, PrimitiveType.Cylinder);
                piece.localEulerAngles = new Vector3(90, 0, 0);
            }
            Ring("Nacelle", 0, 4.6f, 15.7f, "465B6A");
            Ring("Collar", -6.8f, 4.7f, 0.55f, Steel);
            Ring("Outlet", -8.2f, 4.2f, 1.3f, Dark);
            Ring("Intake", 7.9f, 3.75f, 0.25f, Dark);
            Ring("Lip", 7, 4.7f, 0.6f, Hull);
            Ring("Exhaust", -8.9f, 3.4f, 0.1f, Red);
            exhausts[index] = frame.GetChild(frame.childCount - 1).GetComponent<Renderer>();
            plumes[index] = art.Part(frame, "Thrust", Vector3.back * 9, Vector3.one, "FF846A", PrimitiveType.Sphere);
        }

        float rotor, lastShots;

        public void Show(FlightState state,int shots)
        {
            if(shots!=lastShots) rotor=Time.time+0.04f;
            if(Time.time<rotor) DefenceBarrel.Rotate(0,3000*Time.deltaTime,0);
            lastShots=shots;
            mainBase.localRotation = Quaternion.Euler(0,state.mainGun.x,0);
            mainJoint.localRotation = Quaternion.Euler(-state.mainGun.y,0,0);
            defenceBase.localRotation = Quaternion.Euler(0,state.defenceGun.x,0);
            defenceJoint.localRotation = Quaternion.Euler(-state.defenceGun.y,0,0);
            for (int i = 0; i < 4; i++)
            {
                float p = state.enginePower[i];
                pivots[i].localRotation = Turbine.Rotation(state.tilt[i], state.swivel[i]);
                exhausts[i].sharedMaterial = art.Paint(state.engineHp[i] == 0 ? "110F14" : p > 0 ? "FF624A" : Red);
                plumes[i].localScale = new Vector3(2.4f, 2.4f, 12) * p;
            }
        }

        Vector3 Pos(float x, float y, float side) => new(side, (374 - y) * scale, (x - 650) * scale);
        Transform Box(string name, float x, float y, float offset, float w, float h, float l, string color,
            PrimitiveType type = PrimitiveType.Cube) => art.Part(root, name, Pos(x, y, offset), new Vector3(w,h,l), color, type);

        // Поперечные сечения. Первые три координаты в пикселях рисунка, полуширина в метрах.
        Transform Loft(string name, string color, params (float x, float top, float bottom, float halfWidth)[] slices)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = vertices.Count;
                vertices.AddRange(new[] {a,b,c,d});
                triangles.AddRange(new[] {n,n+1,n+2, n,n+2,n+3});
            }

            Vector3[] prev = null;
            foreach (var s in slices)
            {
                float w = s.halfWidth;
                float bevel = Mathf.Min(8, (s.bottom - s.top) * 0.2f);
                Vector3[] ring = {
                    Pos(s.x,s.top,-w*0.86f), Pos(s.x,s.top,w*0.86f),
                    Pos(s.x,s.top+bevel,w), Pos(s.x,s.bottom-bevel,w),
                    Pos(s.x,s.bottom,w*0.73f), Pos(s.x,s.bottom,-w*0.73f),
                    Pos(s.x,s.bottom-bevel,-w), Pos(s.x,s.top+bevel,-w)
                };
                if (prev != null)
                    for (int i = 0; i < 8; i++) Quad(prev[i], ring[i], ring[(i+1)%8], prev[(i+1)%8]);
                else
                    for (int i = 1; i < 7; i++) Quad(ring[0],ring[i],ring[i+1],ring[0]);
                prev = ring;
            }
            for (int i = 1; i < 7; i++) Quad(prev[0],prev[i+1],prev[i],prev[0]);
            return art.Surface(root, name, color, vertices, triangles);
        }
    }
}
