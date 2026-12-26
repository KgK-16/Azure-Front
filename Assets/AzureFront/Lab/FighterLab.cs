using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed class FighterLab : MonoBehaviour
    {
        internal FighterFlight flight;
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
            model=new FighterModel(plane.transform,art,recon ? "Recon" : "Seablade");
            start=fjord ? FjordMap.StartPoint(0) : ocean ? SunriseOcean.StartPoint(0,0) : Vector3.zero;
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
            OnApplicationFocus(Application.isFocused);
        }

        void Restart()
        {
            flight.body.isKinematic=false;
            flight.Spawn(start,heading);
            crashed=false;
            throttleAxis=next=0;
            guidance.Reset(flight.body.rotation);
            model.Show(flight.solver.state);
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
            throttleAxis=0;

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
            if(k.rKey.wasPressedThisFrame) { Restart(); return; }
            if(k.hKey.wasPressedThisFrame) help=!help;
            throttleAxis=(k.shiftKey.isPressed?1:0)-(k.ctrlKey.isPressed?1:0);
            guidance.Read(k,Mouse.current,flight.body.rotation*Vector3.forward);
        }

        void FixedUpdate()
        {
            if(crashed) return;
            var p=flight.body.position;
            if(p.y<=Mathf.Max(0,fjord ? fjord.Height(p) : 0)+1)
            {
                crashed=true;
                flight.body.isKinematic=true;
                return;
            }
            float dt=Time.fixedDeltaTime;
            flight.command.power=Mathf.Clamp01(flight.command.power+throttleAxis*flight.solver.data.throttle_per_s*dt);
            flight.command.axes=guidance.Command(flight,dt);
            flight.Tick(dt);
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
            model.Show(flight.solver.state);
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
            controls.text=guidance.Assisted
                ? "W S  PITCH    A D  BANK    Q E  YAW    I  MODE    SHIFT CTRL  POWER    RMB  VIEW    R  RESET    H  HELP    ESC  MENU"
                : "W S  PITCH    A D  BANK    Q E  YAW    I  MODE    SHIFT CTRL  POWER    MOUSE  VIEW    RMB  CENTER    R  RESET    H  HELP";
            title.text=callsign+"   /   "+(World ? SceneManager.GetActiveScene().name.ToUpperInvariant() : "TEST RANGE")+
                "\n"+FighterGuidance.Name(FighterGuidance.Mode)+"    I  "+FighterGuidance.Name(FighterGuidance.Next(FighterGuidance.Mode));
            var v=rb.linearVelocity;
            var a=flight.solver.state;
            float bank=Mathf.DeltaAngle(rb.rotation.eulerAngles.z,0);
            attitude.text=$"BANK  {bank:+0;-0;0}    VS  {v.y:+0;-0;0} M/S\nWING AOA  {a[0].alpha:F1}  /  {a[1].alpha:F1}";
            string spool = callsign==FighterModel.Recon ? $"PROP {a[5].spool*100:F0}%"
                : $"SPOOL {a[6].spool*100:F0} / {a[7].spool*100:F0}%";
            readout.text=crashed ? "IMPACT   /   R TO RESTART" :
                $"{v.magnitude*3.6f:F0} KM/H     {rb.position.y:F0} M     POWER {flight.command.power*100:F0}%     {spool}";
        }

        void OnDestroy()
        {
            if(panel) Destroy(panel);
            UnityEngine.Cursor.lockState=CursorLockMode.None;
            UnityEngine.Cursor.visible=true;
        }
    }
}
