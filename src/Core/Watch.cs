using System;
using System.Collections.Generic;
using System.Linq;

namespace LightsOut
{
    public enum Phase { NotStarted, Working, Quiet, Finished, DeadlineReached }

    /// <summary>Decides when it is time to power off. No clock and no side effects, so it is easy to test.</summary>
    public sealed class Watch
    {
        public DateTime Start;      // UTC, when the user armed the timer
        public DateTime? Deadline;  // UTC, null means wait forever
        public TimeSpan QuietTime;

        public TimeSpan QuietLeft { get; private set; }

        public Phase Evaluate(DateTime now, IEnumerable<Session> sessions)
        {
            if (Deadline.HasValue && now >= Deadline.Value) return Phase.DeadlineReached;

            var all = sessions.ToList();
            if (all.Any(s => s.Status != Status.Done)) return Phase.Working;

            // Work that ended before arming does not count: the user is about to send a new prompt.
            var finished = all.Where(s => s.Updated >= Start).ToList();
            if (finished.Count == 0) return Phase.NotStarted;

            QuietLeft = finished.Max(s => s.Updated) + QuietTime - now;
            return QuietLeft > TimeSpan.Zero ? Phase.Quiet : Phase.Finished;
        }
    }
}
