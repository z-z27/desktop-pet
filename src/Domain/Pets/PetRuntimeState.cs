using DesktopPet.Domain.Behaviors;

namespace DesktopPet.Domain.Pets;

public enum Mood
{
    Neutral,
    Happy,
    Sad,
    Curious,
    Tired,
    Concerned,
}

public enum PetInteractionState
{
    Free,
    Hovered,
    Dragging,
    Chatting,
    MenuOpen,
}

public enum PetAiState
{
    Idle,
    Thinking,
    Responding,
    Offline,
    Error,
}

public enum PetInteractionKind
{
    Click,
    Drag,
    Conversation,
}

public sealed class PetRuntimeState
{
    public const int MinimumEnergy = 0;
    public const int MaximumEnergy = 100;
    public const int DefaultEnergy = 70;
    public const int TiredEnergyThreshold = 20;
    public const int RecoveredEnergyThreshold = 40;

    public const int MinimumAffinity = 0;
    public const int MaximumAffinity = 100;
    public const int DefaultAffinity = 0;

    public PetRuntimeState(
        DateTimeOffset createdAt,
        int energy = DefaultEnergy,
        int affinity = DefaultAffinity)
    {
        if (energy is < MinimumEnergy or > MaximumEnergy)
        {
            throw new ArgumentOutOfRangeException(nameof(energy));
        }

        if (affinity is < MinimumAffinity or > MaximumAffinity)
        {
            throw new ArgumentOutOfRangeException(nameof(affinity));
        }

        Energy = energy;
        Affinity = affinity;
        LastInteractionAt = createdAt;
        Mood = energy <= TiredEnergyThreshold ? Mood.Tired : Mood.Neutral;
    }

    public Mood Mood { get; private set; }

    public int Energy { get; private set; }

    public int Affinity { get; private set; }

    public DateTimeOffset LastInteractionAt { get; private set; }

    public PetBehavior CurrentBehavior { get; private set; } = PetBehavior.Idle;

    public BehaviorSource CurrentBehaviorSource { get; private set; } =
        BehaviorSource.RandomIdle;

    public PetInteractionState InteractionState { get; private set; } =
        PetInteractionState.Free;

    public PetAiState AiState { get; private set; } = PetAiState.Idle;

    public bool IsVisible { get; private set; } = true;

    public void ChangeMood(Mood mood)
    {
        if (!Enum.IsDefined(mood))
        {
            throw new ArgumentOutOfRangeException(nameof(mood));
        }

        Mood = mood;
    }

    public void SpendEnergy(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Energy = Clamp(Energy, -amount, MinimumEnergy, MaximumEnergy);
        if (Energy <= TiredEnergyThreshold)
        {
            Mood = Mood.Tired;
        }
    }

    public void RecoverEnergy(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Energy = Clamp(Energy, amount, MinimumEnergy, MaximumEnergy);
        if (
            Mood == Mood.Tired &&
            Energy >= RecoveredEnergyThreshold
        )
        {
            Mood = Mood.Neutral;
        }
    }

    public void AdjustAffinity(int delta)
    {
        Affinity = Clamp(
            Affinity,
            delta,
            MinimumAffinity,
            MaximumAffinity);
    }

    public void RecordInteraction(
        PetInteractionKind interaction,
        DateTimeOffset occurredAt)
    {
        if (!Enum.IsDefined(interaction))
        {
            throw new ArgumentOutOfRangeException(nameof(interaction));
        }

        if (occurredAt < LastInteractionAt)
        {
            throw new ArgumentOutOfRangeException(
                nameof(occurredAt),
                "Interaction time cannot move backwards.");
        }

        switch (interaction)
        {
            case PetInteractionKind.Click:
                AdjustAffinity(1);
                if (Energy > TiredEnergyThreshold)
                {
                    Mood = Mood.Happy;
                }

                break;
            case PetInteractionKind.Drag:
                AdjustAffinity(1);
                SpendEnergy(1);
                if (Energy > TiredEnergyThreshold)
                {
                    Mood = Mood.Curious;
                }

                break;
            case PetInteractionKind.Conversation:
                AdjustAffinity(2);
                SpendEnergy(2);
                if (Energy > TiredEnergyThreshold)
                {
                    Mood = Mood.Happy;
                }

                break;
            default:
                throw new InvalidOperationException("Unknown interaction kind.");
        }

        LastInteractionAt = occurredAt;
    }

    public void SetInteractionState(PetInteractionState state)
    {
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        InteractionState = state;
    }

    public void SetAiState(PetAiState state)
    {
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        AiState = state;
    }

    public void SetVisible(bool visible)
    {
        IsVisible = visible;
    }

    public BehaviorTransition TryStartBehavior(BehaviorIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);

        var previous = CurrentBehavior;
        var decision = ActionPolicy.Evaluate(this, intent);
        if (!decision.Allowed)
        {
            return new BehaviorTransition(
                false,
                previous,
                previous,
                decision.RejectionReason);
        }

        CurrentBehavior = intent.Behavior;
        CurrentBehaviorSource = intent.Source;
        return new BehaviorTransition(
            true,
            previous,
            CurrentBehavior,
            BehaviorRejectionReason.None);
    }

    public void CompleteCurrentBehavior()
    {
        if (CurrentBehavior == PetBehavior.Shutdown)
        {
            throw new InvalidOperationException(
                "Shutdown is terminal and cannot complete back to idle.");
        }

        CurrentBehavior = PetBehavior.Idle;
        CurrentBehaviorSource = BehaviorSource.RandomIdle;
    }

    private static int Clamp(
        int current,
        int delta,
        int minimum,
        int maximum)
    {
        return checked((int)Math.Clamp(
            (long)current + delta,
            minimum,
            maximum));
    }
}
