namespace DesktopPet.Application.Chat;

public sealed class ChatService
{
    public const int MaximumInputLength = 2_000;
    public const int MaximumHistoryMessages = 40;
    public const int ProviderHistoryMessages = 20;

    private readonly object _messageGate = new();
    private readonly List<ChatMessage> _messages = [];
    private readonly IModelProvider _provider;
    private readonly PetResponseParser _parser;

    private int _generationActive;

    public ChatService(
        IModelProvider provider,
        PetResponseParser parser)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    public string ProviderId => _provider.ProviderId;

    public bool IsGenerating => Volatile.Read(ref _generationActive) != 0;

    public IReadOnlyList<ChatMessage> Messages
    {
        get
        {
            lock (_messageGate)
            {
                return _messages.ToArray();
            }
        }
    }

    public async Task<ChatProviderSnapshot> GetProviderSnapshotAsync(
        CancellationToken cancellationToken)
    {
        var health = await _provider.CheckHealthAsync(cancellationToken);
        var models = await _provider.ListModelsAsync(cancellationToken);
        return new ChatProviderSnapshot(
            _provider.ProviderId,
            health.IsAvailable,
            health.StatusCode,
            models.FirstOrDefault()?.Id ?? "none");
    }

    public async Task<ChatTurnResult> SendAsync(
        string input,
        CancellationToken cancellationToken)
    {
        var normalizedInput = ValidateAndNormalizeInput(input);
        if (Interlocked.CompareExchange(ref _generationActive, 1, 0) != 0)
        {
            throw new ChatBusyException();
        }

        var userMessage = new ChatMessage(
            ChatMessageRole.User,
            normalizedInput);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ChatMessage[] providerHistory;
            lock (_messageGate)
            {
                providerHistory = _messages
                    .TakeLast(ProviderHistoryMessages)
                    .ToArray();
                AddBounded(userMessage);
            }

            var providerResponse = await _provider.GenerateAsync(
                new ModelRequest(normalizedInput, providerHistory),
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var parsed = _parser.Parse(providerResponse.Content);
            var assistantMessage = new ChatMessage(
                ChatMessageRole.Assistant,
                parsed.Response.Reply);
            lock (_messageGate)
            {
                AddBounded(assistantMessage);
            }

            return new ChatTurnResult(
                userMessage,
                assistantMessage,
                parsed.Response,
                parsed.UsedFallback);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is not ChatBusyException and
            not ChatInputException)
        {
            throw new ChatGenerationException(exception);
        }
        finally
        {
            Volatile.Write(ref _generationActive, 0);
        }
    }

    public bool TryClear()
    {
        if (IsGenerating)
        {
            return false;
        }

        lock (_messageGate)
        {
            _messages.Clear();
        }

        return true;
    }

    private void AddBounded(ChatMessage message)
    {
        _messages.Add(message);
        if (_messages.Count > MaximumHistoryMessages)
        {
            _messages.RemoveRange(
                0,
                _messages.Count - MaximumHistoryMessages);
        }
    }

    private static string ValidateAndNormalizeInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ChatInputException("Chat input cannot be empty.");
        }

        var normalized = input.Trim();
        if (normalized.Length > MaximumInputLength)
        {
            throw new ChatInputException(
                $"Chat input cannot exceed {MaximumInputLength} characters.");
        }

        return normalized;
    }
}
