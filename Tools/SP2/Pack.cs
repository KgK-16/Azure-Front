using System;
using System.IO;
using System.Xml.Linq;
using Assets.Scripts.Mods;

class Pack
{
    static void Main(string[] args)
    {
        if (args.Length == 2)
        {
            using (var target = File.Create(args[1]))
            {
                new ModHeader(66L, null, null, null, null).Write(target);
                if (target.Position != 66) throw new InvalidDataException();
                using (var bundle = File.OpenRead(args[0])) bundle.CopyTo(target);
            }
            return;
        }
        var dir = "Assets/_ModAssets_/";
        Directory.CreateDirectory(dir);
        var xml = XDocument.Parse("<ModManifest buildID='" + Guid.NewGuid() +
          "'><Mod apiVersion='0.0.0.0' name='SP2 Flight Recorder' author='Azure Front' description='Local telemetry' versionMajor='2' versionMinor='0' lastUpdated='2026-12-27T00:00:00Z' buildUnityVersion='6000.3.28f1' buildOperatingSystem='Windows' loadPriority='0'><Assemblies><Assembly path='Assets/_ModAssets_/Recorder.bytes'/></Assemblies><OtherAssets/><Prefabs/><MaterialShaderMap/></Mod></ModManifest>");
        File.WriteAllBytes(dir + "ModManifest.xml.bytes", AssetHeaders.SaveManifest(xml));
        using (var target = File.Create(dir + "Recorder.bytes"))
            AssetHeaders.SaveAsset(target, File.ReadAllBytes(args[0]), AssetHeaders.AssemblyHeader);
    }
}



