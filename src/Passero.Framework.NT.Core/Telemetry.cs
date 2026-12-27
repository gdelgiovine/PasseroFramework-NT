using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Passero.Framework.NT;

/// <summary>Optional standard .NET instrumentation. No exporter, logger or external dependency.
/// Only fixed operation/component/engine/outcome labels, duration and row counts are emitted.</summary>
public static class PasseroTelemetry
{
    public const string ActivitySourceName = "Passero.Framework.NT";
    public const string MeterName = "Passero.Framework.NT";
    // Instrument discovery can itself execute application listener callbacks.
    // Isolate creation too, so a bad discovery callback cannot poison static initialization.
    private static T? TryCreate<T>(Func<T> create) where T : class
    {
        try { return create(); } catch { return null; }
    }
    private static readonly ActivitySource? Source = TryCreate(() => new ActivitySource(ActivitySourceName));
    private static readonly Meter? Meter = TryCreate(() => new Meter(MeterName));
    private static readonly Counter<long>? Operations = Meter is { } meter ? TryCreate(() => meter.CreateCounter<long>("passero.operations", "{operation}")) : null;
    private static readonly Histogram<double>? Duration = Meter is { } durationMeter ? TryCreate(() => durationMeter.CreateHistogram<double>("passero.operation.duration", "ms")) : null;
    private static readonly Histogram<long>? Rows = Meter is { } rowsMeter ? TryCreate(() => rowsMeter.CreateHistogram<long>("passero.operation.rows", "{row}")) : null;

    // Do not create a scope, clock or tag collection when no listener is enabled.
    internal static Scope? Start(string component, string operation, OrmEngine? engine = null, Guid? persistenceId = null)
    {
        try
        {
            if (Source?.HasListeners() != true && Operations?.Enabled != true && Duration?.Enabled != true && Rows?.Enabled != true) return null;
            return new Scope(component, operation, engine, persistenceId);
        }
        catch { return null; }
    }

    internal sealed class Scope
    {
        private readonly string _component, _operation;
        private readonly string? _engine;
        private readonly long _start = Stopwatch.GetTimestamp();
        private readonly Activity? _previous, _activity;
        private int _completed;

        internal Scope(string component, string operation, OrmEngine? engine, Guid? persistenceId)
        {
            _component = component;
            _operation = operation;
            _engine = engine?.ToString();
            _previous = Activity.Current;
            try
            {
                _activity = Source?.StartActivity($"passero.{component}.{operation}", ActivityKind.Internal);
                _activity?.SetTag("passero.component", component);
                _activity?.SetTag("passero.operation", operation);
                if (_engine is not null) _activity?.SetTag("passero.engine", _engine);
                if (persistenceId is { } id) _activity?.SetTag("passero.persistence.id", id.ToString("D"));
            }
            catch
            {
                // A faulty listener/sampler must not change application behavior.
                try { Activity.Current = _previous; } catch { }
            }
        }

        internal void Complete(OperationOutcome outcome, long? rows = null, bool cleanupFailed = false)
        {
            if (Interlocked.Exchange(ref _completed, 1) != 0) return;
            var elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            var outcomeName = outcome.ToString();
            var tags = new TagList
            {
                { "passero.component", _component },
                { "passero.operation", _operation },
                { "passero.outcome", outcomeName }
            };
            if (_engine is not null) tags.Add("passero.engine", _engine);
            // Metric callbacks are synchronous and can throw. Isolate each instrument
            // and the activity independently; never emit exception messages or data.
            try { Operations?.Add(1, tags); } catch { }
            try { Duration?.Record(elapsed, tags); } catch { }
            if (rows is { } count) try { Rows?.Record(count, tags); } catch { }
            if (_activity is null) return;
            try
            {
                _activity.SetTag("passero.outcome", outcomeName);
                if (rows is { } n) _activity.SetTag("passero.rows", n);
                if (cleanupFailed) _activity.SetTag("passero.cleanup_failed", true);
                if (outcome is OperationOutcome.Failed or OperationOutcome.RolledBack or
                    OperationOutcome.RollbackFailed or OperationOutcome.CommitOutcomeUnknown or OperationOutcome.CommittedNeedsReload)
                    _activity.SetStatus(ActivityStatusCode.Error);
            }
            catch { }
            finally
            {
                try { _activity.Stop(); } catch { }
                if (ReferenceEquals(Activity.Current, _activity)) try { Activity.Current = _previous; } catch { }
            }
        }
    }
}
