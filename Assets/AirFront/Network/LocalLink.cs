using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AirFront.Flight;
using AirFront.Combat;
using UnityEngine;

namespace AirFront.Network
{
    // Два процесса на одном ПК. Нет внешнего сетевого доступа и проброса портов.
    public sealed class LocalLink : IDisposable
    {
        [Serializable] struct Request { public int tick; public PilotCommand input; }
        [Serializable] internal struct Snapshot { public int tick; public FlightState host, guest; public CombatFrame combat; }

        readonly IPEndPoint server = new(IPAddress.Loopback, 39127);
        readonly UdpClient socket;
        IPEndPoint guest;
        int sent, received;
        float lastSeen = -10;
        public bool Connected => Time.realtimeSinceStartup - lastSeen < 1;
        public bool IsClient { get; }

        public LocalLink(bool client)
        {
            IsClient = client;
            socket = new UdpClient(client ? new IPEndPoint(IPAddress.Loopback, 0) : server);
        }

        public void SendInput(PilotCommand input) =>
            Send(server, new Request { tick = ++sent, input = input });

        public void SendState(FlightState host, FlightState other, CombatFrame combat)
        {
            if (guest != null && Connected)
                Send(guest, new Snapshot { tick = ++sent, host = host, guest = other, combat = combat });
        }

        void Send(IPEndPoint address, object message)
        {
            byte[] data = Encode(message);
            socket.Send(data, data.Length, address);
        }

        internal static byte[] Encode(object message)
        {
            byte[] data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
            if (data.Length > 65000 && message is Snapshot snapshot)
            {
                var frame = snapshot.combat;
                snapshot.combat = new CombatFrame { guns=frame.guns, hp=frame.hp };
                data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(snapshot));
            }
            return data;
        }

        // При потере пакета новое состояние заменяет предыдущее. Старые кадры игнорируются.
        public void Poll(ref PilotCommand remote, FlightState[] view, ref CombatFrame combat)
        {
            for (int n = 0; n < 32 && socket.Available > 0; n++)
            {
                IPEndPoint from = null;
                byte[] data;
                try { data = socket.Receive(ref from); }
                catch (SocketException) { break; }
                if (data.Length > (IsClient ? 65000 : 4096)) continue;
                string json = Encoding.UTF8.GetString(data);
                try
                {
                    if (IsClient)
                    {
                        if (!server.Equals(from)) continue;
                        var state = JsonUtility.FromJson<Snapshot>(json);
                        if (state.tick <= received && Connected) continue;
                        if (state.combat?.guns?.Length!=2 || state.combat.hp?.Length!=6 || state.combat.traces==null) continue;
                        combat = state.combat;
                        received = state.tick;
                        view[0] = state.host;
                        view[1] = state.guest;
                    }
                    else
                    {
                        if (Connected && !from.Equals(guest)) continue;
                        var request = JsonUtility.FromJson<Request>(json);
                        if (request.tick <= received && Connected) continue;
                        guest = from;
                        received = request.tick;
                        remote = request.input;
                        remote.yaw = Mathf.Clamp(remote.yaw, -1, 1);
                        remote.roll = Mathf.Clamp(remote.roll, -1, 1);
                        remote.throttle = Mathf.Clamp(remote.throttle, -1, 1);
                        remote.climb = Mathf.Clamp(remote.climb, -1, 1);
                        remote.tilt = Mathf.Clamp(remote.tilt, -1, 1);
                        remote.swivel = Mathf.Clamp(remote.swivel, -1, 1);
                    }
                    lastSeen = Time.realtimeSinceStartup;
                }
                catch (ArgumentException) { /* чужая датаграмма */ }
            }
            if (!Connected) remote.ReleaseAxes();
        }

        public void Dispose() => socket.Close();
    }
}
