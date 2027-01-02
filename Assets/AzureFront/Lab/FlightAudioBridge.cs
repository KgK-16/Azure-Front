using AzureFront.Audio.Flight;
using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    internal sealed partial class CombatAudioBridge
    {
        FlightCue carrier, missile;
        FlightMix mix;
        Transform[] roots;
        int vessels, generation, contacts;
        CombatOperations operations;
        FighterFlight player;
        AircraftMotion partner;
        bool crashed;
        Vector3[] positions;
        readonly OrdnanceFlight[] owners = new OrdnanceFlight[960];
        readonly int[] runs = new int[960];
        readonly bool[] shown = new bool[64];

        internal static FlightKind Kind(VehicleSpec spec,FlightProfile profile) =>
            spec.id=="s70" ? FlightKind.Ship :
            spec.Aircraft && profile is { prop:false } ? FlightKind.Jet : FlightKind.None;

        internal void Configure(VehicleSpec spec,StationFlight solver)
        {
#if AF_AUDIO_CAPTURE
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-noFlight")>=0) return;
#endif
            carrier=bank.Prepare(Kind(spec,solver?.data.profile));
            missile=bank.Prepare(FlightKind.Missile);
            mix=timeline.EnableFlight();
        }

        internal void Fleet(Transform[] models,int count,CombatOperations ops,Vector3[] stores,int number)
        {
            roots=models;
            vessels=count;
            operations=ops;
            positions=stores;
            contacts=number;
        }

        internal void Aircraft(FighterFlight pilot,bool lost,AircraftMotion other,CombatOperations ops)
        {
            player=pilot;
            partner=other;
            crashed=lost;
            operations=ops;
        }

        void ClearFlight()
        {
            System.Array.Clear(owners,0,owners.Length);
            System.Array.Clear(shown,0,shown.Length);
            System.Array.Clear(tracks,0,tracks.Length);
            trackCount=0;
        }

        void Jet(int index,StationFlight solver,Vector3 point,Quaternion pose,Vector3 velocity,Vector3 ear)
        {
            var sys=solver.systems;
            float power=0;
            int live=0;
            for (int i=solver.engine;i<=solver.lastEngine;i++)
            {
                ref var engine=ref solver.state[i];
                if (engine.failed || engine.detached || engine.integrity<=0) continue;
                power+=engine.spool;
                live++;
            }
            mix.Submit(index,0,carrier,point,pose*Vector3.forward,velocity,power/Mathf.Max(1,live),
                live>0 && !sys.off && sys.fuel>0,clock,ear);
        }

        void PresentFlight(CombatFrame frame,FlightState[] view,int step,Vector3 ear,bool guest,bool ended,bool seek)
        {
            if (mix==null) return;
            if (carrier && player!=null)
            {
                if (!crashed) Jet(0,player.solver,player.body.transform.position,player.body.transform.rotation,player.Velocity-player.wind,ear);
                if (partner!=null && !partner.crashed) Jet(1,partner.solver,partner.position,partner.rotation,partner.velocity,ear);
            }
            if (carrier && view!=null)
            for (int i=0;i<vessels;i++)
            {
                ref var state=ref view[i];
                if (!roots[i].gameObject.activeSelf || state.hullHp<=0) { shown[i]=false; continue; }
                bool restore=seek || !shown[i] && (guest || positions!=null || previous>=0 || step>5);
                shown[i]=true;
                mix.Submit(i,state.run,carrier,roots[i].position,roots[i].forward,state.velocity,
                    state.enginePower.magnitude*.5f,state.engineHp.sqrMagnitude>0,clock,ear,restore);
            }
            if (!missile || ended) return;
            if (operations==null)
            {
                if (positions!=null) Remote(frame,step,ear);
                return;
            }
            var flights=operations.Flights;
            for (int i=0;i<flights.Length && i<owners.Length;i++)
            {
                var f=flights[i];
                if (f==null || !f.Active || f.profile.kind!=OrdnanceKind.Missile) { owners[i]=null; continue; }
                if (owners[i]!=f) { owners[i]=f; runs[i]=++generation; }
                mix.Submit(64+i,runs[i],missile,f.Position,f.target.signature.forward,f.Velocity,1,
                    f.Exhaust,clock,ear,seek || previous<0 && f.Age>3);
            }
        }

        // Protocol 3 supplies launch IDs by ammunition, then anonymous positions.
        // Match disclosed launches only. Never infer a motor from an unidentified dot.
        struct Track
        {
            internal Vector3 origin, position, velocity;
            internal int source, launched, last, generation, ignite, cutoff;
            internal bool matched;
        }
        readonly Track[] tracks=new Track[512];
        int trackCount;
        void Remote(CombatFrame frame,int step,Vector3 ear)
        {
            foreach (var e in frame.sounds)
            {
                var item=e.item;
                if (item.kind!=BattleEventKind.Launched || trackCount==tracks.Length ||
                    (uint)(int)item.round>=WeaponRegistry.Count ||
                    WeaponRegistry.Get(item.round).store?.flight.kind!=OrdnanceKind.Missile) continue;
                bool duplicate=false;
                for (int i=0;i<trackCount;i++)
                    if (tracks[i].launched==e.step && tracks[i].source==item.source &&
                        (tracks[i].origin-item.point).sqrMagnitude<1) duplicate=true;
                if (duplicate) continue;
                var data=WeaponRegistry.Data(item.round);
                tracks[trackCount++]=new Track { origin=item.point,position=item.point,source=item.source,launched=e.step,
                    last=e.step,generation=++generation,ignite=e.step+(data.departure?.Duration??0),
                    cutoff=e.step+data.store.motorTicks };
            }
            if (step!=previous)
            {
                for (int j=0;j<trackCount;j++) tracks[j].matched=false;
                for (int i=0;i<contacts;i++)
                {
                    int best=-1;
                    float score=float.MaxValue;
                    for (int j=0;j<trackCount;j++)
                    {
                        ref var t=ref tracks[j];
                        if (t.matched) continue;
                        float dt=Mathf.Max(0,step-t.last)*FireRange.Dt;
                        float radius=20+dt*950;
                        float d=(positions[i]-t.position-t.velocity*dt).sqrMagnitude;
                        if (d>=score || d>radius*radius) continue;
                        best=j;
                        score=d;
                    }
                    if (best<0) continue;
                    ref var b=ref tracks[best];
                    if (step>b.last) b.velocity=(positions[i]-b.position)/((step-b.last)*FireRange.Dt);
                    b.position=positions[i];
                    b.last=step;
                    b.matched=true;
                }
            }
            for (int j=trackCount-1;j>=0;j--)
            {
                ref var t=ref tracks[j];
                if (step-t.last>10) { tracks[j]=tracks[--trackCount]; continue; }
                if (!t.matched && t.last==t.launched) continue;
                bool on=step>=t.ignite && step<t.cutoff;
                mix.Submit(64+(t.generation&511),t.generation,missile,t.position,t.velocity.normalized,t.velocity,1,
                    on, (on ? t.ignite : step>=t.cutoff ? t.cutoff : step)*(double)FireRange.Dt,ear);
            }
        }
    }
}
