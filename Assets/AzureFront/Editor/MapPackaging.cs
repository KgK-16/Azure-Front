using UnityEditor.Build;

namespace AzureFront.Editor
{
    // Stage existing bake outputs without duplicating them in the source tree.
    internal sealed class MapPackaging : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            MapRegistry.Reset();
            var land = MapRegistry.Find(MapRegistry.LandId);
            foreach (var name in new[] { "Heights.bytes", "Splits.bytes", "Sites.json", "Relief.png" })
                context.AddAdditionalPathToStreamingAssets(land.FilePath(name), "Maps/" + land.id + "/" + name);
        }
    }
}
