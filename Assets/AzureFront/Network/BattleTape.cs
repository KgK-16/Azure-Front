using System;
using System.IO;
using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.Network
{
    // Record the host's visible picture. Playback never creates a physics world.
    internal sealed class BattleTape : IDisposable
    {
        const int Magic = 0x32465241;
        readonly FleetCodec codec;
        readonly BinaryReader input;
        readonly BinaryWriter output;
        readonly MemoryStream buffer = new(16384);
        readonly BinaryWriter encoder;
        readonly BinaryReader decoder;
        int previous = -1;
        public bool Finished { get; private set; }

        public BattleTape(string scene, FleetCodec codec, bool playback)
        {
            this.codec = codec;
            string directory = Path.Combine(Application.persistentDataPath, "Replays");
#if AF_AUDIO_CAPTURE
            directory = Path.Combine(Application.dataPath,"../MeasurementReplays");
#endif
            Directory.CreateDirectory(directory);
            try
            {
                if (playback)
                {
                    var files = Directory.GetFiles(directory, scene + "-*.afr");
                    if (files.Length == 0) throw new FileNotFoundException("No recording for " + scene);
                    Array.Sort(files, StringComparer.Ordinal);
                    input = new BinaryReader(File.OpenRead(files[^1]));
                    if (input.ReadInt32() != Magic || input.ReadInt32() != codec.visible.Length)
                        throw new InvalidDataException("Incompatible recording");
                    decoder = new BinaryReader(buffer);
                }
                else
                {
                    string name = scene + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", System.Globalization.CultureInfo.InvariantCulture) + ".afr";
                    output = new BinaryWriter(File.Open(Path.Combine(directory, name), FileMode.CreateNew, FileAccess.Write));
                    output.Write(Magic);
                    output.Write(codec.visible.Length);
                    encoder = new BinaryWriter(buffer);
                }
            }
            catch { Dispose(); throw; }
        }

        public void Capture(in BattleSnapshot frame)
        {
            if (frame.tick <= previous || Finished) return;
            buffer.SetLength(0);
            encoder.Write(frame.tick);
            codec.Write(encoder, frame, -1);
            codec.Filter(frame.combat.events);
            SnapshotCodec.WriteEvents(encoder, codec.events, true);
            output.Write((int)buffer.Length);
            buffer.WriteTo(output.BaseStream);
            previous = frame.tick;
            Finished = codec.Ended;
            if (Finished || previous % 50 == 0) output.Flush();
        }

        public int Next(FlightState[] bodies, CombatFrame frame)
        {
            frame.events.Clear();
            // Render may consume more than one replay step at once.
            if (frame.sounds.Count > 4096) frame.sounds.Clear();
            if (input.BaseStream.Position == input.BaseStream.Length) { Finished = true; frame.traces.Clear(); return previous; }
            int size = input.ReadInt32();
            if (size < 12 || size > 1048576) throw new InvalidDataException();
            buffer.SetLength(size);
            buffer.Position = 0;
            for (int offset = 0; offset < size;)
            {
                int n = input.Read(buffer.GetBuffer(), offset, size - offset);
                if (n == 0) throw new EndOfStreamException();
                offset += n;
            }
            int tick = decoder.ReadInt32();
            if (tick <= previous || !codec.Read(decoder, tick, bodies, frame)) throw new InvalidDataException();
            SnapshotCodec.ReadEvents(decoder, frame, tick - 1, codec.traces);
            codec.traces.Draw(tick, frame);
            return previous = tick;
        }

        public void Dispose()
        {
            input?.Dispose();
            output?.Dispose();
            buffer.Dispose();
        }
    }
}
