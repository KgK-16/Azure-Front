using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class FighterLab : MonoBehaviour
    {
        internal FighterFlight flight;
        HudArmament stores;
        int sortieKit;
        GunneryView explosions;
        internal Camera chase;
        internal Label readout;
        internal bool review;
        internal VisualElement overlay;
        FjordMap fjord;
        SunriseOcean ocean;
        PanelSettings panel;
        HudSettings settings;
        Label controls, title, attitude;
        FighterGuidance guidance;
        FighterModel model;
        VisualElement cues;
        Vector2 commandPoint, nosePoint;
        bool showCommand, showNose;
        Vector3 start;
        float heading, throttleAxis, next;
        bool help=true, crashed;
        bool World => fjord || ocean;

        string callsign;
        VisualElement blackout;
        AudioSource warning;
        bool pullUp;
        float steering;
        System.Func<Vector3,float> ground;
        FlightRecorder recorder;
        FlightSystems Systems => flight.solver.systems;

        float Surface(Vector3 p)
        {
            if(fjord)
            {
                float height=fjord.Height(p);
                if(height>0) return height;
            }
            if(!World && Mathf.Abs(p.x)<36 && Mathf.Abs(p.z)<2000) return 1;
            return float.NegativeInfinity;
        }

        internal void Initialize(Shapes art,FjordMap terrain,SunriseOcean sea,bool recon)
        {
            callsign=recon ? FighterModel.Recon : FighterModel.Name;
            guidance=new FighterGuidance();
            fjord=terrain;
            ocean=sea;
            chase=new TestRange(art,fjord,0,ocean).Camera;
            var plane=new GameObject(callsign);
            var body=plane.AddComponent<Rigidbody>();
            body.interpolation=RigidbodyInterpolation.Interpolate;
            flight=new FighterFlight(body,AircraftData.Load(recon ? "ReconFlight" : "TwinFin"));
            flight.solver.Prepare();
            ground=Surface;
            if(!World)
            {
                art.Part(null,"Test runway",Vector3.zero,new Vector3(72,2,4000),"454B50");
                for(int i=-49;i<=49;i++)
                    art.Part(null,"Centerline",new Vector3(0,1.015f,i*40),new Vector3(.5f,.02f,15),"F1F1E9");
            }
            model=new FighterModel(plane.transform,art,recon ? "Recon" : "Seablade",Systems.profile);
            start=fjord ? FjordMap.StartPoint(0) : ocean ? SunriseOcean.StartPoint(0,0) : Vector3.zero;
            stores=new HudArmament(art,fjord,start,aircraft:flight);
            explosions=new GunneryView(art,chase,false);
            warning=chase.gameObject.AddComponent<AudioSource>();
            warning.clip=Resources.Load<AudioClip>("PullUp");
            warning.loop=true;
            heading=World ? FjordMap.Bearing(0) : 0;
            Restart();

            panel=ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet=Resources.Load<ThemeStyleSheet>("HudTheme");
            var host=new GameObject("Fighter display");
            host.SetActive(false);
            host.transform.SetParent(transform,false);
            var document=host.AddComponent<UIDocument>();
            document.panelSettings=panel;
            host.SetActive(true);
            overlay=document.rootVisualElement;
            overlay.style.unityFontDefinition=FontDefinition.FromFont(Resources.Load<Font>("Airborne"));
            cues=new VisualElement { pickingMode=PickingMode.Ignore };
            cues.StretchToParentSize();
            cues.generateVisualContent+=DrawCues;
            overlay.Add(cues);
            Label Line(TextAnchor anchor)
            {
                var label=new Label { pickingMode=PickingMode.Ignore };
                label.style.position=Position.Absolute;
                label.style.unityTextAlign=anchor;
                label.style.backgroundColor=new Color(.025f,.075f,.11f,.68f);
                label.style.paddingLeft=label.style.paddingRight=12;
                label.style.paddingTop=label.style.paddingBottom=5;
                overlay.Add(label);
                return label;
            }
            title=Line(TextAnchor.MiddleLeft);
            readout=Line(TextAnchor.MiddleLeft);
            attitude=Line(TextAnchor.MiddleRight);
            controls=Line(TextAnchor.MiddleCenter);
            title.style.left=readout.style.left=attitude.style.right=18;
            title.style.top=attitude.style.top=20;
            readout.style.bottom=62;
            controls.style.left=controls.style.right=18;
            controls.style.bottom=16;

            settings=new HudSettings(overlay,true);
            host.AddComponent<HudPerformance>().Attach(overlay,false);
            blackout=new VisualElement { pickingMode=PickingMode.Ignore };
            blackout.StretchToParentSize();
            blackout.style.backgroundColor=Color.black;
            blackout.style.opacity=0;
            overlay.Add(blackout);
            OnApplicationFocus(Application.isFocused);
        }

        void Restart()
        {
            flight.body.isKinematic=false;
            flight.Spawn(start,heading);
            stores.ops.Reset();
            crashed=pullUp=false;
            warning.Stop();
            steering=0;
            throttleAxis=next=0;
            guidance.Reset(flight.body.rotation);
            model.Show(flight.solver);
        }

        void OnApplicationFocus(bool focus)
        {
            if (settings==null) return;
            guidance.Suspend();
            throttleAxis=0;
            bool grab=focus && !settings.Editing;
            UnityEngine.Cursor.lockState=grab?CursorLockMode.Locked:CursorLockMode.None;
            UnityEngine.Cursor.visible=!grab;
        }

        void Update()
        {
            var k=Keyboard.current;
            throttleAxis=steering=0;
            Systems.braking=false;

            bool esc=k?.escapeKey.wasPressedThisFrame==true, toggle=k?.f4Key.wasPressedThisFrame==true;
            if(settings.Editing || toggle)
            {
                if(!settings.Editing) settings.Open();
                else if(toggle || esc || settings.Closing) settings.Close();
                OnApplicationFocus(Application.isFocused);
                return;
            }
            if(k==null || (!Application.isFocused && !FighterProbe.Active))
            {
                guidance.Suspend();
                return;
            }
            if(esc) { FlightLab.ReturnToMenu(); return; }
            if(k.f2Key.wasPressedThisFrame || k.f3Key.wasPressedThisFrame)
            {
                SceneManager.LoadScene(k.f3Key.wasPressedThisFrame ?
                    (ocean?"Fjord":SunriseOcean.SceneName) : World?"FlightLab":"Fjord");
                return;
            }
            if(Systems.Locked && !crashed) { guidance.Suspend(); return; }
            if(k.rKey.wasPressedThisFrame)
            {
                sortieKit=k.shiftKey.isPressed?(sortieKit+1)%8:0;
                Restart();
                if(sortieKit>0)
                {
                    Systems.Rearm((Combat.Round)((int)Combat.Round.Heat+sortieKit-1));
                    Systems.Balance(flight.body,flight.solver.state);
                    model.Show(flight.solver);
                }
                return;
            }
            if(k.f8Key.wasPressedThisFrame)
            {
                if(recorder==null) recorder=new FlightRecorder(callsign);
                else { recorder.Dispose(); recorder=null; }
            }
            if(k.gKey.wasPressedThisFrame && !Systems.gearBroken) Systems.gearDown=!Systems.gearDown;
            if(Systems.profile.carrier)
            {
                if(k.cKey.wasPressedThisFrame) Systems.launch=!Systems.launch;
                if(k.tKey.wasPressedThisFrame) Systems.hook=!Systems.hook;
            }
            if(Systems.profile.highLift && k.fKey.wasPressedThisFrame) Systems.flapMode=(Systems.flapMode+1)%3;
            if(k.xKey.wasPressedThisFrame) Systems.off=!Systems.off;
            if(k.vKey.wasPressedThisFrame)
            {
                if(Systems.profile.prop) Systems.feather=!Systems.feather;
                else if(Systems.profile.afterburner>0) Systems.burner=!Systems.burner;
            }
            if(Systems.profile.prop)
                Systems.propPitch=Mathf.Clamp(Systems.propPitch+Time.deltaTime*((k.periodKey.isPressed?1:0)-(k.commaKey.isPressed?1:0)),.45f,1);
            if(Systems.profile.vectorAngle>0)
                Systems.vector=Mathf.Clamp01(Systems.vector+Time.deltaTime*((k.pageUpKey.isPressed?1:0)-(k.pageDownKey.isPressed?1:0)));
            if(!crashed && !Systems.Locked) stores.Input(k,flight.body.position,flight.body.rotation);
            if(k.jKey.wasPressedThisFrame)
                for(int i=0;i<Systems.released.Length;i++) if(Systems.Drop(i)) break;
            Systems.braking=k.bKey.isPressed;
            steering=(k.eKey.isPressed?1:0)-(k.qKey.isPressed?1:0);
            if(k.hKey.wasPressedThisFrame) help=!help;
            throttleAxis=(k.shiftKey.isPressed?1:0)-(k.ctrlKey.isPressed?1:0);
            guidance.Read(k,Mouse.current,flight.body.rotation*Vector3.forward);
        }

        void FixedUpdate()
        {
            if(crashed) return;
            if(Systems.Locked)
            {
                throttleAxis=steering=0;
                Systems.braking=false;
            }
            var p=flight.body.position;
            var sys=Systems;
            sys.Detail(0,true,0);
            sys.clearance=p.y-Mathf.Max(0,Surface(p));
            var future=p+flight.body.linearVelocity*3;
            pullUp= !sys.Extended && future.y<Mathf.Max(0,Surface(future))+18 && flight.body.linearVelocity.y< -4;
            if(pullUp && !warning.isPlaying) warning.Play();
            if(!pullUp && warning.isPlaying) warning.Stop();
            if(sys.clearance<=1 || !stores.AircraftTick(!World))
            {
                warning.Stop();
                crashed=true;
                flight.body.isKinematic=true;
                return;
            }
            float dt=Time.fixedDeltaTime;
            flight.command.power=Mathf.Clamp01(flight.command.power+throttleAxis*flight.solver.data.throttle_per_s*dt);
            flight.command.axes=guidance.Command(flight,dt);
            flight.Tick(dt);
            WheelContact.Step(flight,ground,steering,dt,!World);
            recorder?.Write(flight,guidance.Demand,dt);
        }

        internal void Follow() => guidance.Follow(chase,flight.body.transform,fjord);

        bool Project(Vector3 direction,out Vector2 pixel)
        {
            var local=chase.transform.InverseTransformDirection(direction);
            pixel=Vector2.zero;
            if(local.z<=0) return false;
            var p=chase.WorldToScreenPoint(chase.transform.position+direction*1000);
            pixel=new(p.x,Screen.height-p.y);
            return p.x>0 && p.x<Screen.width && p.y>0 && p.y<Screen.height;
        }

        void DrawCues(MeshGenerationContext ctx)
        {
            if(crashed || settings.Editing || review) return;
            var pen=ctx.painter2D;
            float scale=Mathf.Max(.55f,settings.Style.Scale);
            pen.strokeColor=settings.Style.Ink;
            pen.lineWidth=1.6f*scale;
            if(showCommand)
            {
                pen.BeginPath();
                for(int i=0;i<=36;i++)
                {
                    float theta=i*Mathf.PI/18;
                    var pt=commandPoint+new Vector2(Mathf.Cos(theta),Mathf.Sin(theta))*11*scale;
                    if(i==0) pen.MoveTo(pt);
                    else pen.LineTo(pt);
                }
                pen.Stroke();
            }
            if(!showNose) return;
            pen.BeginPath();
            pen.MoveTo(nosePoint+new Vector2(-7,2)*scale);
            pen.LineTo(nosePoint+Vector2.down*2*scale);
            pen.LineTo(nosePoint+Vector2.up*3*scale);
            pen.LineTo(nosePoint+Vector2.down*2*scale);
            pen.LineTo(nosePoint+new Vector2(7,2)*scale);
            pen.Stroke();
        }

        void LateUpdate()
        {
            if(review) return;
            stores.Draw(explosions);
            model.Show(flight.solver);
            blackout.style.opacity=crashed ? 0 : Systems.darkness;
            Follow();
            showNose=guidance.Assisted && Project(flight.body.transform.forward,out nosePoint);
            showCommand=guidance.Assisted && Project(guidance.Target,out commandPoint);
            cues.MarkDirtyRepaint();
            var rb=flight.body;
            if(Time.unscaledTime<next) return;
            next=Time.unscaledTime+.08f;
            var style=settings.Style;
            float size=Mathf.Min(Mathf.Min(Screen.width/1130f,Screen.height/660f),Mathf.Max(.55f,style.Scale));
            void Format(Label label,int points)
            {
                label.style.color=style.Ink;
                label.style.fontSize=points*size;
                label.style.backgroundColor=style.LightPanel ? new Color(.92f,.96f,1,.8f) : new Color(.025f,.075f,.11f,.68f);
            }
            Format(title,17);
            Format(readout,22);
            Format(attitude,18);
            Format(controls,15);
            settings.Layout(true);
            controls.visible=help && !settings.Editing;
            controls.text="W S  PITCH   A D  ROLL   Q E  YAW   SHIFT CTRL  POWER   L  AOA   I  MODE   G  GEAR   B  BRAKE   F  FLAPS   R  RESET   H  HELP\nN NEXT   K FIRE   Z FLARE   O RADAR   Y DRONE   U INBOUND   P REARM   SHIFT P LOAD   SHIFT R KIT";
            var sys=Systems;
            string gear=sys.gearBroken?"LOST":sys.Extended?"DOWN":sys.gear==0?"UP":$"{sys.gear:P0}";
            string flap=!sys.profile.highLift?"N/A":sys.flapMode==0?"AUTO":sys.flapMode==1?"UP":"DOWN";
            title.text=callsign+"   /   "+FighterGuidance.Name(FighterGuidance.Mode)+
                $"   FBW {sys.profile.assist:P0}   AOA {(guidance.Limit?"ON":"OFF")}\nGEAR {gear}   FLAPS {flap}   FUEL {sys.FuelFraction:P0}"+
                (sys.off?"   ENGINE OFF":sys.feather?"   FEATHER":sys.burner?"   AB":"")+
                (pullUp?"   PULL UP":"")+(recorder!=null?"   REC":"")+"\n"+stores.ops.Status();
            var v=rb.linearVelocity;
            var a=flight.solver.state;
            float bank=Mathf.DeltaAngle(rb.rotation.eulerAngles.z,0);
            string incidence=v.magnitude<5?"--":$"{a[0].alpha:F1}  /  {a[1].alpha:F1}";
            attitude.text=$"{sys.load:F1} G    BANK  {bank:+0;-0;0}    VS  {v.y:+0;-0;0} M/S\nWING AOA  {incidence}";
            string spool = callsign==FighterModel.Recon ? $"PROP {a[5].rpm:F0} RPM"
                : $"THRUST {a[6].spool*100:F0} / {a[7].spool*100:F0}%";
            readout.text=crashed ? "IMPACT   /   R TO RESTART" :
                $"{v.magnitude*3.6f:F0} KM/H     {rb.position.y:F0} M     POWER {flight.command.power*100:F0}%     {spool}";
        }


        void OnDestroy()
        {
            recorder?.Dispose();
            explosions?.Dispose();
            flight?.solver.Dispose();
            if(panel) Destroy(panel);
            UnityEngine.Cursor.lockState=CursorLockMode.None;
            UnityEngine.Cursor.visible=true;
        }
    }
}
