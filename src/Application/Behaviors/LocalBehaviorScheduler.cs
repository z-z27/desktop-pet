using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;

namespace DesktopPet.Application.Behaviors;

public enum BehaviorCompletionMode
{
    Timed,
    External,
    Persistent,
}

public sealed record ScheduledBehavior(
    BehaviorIntent Intent,
    BehaviorCompletionMode CompletionMode,
    TimeSpan Duration)
{
    public static ScheduledBehavior Timed(
        PetBehavior behavior,
        BehaviorSource source,
        TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        return new ScheduledBehavior(
            new BehaviorIntent(behavior, source),
            BehaviorCompletionMode.Timed,
            duration);
    }

    public static ScheduledBehavior External(
        PetBehavior behavior,
        BehaviorSource source)
    {
        return new ScheduledBehavior(
            new BehaviorIntent(behavior, source),
            BehaviorCompletionMode.External,
            TimeSpan.Zero);
    }

    public static ScheduledBehavior Persistent(
        PetBehavior behavior,
        BehaviorSource source)
    {
        return new ScheduledBehavior(
            new BehaviorIntent(behavior, source),
            BehaviorCompletionMode.Persistent,
            TimeSpan.Zero);
    }
}

public interface IBehaviorRandom
{
    double NextUnit();
}

public sealed class SystemBehaviorRandom : IBehaviorRandom
{
    public double NextUnit()
    {
        return Random.Shared.NextDouble();
    }
}

public sealed record LocalBehaviorSchedulerSettings(
    TimeSpan EvaluationInterval,
    TimeSpan MinimumIdleDelay,
    TimeSpan MaximumIdleDelay,
    int SleepEnergyThreshold,
    int WakeEnergyThreshold)
{
    public static LocalBehaviorSchedulerSettings Default { get; } = new(
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(12),
        TimeSpan.FromSeconds(28),
        PetRuntimeState.TiredEnergyThreshold,
        60);

    public void Validate()
    {
        ValidateDuration(
            EvaluationInterval,
            TimeSpan.FromMilliseconds(250),
            TimeSpan.FromSeconds(60),
            nameof(EvaluationInterval));
        ValidateDuration(
            MinimumIdleDelay,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromMinutes(10),
            nameof(MinimumIdleDelay));
        ValidateDuration(
            MaximumIdleDelay,
            MinimumIdleDelay,
            TimeSpan.FromMinutes(10),
            nameof(MaximumIdleDelay));

        if (
            SleepEnergyThreshold is
                < PetRuntimeState.MinimumEnergy or
                > PetRuntimeState.MaximumEnergy
        )
        {
            throw new ArgumentOutOfRangeException(nameof(SleepEnergyThreshold));
        }

        if (
            WakeEnergyThreshold is
                < PetRuntimeState.MinimumEnergy or
                > PetRuntimeState.MaximumEnergy ||
            WakeEnergyThreshold <= SleepEnergyThreshold
        )
        {
            throw new ArgumentOutOfRangeException(nameof(WakeEnergyThreshold));
        }
    }

    private static void ValidateDuration(
        TimeSpan value,
        TimeSpan minimum,
        TimeSpan maximum,
        string parameterName)
    {
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}

public sealed class LocalBehaviorScheduler
{
    private readonly LocalBehaviorSchedulerSettings _settings;
    private readonly IBehaviorRandom _random;

    private TimeSpan _evaluationElapsed;
    private TimeSpan _idleElapsed;
    private TimeSpan _nextIdleDelay;
    private bool _wasPaused;

    public LocalBehaviorScheduler(
        LocalBehaviorSchedulerSettings settings,
        IBehaviorRandom random)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Validate();
        _random = random ?? throw new ArgumentNullException(nameof(random));
        _nextIdleDelay = GetNextIdleDelay();
    }

    public ScheduledBehavior? Advance(
        TimeSpan elapsed,
        PetRuntimeState state)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        ArgumentNullException.ThrowIfNull(state);

        if (!CanEvaluateOrdinaryBehavior(state))
        {
            PauseIdleClock();
            return null;
        }

        if (_wasPaused)
        {
            _wasPaused = false;
            _nextIdleDelay = GetNextIdleDelay();
        }

        _evaluationElapsed += elapsed;
        _idleElapsed += elapsed;
        if (_evaluationElapsed < _settings.EvaluationInterval)
        {
            return null;
        }

        _evaluationElapsed = TimeSpan.FromTicks(
            _evaluationElapsed.Ticks %
            _settings.EvaluationInterval.Ticks);

        if (state.CurrentBehavior == PetBehavior.Sleep)
        {
            return state.Energy >= _settings.WakeEnergyThreshold
                ? ScheduledBehavior.Timed(
                    PetBehavior.WakeUp,
                    BehaviorSource.Proactive,
                    TimeSpan.FromSeconds(1.5))
                : null;
        }

        if (state.CurrentBehavior != PetBehavior.Idle)
        {
            _idleElapsed = TimeSpan.Zero;
            return null;
        }

        if (state.Energy <= _settings.SleepEnergyThreshold)
        {
            ResetIdleClock();
            return ScheduledBehavior.Persistent(
                PetBehavior.Sleep,
                BehaviorSource.Proactive);
        }

        if (_idleElapsed < _nextIdleDelay)
        {
            return null;
        }

        ResetIdleClock();
        return ScheduledBehavior.Timed(
            PetBehavior.LookAtCursor,
            BehaviorSource.RandomIdle,
            TimeSpan.FromSeconds(2));
    }

    public void NotifyActivity()
    {
        _evaluationElapsed = TimeSpan.Zero;
        ResetIdleClock();
    }

    private bool CanEvaluateOrdinaryBehavior(PetRuntimeState state)
    {
        return
            state.IsVisible &&
            state.InteractionState == PetInteractionState.Free &&
            state.CurrentBehavior is
                PetBehavior.Idle or
                PetBehavior.Sleep;
    }

    private void PauseIdleClock()
    {
        _evaluationElapsed = TimeSpan.Zero;
        _idleElapsed = TimeSpan.Zero;
        _wasPaused = true;
    }

    private void ResetIdleClock()
    {
        _idleElapsed = TimeSpan.Zero;
        _nextIdleDelay = GetNextIdleDelay();
    }

    private TimeSpan GetNextIdleDelay()
    {
        if (_settings.MinimumIdleDelay == _settings.MaximumIdleDelay)
        {
            return _settings.MinimumIdleDelay;
        }

        var delayRange =
            _settings.MaximumIdleDelay - _settings.MinimumIdleDelay;
        return
            _settings.MinimumIdleDelay +
            TimeSpan.FromTicks(
                checked((long)(delayRange.Ticks * NextUnit())));
    }

    private double NextUnit()
    {
        var value = _random.NextUnit();
        if (!double.IsFinite(value) || value is < 0d or >= 1d)
        {
            throw new InvalidOperationException(
                "Behavior random values must be finite and in [0, 1).");
        }

        return value;
    }
}
