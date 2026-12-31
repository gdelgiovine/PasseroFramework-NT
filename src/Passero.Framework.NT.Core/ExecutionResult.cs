using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Runtime.ExceptionServices;

namespace Passero.Framework.NT;

/// <summary>Dev-compatible severity; a warning is not a failure.</summary>
public enum ExecutionResultCodes { Success = 0, Warning = 1, Failed = 2 }
public enum ExecutionErrorKind { None, Validation, Concurrency, Authorization, Canceled, Unavailable, Vetoed, CommitOutcomeUnknown, CommittedNeedsReload, RollbackFailed, Other }

/// <summary>Immutable operation metadata. Exceptions are for trusted diagnostic consumers, not client display.</summary>
public class ExecutionResult
{
    internal ExecutionResult(string context, OperationOutcome outcome, Exception? error, Exception? cleanup,
        object? value, bool hasValue, ExecutionErrorKind? kind = null)
    {
        Context = context;
        Outcome = outcome;
        Exception = error;
        CleanupError = cleanup;
        Value = value;
        HasValue = hasValue;
        ErrorKind = kind ?? Classify(outcome, error);
        ResultCode = outcome switch
        {
            OperationOutcome.Succeeded or OperationOutcome.Committed when cleanup is null => ExecutionResultCodes.Success,
            OperationOutcome.Succeeded or OperationOutcome.Committed or OperationOutcome.NoOp => ExecutionResultCodes.Warning,
            _ => ExecutionResultCodes.Failed
        };
        ResultMessage = outcome switch
        {
            OperationOutcome.CommittedNeedsReload => "Committed; reload before retrying.",
            OperationOutcome.CommitOutcomeUnknown => "Commit outcome unknown; reconcile before retrying.",
            OperationOutcome.RollbackFailed => "Rollback failed; reconcile before retrying.",
            OperationOutcome.RolledBack => "Operation rolled back.",
            OperationOutcome.NoOp => "No changes performed.",
            OperationOutcome.Vetoed => "Operation vetoed.",
            OperationOutcome.Canceled => "Operation canceled.",
            OperationOutcome.Committed when cleanup is not null => "Committed; cleanup reported an error.",
            OperationOutcome.Committed => "Committed.",
            OperationOutcome.Succeeded => "Operation succeeded.",
            _ => ErrorKind switch
            {
                ExecutionErrorKind.Validation => "Validation failed.",
                ExecutionErrorKind.Concurrency => "The row has changed or no longer exists.",
                ExecutionErrorKind.Authorization => "The operation is not authorized.",
                ExecutionErrorKind.Unavailable => "The operation is unavailable.",
                _ => "Operation failed."
            }
        };
    }

    public string Context { get; }
    public OperationOutcome Outcome { get; }
    public ExecutionResultCodes ResultCode { get; }
    public ExecutionErrorKind ErrorKind { get; }
    public int ErrorCode => (int)ErrorKind;
    public string ResultMessage { get; }
    public Exception? Exception { get; }
    public Exception? CleanupError { get; }
    public object? Value { get; }
    public bool HasValue { get; }
    public bool Success => ResultCode != ExecutionResultCodes.Failed;
    public bool Failed => !Success;
    public bool Warning => ResultCode == ExecutionResultCodes.Warning;
    public bool IsCanceled => ErrorKind == ExecutionErrorKind.Canceled;
    public bool IsCommitted => Outcome is OperationOutcome.Committed or OperationOutcome.CommittedNeedsReload;
    public bool RequiresReconciliation => Outcome is OperationOutcome.CommitOutcomeUnknown or OperationOutcome.CommittedNeedsReload or OperationOutcome.RollbackFailed;

    public static ExecutionResult FromOutcome(string context, OperationOutcome outcome, Exception? error = null,
        Exception? cleanupError = null, ExecutionErrorKind? errorKind = null) =>
        new(context, outcome, error, cleanupError, null, false, errorKind);

    public static ExecutionResult FromException(string context, Exception error, bool cancellationRequested = false)
    {
        ArgumentNullException.ThrowIfNull(error);
        return FromOutcome(context, OutcomeFor(error, cancellationRequested), error,
            (error as RollbackFailedException)?.CleanupError);
    }

    internal static OperationOutcome OutcomeFor(Exception error, bool cancellationRequested) => error switch
    {
        CommitOutcomeUnknownException => OperationOutcome.CommitOutcomeUnknown,
        CommittedPublicationException => OperationOutcome.CommittedNeedsReload,
        RollbackFailedException => OperationOutcome.RollbackFailed,
        OperationCanceledException when cancellationRequested => OperationOutcome.Canceled,
        _ => OperationOutcome.Failed
    };

    private static ExecutionErrorKind Classify(OperationOutcome outcome, Exception? error) => outcome switch
    {
        OperationOutcome.CommitOutcomeUnknown => ExecutionErrorKind.CommitOutcomeUnknown,
        OperationOutcome.CommittedNeedsReload => ExecutionErrorKind.CommittedNeedsReload,
        OperationOutcome.RollbackFailed => ExecutionErrorKind.RollbackFailed,
        OperationOutcome.Vetoed => ExecutionErrorKind.Vetoed,
        OperationOutcome.Canceled => ExecutionErrorKind.Canceled,
        OperationOutcome.Succeeded or OperationOutcome.Committed or OperationOutcome.NoOp => ExecutionErrorKind.None,
        _ => error switch
        {
            ModelValidationException or CollectionValidationException or ValidationException => ExecutionErrorKind.Validation,
            DBConcurrencyException => ExecutionErrorKind.Concurrency,
            UnauthorizedAccessException => ExecutionErrorKind.Authorization,
            _ => ExecutionErrorKind.Other
        }
    };

    /// <summary>Opt back into exception-based control flow without losing the original stack.</summary>
    public void ThrowIfFailed()
    {
        if (!Failed) return;
        if (Exception is { } error) ExceptionDispatchInfo.Capture(error).Throw();
        throw new InvalidOperationException(ResultMessage);
    }

    internal static async Task<ExecutionResult<T>> CaptureAsync<T>(string context, Func<Task<T>> action,
        CancellationToken ct, OperationOutcome success = OperationOutcome.Succeeded)
    {
        try { return ExecutionResult<T>.WithValue(context, success, await action()); }
        catch (Exception ex) { return ExecutionResult<T>.WithoutValue(FromException(context, ex, ct.IsCancellationRequested)); }
    }
}

/// <summary>Typed payload, present only for a successful result; use HasValue to distinguish default values.</summary>
public sealed class ExecutionResult<T> : ExecutionResult
{
    private ExecutionResult(ExecutionResult metadata, T? value, bool hasValue)
        : base(metadata.Context, metadata.Outcome, metadata.Exception, metadata.CleanupError,
            hasValue ? (object?)value : null, hasValue, metadata.ErrorKind) { }

    public new T? Value => HasValue ? (T?)base.Value : default;

    internal static ExecutionResult<T> WithValue(string context, OperationOutcome outcome, T value, Exception? cleanup = null) =>
        new(FromOutcome(context, outcome, cleanupError: cleanup), value, true);

    internal static ExecutionResult<T> WithValue(ExecutionResult metadata, T value) => new(metadata, value, metadata.Success);
    internal static ExecutionResult<T> WithoutValue(ExecutionResult metadata) => new(metadata, default, false);

    public static ExecutionResult<T> Failure(string context, Exception error, bool cancellationRequested = false) =>
        WithoutValue(FromException(context, error, cancellationRequested));

    public ExecutionResult ToExecutionResult() => this;
}
