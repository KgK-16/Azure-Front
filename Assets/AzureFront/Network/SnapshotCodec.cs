using System;
using System.IO;
using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Network
{
    // One instance per endpoint. Reuse buffers, lists and the acknowledged state ring.
    internal sealed class SnapshotCodec
    {
        internal sealed class Sample
        {
            public int tick = -1;
            public readonly FlightState[] bodies = new FlightState[2];
        }
        readonly Sample[] history = new Sample[32];
        readonly ShotBatch shots = new();
        readonly HitReport[][] reports = { new HitReport[3], new HitReport[3] };
        internal SnapshotCodec()
        {
            for (int i = 0; i < history.Length; i++) history[i] = new Sample();
        }

        public Sample Get(int tick)
        {
            var sample = history[tick & 31];
            return tick >= 0 && sample.tick == tick ? sample : null;
        }
        public void Clear()
        {
            foreach (var entry in history) entry.tick = -1;
        }
        static void Vector(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 Vector(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static void Four(BinaryWriter w, Vector4 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w); }
        static Vector4 Four(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        public static void Command(BinaryWriter w, PilotCommand c)
        {
            w.Write((sbyte)c.throttle); w.Write((sbyte)c.yaw); w.Write((sbyte)c.climb);
            w.Write((sbyte)c.roll); w.Write((sbyte)c.tilt); w.Write((sbyte)c.swivel);
            w.Write(c.reset); w.Write(c.instructor); w.Write(c.failures); w.Write(c.trigger);
            Vector(w, c.sight);
            w.Write((byte)((c.freeLook ? 1 : 0) | (c.firing ? 2 : 0) | (c.gatling ? 4 : 0) | (c.highExplosive ? 8 : 0)));
        }
        public static PilotCommand Command(BinaryReader r)
        {
            static int Axis(BinaryReader reader) => Mathf.Clamp((int)reader.ReadSByte(), -1, 1);
            var c = new PilotCommand
            {
                throttle = Axis(r),
                yaw = Axis(r),
                climb = Axis(r),
                roll = Axis(r),
                tilt = Axis(r),
                swivel = Axis(r),
                reset = r.ReadInt32(),
                instructor = r.ReadInt32(),
                failures = r.ReadInt32(),
                trigger = r.ReadInt32(),
                sight = Vector(r)
            };
            int mask = r.ReadByte();
            c.freeLook = (mask & 1) != 0; c.firing = (mask & 2) != 0; c.gatling = (mask & 4) != 0; c.highExplosive = (mask & 8) != 0;
            return c;
        }

        public static void WriteEvents(BinaryWriter writer, EventBuffer events, bool compact = false)
        {
            writer.Write((ushort)events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                // The packet supplies the tick. A fleet shot occupies 16 bytes.
                if (compact && e.kind == BattleEventKind.Fired)
                {
                    writer.Write((byte)(128 | e.source | (e.module << 3) | ((int)GunSet.Current.Trace(e.round) << 5)));
                    FleetCodec.Position(writer, e.point);
                    for (int j = 0; j < 3; j++)
                        writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(e.velocity[j] * 16), -32768, 32767));
                    continue;
                }
                writer.Write((byte)e.kind);
                writer.Write((byte)e.round);
                writer.Write(e.source);
                writer.Write(e.target);
                writer.Write(e.module);
                writer.Write(e.value);
                Vector(writer, e.point);
            }
        }

        public static void ReadEvents(BinaryReader reader, CombatFrame frame, int tick, FleetTraces traces = null)
        {
            int count = reader.ReadUInt16();
            if (reader.BaseStream.Length - reader.BaseStream.Position < 16L * count) throw new InvalidDataException();
            for (int i = 0; i < count; i++)
            {
                byte tag = reader.ReadByte();
                if ((tag & 128) != 0 && traces != null)
                {
                    var p = FleetCodec.Position(reader);
                    Vector3 v = default;
                    for (int j = 0; j < 3; j++) v[j] = reader.ReadInt16() / 16f;
                    if (((tag >> 5) & 3) > 2 || ((tag >> 3) & 3) > 2) throw new InvalidDataException();
                    frame.events.Add(BattleEventKind.Fired, tag & 7, p, GunSet.Current.Decode((tag >> 5) & 3), module: (tag >> 3) & 3, velocity: v);
                    var shot = frame.events[frame.events.Count - 1];
                    traces.Add(shot, tick);
                    frame.QueueSound(shot, tick);
                    continue;
                }
                if (tag > (byte)BattleEventKind.Rearmed) throw new InvalidDataException();
                var kind = (BattleEventKind)tag;
                var round = (Round)reader.ReadByte();
                int source = reader.ReadInt32(), target = reader.ReadInt32(), module = reader.ReadInt32(), value = reader.ReadInt32();
                frame.events.Add(kind, source, Vector(reader), round, target, module, value);
                var item = frame.events[frame.events.Count - 1];
                frame.QueueSound(item, tick);
                if (kind == BattleEventKind.Impact) traces?.Stop(item, tick);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException();
        }

        static void Body(BinaryWriter w, in FlightState s, in FlightState b, bool full)
        {
            byte mask = 0;
            if (full || !s.position.Equals(b.position) || !s.rotation.Equals(b.rotation)) mask |= 1;
            if (full || !s.velocity.Equals(b.velocity) || !s.angularVelocity.Equals(b.angularVelocity)) mask |= 2;
            if (full || s.hullHp != b.hullHp || !s.engineHp.Equals(b.engineHp)) mask |= 4;
            if (full || !s.tilt.Equals(b.tilt) || !s.swivel.Equals(b.swivel) || !s.enginePower.Equals(b.enginePower)) mask |= 8;
            if (full || !s.mainGun.Equals(b.mainGun) || !s.defenceGun.Equals(b.defenceGun)) mask |= 16;
            w.Write(mask);
            if ((mask & 1) != 0) { Vector(w, s.position); Four(w, new Vector4(s.rotation.x, s.rotation.y, s.rotation.z, s.rotation.w)); }
            if ((mask & 2) != 0) { Vector(w, s.velocity); Vector(w, s.angularVelocity); }
            if ((mask & 4) != 0) { w.Write(s.hullHp); Four(w, s.engineHp); }
            if ((mask & 8) != 0) { Four(w, s.tilt); Four(w, s.swivel); Four(w, s.enginePower); }
            if ((mask & 16) != 0) Four(w, new Vector4(s.mainGun.x, s.mainGun.y, s.defenceGun.x, s.defenceGun.y));
            w.Write(s.run); w.Write(s.throttle); w.Write(s.heading); w.Write(s.altitude); w.Write(s.lift);
            w.Write(s.accelerationTime); w.Write(s.assist); w.Write(s.cruiseReached);
        }
        static FlightState Body(BinaryReader r, FlightState s)
        {
            byte mask = r.ReadByte();
            if ((mask & 1) != 0) { s.position = Vector(r); var q = Four(r); s.rotation = new Quaternion(q.x, q.y, q.z, q.w); }
            if ((mask & 2) != 0) { s.velocity = Vector(r); s.angularVelocity = Vector(r); }
            if ((mask & 4) != 0) { s.hullHp = r.ReadInt32(); s.engineHp = Four(r); }
            if ((mask & 8) != 0) { s.tilt = Four(r); s.swivel = Four(r); s.enginePower = Four(r); }
            if ((mask & 16) != 0) { var v = Four(r); s.mainGun = new Vector2(v.x, v.y); s.defenceGun = new Vector2(v.z, v.w); }
            s.run = r.ReadInt32(); s.throttle = r.ReadSingle(); s.heading = r.ReadSingle(); s.altitude = r.ReadSingle(); s.lift = r.ReadSingle();
            s.accelerationTime = r.ReadSingle(); s.assist = r.ReadBoolean(); s.cruiseReached = r.ReadBoolean();
            return s;
        }

        internal static void Gun(BinaryWriter w, GunStatus g)
        {
            w.Write(g.left); w.Write(g.right); w.Write(g.delay); w.Write(g.next);
            w.Write(g.mainShots); w.Write(g.smallShots);
            int count = 0;
            if (g.hits != null) while (count < g.hits.Length && g.hits[count].ticks > 0) count++;
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var h = g.hits[i];
                w.Write(h.armour); w.Write(h.remaining); w.Write(h.damage); w.Write(h.target); w.Write(h.ship);
                w.Write(h.ticks); w.Write(h.count); w.Write((byte)h.result); w.Write((byte)h.round);
            }
        }
        internal static GunStatus Gun(BinaryReader r, HitReport[] hits)
        {
            var g = new GunStatus
            {
                left = r.ReadInt32(),
                right = r.ReadInt32(),
                delay = r.ReadInt32(),
                next = r.ReadInt32(),
                mainShots = r.ReadInt32(),
                smallShots = r.ReadInt32(),
                hits = hits
            };
            int count = r.ReadByte();
            if (count > hits.Length) throw new InvalidDataException();
            Array.Clear(hits, 0, hits.Length);
            for (int i = 0; i < count; i++) hits[i] = new HitReport
            {
                armour = r.ReadInt32(),
                remaining = r.ReadInt32(),
                damage = r.ReadInt32(),
                target = r.ReadInt32(),
                ship = r.ReadInt32(),
                ticks = r.ReadInt32(),
                count = r.ReadInt32(),
                result = (Result)r.ReadByte(),
                round = (Round)r.ReadByte()
            };
            return g;
        }

        public void Write(BinaryWriter w, int tick, int ack, FlightState a, FlightState b, CombatFrame frame, ShotBatch batch)
        {
            var basis = tick - ack < 30 ? Get(ack) : null;
            var dest = history[tick & 31];
            dest.tick = tick; dest.bodies[0] = a; dest.bodies[1] = b;
            w.Write(basis?.tick ?? -1);
            for (int i = 0; i < 2; i++)
            {
                Body(w, dest.bodies[i], basis == null ? default : basis.bodies[i], basis == null);
                Gun(w, frame.guns[i]);
            }
            foreach (int hp in frame.hp) w.Write(hp);
            int count = 0;
            foreach (var fx in frame.traces) if (fx.kind > TraceKind.CIWS) count++;
            w.Write((ushort)count);
            foreach (var fx in frame.traces)
            {
                if (fx.kind <= TraceKind.CIWS) continue;
                w.Write((byte)fx.kind); w.Write(fx.size); Vector(w, fx.a); Vector(w, fx.b);
            }
            w.Write((ushort)batch.visible.Count);
            foreach (int id in batch.visible) w.Write(id);
            w.Write((ushort)batch.launches.Count);
            foreach (var shot in batch.launches)
            {
                w.Write(shot.id); w.Write((byte)shot.type); Vector(w, shot.position); Vector(w, shot.velocity);
            }
        }

        public bool Read(BinaryReader r, int tick, CombatFrame frame, ShotReplay replay, bool reset)
        {
            int ack = r.ReadInt32();
            var basis = Get(ack);
            if (ack >= 0 && basis == null) return false;
            var dest = history[tick & 31];
            dest.tick = -1;
            for (int i = 0; i < 2; i++)
            {
                dest.bodies[i] = Body(r, basis == null ? default : basis.bodies[i]);
                frame.guns[i] = Gun(r, reports[i]);
            }
            for (int i = 0; i < 6; i++) frame.hp[i] = r.ReadInt32();
            frame.traces.Clear();
            int count = r.ReadUInt16();
            for (int i = 0; i < count; i++) frame.traces.Add(new Trace { kind = (TraceKind)r.ReadByte(), size = r.ReadSingle(), a = Vector(r), b = Vector(r) });
            shots.step = tick; shots.visible.Clear(); shots.launches.Clear();
            count = r.ReadUInt16();
            for (int i = 0; i < count; i++) shots.visible.Add(r.ReadInt32());
            count = r.ReadUInt16();
            for (int i = 0; i < count; i++) shots.launches.Add(new ShotLaunch
            {
                id = r.ReadInt32(),
                type = (Round)r.ReadByte(),
                position = Vector(r),
                velocity = Vector(r)
            });
            replay.Draw(shots, frame, reset);
            dest.tick = tick;
            return true;
        }

        // Bracket a delayed presentation time. Bound gaps and never smooth across a respawn.
        public FlightState SampleAt(int id, float tick, FlightState fallback)
        {
            Sample lo = null, hi = null;
            foreach (var s in history)
            {
                if (s.tick < 0) continue;
                if (s.tick <= tick && (lo == null || s.tick > lo.tick)) lo = s;
                if (s.tick >= tick && (hi == null || s.tick < hi.tick)) hi = s;
            }
            if (lo == null) return hi == null ? fallback : hi.bodies[id];
            if (hi == null || hi == lo) return lo.bodies[id];
            var a = lo.bodies[id]; var b = hi.bodies[id];
            if (a.run != b.run) return a;
            float t = (tick - lo.tick) / (hi.tick - lo.tick);
            float dt = (hi.tick - lo.tick) * SimulationTime.Step;
            a.position = Vector3.Lerp(a.position, b.position, t * t * (3 - 2 * t)) +
                dt * t * (1 - t) * ((1 - t) * a.velocity - t * b.velocity);
            a.rotation = Quaternion.Slerp(a.rotation, b.rotation, t);
            a.mainGun = Vector2.Lerp(a.mainGun, b.mainGun, t);
            a.defenceGun = Vector2.Lerp(a.defenceGun, b.defenceGun, t);
            return a;
        }
    }
}
