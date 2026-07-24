namespace DesktopPet.Presentation.Diagnostics;

internal sealed class M2RuntimeDiagnosticController
{
    private const string LifecyclePrefix = "--m2-lifecycle-cycles=";
    private const string PerformanceVisiblePrefix =
        "--m2-performance-visible-seconds=";
    private const string PerformanceHiddenPrefix =
        "--m2-performance-hidden-seconds=";
    private const string MouthCyclesPrefix = "--m2-mouth-cycles=";

    private readonly Action _unloadVisual;
    private readonly Func<bool> _reloadVisual;
    private readonly Func<bool> _hideWindow;
    private readonly Func<bool> _showWindow;
    private readonly Func<bool> _isWindowVisible;
    private readonly Func<bool> _isLive2D;
    private readonly Action<float> _setMouthOpen;
    private readonly Action _releaseMouth;
    private readonly Action<string> _print;
    private readonly Action<string> _printError;
    private readonly Action<int> _quit;
    private readonly Scenario _scenario;
    private readonly int _cycleTarget;
    private readonly int _visibleSeconds;
    private readonly int _hiddenSeconds;
    private readonly int _mouthCycles;

    private Phase _phase = Phase.InitialDelay;
    private double _remainingSeconds = 1d;
    private int _reloadCyclesCompleted;
    private int _visibilityCyclesCompleted;
    private bool _completed;
    private double _mouthElapsedSeconds;

    private M2RuntimeDiagnosticController(
        Scenario scenario,
        int cycleTarget,
        int visibleSeconds,
        int hiddenSeconds,
        int mouthCycles,
        Action unloadVisual,
        Func<bool> reloadVisual,
        Func<bool> hideWindow,
        Func<bool> showWindow,
        Func<bool> isWindowVisible,
        Func<bool> isLive2D,
        Action<float> setMouthOpen,
        Action releaseMouth,
        Action<string> print,
        Action<string> printError,
        Action<int> quit)
    {
        _scenario = scenario;
        _cycleTarget = cycleTarget;
        _visibleSeconds = visibleSeconds;
        _hiddenSeconds = hiddenSeconds;
        _mouthCycles = mouthCycles;
        _unloadVisual = unloadVisual;
        _reloadVisual = reloadVisual;
        _hideWindow = hideWindow;
        _showWindow = showWindow;
        _isWindowVisible = isWindowVisible;
        _isLive2D = isLive2D;
        _setMouthOpen = setMouthOpen;
        _releaseMouth = releaseMouth;
        _print = print;
        _printError = printError;
        _quit = quit;
    }

    public static M2RuntimeDiagnosticController? TryCreate(
        IReadOnlyList<string> arguments,
        Action unloadVisual,
        Func<bool> reloadVisual,
        Func<bool> hideWindow,
        Func<bool> showWindow,
        Func<bool> isWindowVisible,
        Func<bool> isLive2D,
        Action<float> setMouthOpen,
        Action releaseMouth,
        Action<string> print,
        Action<string> printError,
        Action<int> quit)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(unloadVisual);
        ArgumentNullException.ThrowIfNull(reloadVisual);
        ArgumentNullException.ThrowIfNull(hideWindow);
        ArgumentNullException.ThrowIfNull(showWindow);
        ArgumentNullException.ThrowIfNull(isWindowVisible);
        ArgumentNullException.ThrowIfNull(isLive2D);
        ArgumentNullException.ThrowIfNull(setMouthOpen);
        ArgumentNullException.ThrowIfNull(releaseMouth);
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(printError);
        ArgumentNullException.ThrowIfNull(quit);

        var lifecycleCycles = ReadOptionalInt(
            arguments,
            LifecyclePrefix,
            minimum: 1,
            maximum: 20);
        var visibleSeconds = ReadOptionalInt(
            arguments,
            PerformanceVisiblePrefix,
            minimum: 10,
            maximum: 7200);
        var hiddenSeconds = ReadOptionalInt(
            arguments,
            PerformanceHiddenPrefix,
            minimum: 5,
            maximum: 1800);
        var mouthCycles = ReadOptionalInt(
            arguments,
            MouthCyclesPrefix,
            minimum: 1,
            maximum: 20);

        var scenarioCount =
            (lifecycleCycles is null ? 0 : 1) +
            (mouthCycles is null ? 0 : 1) +
            (visibleSeconds is null && hiddenSeconds is null ? 0 : 1);
        if (scenarioCount > 1)
        {
            throw new ArgumentException(
                "Only one M2 diagnostic scenario may run at a time.",
                nameof(arguments));
        }

        if (lifecycleCycles is not null)
        {
            return new M2RuntimeDiagnosticController(
                Scenario.Lifecycle,
                lifecycleCycles.Value,
                0,
                0,
                0,
                unloadVisual,
                reloadVisual,
                hideWindow,
                showWindow,
                isWindowVisible,
                isLive2D,
                setMouthOpen,
                releaseMouth,
                print,
                printError,
                quit);
        }

        if (mouthCycles is not null)
        {
            return new M2RuntimeDiagnosticController(
                Scenario.Mouth,
                0,
                0,
                0,
                mouthCycles.Value,
                unloadVisual,
                reloadVisual,
                hideWindow,
                showWindow,
                isWindowVisible,
                isLive2D,
                setMouthOpen,
                releaseMouth,
                print,
                printError,
                quit);
        }

        if (visibleSeconds is null && hiddenSeconds is null)
        {
            return null;
        }

        if (visibleSeconds is null || hiddenSeconds is null)
        {
            throw new ArgumentException(
                "Both M2 performance durations are required.",
                nameof(arguments));
        }

        return new M2RuntimeDiagnosticController(
            Scenario.Performance,
            0,
            visibleSeconds.Value,
            hiddenSeconds.Value,
            0,
            unloadVisual,
            reloadVisual,
            hideWindow,
            showWindow,
            isWindowVisible,
            isLive2D,
            setMouthOpen,
            releaseMouth,
            print,
            printError,
            quit);
    }

    public void Process(double delta)
    {
        if (_completed)
        {
            return;
        }

        if (!double.IsFinite(delta) || delta < 0d)
        {
            Fail("The diagnostic received an invalid frame delta.");
            return;
        }

        _remainingSeconds -= delta;
        if (_scenario == Scenario.Mouth)
        {
            AdvanceMouth(delta);
            return;
        }

        if (_remainingSeconds > 0d)
        {
            return;
        }

        if (_scenario == Scenario.Lifecycle)
        {
            AdvanceLifecycle();
        }
        else
        {
            AdvancePerformance();
        }
    }

    private void AdvanceMouth(double delta)
    {
        switch (_phase)
        {
            case Phase.InitialDelay:
                if (_remainingSeconds > 0d)
                {
                    return;
                }

                if (!_isLive2D() || !_isWindowVisible())
                {
                    Fail("The mouth probe requires a visible Live2D model.");
                    return;
                }

                _print(
                    $"DesktopPet M2 mouth probe started. Cycles: {_mouthCycles}.");
                _phase = Phase.MouthAnimating;
                _remainingSeconds = _mouthCycles * 2d;
                break;

            case Phase.MouthAnimating:
                _mouthElapsedSeconds += delta;
                var normalizedValue =
                    0.5f -
                    0.5f * MathF.Cos(
                        (float)(_mouthElapsedSeconds * Math.PI));
                _setMouthOpen(normalizedValue);
                if (_remainingSeconds > 0d)
                {
                    return;
                }

                _releaseMouth();
                _print("DesktopPet M2 mouth probe released the mouth parameter.");
                _phase = Phase.FinalDelay;
                _remainingSeconds = 1d;
                break;

            case Phase.FinalDelay:
                if (_remainingSeconds > 0d)
                {
                    return;
                }

                Complete(
                    $"DesktopPet M2 mouth probe completed. " +
                    $"Cycles: {_mouthCycles}.");
                break;

            default:
                Fail("The mouth diagnostic entered an invalid phase.");
                break;
        }
    }

    private void AdvanceLifecycle()
    {
        switch (_phase)
        {
            case Phase.InitialDelay:
                if (!_isLive2D())
                {
                    Fail("The initial Live2D model is not loaded.");
                    return;
                }

                _phase = Phase.Unload;
                _remainingSeconds = 0d;
                break;

            case Phase.Unload:
                _unloadVisual();
                _print(
                    $"DesktopPet M2 lifecycle unload completed. " +
                    $"Cycle: {_reloadCyclesCompleted + 1}.");
                _phase = Phase.Reload;
                _remainingSeconds = 0.2d;
                break;

            case Phase.Reload:
                if (!_reloadVisual() || !_isLive2D())
                {
                    Fail(
                        $"Live2D reload cycle {_reloadCyclesCompleted + 1} failed.");
                    return;
                }

                _reloadCyclesCompleted++;
                _print(
                    $"DesktopPet M2 lifecycle reload completed. " +
                    $"Cycle: {_reloadCyclesCompleted}.");
                _phase = Phase.RenderAfterReload;
                _remainingSeconds = 0.5d;
                break;

            case Phase.RenderAfterReload:
                if (_reloadCyclesCompleted < _cycleTarget)
                {
                    _phase = Phase.Unload;
                    _remainingSeconds = 0d;
                    break;
                }

                _phase = Phase.Hide;
                _remainingSeconds = 0d;
                break;

            case Phase.Hide:
                if (!_hideWindow())
                {
                    Fail(
                        $"Window hide cycle {_visibilityCyclesCompleted + 1} failed.");
                    return;
                }

                _phase = Phase.VerifyHidden;
                _remainingSeconds = 0.4d;
                break;

            case Phase.VerifyHidden:
                if (_isWindowVisible())
                {
                    Fail(
                        $"Window hide cycle {_visibilityCyclesCompleted + 1} " +
                        "did not change native visibility.");
                    return;
                }

                _phase = Phase.Show;
                _remainingSeconds = 0d;
                break;

            case Phase.Show:
                if (!_showWindow())
                {
                    Fail(
                        $"Window show cycle {_visibilityCyclesCompleted + 1} failed.");
                    return;
                }

                _phase = Phase.VerifyVisible;
                _remainingSeconds = 0.5d;
                break;

            case Phase.VerifyVisible:
                if (!_isWindowVisible() || !_isLive2D())
                {
                    Fail(
                        $"Window show cycle {_visibilityCyclesCompleted + 1} " +
                        "did not restore the Live2D visual.");
                    return;
                }

                _visibilityCyclesCompleted++;
                _print(
                    $"DesktopPet M2 visibility cycle completed. " +
                    $"Cycle: {_visibilityCyclesCompleted}.");
                if (_visibilityCyclesCompleted < _cycleTarget)
                {
                    _phase = Phase.Hide;
                    _remainingSeconds = 0.2d;
                    break;
                }

                _phase = Phase.FinalDelay;
                _remainingSeconds = 1d;
                break;

            case Phase.FinalDelay:
                Complete(
                    $"DesktopPet M2 lifecycle probe completed. " +
                    $"Reload cycles: {_reloadCyclesCompleted}; " +
                    $"visibility cycles: {_visibilityCyclesCompleted}.");
                break;

            default:
                Fail("The lifecycle diagnostic entered an invalid phase.");
                break;
        }
    }

    private void AdvancePerformance()
    {
        switch (_phase)
        {
            case Phase.InitialDelay:
                if (!_isLive2D() || !_isWindowVisible())
                {
                    Fail("The performance probe requires a visible Live2D model.");
                    return;
                }

                _print(
                    $"DesktopPet M2 performance visible phase started. " +
                    $"Seconds: {_visibleSeconds}.");
                _phase = Phase.VisibleSampling;
                _remainingSeconds = _visibleSeconds;
                break;

            case Phase.VisibleSampling:
                if (!_hideWindow())
                {
                    Fail("The performance probe could not hide the main window.");
                    return;
                }

                _print(
                    $"DesktopPet M2 performance hidden phase started. " +
                    $"Seconds: {_hiddenSeconds}.");
                _phase = Phase.HiddenSampling;
                _remainingSeconds = _hiddenSeconds;
                break;

            case Phase.HiddenSampling:
                if (!_showWindow())
                {
                    Fail("The performance probe could not restore the main window.");
                    return;
                }

                _print("DesktopPet M2 performance window restored.");
                _phase = Phase.FinalDelay;
                _remainingSeconds = 5d;
                break;

            case Phase.FinalDelay:
                if (!_isLive2D() || !_isWindowVisible())
                {
                    Fail(
                        "The performance probe did not restore a visible Live2D model.");
                    return;
                }

                Complete(
                    "DesktopPet M2 performance probe completed.");
                break;

            default:
                Fail("The performance diagnostic entered an invalid phase.");
                break;
        }
    }

    private void Complete(string message)
    {
        _completed = true;
        if (_scenario == Scenario.Mouth)
        {
            _releaseMouth();
        }
        _print(message);
        _quit(0);
    }

    private void Fail(string message)
    {
        _completed = true;
        if (_scenario == Scenario.Mouth)
        {
            _releaseMouth();
        }
        _printError($"DesktopPet M2 diagnostic failed: {message}");
        _quit(1);
    }

    private static int? ReadOptionalInt(
        IReadOnlyList<string> arguments,
        string prefix,
        int minimum,
        int maximum)
    {
        var matchingArguments = arguments
            .Where(argument => argument.StartsWith(prefix, StringComparison.Ordinal))
            .ToArray();
        if (matchingArguments.Length == 0)
        {
            return null;
        }

        if (
            matchingArguments.Length != 1 ||
            !int.TryParse(
                matchingArguments[0].AsSpan(prefix.Length),
                out var value) ||
            value < minimum ||
            value > maximum
        )
        {
            throw new ArgumentOutOfRangeException(
                nameof(arguments),
                $"Diagnostic value for '{prefix}' must be between " +
                $"{minimum} and {maximum}.");
        }

        return value;
    }

    private enum Scenario
    {
        Lifecycle,
        Performance,
        Mouth,
    }

    private enum Phase
    {
        InitialDelay,
        Unload,
        Reload,
        RenderAfterReload,
        Hide,
        VerifyHidden,
        Show,
        VerifyVisible,
        VisibleSampling,
        HiddenSampling,
        MouthAnimating,
        FinalDelay,
    }
}
