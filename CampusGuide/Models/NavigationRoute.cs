namespace CampusGuide.Models
{
    public class NavigationRoute
    {
        public int DistanceMeters { get; set; }
        public TimeSpan Duration { get; set; }
        public List<Coordinates> PolylinePoints { get; set; } = new();
        public List<NavigationStep> Steps { get; set; } = new();
    }

    public class NavigationStep
    {
        public string Instruction { get; set; } = string.Empty;
        public string Maneuver { get; set; } = string.Empty;
        public int DistanceMeters { get; set; }
        public TimeSpan Duration { get; set; }
        public Coordinates Start { get; set; } = new();
        public Coordinates End { get; set; } = new();

        public string DistanceText =>
            DistanceMeters >= 1000
                ? $"{DistanceMeters / 1000.0:0.0} km"
                : $"{DistanceMeters} m";
    }
}
