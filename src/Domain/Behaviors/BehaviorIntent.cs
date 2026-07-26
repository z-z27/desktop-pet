namespace DesktopPet.Domain.Behaviors;

public enum PetBehavior
{
    Idle,
    Blink,
    LookAtCursor,
    WalkLeft,
    WalkRight,
    Sleep,
    WakeUp,
    Talk,
    Happy,
    Sad,
    Dragged,
    Fall,
    Land,
    Celebrate,
    Comfort,
    Thinking,
    ErrorRecovery,
    Shutdown,
}

public enum BehaviorSource
{
    RandomIdle,
    Proactive,
    AiReaction,
    ConversationFeedback,
    DirectInteraction,
    Dragging,
    ErrorRecovery,
    Shutdown,
}

public enum BehaviorPriority
{
    RandomIdle = 100,
    Proactive = 200,
    AiReaction = 300,
    ConversationFeedback = 400,
    DirectInteraction = 500,
    Dragging = 600,
    ErrorRecovery = 700,
    Shutdown = 800,
}

public sealed record BehaviorIntent
{
    public BehaviorIntent(PetBehavior behavior, BehaviorSource source)
    {
        if (!Enum.IsDefined(behavior))
        {
            throw new ArgumentOutOfRangeException(nameof(behavior));
        }

        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }

        Behavior = behavior;
        Source = source;
    }

    public PetBehavior Behavior { get; }

    public BehaviorSource Source { get; }

    public BehaviorPriority Priority => ActionPolicy.GetPriority(Source);
}

public enum BehaviorRejectionReason
{
    None,
    InvalidSourceForBehavior,
    RandomIdleCannotMove,
    Hidden,
    ChattingBlocksSleep,
    LandingProtected,
    ShutdownInProgress,
    AlreadyActive,
    LowerPriority,
    BusyAtSamePriority,
}

public readonly record struct BehaviorDecision(
    bool Allowed,
    BehaviorRejectionReason RejectionReason)
{
    public static BehaviorDecision Permit()
    {
        return new BehaviorDecision(true, BehaviorRejectionReason.None);
    }

    public static BehaviorDecision Reject(BehaviorRejectionReason reason)
    {
        if (reason == BehaviorRejectionReason.None)
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        return new BehaviorDecision(false, reason);
    }
}

public readonly record struct BehaviorTransition(
    bool Started,
    PetBehavior PreviousBehavior,
    PetBehavior CurrentBehavior,
    BehaviorRejectionReason RejectionReason);
