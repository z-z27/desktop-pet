using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class PetRuntimeStateTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DefaultStateStartsVisibleNeutralAndIdle()
    {
        var state = new PetRuntimeState(Start);

        Assert.Equal(Mood.Neutral, state.Mood);
        Assert.Equal(PetRuntimeState.DefaultEnergy, state.Energy);
        Assert.Equal(PetRuntimeState.DefaultAffinity, state.Affinity);
        Assert.Equal(PetBehavior.Idle, state.CurrentBehavior);
        Assert.Equal(PetInteractionState.Free, state.InteractionState);
        Assert.Equal(PetAiState.Idle, state.AiState);
        Assert.True(state.IsVisible);
    }

    [Fact]
    public void EnergyIsBoundedAndTiredMoodRecoversAtHysteresisThreshold()
    {
        var state = new PetRuntimeState(Start);

        state.SpendEnergy(500);
        Assert.Equal(PetRuntimeState.MinimumEnergy, state.Energy);
        Assert.Equal(Mood.Tired, state.Mood);

        state.RecoverEnergy(PetRuntimeState.RecoveredEnergyThreshold - 1);
        Assert.Equal(Mood.Tired, state.Mood);

        state.RecoverEnergy(1);
        Assert.Equal(PetRuntimeState.RecoveredEnergyThreshold, state.Energy);
        Assert.Equal(Mood.Neutral, state.Mood);

        state.RecoverEnergy(500);
        Assert.Equal(PetRuntimeState.MaximumEnergy, state.Energy);
    }

    [Fact]
    public void AffinityIsClampedAtBothBounds()
    {
        var state = new PetRuntimeState(Start, affinity: 50);

        state.AdjustAffinity(500);
        Assert.Equal(PetRuntimeState.MaximumAffinity, state.Affinity);

        state.AdjustAffinity(-500);
        Assert.Equal(PetRuntimeState.MinimumAffinity, state.Affinity);
    }

    [Theory]
    [InlineData(PetInteractionKind.Click, 1, 70, Mood.Happy)]
    [InlineData(PetInteractionKind.Drag, 1, 69, Mood.Curious)]
    [InlineData(PetInteractionKind.Conversation, 2, 68, Mood.Happy)]
    public void InteractionRulesUpdateStateDeterministically(
        PetInteractionKind interaction,
        int expectedAffinity,
        int expectedEnergy,
        Mood expectedMood)
    {
        var state = new PetRuntimeState(Start);
        var occurredAt = Start.AddMinutes(1);

        state.RecordInteraction(interaction, occurredAt);

        Assert.Equal(expectedAffinity, state.Affinity);
        Assert.Equal(expectedEnergy, state.Energy);
        Assert.Equal(expectedMood, state.Mood);
        Assert.Equal(occurredAt, state.LastInteractionAt);
    }

    [Fact]
    public void InteractionTimeCannotMoveBackwards()
    {
        var state = new PetRuntimeState(Start);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => state.RecordInteraction(
                PetInteractionKind.Click,
                Start.AddSeconds(-1)));
    }

    [Fact]
    public void AcceptedBehaviorTransitionMutatesStateAndCompletionReturnsToIdle()
    {
        var state = new PetRuntimeState(Start);

        var transition = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.WalkLeft,
                BehaviorSource.DirectInteraction));

        Assert.True(transition.Started);
        Assert.Equal(PetBehavior.Idle, transition.PreviousBehavior);
        Assert.Equal(PetBehavior.WalkLeft, state.CurrentBehavior);
        Assert.Equal(
            BehaviorSource.DirectInteraction,
            state.CurrentBehaviorSource);

        state.CompleteCurrentBehavior();

        Assert.Equal(PetBehavior.Idle, state.CurrentBehavior);
        Assert.Equal(BehaviorSource.RandomIdle, state.CurrentBehaviorSource);
    }

    [Fact]
    public void RejectedBehaviorTransitionLeavesStateUnchanged()
    {
        var state = new PetRuntimeState(Start);
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Dragged,
                    BehaviorSource.Dragging))
                .Started);

        var rejected = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.WalkRight,
                BehaviorSource.DirectInteraction));

        Assert.False(rejected.Started);
        Assert.Equal(BehaviorRejectionReason.LowerPriority, rejected.RejectionReason);
        Assert.Equal(PetBehavior.Dragged, state.CurrentBehavior);
        Assert.Equal(BehaviorSource.Dragging, state.CurrentBehaviorSource);
    }
}
