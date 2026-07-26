using DesktopPet.Application.Behaviors;
using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class BehaviorServiceTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);

    private static readonly LocalBehaviorSchedulerSettings SchedulerSettings = new(
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(2),
        20,
        60);

    private static readonly BehaviorServiceSettings EnergySettings = new(
        TimeSpan.FromSeconds(10),
        2,
        TimeSpan.FromSeconds(5),
        5);

    [Fact]
    public void TimedBehaviorStartsAndCompletesDeterministically()
    {
        var service = CreateService(new SequenceRandom(0.6d));
        var started = new List<PetBehavior>();
        var completed = new List<PetBehavior>();
        service.BehaviorStarted += intent => started.Add(intent.Behavior);
        service.BehaviorCompleted += completed.Add;

        service.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(PetBehavior.LookAtCursor, service.State.CurrentBehavior);

        service.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Equal(PetBehavior.LookAtCursor, service.State.CurrentBehavior);

        service.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(PetBehavior.Idle, service.State.CurrentBehavior);
        Assert.Equal([PetBehavior.LookAtCursor], started);
        Assert.Equal([PetBehavior.LookAtCursor], completed);
    }

    [Fact]
    public void DraggingInterruptsChatAndEndsInFreeState()
    {
        var service = CreateService(new SequenceRandom());
        Assert.True(service.TryBeginChatting());
        Assert.Equal(PetInteractionState.Chatting, service.State.InteractionState);
        Assert.Equal(PetBehavior.Thinking, service.State.CurrentBehavior);
        Assert.Equal(PetAiState.Thinking, service.State.AiState);

        Assert.True(service.TryBeginDragging());
        Assert.Equal(PetInteractionState.Dragging, service.State.InteractionState);
        Assert.Equal(PetBehavior.Dragged, service.State.CurrentBehavior);
        Assert.Equal(PetAiState.Idle, service.State.AiState);

        Assert.True(service.EndDragging(Start.AddMinutes(1)));

        Assert.Equal(PetInteractionState.Free, service.State.InteractionState);
        Assert.Equal(PetBehavior.Idle, service.State.CurrentBehavior);
        Assert.Equal(1, service.State.Affinity);
        Assert.Equal(69, service.State.Energy);
    }

    [Fact]
    public void ChatCannotBeginWhileDragging()
    {
        var service = CreateService(new SequenceRandom());
        Assert.True(service.TryBeginDragging());

        Assert.False(service.TryBeginChatting());
        Assert.Equal(PetInteractionState.Dragging, service.State.InteractionState);
        Assert.Equal(PetBehavior.Dragged, service.State.CurrentBehavior);
    }

    [Fact]
    public void ChattingPreventsLowEnergyAutoSleep()
    {
        var service = CreateService(
            new SequenceRandom(),
            new PetRuntimeState(Start, energy: 20));
        Assert.True(service.TryBeginChatting());

        service.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(PetBehavior.Thinking, service.State.CurrentBehavior);
        Assert.Equal(PetInteractionState.Chatting, service.State.InteractionState);
    }

    [Fact]
    public void CompletedChatCanApplyValidatedConversationFeedback()
    {
        var service = CreateService(new SequenceRandom());
        Assert.True(service.TryBeginChatting());
        Assert.True(service.EndChatting(Start.AddSeconds(1), true));

        var applied = service.TryApplyConversationFeedback(
            Mood.Concerned,
            PetBehavior.Comfort);

        Assert.True(applied);
        Assert.Equal(Mood.Concerned, service.State.Mood);
        Assert.Equal(PetBehavior.Comfort, service.State.CurrentBehavior);
        Assert.Equal(
            BehaviorSource.ConversationFeedback,
            service.State.CurrentBehaviorSource);
        Assert.Equal(PetAiState.Idle, service.State.AiState);
        Assert.Equal(2, service.State.Affinity);
        Assert.Equal(68, service.State.Energy);
    }

    [Fact]
    public void NewChatInterruptsPreviousConversationFeedback()
    {
        var service = CreateService(new SequenceRandom());
        Assert.True(service.TryBeginChatting());
        Assert.True(service.EndChatting(Start.AddSeconds(1), true));
        Assert.True(
            service.TryApplyConversationFeedback(
                Mood.Concerned,
                PetBehavior.Comfort));
        Assert.Equal(PetBehavior.Comfort, service.State.CurrentBehavior);

        var beganNextChat = service.TryBeginChatting();

        Assert.True(beganNextChat);
        Assert.Equal(PetInteractionState.Chatting, service.State.InteractionState);
        Assert.Equal(PetAiState.Thinking, service.State.AiState);
        Assert.Equal(PetBehavior.Thinking, service.State.CurrentBehavior);
        Assert.Equal(
            BehaviorSource.ConversationFeedback,
            service.State.CurrentBehaviorSource);
    }

    [Theory]
    [InlineData(PetBehavior.WalkLeft)]
    [InlineData(PetBehavior.WalkRight)]
    [InlineData(PetBehavior.Dragged)]
    [InlineData(PetBehavior.Fall)]
    [InlineData(PetBehavior.Land)]
    [InlineData(PetBehavior.Shutdown)]
    public void ConversationFeedbackRejectsWindowAndLifecycleBehavior(
        PetBehavior behavior)
    {
        var service = CreateService(new SequenceRandom());

        var applied = service.TryApplyConversationFeedback(
            Mood.Happy,
            behavior);

        Assert.False(applied);
        Assert.Equal(PetBehavior.Idle, service.State.CurrentBehavior);
        Assert.Equal(Mood.Neutral, service.State.Mood);
    }

    [Fact]
    public void ActiveEnergyDrainsAndSleepingEnergyRecoversInIntervals()
    {
        var state = new PetRuntimeState(Start, energy: 30);
        var service = CreateService(new SequenceRandom(0.6d), state);

        service.Advance(TimeSpan.FromSeconds(25));
        Assert.Equal(26, state.Energy);

        var sleep = service.TryStart(
            ScheduledBehavior.Persistent(
                PetBehavior.Sleep,
                BehaviorSource.Proactive));
        Assert.True(sleep.Started);

        service.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(36, state.Energy);
    }

    [Fact]
    public void HiddenStatePausesEnergyAndCompletesRandomIdleBehavior()
    {
        var service = CreateService(new SequenceRandom(0.1d));
        service.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(PetBehavior.LookAtCursor, service.State.CurrentBehavior);

        service.SetVisible(false);
        var energy = service.State.Energy;
        service.Advance(TimeSpan.FromHours(1));

        Assert.Equal(PetBehavior.Idle, service.State.CurrentBehavior);
        Assert.Equal(energy, service.State.Energy);
    }

    [Fact]
    public void StaleExternalCompletionCannotCancelANewerBehavior()
    {
        var service = CreateService(new SequenceRandom());
        Assert.True(
            service.TryStart(
                ScheduledBehavior.External(
                    PetBehavior.WalkLeft,
                    BehaviorSource.DirectInteraction))
                .Started);
        Assert.True(service.TryBeginDragging());

        Assert.False(service.CompleteExternalBehavior(PetBehavior.WalkLeft));
        Assert.Equal(PetBehavior.Dragged, service.State.CurrentBehavior);
    }

    [Fact]
    public void ClickUpdatesStateWithoutStartingAnUnrequestedVisualBehavior()
    {
        var service = CreateService(new SequenceRandom());

        service.RecordClick(Start.AddSeconds(1));

        Assert.Equal(1, service.State.Affinity);
        Assert.Equal(Mood.Happy, service.State.Mood);
        Assert.Equal(PetBehavior.Idle, service.State.CurrentBehavior);
    }

    [Fact]
    public void RuntimeNormalizesAClockAdjustmentWithoutBreakingInteraction()
    {
        var service = CreateService(new SequenceRandom());

        service.RecordClick(Start.AddSeconds(-1));

        Assert.Equal(Start, service.State.LastInteractionAt);
        Assert.Equal(1, service.State.Affinity);
    }

    [Fact]
    public void EnergyIntervalsAtBoundsRemainSafe()
    {
        var empty = new PetRuntimeState(
            Start,
            energy: PetRuntimeState.MinimumEnergy);
        var activeService = CreateService(new SequenceRandom(), empty);
        activeService.SetVisible(false);
        activeService.Advance(TimeSpan.FromHours(1));
        activeService.SetVisible(true);
        activeService.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(PetRuntimeState.MinimumEnergy, empty.Energy);

        var full = new PetRuntimeState(
            Start,
            energy: PetRuntimeState.MaximumEnergy);
        var sleepingService = CreateService(new SequenceRandom(), full);
        Assert.True(
            sleepingService.TryStart(
                ScheduledBehavior.Persistent(
                    PetBehavior.Sleep,
                    BehaviorSource.Proactive))
                .Started);
        sleepingService.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(PetRuntimeState.MaximumEnergy, full.Energy);
    }

    private static BehaviorService CreateService(
        IBehaviorRandom random,
        PetRuntimeState? state = null)
    {
        return new BehaviorService(
            state ?? new PetRuntimeState(Start),
            new LocalBehaviorScheduler(SchedulerSettings, random),
            EnergySettings);
    }

    private sealed class SequenceRandom(params double[] values)
        : IBehaviorRandom
    {
        private readonly Queue<double> _values = new(values);

        public double NextUnit()
        {
            if (_values.Count == 0)
            {
                throw new InvalidOperationException(
                    "The deterministic random sequence was exhausted.");
            }

            return _values.Dequeue();
        }
    }
}
