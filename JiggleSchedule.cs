namespace MouseJiggler;

internal sealed class JiggleSchedule(int delaySeconds, int durationSeconds, int? intervalSeconds)
{
    private readonly long startAt = delaySeconds * 1000L;
    private readonly long? stopAt = durationSeconds == 0 ? null : (delaySeconds + durationSeconds) * 1000L;
    private long nextMoveAt = delaySeconds * 1000L;

    public ScheduleUpdate Tick(long elapsedMs)
    {
        if (elapsedMs < startAt)
            return Countdown(RunPhase.Waiting, startAt - elapsedMs, long.MaxValue, false);

        if (stopAt is long end && elapsedMs >= end)
            return new(RunPhase.Finished, false, 0, null);

        bool move = false;
        long untilMove = long.MaxValue;
        if (intervalSeconds is int interval)
        {
            move = elapsedMs >= nextMoveAt;
            if (move)
                nextMoveAt = elapsedMs + interval * 1000L;
            untilMove = nextMoveAt - elapsedMs;
        }
        return stopAt is long deadline
            ? Countdown(RunPhase.Running, deadline - elapsedMs, untilMove, move)
            : new(RunPhase.Running, move, intervalSeconds.HasValue ? (int)untilMove : 0, null);
    }

    private static ScheduleUpdate Countdown(RunPhase phase, long remainingMs, long untilMove, bool move)
    {
        int seconds = (int)((remainingMs + 999) / 1000);
        long untilDisplayChanges = remainingMs - (seconds - 1) * 1000L;
        return new(phase, move, (int)Math.Min(untilDisplayChanges, untilMove), seconds);
    }
}

internal enum RunPhase { Waiting, Running, Finished }

internal readonly record struct ScheduleUpdate(RunPhase Phase, bool Move, int WakeInMs, int? SecondsLeft);
