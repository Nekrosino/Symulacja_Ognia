using System;

namespace FireSimulation.Events
{
    /// <summary>
    /// One immutable entry in the simulation event timeline:
    /// severity + tick/sim-time timestamp + event type + message.
    /// </summary>
    [Serializable]
    public struct EventLogEntry
    {
        public int Tick;
        public float SimTime;            // seconds of simulated time
        public EventSeverity Severity;
        public SimulationEventType Type;
        public string Message;

        public static EventLogEntry Info(int tick, float simTime, SimulationEventType type, string message)
            => new EventLogEntry { Tick = tick, SimTime = simTime, Severity = EventSeverity.Info, Type = type, Message = message };

        public static EventLogEntry Warn(int tick, float simTime, SimulationEventType type, string message)
            => new EventLogEntry { Tick = tick, SimTime = simTime, Severity = EventSeverity.Warn, Type = type, Message = message };

        public static EventLogEntry Error(int tick, float simTime, SimulationEventType type, string message)
            => new EventLogEntry { Tick = tick, SimTime = simTime, Severity = EventSeverity.Error, Type = type, Message = message };

        public override string ToString()
            => $"[{SimTime,7:0.0}s | t{Tick}] {Severity,-5} {Type}: {Message}";
    }
}
