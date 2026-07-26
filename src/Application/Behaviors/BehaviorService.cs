using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;

namespace DesktopPet.Application.Behaviors;

public sealed record BehaviorServiceSettings(
    TimeSpan ActiveEnergyInterval,
    int ActiveEnergyCost,
    TimeSpan SleepingEnergyInterval,
    int SleepingEnergyRecovery)
{
    public static BehaviorServiceSettings Default { get; } = new(
        TimeSpan.FromMinutes(5),
        1,
        TimeSpan.FromSeconds(30),
        2);

    public void Validate()
    {
        ValidateInterval(ActiveEnergyInterval, nameof(ActiveEnergyInterval));
        ValidateInterval(SleepingEnergyInterval, nameof(SleepingEnergyInterval));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ActiveEnergyCost);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SleepingEnergyRecovery);
    }

    private static void ValidateInterval(
        TimeSpan interval,
        string parameterName)
    {
        if (
            interval < TimeSpan.FromSeconds(1) ||
            interval > TimeSpan.FromHours(24)
        )
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}

public sealed class BehaviorService
{
    private readonly LocalBehaviorScheduler _scheduler;
    private readonly BehaviorServiceSettings _settings;

    private TimeSpan _activeEnergyElapsed;
    private TimeSpan _sleepingEnergyElapsed;
    private TimeSpan? _timedBehaviorRemaining;
    private BehaviorCompletionMode _completionMode =
        BehaviorCompletionMode.Persistent;

    public BehaviorService(
        PetRuntimeState state,
        LocalBehaviorScheduler scheduler,
        BehaviorServiceSettings settings)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Validate();
    }

    public PetRuntimeState State { get; }

    public event Action<BehaviorIntent>? BehaviorStarted;

    public event Action<PetBehavior>? BehaviorCompleted;

    public void Advance(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        AdvanceEnergy(elapsed);
        var behaviorCompleted = AdvanceTimedBehavior(elapsed);
        var scheduled = _scheduler.Advance(
            behaviorCompleted ? TimeSpan.Zero : elapsed,
            State);
        if (scheduled is not null)
        {
            _ = TryStart(scheduled);
        }
    }

    public BehaviorTransition TryStart(ScheduledBehavior scheduled)
    {
        ArgumentNullException.ThrowIfNull(scheduled);
        ValidateScheduledBehavior(scheduled);

        var previous = State.CurrentBehavior;
        var transition = State.TryStartBehavior(scheduled.Intent);
        if (!transition.Started)
        {
            return transition;
        }

        if (previous != PetBehavior.Idle)
        {
            BehaviorCompleted?.Invoke(previous);
        }

        _completionMode = scheduled.CompletionMode;
        _timedBehaviorRemaining =
            scheduled.CompletionMode == BehaviorCompletionMode.Timed
                ? scheduled.Duration
                : null;
        _scheduler.NotifyActivity();
        BehaviorStarted?.Invoke(scheduled.Intent);
        return transition;
    }

    public bool CompleteExternalBehavior(PetBehavior expectedBehavior)
    {
        if (
            _completionMode != BehaviorCompletionMode.External ||
            State.CurrentBehavior != expectedBehavior
        )
        {
            return false;
        }

        CompleteCurrentBehavior();
        return true;
    }

    public bool TryBeginDragging()
    {
        var transition = TryStart(
            ScheduledBehavior.External(
                PetBehavior.Dragged,
                BehaviorSource.Dragging));
        if (!transition.Started)
        {
            return false;
        }

        State.SetInteractionState(PetInteractionState.Dragging);
        State.SetAiState(PetAiState.Idle);
        return true;
    }

    public bool EndDragging(
        DateTimeOffset occurredAt,
        bool recordInteraction = true)
    {
        if (State.InteractionState != PetInteractionState.Dragging)
        {
            return false;
        }

        State.SetInteractionState(PetInteractionState.Free);
        if (recordInteraction)
        {
            State.RecordInteraction(
                PetInteractionKind.Drag,
                NormalizeInteractionTime(occurredAt));
        }

        _scheduler.NotifyActivity();
        _ = CompleteExternalBehavior(PetBehavior.Dragged);
        return true;
    }

    public bool TryBeginChatting()
    {
        if (State.InteractionState == PetInteractionState.Dragging)
        {
            return false;
        }

        // A reply animation is only transient presentation feedback. A new
        // user message must be able to replace it immediately instead of
        // being rejected as another behavior at the same priority.
        if (
            State.InteractionState == PetInteractionState.Free &&
            State.CurrentBehaviorSource ==
                BehaviorSource.ConversationFeedback
        )
        {
            CompleteCurrentBehavior();
        }

        var transition = TryStart(
            ScheduledBehavior.Persistent(
                PetBehavior.Thinking,
                BehaviorSource.ConversationFeedback));
        if (!transition.Started)
        {
            return false;
        }

        State.SetInteractionState(PetInteractionState.Chatting);
        State.SetAiState(PetAiState.Thinking);
        return true;
    }

    public bool EndChatting(
        DateTimeOffset occurredAt,
        bool conversationCompleted)
    {
        if (State.InteractionState != PetInteractionState.Chatting)
        {
            return false;
        }

        State.SetInteractionState(PetInteractionState.Free);
        State.SetAiState(PetAiState.Idle);
        if (conversationCompleted)
        {
            State.RecordInteraction(
                PetInteractionKind.Conversation,
                NormalizeInteractionTime(occurredAt));
        }

        _scheduler.NotifyActivity();
        if (
            State.CurrentBehaviorSource ==
                BehaviorSource.ConversationFeedback
        )
        {
            CompleteCurrentBehavior();
        }

        return true;
    }

    public bool TryApplyConversationFeedback(
        Mood mood,
        PetBehavior? behavior)
    {
        if (!Enum.IsDefined(mood))
        {
            throw new ArgumentOutOfRangeException(nameof(mood));
        }

        if (behavior is null or PetBehavior.Idle)
        {
            State.ChangeMood(mood);
            return true;
        }

        if (!IsAllowedConversationFeedback(behavior.Value))
        {
            return false;
        }

        var duration = behavior.Value == PetBehavior.WakeUp
            ? TimeSpan.FromSeconds(1.5)
            : TimeSpan.FromSeconds(2.5);
        var transition = TryStart(
            ScheduledBehavior.Timed(
                behavior.Value,
                BehaviorSource.ConversationFeedback,
                duration));
        if (!transition.Started)
        {
            return false;
        }

        State.ChangeMood(mood);
        return true;
    }

    public void RecordClick(DateTimeOffset occurredAt)
    {
        State.RecordInteraction(
            PetInteractionKind.Click,
            NormalizeInteractionTime(occurredAt));
        _scheduler.NotifyActivity();
    }

    public void SetVisible(bool visible)
    {
        if (State.IsVisible == visible)
        {
            return;
        }

        State.SetVisible(visible);
        _scheduler.NotifyActivity();
        if (
            !visible &&
            State.CurrentBehaviorSource is
                BehaviorSource.RandomIdle or
                BehaviorSource.Proactive &&
            State.CurrentBehavior != PetBehavior.Sleep
        )
        {
            CompleteCurrentBehavior();
        }
    }

    private void AdvanceEnergy(TimeSpan elapsed)
    {
        if (!State.IsVisible || elapsed == TimeSpan.Zero)
        {
            return;
        }

        if (State.CurrentBehavior == PetBehavior.Sleep)
        {
            _activeEnergyElapsed = TimeSpan.Zero;
            _sleepingEnergyElapsed += elapsed;
            var recoveryCount = ConsumeIntervals(
                ref _sleepingEnergyElapsed,
                _settings.SleepingEnergyInterval);
            if (
                recoveryCount > 0 &&
                State.Energy < PetRuntimeState.MaximumEnergy
            )
            {
                State.RecoverEnergy(
                    GetBoundedAmount(
                        recoveryCount,
                        _settings.SleepingEnergyRecovery,
                        PetRuntimeState.MaximumEnergy - State.Energy));
            }

            return;
        }

        _sleepingEnergyElapsed = TimeSpan.Zero;
        _activeEnergyElapsed += elapsed;
        var costCount = ConsumeIntervals(
            ref _activeEnergyElapsed,
            _settings.ActiveEnergyInterval);
        if (
            costCount > 0 &&
            State.Energy > PetRuntimeState.MinimumEnergy
        )
        {
            State.SpendEnergy(
                GetBoundedAmount(
                    costCount,
                    _settings.ActiveEnergyCost,
                    State.Energy));
        }
    }

    private bool AdvanceTimedBehavior(TimeSpan elapsed)
    {
        if (
            _completionMode != BehaviorCompletionMode.Timed ||
            _timedBehaviorRemaining is null
        )
        {
            return false;
        }

        _timedBehaviorRemaining -= elapsed;
        if (_timedBehaviorRemaining > TimeSpan.Zero)
        {
            return false;
        }

        CompleteCurrentBehavior();
        return true;
    }

    private void CompleteCurrentBehavior()
    {
        var completed = State.CurrentBehavior;
        State.CompleteCurrentBehavior();
        _completionMode = BehaviorCompletionMode.Persistent;
        _timedBehaviorRemaining = null;
        _scheduler.NotifyActivity();
        BehaviorCompleted?.Invoke(completed);
    }

    private static long ConsumeIntervals(
        ref TimeSpan elapsed,
        TimeSpan interval)
    {
        var count = elapsed.Ticks / interval.Ticks;
        elapsed = TimeSpan.FromTicks(elapsed.Ticks % interval.Ticks);
        return count;
    }

    private static int GetBoundedAmount(
        long intervalCount,
        int amountPerInterval,
        int availableRange)
    {
        var intervalsToFillRange =
            ((long)availableRange + amountPerInterval - 1) /
            amountPerInterval;
        if (intervalCount >= intervalsToFillRange)
        {
            return availableRange;
        }

        return checked((int)(intervalCount * amountPerInterval));
    }

    private DateTimeOffset NormalizeInteractionTime(DateTimeOffset occurredAt)
    {
        return occurredAt < State.LastInteractionAt
            ? State.LastInteractionAt
            : occurredAt;
    }

    private static void ValidateScheduledBehavior(ScheduledBehavior scheduled)
    {
        if (
            scheduled.CompletionMode == BehaviorCompletionMode.Timed &&
            scheduled.Duration <= TimeSpan.Zero
        )
        {
            throw new ArgumentException(
                "Timed behavior requires a positive duration.",
                nameof(scheduled));
        }

        if (
            scheduled.CompletionMode != BehaviorCompletionMode.Timed &&
            scheduled.Duration != TimeSpan.Zero
        )
        {
            throw new ArgumentException(
                "Only timed behavior may define a duration.",
                nameof(scheduled));
        }
    }

    private static bool IsAllowedConversationFeedback(PetBehavior behavior)
    {
        return behavior is
            PetBehavior.Talk or
            PetBehavior.Happy or
            PetBehavior.Sad or
            PetBehavior.Sleep or
            PetBehavior.WakeUp or
            PetBehavior.Celebrate or
            PetBehavior.Comfort;
    }
}
