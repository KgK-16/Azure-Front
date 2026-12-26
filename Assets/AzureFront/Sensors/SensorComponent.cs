namespace AzureFront.Sensors
{
    public struct SensorComponent
    {
        public float radar, optics, weather, halfArc, maxElevation, clutterHeight, clutter;
        public int searchTicks, trackTicks, visualTicks;
        public static SensorComponent Create(ContactType type) => new()
        {
            radar=type==ContactType.Spear?100000:type==ContactType.Seablade?60000:0,
            optics=12000, weather=1, halfArc=180, maxElevation=80,
            clutterHeight=50, clutter=.45f, searchTicks=100, trackTicks=50, visualTicks=13
        };
    }
}
