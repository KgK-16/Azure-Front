using AzureFront.Flight;
namespace AzureFront.Sensors
{
    public struct SensorComponent
    {
        public float radar, optics, weather, halfArc, maxElevation, clutterHeight, clutter;
        public static SensorComponent Create(ContactType type) => Create(VehicleRegistry.Default(false));
        public static SensorComponent Create(VehicleSpec vehicle) => new()
        {
            radar = vehicle.radar,
            optics = 12000,
            weather = 1,
            halfArc = 180,
            maxElevation = 80,
            clutterHeight = 50,
            clutter = .45f
        };
    }
}
