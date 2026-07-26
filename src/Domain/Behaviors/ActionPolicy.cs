using DesktopPet.Domain.Pets;

namespace DesktopPet.Domain.Behaviors;

public static class ActionPolicy
{
    public static BehaviorPriority GetPriority(BehaviorSource source)
    {
        return source switch
        {
            BehaviorSource.RandomIdle => BehaviorPriority.RandomIdle,
            BehaviorSource.Proactive => BehaviorPriority.Proactive,
            BehaviorSource.AiReaction => BehaviorPriority.AiReaction,
            BehaviorSource.ConversationFeedback =>
                BehaviorPriority.ConversationFeedback,
            BehaviorSource.DirectInteraction => BehaviorPriority.DirectInteraction,
            BehaviorSource.Dragging => BehaviorPriority.Dragging,
            BehaviorSource.ErrorRecovery => BehaviorPriority.ErrorRecovery,
            BehaviorSource.Shutdown => BehaviorPriority.Shutdown,
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };
    }

    public static BehaviorDecision Evaluate(
        PetRuntimeState state,
        BehaviorIntent intent)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(intent);

        if (
            intent.Source == BehaviorSource.RandomIdle &&
            intent.Behavior is PetBehavior.WalkLeft or PetBehavior.WalkRight
        )
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.RandomIdleCannotMove);
        }

        if (!HasValidLifecycleSource(intent))
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.InvalidSourceForBehavior);
        }

        if (
            state.CurrentBehavior == PetBehavior.Shutdown &&
            intent.Behavior != PetBehavior.Shutdown
        )
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.ShutdownInProgress);
        }

        if (
            !state.IsVisible &&
            intent.Source is
                BehaviorSource.RandomIdle or
                BehaviorSource.Proactive or
                BehaviorSource.AiReaction or
                BehaviorSource.ConversationFeedback
        )
        {
            return BehaviorDecision.Reject(BehaviorRejectionReason.Hidden);
        }

        if (
            state.InteractionState == PetInteractionState.Chatting &&
            intent.Behavior == PetBehavior.Sleep
        )
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.ChattingBlocksSleep);
        }

        if (
            state.CurrentBehavior == PetBehavior.Land &&
            intent.Source is BehaviorSource.RandomIdle or BehaviorSource.Proactive
        )
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.LandingProtected);
        }

        if (state.CurrentBehavior == intent.Behavior)
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.AlreadyActive);
        }

        if (
            state.CurrentBehavior == PetBehavior.Sleep &&
            intent.Behavior == PetBehavior.WakeUp &&
            intent.Priority >= GetPriority(state.CurrentBehaviorSource)
        )
        {
            return BehaviorDecision.Permit();
        }

        if (state.CurrentBehavior == PetBehavior.Idle)
        {
            return BehaviorDecision.Permit();
        }

        var currentPriority = GetPriority(state.CurrentBehaviorSource);
        if (intent.Priority < currentPriority)
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.LowerPriority);
        }

        if (intent.Priority == currentPriority)
        {
            return BehaviorDecision.Reject(
                BehaviorRejectionReason.BusyAtSamePriority);
        }

        return BehaviorDecision.Permit();
    }

    private static bool HasValidLifecycleSource(BehaviorIntent intent)
    {
        if (
            intent.Behavior == PetBehavior.Shutdown ||
            intent.Source == BehaviorSource.Shutdown
        )
        {
            return
                intent.Behavior == PetBehavior.Shutdown &&
                intent.Source == BehaviorSource.Shutdown;
        }

        if (
            intent.Behavior == PetBehavior.ErrorRecovery ||
            intent.Source == BehaviorSource.ErrorRecovery
        )
        {
            return
                intent.Behavior == PetBehavior.ErrorRecovery &&
                intent.Source == BehaviorSource.ErrorRecovery;
        }

        if (
            intent.Behavior == PetBehavior.Dragged ||
            intent.Source == BehaviorSource.Dragging
        )
        {
            return
                intent.Behavior == PetBehavior.Dragged &&
                intent.Source == BehaviorSource.Dragging;
        }

        return true;
    }
}
