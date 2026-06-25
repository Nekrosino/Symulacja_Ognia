namespace FireSimulation.Systems
{
    /// <summary>
    /// Stochastic atmospheric perturbations that intermittently alter the burning environment —
    /// the front is perturbed by wind gusts, bearing shifts, lulls, and moisture showers, each
    /// scheduled on a mean-time-between-events basis.
    /// All effects are physically grounded (wind and fuel-moisture changes) — not game mechanics.
    /// </summary>
    public enum WeatherEventType
    {
        /// <summary>Transient surge in wind speed; reverts when the gust passes.</summary>
        WindGust,
        /// <summary>Persistent change in wind bearing.</summary>
        WindShift,
        /// <summary>Transient near-calm; wind speed drops, reverts afterwards.</summary>
        Lull,
        /// <summary>Rain wets fuel domain-wide — a lasting moisture increase.</summary>
        RainShower,
        /// <summary>Brief humidity bump — a smaller, lasting moisture increase.</summary>
        MoistureSpike,
        /// <summary>Hot dry spell — domain-wide moisture decrease.</summary>
        DryingSpell
    }

    /// <summary>
    /// Static metadata table for <see cref="WeatherEventType"/> — label, min/max duration,
    /// relative weight, and whether the effect is transient or a permanent physical change.
    /// </summary>
    public readonly struct WeatherEventInfo
    {
        public readonly string Label;
        public readonly int MinDurationTicks;
        public readonly int MaxDurationTicks;
        public readonly float Weight;          // relative likelihood when an event fires
        public readonly bool Reverts;          // transient (true) vs permanent physical change (false)

        public WeatherEventInfo(string label, int minTicks, int maxTicks, float weight, bool reverts)
        {
            Label = label;
            MinDurationTicks = minTicks;
            MaxDurationTicks = maxTicks;
            Weight = weight;
            Reverts = reverts;
        }

        public static WeatherEventInfo Of(WeatherEventType type) => type switch
        {
            WeatherEventType.WindGust      => new WeatherEventInfo("Wind gust",       4, 12, 3.0f, true),
            WeatherEventType.WindShift     => new WeatherEventInfo("Wind shift",       1,  1, 2.0f, false),
            WeatherEventType.Lull          => new WeatherEventInfo("Lull",             4, 10, 1.5f, true),
            WeatherEventType.RainShower    => new WeatherEventInfo("Rain shower",      8, 20, 1.0f, false),
            WeatherEventType.MoistureSpike => new WeatherEventInfo("Humidity bump",    4, 10, 1.5f, false),
            WeatherEventType.DryingSpell   => new WeatherEventInfo("Drying spell",     8, 20, 1.5f, false),
            _                              => new WeatherEventInfo("Unknown",          1,  1, 0f,   false)
        };
    }
}
