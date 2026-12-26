using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    // Commands are world directions. Only the view reads the filtered camera basis.
    internal sealed class FighterGuidance
    {
        // JsonUtility populates the serialized fields from SeabladeView.
#pragma warning disable CS0649
        [System.Serializable]
        sealed class Tuning
        {
            public float sensitivity, orbitSensitivity, distance, minimumZoom, maximumZoom, fov;
            public float framing, downAngle, lookAhead, damping, rollCoupling;
            public float maxBank, bankGain, pitchGain, pitchDamping, rollDamping, yawDamping;
            public float maxIncidence, releaseSeconds, rollRateScale;
            public float damperStrength, limiterStrength, pullStart, pushStart, limitSlope;
        }

#pragma warning restore CS0649
        readonly Tuning tune=JsonUtility.FromJson<Tuning>(Resources.Load<TextAsset>("SeabladeView").text);
        internal const string ModeKey="AzureFront.Seablade.Keyboard";
        internal enum Scheme { Mouse, Keyboard, Manual }
        internal static Scheme Mode;
        internal static Scheme Saved => (Scheme)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey,0),0,2);
        internal static Scheme Next(Scheme mode) => (Scheme)(((int)mode+1)%3);
        internal static string Name(Scheme mode) => mode switch
        {
            Scheme.Mouse => "Mouse assist",
            Scheme.Keyboard => "Keyboard",
            _ => "Full manual"
        };
        public bool Assisted => Mode==Scheme.Mouse;
        public Vector3 Target { get; private set; }
        Vector3 input, held, manual, authority, guided;
        Vector2 orbit;
        Quaternion basis;
        float range, zoom;
        bool free, discard, resetView;

        public void Reset(Quaternion rotation)
        {
            guided=Target=rotation*Vector3.forward;
            basis=rotation;
            manual=authority=Vector3.zero;
            orbit=Vector2.zero;
            range=zoom=tune.distance;
            resetView=true;
            Suspend();
        }

        public void Suspend()
        {
            input=held=Vector3.zero;
            free=false;
            discard=true;
        }

        public void Read(Keyboard k, Mouse mouse, Vector3 forward)
        {
            if(k.iKey.wasPressedThisFrame)
            {
                Mode=Next(Mode);
                guided=Target=forward;
                discard=true;
            }
            float Axis(bool plus,bool minus) => (plus?1:0)-(minus?1:0);
            bool up=k.sKey.isPressed, down=k.wKey.isPressed;
            bool left=k.aKey.isPressed, right=k.dKey.isPressed;
            bool rudderL=k.qKey.isPressed, rudderR=k.eKey.isPressed;
            input=new(Axis(up,down),Axis(right,left),Axis(rudderR,rudderL));
            held=new(up||down?1:0,left||right?1:0,rudderL||rudderR?1:0);
            bool wasFree=free;
            free=!Assisted || (mouse!=null && mouse.rightButton.isPressed);
            if(mouse==null) return;
            zoom=Mathf.Clamp(zoom-mouse.scroll.ReadValue().y*.025f,tune.minimumZoom,tune.maximumZoom);
            var delta=mouse.delta.ReadValue();
            if(discard || (wasFree && !free)) delta=Vector2.zero;
            discard=false;
            if(!Assisted && mouse.rightButton.wasPressedThisFrame) orbit=Vector2.zero;
            else if(free)
            {
                orbit.x=Mathf.DeltaAngle(0,orbit.x+delta.x*tune.orbitSensitivity);
                orbit.y=Mathf.Clamp(orbit.y-delta.y*tune.orbitSensitivity,-82,82);
            }
            else if(Assisted && delta.sqrMagnitude>0)
            {
                float heading=Mathf.Atan2(Target.x,Target.z)*Mathf.Rad2Deg+delta.x*tune.sensitivity;
                float elevation=Mathf.Asin(Mathf.Clamp(Target.y,-1,1))*Mathf.Rad2Deg+delta.y*tune.sensitivity;
                Target=Quaternion.Euler(-Mathf.Clamp(elevation,-89,89),heading,0)*Vector3.forward;
            }
        }

        static float Bank(Quaternion q) => Mathf.Atan2(-(q*Vector3.right).y,(q*Vector3.up).y)*Mathf.Rad2Deg;

        public Vector3 Command(FighterFlight plane,float dt)
        {
            if(!Assisted) { authority=Vector3.one; manual=input; }
            if(Mode==Scheme.Manual) return input;
            var body=plane.body;
            var q=body.rotation;
            var inverse=Quaternion.Inverse(q);
            // Smooth the direction, never the pilot's manual override or rate feedback.
            guided=Vector3.Slerp(guided,Target,1-Mathf.Exp(-16*dt));
            var local=inverse*guided;
            var rate=inverse*body.angularVelocity;
            var air=inverse*(body.linearVelocity-plane.wind);
            float alpha=Mathf.Atan2(-air.y,air.z)*Mathf.Rad2Deg;
            float incidence=-plane.solver.data.stations[0].rotation.x;
            var axes=Assisted ? Steer(plane,dt,local,rate,air,q,alpha,incidence) : input;
            axes.x=Stabilize(axes.x,alpha+incidence,-rate.x,air.magnitude,plane.solver.data.speed_mps);
            return axes;
        }

        // See Docs/Decisions/Flight.md. Only commands into the limit lose authority.
        float Stabilize(float pitch,float aoa,float noseRate,float speed,float referenceSpeed)
        {
            float upper=Mathf.Clamp01(1-tune.limitSlope*Mathf.Max(0,aoa-tune.pullStart));
            float lower=-Mathf.Clamp01(1-tune.limitSlope*Mathf.Max(0,tune.pushStart-aoa));
            float limited=Mathf.Lerp(pitch,Mathf.Clamp(pitch,lower,upper),tune.limiterStrength);
            float gain=Mathf.Clamp(referenceSpeed/Mathf.Max(1,speed),.5f,1.8f);
            float damping=Mathf.Clamp01(tune.damperStrength)*tune.pitchDamping*gain*noseRate;
            return Mathf.Clamp(limited-damping,-1,1);
        }

        Vector3 Steer(FighterFlight plane,float dt,Vector3 local,Vector3 rate,Vector3 air,
            Quaternion q,float alpha,float incidence)
        {
            var nose=q*Vector3.forward;
            float speed=air.magnitude;
            float bank=Bank(q);
            // Resolve target error in a level frame, including targets behind the wing.
            var right=Vector3.Cross(Vector3.up,nose);
            if(right.sqrMagnitude<.0001f) right=q*Vector3.right;
            right.Normalize();
            float lateral=Vector3.Dot(guided,right);
            float turn=Mathf.Atan2(lateral,local.z)*Mathf.Rad2Deg;
            float limit=tune.maxBank*Mathf.InverseLerp(45,125,speed);
            float speedFactor=Mathf.Clamp(speed/plane.solver.data.speed_mps,.55f,2.4f);
            float desiredBank=limit*Mathf.Atan(turn*tune.bankGain*speedFactor)*2/Mathf.PI;
            // Start unwinding before the ailerons have fully reversed.
            float bankError=Mathf.DeltaAngle(bank,desiredBank)+rate.z*5f;
            float requestedRate=Mathf.Clamp(bankError*.062f,-2.55f,2.55f)*tune.rollRateScale;
            float roll=(requestedRate+rate.z)*tune.rollDamping/speedFactor;

            // Balance the normal component of gravity, then pull toward the target.
            float pitchError=Mathf.Atan2(local.y,Mathf.Max(.36f,local.z))*Mathf.Rad2Deg;
            float trim=incidence*((q*Vector3.up).y/(speedFactor*speedFactor)-1);
            float bankPull=incidence*(1-Mathf.Max(0,Mathf.Cos(bank*Mathf.Deg2Rad)));
            float demand=Mathf.Clamp(pitchError*tune.pitchGain+trim+bankPull,-12,tune.maxIncidence-incidence);
            // A coordinated turn needs a sustained pitch rate even at steady incidence.
            float pullRate=Mathf.Clamp((demand-trim)*.012f*speedFactor,-.12f,.15f);
            float pitch=.072f*alpha+(.13f*(demand-alpha)+pullRate*tune.pitchDamping)/speedFactor;
            float slip=Mathf.Atan2(air.x,Mathf.Max(1,air.z));
            float yaw=(Mathf.Clamp(local.x*4.5f,-.48f,.48f)+slip*2.15f-rate.y*tune.yawDamping)/speedFactor;
            var result=new Vector3(pitch,roll,yaw);
            result.x=Mathf.Min(result.x,Mathf.InverseLerp(33,80,speed));
            for(int i=0;i<3;i++)
            {
                if(held[i]>0) { manual[i]=input[i]; authority[i]=1; }
                else authority[i]=Mathf.MoveTowards(authority[i],0,dt/tune.releaseSeconds);
                result[i]=Mathf.Lerp(Mathf.Clamp(result[i],-1,1),manual[i],authority[i]);
            }
            return result;
        }

        public void Follow(Camera camera,Transform root,FjordMap terrain)
        {
            float dt=Time.unscaledDeltaTime;
            float smooth=resetView?1:1-Mathf.Exp(-tune.damping*dt);
            var forward=Vector3.Slerp(root.forward,Assisted?Target:root.forward,tune.lookAhead);
            // Parallel transport at the poles, then unwind residual roll at a bounded speed.
            forward=Vector3.Slerp(basis*Vector3.forward,forward,smooth);
            var carried=Quaternion.FromToRotation(basis*Vector3.forward,forward)*basis;
            var right=Vector3.Cross(Vector3.up,forward);
            float level=Vector3.SignedAngle(carried*Vector3.right,right,forward);
            float maxStep=115*dt*Mathf.InverseLerp(.03f,.32f,right.magnitude);
            var reference=Quaternion.AngleAxis(Mathf.Clamp(level*smooth,-maxStep,maxStep),forward)*carried;
            basis=reference;
            if(Assisted && !free) orbit=Vector2.Lerp(orbit,Vector2.zero,1-Mathf.Exp(-9*dt));
            range=Mathf.Lerp(range,zoom,smooth);
            camera.fieldOfView=tune.fov;
            float lean=-tune.rollCoupling*Mathf.Sin(Bank(root.rotation)*Mathf.Deg2Rad)*Mathf.Rad2Deg;
            var view=basis*Quaternion.Euler(tune.downAngle+orbit.y,orbit.x,lean);
            var focus=root.position+view*Vector3.up*(range*tune.framing);
            var pos=focus-view*Vector3.forward*range;
            float floor=Mathf.Max(0,terrain?terrain.Height(pos):0);
            if(terrain && Physics.Linecast(focus,pos,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                floor=Mathf.Max(floor,hit.point.y);
            if(pos.y<floor+3)
            {
                pos.y=floor+3;
                view=Quaternion.LookRotation(focus-pos,view*Vector3.up);
            }
            camera.transform.SetPositionAndRotation(pos,view);
            resetView=false;
        }
    }
}
