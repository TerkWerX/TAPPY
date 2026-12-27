namespace Tappy.Core.Joyride;

public sealed record Deck(string Name, string Buttons, string Axes)
{
    public static Deck Steam { get; } = new("Steam Controller 2026", "A B X Y L1 R1 L4 R4 L5 R5 LeftClick RightClick LeftTouch RightTouch Grip Steam Menu View Quick LeftPadClick RightPadClick LeftStickTouch RightStickTouch LeftGrip RightGrip LeftTriggerClick RightTriggerClick", "LeftX LeftY RightX RightY LT RT PadX PadY LeftPadX LeftPadY RightPadX RightPadY Pitch Yaw Roll LeftPressure RightPressure");

    public static Deck Windows { get; } = Numbered("Windows joystick", 32, "X Y Z R U V");

    public static IReadOnlyList<Deck> Catalog { get; } =
    [
        Steam,
        new("Xbox", "A B X Y LB RB LS RS View Menu", "LeftX LeftY RightX RightY LT RT"),
        new("PlayStation", "Cross Circle Square Triangle L1 R1 L3 R3 Options Share Touch", "LeftX LeftY RightX RightY L2 R2 PadX PadY"),
        Windows,
        Numbered("HOTAS", 64, "StickX StickY Twist ThrottleL ThrottleR Slider"),
        new("Yoke", "TrimUp TrimDown Gear FlapsUp FlapsDown", "Roll Pitch"),
        new("Throttle quadrant", "Reverse Cutoff Feather", "Throttle Propeller Mixture"),
        new("Rudder pedals", "", "Rudder BrakeL BrakeR"),
        new("Racing", "ShiftUp ShiftDown Neutral Reverse Gear1 Gear2 Gear3 Gear4 Gear5 Gear6", "Wheel Gas Brake Clutch Handbrake"),
        Numbered("Button box", 128, "")
    ];

    private static Deck Numbered(string name, int count, string axes) =>
        new(name, string.Join(" ", Enumerable.Range(1, count).Select(i => $"Button{i}")), axes);

    public IEnumerable<string> Controls => Digital.Concat(Analog.SelectMany(axis => new[] { axis + "Low", axis + "High" }))
        .Concat(Analog.Contains("PadX") ? Enumerable.Range(0, 8).Select(i => $"Sector{i}") : [])
        .Concat(this == Steam ? Enumerable.Range(0, 8).SelectMany(i => new[] { $"LeftSector{i}", $"RightSector{i}" }) : []);

    public string[] Analog => Axes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    public IEnumerable<string> Digital => Buttons.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Concat(Enumerable.Range(0, 8).Select(i => $"Hat{i}"));
}

public sealed record Calibration(int Low = 0, int Center = 500, int High = 1000, double Dead = .05,
    double Curve = 1, bool Invert = false, double Response = 1, double AntiDead = 0)
{
    public double Apply(int raw, double? previous = null)
    {
        if (Low < 0 || High > 1000 || Low >= Center || Center >= High ||
            !(Dead >= 0 && Dead < 1 && Curve >= .1 && Curve <= 5 && Response > 0 && Response <= 1 && AntiDead >= 0 && AntiDead < 1))
            throw new ArgumentException("Check axis limits, dead zone, curve and response.");
        double delta = Math.Clamp(raw, Low, High) - Center;
        var magnitude = Math.Abs(delta) / (delta < 0 ? Center - Low : High - Center);
        var value = Math.Pow(Math.Max(0, magnitude - Dead) / (1 - Dead), Curve) * Math.Sign(delta) * (Invert ? -1 : 1);
        if (value != 0) value = Math.CopySign(AntiDead + Math.Abs(value) * (1 - AntiDead), value);
        return previous is double prior ? prior + (value - prior) * Response : value;
    }
}
