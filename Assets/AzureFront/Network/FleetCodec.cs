using System;
using System.IO;
using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.Network
{
    // One instance per recipient. Only write contacts from that team's picture.
    internal sealed class FleetCodec
    {
        internal readonly int seat;
        readonly FjordDuel match;
        internal readonly bool[] visible;
        internal readonly float[] quality;
        readonly FlightState[][] history = new FlightState[32][];
        readonly int[] times = new int[32], masks = new int[32];
        internal readonly EventBuffer events = new();
        internal readonly Vector3[] stores = new Vector3[512];
        internal int storeCount, missileCount;
        internal string result;
        internal bool Ended => match?.Result != null;
        internal FleetCodec(int seat, int count, FjordDuel match = null)
        {
            this.seat = seat;
            this.match = match;
            visible = new bool[count];
            quality = new float[count];
            for (int i = 0; i < 32; i++) history[i] = new FlightState[count];
            Clear();
        }
        internal readonly FleetTraces traces = new();
        internal void Clear()
        {
            traces.Clear();
            Array.Fill(times, -1);
            Array.Clear(visible, 0, visible.Length);
            storeCount = missileCount = 0;
            result = null;
        }
        internal bool Has(int tick) => tick >= 0 && times[tick & 31] == tick;
        bool Seen(int id) => id >= 0 && id < match.Count && (match.Team(id) == match.Team(seat) ||
            match.detection.Contact(match.Team(seat), id).IsDetected);
        bool Observed(int id) => Seen(id) && (match.Team(id) == match.Team(seat) ||
            match.detection.Contact(match.Team(seat), id).observed);
        internal void Filter(EventBuffer source)
        {
            events.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                var e = source[i];
                if (!Observed(e.source) || e.target >= 0 && !Observed(e.target)) continue;
                events.Add(e.kind, e.source, e.point, e.round, e.target, e.module, e.value, e.velocity);
            }
        }

        static void Coordinate(BinaryWriter w, float n)
        {
            int v = Mathf.Clamp(Mathf.RoundToInt(n * 100), -8388608, 8388607);
            w.Write((ushort)v);
            w.Write((byte)(v >> 16));
        }
        static float Coordinate(BinaryReader r) => (r.ReadUInt16() + (r.ReadSByte() << 16)) * .01f;
        internal static void Position(BinaryWriter w, Vector3 p)
        { Coordinate(w, p.x); Coordinate(w, p.y); Coordinate(w, p.z); }
        internal static Vector3 Position(BinaryReader r) => new(Coordinate(r), Coordinate(r), Coordinate(r));

        static uint Pack(Quaternion q)
        {
            int largest = 0;
            for (int j = 1; j < 4; j++) if (Mathf.Abs(q[j]) > Mathf.Abs(q[largest])) largest = j;
            uint bits = (uint)largest;
            float scale = Mathf.Sign(q[largest]) * 723;
            for (int j = 0; j < 4; j++) if (j != largest)
                    bits = (bits << 10) | (uint)Mathf.Clamp(Mathf.RoundToInt(q[j] * scale) + 512, 0, 1023);
            return bits;
        }
        static Quaternion Unpack(uint bits)
        {
            int largest = (int)(bits >> 30);
            Quaternion q = default;
            float sum = 0;
            for (int j = 3; j >= 0; j--) if (j != largest)
                {
                    q[j] = ((int)(bits & 1023) - 512) / 723f;
                    sum += q[j] * q[j];
                    bits >>= 10;
                }
            q[largest] = Mathf.Sqrt(Mathf.Max(0, 1 - sum));
            return q;
        }

        internal void Write(BinaryWriter w, in BattleSnapshot frame, int ack)
        {
            int tick = frame.tick, index = tick & 31;
            if (!Has(ack) || tick - ack >= 30 || ack >= tick) ack = -1;
            w.Write(ack);
            int mask = 0;
            for (int i = 0; i < visible.Length; i++) if (Seen(i)) mask |= 1 << i;
            w.Write((ushort)mask);
            for (int i = 0; i < visible.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var body = frame.bodies[i];
                bool enemy = match.Team(i) != match.Team(seat);
                if (enemy)
                {
                    var track = match.detection.Contact(match.Team(seat), i);
                    body.position = track.Position;
                    body.velocity = track.Velocity;
                    if (!track.observed)
                    {
                        body = new FlightState
                        {
                            position = track.Position,
                            velocity = track.Velocity,
                            rotation = track.Velocity.sqrMagnitude > .1f ? Quaternion.LookRotation(track.Velocity) : Quaternion.identity
                        };
                    }
                }
                w.Write(enemy ? (byte)Mathf.RoundToInt(match.detection.Contact(match.Team(seat), i).Quality * 255) : (byte)255);
                bool delta = ack >= 0 && (masks[ack & 31] & (1 << i)) != 0;
                var basis = history[ack & 31][i];
                bool health = !delta || body.hullHp != basis.hullHp || body.engineHp != basis.engineHp;
                bool pose = !delta || body.position != basis.position || body.rotation != basis.rotation || body.velocity != basis.velocity;
                w.Write((byte)((pose ? 1 : 0) | (health ? 2 : 0)));
                if (pose)
                {
                    Position(w, body.position);
                    w.Write(Pack(body.rotation));
                    for (int j = 0; j < 3; j++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(body.velocity[j] * 100), -32768, 32767));
                }
                if (health)
                {
                    w.Write((ushort)body.hullHp);
                    for (int j = 0; j < 4; j++) w.Write((ushort)body.engineHp[j]);
                }
                for (int j = 0; j < 2; j++)
                {
                    w.Write((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, body.mainGun[j]) * 100));
                    w.Write((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, body.defenceGun[j]) * 100));
                }
                w.Write((byte)Mathf.RoundToInt(body.throttle * 255));
                if (i == seat)
                {
                    w.Write(body.heading); w.Write(body.altitude); w.Write(body.assist);
                    var gun = frame.combat.guns[i];
                    Array.Clear(hits, 0, hits.Length);
                    int used = 0;
                    if (gun.hits != null)
                        foreach (var h in gun.hits)
                            if (h.ticks > 0 && (h.ship < 0 || Observed(h.ship)) && used < hits.Length)
                                hits[used++] = h;
                    gun.hits = hits;
                    SnapshotCodec.Gun(w, gun);
                }
                history[index][i] = body;
            }
            masks[index] = mask;
            times[index] = tick;
            int n = 0;
            var flights = match.operations.Flights;
            for (int i = 0; i < flights.Length && n < stores.Length; i++)
            {
                var f = flights[i];
                if (f == null || !f.Active) continue;
                var track = match.detection.Contact(match.Team(seat), match.Count + i);
                if (match.Team(f.owner) == match.Team(seat)) stores[n++] = f.Position;
                else if (track.IsDetected) stores[n++] = track.Position;
            }
            w.Write((ushort)n);
            foreach (var flare in match.operations.Flares)
            {
                if (n == stores.Length) break;
                if (flare == null || flare.heat <= 0) continue;
                if (match.Team(flare.owner) == match.Team(seat))
                    stores[n++] = flare.point.position;
            }
            w.Write((ushort)n);
            for (int i = 0; i < n; i++) Position(w, stores[i]);
            w.Write(match.Result == null ? (byte)0 : match.Result == "DRAW" ? (byte)1 :
                (match.Result == "VICTORY") == (match.Team(seat) == 0) ? (byte)2 : (byte)3);
        }

        readonly HitReport[] hits = new HitReport[3];
        internal bool Read(BinaryReader r, int tick, FlightState[] bodies, CombatFrame frame)
        {
            int ack = r.ReadInt32(), index = tick & 31;
            if (ack >= 0 && !Has(ack)) return false;
            int mask = r.ReadUInt16();
            for (int i = 0; i < visible.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var b = ack < 0 ? default : history[ack & 31][i];
                quality[i] = r.ReadByte() / 255f;
                byte flags = r.ReadByte();
                if ((flags & 1) != 0)
                {
                    b.position = Position(r);
                    b.rotation = Unpack(r.ReadUInt32());
                    for (int j = 0; j < 3; j++) b.velocity[j] = r.ReadInt16() * .01f;
                }
                if ((flags & 2) != 0)
                {
                    b.hullHp = r.ReadUInt16();
                    for (int j = 0; j < 4; j++) b.engineHp[j] = r.ReadUInt16();
                }
                for (int j = 0; j < 2; j++)
                {
                    b.mainGun[j] = r.ReadInt16() * .01f;
                    b.defenceGun[j] = r.ReadInt16() * .01f;
                }
                b.throttle = r.ReadByte() / 255f;
                for (int j = 0; j < 4; j++) b.enginePower[j] = b.engineHp[j] > 0 ? b.throttle : 0;
                if (i == seat)
                {
                    b.heading = r.ReadSingle(); b.altitude = r.ReadSingle(); b.assist = r.ReadBoolean();
                    frame.guns[i] = SnapshotCodec.Gun(r, hits);
                }
                history[index][i] = b;
            }
            missileCount = r.ReadUInt16();
            int n = r.ReadUInt16();
            if (n < missileCount || n > stores.Length) throw new InvalidDataException();
            for (int i = 0; i < n; i++) stores[i] = Position(r);
            storeCount = n;
            result = r.ReadByte() switch { 1 => "DRAW", 2 => "VICTORY", 3 => "DEFEAT", _ => null };
            times[index] = tick; masks[index] = mask;
            for (int i = 0; i < visible.Length; i++)
            {
                visible[i] = (mask & (1 << i)) != 0;
                bodies[i] = visible[i] ? history[index][i] : default;
            }
            return true;
        }

        internal FlightState Pose(int id, float tick, FlightState fallback)
        {
            int lo = -1, hi = -1;
            for (int i = 0; i < times.Length; i++)
            {
                if (times[i] < 0 || (masks[i] & (1 << id)) == 0) continue;
                if (times[i] <= tick && (lo < 0 || times[i] > times[lo])) lo = i;
                if (times[i] > tick && (hi < 0 || times[i] < times[hi])) hi = i;
            }
            if (lo < 0 || hi < 0 || times[hi] - times[lo] > 12) return fallback;
            var a = history[lo][id]; var b = history[hi][id];
            float t = (tick - times[lo]) / (times[hi] - times[lo]);
            a.position = Vector3.Lerp(a.position, b.position, t * t * (3 - 2 * t)) +
                (times[hi] - times[lo]) * SimulationTime.Step * t * (1 - t) * ((1 - t) * a.velocity - t * b.velocity);
            a.rotation = Quaternion.Slerp(a.rotation, b.rotation, t);
            return a;
        }
    }
}
