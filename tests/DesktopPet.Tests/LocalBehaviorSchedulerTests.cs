using DesktopPet.Application.Behaviors;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class LocalBehaviorSchedulerTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);

    private static readonly LocalBehaviorSchedulerSettings FastSettings = new(
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(2),
        20,
        60);

    [Fact]
    public void SchedulerMakesNoDecisionBeforeTheIdleDelay()
    {
        var random = new SequenceRandom(0.1d);
        var scheduler = new LocalBehaviorScheduler(FastSettings, random);
        var state = new PetRuntimeState(Start);

        Assert.Null(scheduler.Advance(TimeSpan.FromMilliseconds(999), state));
        Assert.Null(scheduler.Advance(TimeSpan.FromMilliseconds(1), state));

        Assert.Equal(0, random.CallCount);
    }

    [Fact]
    public void SchedulerEmitsOnlyNonLocomotionCursorObservation()
    {
        var scheduler = new LocalBehaviorScheduler(
            FastSettings,
            new SequenceRandom());
        var state = new PetRuntimeState(Start);

        var scheduled = scheduler.Advance(TimeSpan.FromSeconds(2), state);

        Assert.NotNull(scheduled);
        Assert.Equal(PetBehavior.LookAtCursor, scheduled.Intent.Behavior);
        Assert.Equal(BehaviorSource.RandomIdle, scheduled.Intent.Source);
        Assert.Equal(BehaviorCompletionMode.Timed, scheduled.CompletionMode);
        Assert.Equal(TimeSpan.FromSeconds(2), scheduled.Duration);
    }

    [Fact]
    public void SchedulerRandomizesOnlyWhenTheObservationOccurs()
    {
        var settings = FastSettings with
        {
            MinimumIdleDelay = TimeSpan.FromSeconds(1),
            MaximumIdleDelay = TimeSpan.FromSeconds(3),
        };
        var random = new SequenceRandom(0.5d, 0.5d);
        var scheduler = new LocalBehaviorScheduler(
            settings,
            random);
        var state = new PetRuntimeState(Start);

        Assert.Null(scheduler.Advance(TimeSpan.FromSeconds(1), state));
        var scheduled = scheduler.Advance(TimeSpan.FromSeconds(1), state);

        Assert.NotNull(scheduled);
        Assert.Equal(PetBehavior.LookAtCursor, scheduled.Intent.Behavior);
        Assert.Equal(2, random.CallCount);
    }

    [Fact]
    public void LowEnergySelectsPersistentSleepWithoutCallingRandom()
    {
        var random = new SequenceRandom();
        var scheduler = new LocalBehaviorScheduler(FastSettings, random);
        var state = new PetRuntimeState(Start, energy: 20);

        var scheduled = scheduler.Advance(TimeSpan.FromSeconds(1), state);

        Assert.NotNull(scheduled);
        Assert.Equal(PetBehavior.Sleep, scheduled.Intent.Behavior);
        Assert.Equal(BehaviorSource.Proactive, scheduled.Intent.Source);
        Assert.Equal(
            BehaviorCompletionMode.Persistent,
            scheduled.CompletionMode);
        Assert.Equal(0, random.CallCount);
    }

    [Fact]
    public void SleepingPetSchedulesWakeUpAfterRecoveringEnergy()
    {
        var scheduler = new LocalBehaviorScheduler(
            FastSettings,
            new SequenceRandom());
        var state = new PetRuntimeState(Start, energy: 60);
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Sleep,
                    BehaviorSource.Proactive))
                .Started);

        var scheduled = scheduler.Advance(TimeSpan.FromSeconds(1), state);
        var transition = state.TryStartBehavior(scheduled!.Intent);

        Assert.Equal(PetBehavior.WakeUp, scheduled.Intent.Behavior);
        Assert.Equal(BehaviorCompletionMode.Timed, scheduled.CompletionMode);
        Assert.True(transition.Started);
    }

    [Fact]
    public void HiddenDraggingAndChattingStatesPauseTheIdleClock()
    {
        var random = new SequenceRandom(0.1d, 0.1d);
        var scheduler = new LocalBehaviorScheduler(FastSettings, random);
        var state = new PetRuntimeState(Start);

        state.SetVisible(false);
        Assert.Null(scheduler.Advance(TimeSpan.FromMinutes(1), state));

        state.SetVisible(true);
        state.SetInteractionState(PetInteractionState.Dragging);
        Assert.Null(scheduler.Advance(TimeSpan.FromMinutes(1), state));

        state.SetInteractionState(PetInteractionState.Chatting);
        Assert.Null(scheduler.Advance(TimeSpan.FromMinutes(1), state));

        state.SetInteractionState(PetInteractionState.Free);
        Assert.Null(scheduler.Advance(TimeSpan.FromSeconds(1), state));
        Assert.NotNull(scheduler.Advance(TimeSpan.FromSeconds(1), state));
    }

    [Fact]
    public void SchedulerRejectsInvalidRandomOutput()
    {
        var settings = FastSettings with
        {
            MinimumIdleDelay = TimeSpan.FromSeconds(1),
            MaximumIdleDelay = TimeSpan.FromSeconds(3),
        };

        Assert.Throws<InvalidOperationException>(
            () => new LocalBehaviorScheduler(
                settings,
                new SequenceRandom(double.NaN)));
    }

    private sealed class SequenceRandom(params double[] values)
        : IBehaviorRandom
    {
        private readonly Queue<double> _values = new(values);

        public int CallCount { get; private set; }

        public double NextUnit()
        {
            CallCount++;
            if (_values.Count == 0)
            {
                throw new InvalidOperationException(
                    "The deterministic random sequence was exhausted.");
            }

            return _values.Dequeue();
        }
    }
}
