using System;
using System.IO;
using AzureFront.Flight;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Network
{
    // Commands are numbered on the guest timeline. Snapshots acknowledge consumed input,
    // independently of the host's clock. See Docs/Areas/09.md.
    internal sealed class FighterStream : IDisposable
    {
        const int Capacity = 128;
        readonly AirCommand[] history = new AirCommand[Capacity];
        readonly AircraftMotion own, other;
        readonly LocalLink link;
        readonly bool guest;
        CombatFrame scratch = new();
        PilotCommand unused;
        int clock, latest, ack;
        public bool Connected => link.Connected;
        public string Status => link.Error ?? (Connected ? (guest ? "GUEST" : "HOST") : "WAITING FOR PEER");

        internal FighterStream(bool guest, string scene, string model, AircraftMotion own, AircraftMotion other)
        {
            this.guest = guest; this.own = own; this.other = other;
            link = new LocalLink(guest, scene, "flight2|" + WeaponRegistry.Manifest + model + "|" + JsonUtility.ToJson(own.solver.data), null, this);
        }

        internal void ResetPeer()
        {
            latest = ack = 0;
            if (!guest) other.Reset(0);
        }

        internal void Step(AirCommand input)
        {
            link.Poll(ref unused, null, ref scratch);
            clock++;
            if (guest)
            {
                history[clock % Capacity] = input;
                own.Step(input);
                link.SendFlight(clock);
                return;
            }
            own.Step(input);
            if (!Connected) return;
            if (latest > ack)
            {
                ack++;
                other.Step(history[ack % Capacity]);
            }
            else other.Step(other.command);
            if (clock * 2 / 5 != (clock - 1) * 2 / 5) link.SendFlight(clock);
        }

        internal void Write(BinaryWriter w, int tick)
        {
            if (guest)
            {
                for (int n = Math.Max(1, tick - 2); n <= tick; n++) WriteInput(w, history[n % Capacity]);
                return;
            }
            w.Write(ack);
            WriteBody(w, other);
            WriteBody(w, own);
        }

        internal void Receive(BinaryReader r, int tick)
        {
            if (!guest)
            {
                int first = Math.Max(1, tick - 2);
                if (r.BaseStream.Length - r.BaseStream.Position != 30L * (tick - first + 1)) throw new InvalidDataException();
                for (int n = first; n <= tick; n++)
                {
                    var input = ReadInput(r);
                    if (n > latest) history[n % Capacity] = input;
                }
                if (latest < first - 1) ack = first - 1;
                if (tick - ack >= Capacity) ack = first - 1;
                latest = tick;
                return;
            }
            int bytes = 120 + own.solver.systems.contents.Length * 4 + own.solver.state.Length * 16;
            if (r.BaseStream.Length - r.BaseStream.Position != 4 + bytes * 2) throw new InvalidDataException();
            int consumed = r.ReadInt32();
            if (consumed < ack || consumed > clock) throw new InvalidDataException();
            ReadBody(r, own);
            ReadBody(r, other);
            ack = consumed;
            // Do not advance from overwritten history after a long interruption.
            if (clock - ack >= Capacity) return;
            for (int n = ack + 1; n <= clock; n++) own.Step(history[n % Capacity]);
        }

        static void Vec(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static float Number(BinaryReader r)
        {
            float x = r.ReadSingle();
            if (!float.IsFinite(x)) throw new InvalidDataException();
            return x;
        }
        static Vector3 Vec(BinaryReader r) => new(Number(r), Number(r), Number(r));

        static void WriteInput(BinaryWriter w, AirCommand c)
        {
            w.Write(c.restart);
            Vec(w, c.stick.axes); w.Write(c.stick.power);
            w.Write((byte)c.flap);
            w.Write((byte)((c.gear ? 1 : 0) | (c.brake ? 2 : 0) | (c.engineOff ? 4 : 0) | (c.burner ? 8 : 0) |
                (c.feather ? 16 : 0) | (c.hook ? 32 : 0) | (c.launch ? 64 : 0)));
            w.Write(c.propPitch); w.Write(c.vector);
        }

        static AirCommand ReadInput(BinaryReader r)
        {
            var c = new AirCommand { restart = r.ReadInt32() };
            var axes = Vec(r);
            for (int i = 0; i < 3; i++) axes[i] = Mathf.Clamp(axes[i], -1, 1);
            c.stick = new Stick { axes = axes, power = Mathf.Clamp01(Number(r)) };
            c.flap = Mathf.Min(2, (int)r.ReadByte());
            int mask = r.ReadByte();
            c.gear = (mask & 1) != 0; c.brake = (mask & 2) != 0; c.engineOff = (mask & 4) != 0;
            c.burner = (mask & 8) != 0; c.feather = (mask & 16) != 0; c.hook = (mask & 32) != 0; c.launch = (mask & 64) != 0;
            c.propPitch = Mathf.Clamp(Number(r), .45f, 1);
            c.vector = Mathf.Clamp01(Number(r));
            return c;
        }

        static void WriteBody(BinaryWriter w, AircraftMotion a)
        {
            WriteInput(w, a.command);
            w.Write(a.crashed);
            Vec(w, a.position); Vec(w, a.velocity); Vec(w, a.angular);
            var q = a.rotation; w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w);
            var s = a.solver.systems;
            w.Write(s.gear); w.Write(s.gearBroken); w.Write(s.flap); w.Write(s.brake); w.Write(s.sweep);
            w.Write(s.pilot.load); w.Write(s.pilot.exposure); w.Write(s.pilot.unconscious); w.Write(s.pilot.strain); w.Write(s.fuel);
            foreach (float litres in s.contents) w.Write(litres);
            foreach (var p in a.solver.state)
            {
                w.Write(p.deflection); w.Write(p.spool); w.Write(p.rpm); w.Write(p.alpha);
            }
        }

        static void ReadBody(BinaryReader r, AircraftMotion a)
        {
            a.command = ReadInput(r);
            a.crashed = r.ReadBoolean();
            a.position = Vec(r); a.velocity = Vec(r); a.angular = Vec(r);
            a.rotation = Quaternion.Normalize(new Quaternion(Number(r), Number(r), Number(r), Number(r)));
            var s = a.solver.systems;
            s.unit.SetHealth(0, a.crashed ? 0 : s.unit.definition.modules[0].hp);
            a.command.Apply(s);
            s.gear = Number(r); s.gearBroken = r.ReadBoolean(); s.flap = Number(r); s.brake = Number(r); s.sweep = Number(r);
            s.pilot.load = Number(r); s.pilot.exposure = Number(r); s.pilot.unconscious = Number(r); s.pilot.strain = Number(r); s.fuel = Number(r);
            for (int i = 0; i < s.contents.Length; i++) s.contents[i] = Number(r);
            for (int i = 0; i < a.solver.state.Length; i++)
            {
                ref var p = ref a.solver.state[i];
                p.deflection = Number(r); p.spool = Number(r); p.rpm = Number(r); p.alpha = Number(r);
            }
        }

        public void Dispose() => link.Dispose();
    }
}
