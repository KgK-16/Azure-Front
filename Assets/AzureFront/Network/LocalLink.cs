using System;
using System.IO;
using AzureFront.Flight;
using AzureFront.Combat;
using UnityEngine;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Utilities;

namespace AzureFront.Network
{
    // Private two-seat training session. See Docs/Decisions/Architecture.md.
    public sealed class LocalLink : IDisposable
    {
        const int Protocol = 3, Capacity = 65536;
        enum Packet : byte { Input, State, Events, Reject, AirInput, AirState }
        readonly NetworkEndpoint endpoint = NetworkEndpoint.LoopbackIpv4.WithPort(39127);
        readonly ShotReplay replay = new();
        readonly SnapshotCodec codec = new();
        readonly byte[] incoming = new byte[Capacity];
        readonly MemoryStream output = new(Capacity);
        readonly BinaryWriter writer;
        readonly PilotCommand[] recent = new PilotCommand[3];
        readonly BinaryReader reader;
        readonly byte[] sceneId, rulesId;
        NetworkDriver driver;
        NetworkPipeline states, reliable;
        NetworkConnection peer;
        int sent, received, ack = -1;
        float lastSeen = -10, receivedAt;
        bool accepted;
        public bool Connected => accepted && Time.realtimeSinceStartup - lastSeen < 1;
        public bool IsClient { get; }
        public string Error { get; private set; }
        public int SnapshotStep { get; private set; } = -1;
        internal ShotReplay Replay => replay;

        internal readonly FleetCodec fleet;
        public LocalLink(bool client, string scene, string rules) : this(client, scene, rules, null) { }
        readonly FighterStream air;
        internal LocalLink(bool client, string scene, string rules, FleetCodec fleet, FighterStream air = null)
        {
            IsClient = client;
            this.fleet = fleet;
            this.air = air;
            if (air != null) endpoint = NetworkEndpoint.LoopbackIpv4.WithPort(39132);
            if (fleet != null)
            {
                endpoint = NetworkEndpoint.LoopbackIpv4.WithPort((ushort)(39127 + fleet.seat));
                rules += "|fleet6:" + fleet.seat;
            }
            sceneId = Fingerprint(scene);
            rulesId = Fingerprint(rules);
            writer = new BinaryWriter(output);
            reader = new BinaryReader(new MemoryStream(incoming, true));
            var settings = new NetworkSettings();
            try
            {
                settings.WithFragmentationStageParameters(Capacity);
                driver = NetworkDriver.Create(settings);
            }
            finally { settings.Dispose(); }
            try
            {
                states = driver.CreatePipeline(typeof(FragmentationPipelineStage));
                reliable = driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
                if (driver.Bind(client ? NetworkEndpoint.LoopbackIpv4.WithPort(0) : endpoint) != 0 || (!client && driver.Listen() != 0))
                    throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.AddressAlreadyInUse);
                if (client) peer = driver.Connect(endpoint);
            }
            catch { Dispose(); throw; }
        }

        static byte[] Fingerprint(string text)
        {
            string hex = Hash128.Compute(text).ToString();
            var bytes = new byte[16];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return bytes;
        }

        bool Ready => peer.IsCreated && driver.GetConnectionState(peer) == NetworkConnection.State.Connected;
        void Begin(Packet kind, int tick)
        {
            output.Position = 0;
            writer.Write(Protocol); writer.Write(sceneId); writer.Write(rulesId);
            writer.Write((byte)kind); writer.Write(tick);
        }
        void Send(NetworkPipeline pipe)
        {
            int length = (int)output.Position;
            if (length > Capacity || driver.BeginSend(pipe, peer, out var packet, length) != 0) return;
            if (!packet.WriteBytes(output.GetBuffer().AsSpan(0, length))) { driver.AbortSend(packet); return; }
            driver.EndSend(packet);
        }

        internal void SendFlight(int tick)
        {
            if (!Ready || Error != null || (!IsClient && !Connected)) return;
            Begin(IsClient ? Packet.AirInput : Packet.AirState, tick);
            air.Write(writer, tick);
            Send(states);
        }

        public void SendInput(PilotCommand input)
        {
            if (!Ready || Error != null) return;
            recent[++sent % 3] = input;
            Begin(Packet.Input, sent);
            writer.Write(SnapshotStep);
            for (int i = Math.Max(1, sent - 2); i <= sent; i++) SnapshotCodec.Command(writer, recent[i % 3]);
            Send(states);
        }

        internal void SendState(in Match.BattleSnapshot snapshot, bool repeat = false)
        {
            if (!Connected || !Ready) return;
            int tick = snapshot.tick;
            var frame = snapshot.combat;
            // Events go on a separate ordered lane. They never hold up the pose stream.
            fleet?.Filter(frame.events);
            var events = fleet?.events ?? frame.events;
            if (!repeat && events.Count > 0)
            {
                Begin(Packet.Events, tick);
                SnapshotCodec.WriteEvents(writer, events, fleet != null);
                Send(reliable);
            }
            if (tick * 2 / 5 == (tick - 1) * 2 / 5 && fleet == null) return;
            if (fleet != null && tick * 2 / 5 == (tick - 1) * 2 / 5 && !fleet.Ended) return;
            bool keyframe = repeat || sent++ % 20 == 0;
            Begin(Packet.State, tick);
            if (fleet != null) fleet.Write(writer, snapshot, keyframe ? -1 : ack);
            else codec.Write(writer, tick, keyframe ? -1 : ack, snapshot.bodies[0], snapshot.bodies[1], frame, replay.Capture(tick, keyframe));
            Send(states);
        }

        void ResetPeer()
        {
            peer = default;
            received = sent = 0;
            accepted = false;
            ack = SnapshotStep = -1;
            codec.Clear();
            fleet?.Clear();
            air?.ResetPeer();
            Error = null;
        }

        public void Poll(ref PilotCommand remote, FlightState[] view, ref CombatFrame combat)
        {
            driver.ScheduleUpdate().Complete();
            if (IsClient)
            {
                combat.events.Clear();
                if (combat.sounds.Count > 256) combat.sounds.RemoveRange(0, combat.sounds.Count - 256);
                if (!peer.IsCreated) peer = driver.Connect(endpoint);
            }
            else
            {
                NetworkConnection candidate;
                while ((candidate = driver.Accept()).IsCreated)
                {
                    if (peer.IsCreated) driver.Disconnect(candidate);
                    else peer = candidate;
                }
            }
            NetworkEvent.Type type;
            while ((type = driver.PopEvent(out var sender, out var data)) != NetworkEvent.Type.Empty)
            {
                if (sender != peer) continue;
                if (type == NetworkEvent.Type.Disconnect) { if (IsClient) combat.sounds.Clear(); ResetPeer(); continue; }
                if (type != NetworkEvent.Type.Data || data.Length > Capacity || data.Length < 41) continue;
                reader.BaseStream.Position = 0;
                reader.BaseStream.SetLength(data.Length);
                data.ReadBytes(incoming.AsSpan(0, data.Length));
                try
                {
                    int version = reader.ReadInt32();
                    bool sameScene = incoming.AsSpan(4, 16).SequenceEqual(sceneId);
                    bool sameRules = incoming.AsSpan(20, 16).SequenceEqual(rulesId);
                    reader.BaseStream.Position = 36;
                    var kind = (Packet)reader.ReadByte();
                    int tick = reader.ReadInt32();
                    Error = version != Protocol ? "PROTOCOL MISMATCH" : !sameScene ? "MAP MISMATCH" :
                        !sameRules ? "RULES MISMATCH" : null;
                    if (Error != null)
                    {
                        if (!IsClient && Ready) { Begin(Packet.Reject, 0); Send(reliable); }
                        accepted = false;
                        continue;
                    }
                    if (tick <= 0 || tick == int.MaxValue) continue;
                    if (air != null)
                    {
                        if (tick <= received || kind != (IsClient ? Packet.AirState : Packet.AirInput)) continue;
                        air.Receive(reader, tick);
                        received = tick;
                        accepted = true;
                        lastSeen = Time.realtimeSinceStartup;
                        continue;
                    }
                    if (IsClient && kind == Packet.Events)
                    {
                        SnapshotCodec.ReadEvents(reader, combat, tick - 1, fleet?.traces);
                        continue;
                    }
                    if (tick <= received)
                    {
                        if (IsClient && kind == Packet.State && tick == received && fleet?.result != null)
                            lastSeen = Time.realtimeSinceStartup;
                        continue;
                    }
                    if (IsClient && kind == Packet.State)
                    {
                        if (!(fleet != null ? fleet.Read(reader, tick, view, combat) : codec.Read(reader, tick, combat, replay, !Connected))) { SnapshotStep = -1; continue; }
                        SnapshotStep = tick;
                        receivedAt = Time.time;
                        if (fleet != null) fleet.traces.Draw(tick, combat);
                        else
                        {
                            var sample = codec.Get(tick);
                            view[0] = sample.bodies[0]; view[1] = sample.bodies[1];
                        }
                    }
                    else if (!IsClient && kind == Packet.Input)
                    {
                        int baseline = reader.ReadInt32();
                        ack = baseline >= 0 && (fleet?.Has(baseline) ?? (codec.Get(baseline) != null)) ? baseline : -1;
                        var next = remote;
                        for (int i = Math.Max(1, tick - 2); i <= tick; i++)
                        {
                            var command = SnapshotCodec.Command(reader);
                            if (i > received) next = command;
                        }
                        remote = next;
                    }
                    else continue;
                    accepted = true;
                    lastSeen = Time.realtimeSinceStartup;
                    received = tick;
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException || e is InvalidDataException)
                { /* An incomplete packet cannot advance the acknowledged tick. */ }
            }
            if (!Connected)
            {
                remote.ReleaseAxes();
                if (IsClient) fleet?.Clear();
            }
        }

        public FlightState Present(int id, FlightState fallback) => !Connected || SnapshotStep < 0 ? fallback :
            fleet != null ? fleet.Pose(id, SnapshotStep + (Time.time - receivedAt - .1f) / SimulationTime.Step, fallback) :
            codec.SampleAt(id, SnapshotStep + (Time.time - receivedAt - .1f) / SimulationTime.Step, fallback);

        public void Dispose()
        {
            if (driver.IsCreated) driver.Dispose();
            writer.Dispose();
            reader.Dispose();
        }
    }
}
