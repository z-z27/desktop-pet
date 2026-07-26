using DesktopPet.Domain.Behaviors;
using DesktopPet.Domain.Pets;
using Xunit;

namespace DesktopPet.Tests;

public sealed class ActionPolicyTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 7, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PrioritiesMatchTheFrozenHighestToLowestOrder()
    {
        var priorities = Enum.GetValues<BehaviorSource>()
            .Select(ActionPolicy.GetPriority)
            .Select(value => (int)value)
            .ToArray();

        Assert.Equal(
            [
                100,
                200,
                300,
                400,
                500,
                600,
                700,
                800,
            ],
            priorities);
    }

    [Fact]
    public void DraggingInterruptsConversationButNotShutdown()
    {
        var state = new PetRuntimeState(Start);
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Talk,
                    BehaviorSource.ConversationFeedback))
                .Started);

        var dragging = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Dragged,
                BehaviorSource.Dragging));

        Assert.True(dragging.Started);

        state.CompleteCurrentBehavior();
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Shutdown,
                    BehaviorSource.Shutdown))
                .Started);

        var rejected = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Dragged,
                BehaviorSource.Dragging));

        Assert.False(rejected.Started);
        Assert.Equal(
            BehaviorRejectionReason.ShutdownInProgress,
            rejected.RejectionReason);
    }

    [Fact]
    public void LandingCannotBeInterruptedByOrdinaryRandomBehavior()
    {
        var state = new PetRuntimeState(Start);
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Land,
                    BehaviorSource.DirectInteraction))
                .Started);

        var randomReaction = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Happy,
                BehaviorSource.RandomIdle));
        var directReaction = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Happy,
                BehaviorSource.DirectInteraction));

        Assert.False(randomReaction.Started);
        Assert.Equal(
            BehaviorRejectionReason.LandingProtected,
            randomReaction.RejectionReason);
        Assert.False(directReaction.Started);
        Assert.Equal(
            BehaviorRejectionReason.BusyAtSamePriority,
            directReaction.RejectionReason);
    }

    [Theory]
    [InlineData(PetBehavior.WalkLeft)]
    [InlineData(PetBehavior.WalkRight)]
    public void RandomIdleCannotStartLocomotion(PetBehavior behavior)
    {
        var state = new PetRuntimeState(Start);

        var random = state.TryStartBehavior(
            new BehaviorIntent(behavior, BehaviorSource.RandomIdle));
        var direct = state.TryStartBehavior(
            new BehaviorIntent(behavior, BehaviorSource.DirectInteraction));

        Assert.False(random.Started);
        Assert.Equal(
            BehaviorRejectionReason.RandomIdleCannotMove,
            random.RejectionReason);
        Assert.True(direct.Started);
    }

    [Fact]
    public void ChattingBlocksSleepButAllowsTalk()
    {
        var state = new PetRuntimeState(Start);
        state.SetInteractionState(PetInteractionState.Chatting);

        var sleep = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Sleep,
                BehaviorSource.RandomIdle));
        var talk = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Talk,
                BehaviorSource.ConversationFeedback));

        Assert.False(sleep.Started);
        Assert.Equal(
            BehaviorRejectionReason.ChattingBlocksSleep,
            sleep.RejectionReason);
        Assert.True(talk.Started);
    }

    [Fact]
    public void WakeUpCanReplaceSleepAtTheSameProactivePriority()
    {
        var state = new PetRuntimeState(Start);
        Assert.True(
            state.TryStartBehavior(
                new BehaviorIntent(
                    PetBehavior.Sleep,
                    BehaviorSource.Proactive))
                .Started);

        var wake = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.WakeUp,
                BehaviorSource.Proactive));

        Assert.True(wake.Started);
        Assert.Equal(PetBehavior.WakeUp, state.CurrentBehavior);
    }

    [Fact]
    public void HiddenStatePausesOrdinaryBehaviorButPermitsShutdown()
    {
        var state = new PetRuntimeState(Start);
        state.SetVisible(false);

        var random = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.LookAtCursor,
                BehaviorSource.RandomIdle));
        var shutdown = state.TryStartBehavior(
            new BehaviorIntent(
                PetBehavior.Shutdown,
                BehaviorSource.Shutdown));

        Assert.False(random.Started);
        Assert.Equal(BehaviorRejectionReason.Hidden, random.RejectionReason);
        Assert.True(shutdown.Started);
    }

    [Theory]
    [InlineData(PetBehavior.Shutdown, BehaviorSource.RandomIdle)]
    [InlineData(PetBehavior.Idle, BehaviorSource.Shutdown)]
    [InlineData(PetBehavior.ErrorRecovery, BehaviorSource.DirectInteraction)]
    [InlineData(PetBehavior.Dragged, BehaviorSource.DirectInteraction)]
    public void LifecycleBehaviorsRequireTheirMatchingSource(
        PetBehavior behavior,
        BehaviorSource source)
    {
        var state = new PetRuntimeState(Start);

        var transition = state.TryStartBehavior(
            new BehaviorIntent(behavior, source));

        Assert.False(transition.Started);
        Assert.Equal(
            BehaviorRejectionReason.InvalidSourceForBehavior,
            transition.RejectionReason);
    }

    [Fact]
    public void DomainAssemblyHasNoForbiddenFrameworkDependencies()
    {
        var references = typeof(PetRuntimeState)
            .Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => name is not null)
            .ToArray();

        Assert.DoesNotContain("GodotSharp", references);
        Assert.DoesNotContain("Microsoft.Data.Sqlite", references);
        Assert.DoesNotContain("Serilog", references);
        Assert.DoesNotContain(
            references,
            name => name!.StartsWith(
                "System.Net.Http",
                StringComparison.Ordinal));
    }
}
