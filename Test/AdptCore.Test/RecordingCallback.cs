namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

internal sealed class RecordingCallback
{
    #region Properties
    public bool IsThrowing { get; set; }

    public int CallCountBeforeThrowing { get; set; }

    public bool IsThrowingOnError { get; set; }

    public bool IsFaulting { get; set; }

    public CancellationTokenSource? SourceToCancel { get; set; }

    public bool IsCheckingCancellation { get; set; }

    public CancellationToken ReceivedToken { get; private set; }

    public Func<LogLevel, string, CancellationToken, Task> Callback => RecordAsync;

    public IReadOnlyList<LogMessage> MessageList
    {
        get
        {
            lock (MessageLock)
                return [.. Messages];
        }
    }

    public bool HasErrors => MessageList.Any(p => p.Level == LogLevel.Error);

    public IReadOnlyList<string> InformationList => [.. MessageList.Where(p => p.Level == LogLevel.Information).Select(p => p.Text)];

    public IReadOnlyList<string> WarningList => [.. MessageList.Where(p => p.Level == LogLevel.Warning).Select(p => p.Text)];

    public IReadOnlyList<string> ErrorList => [.. MessageList.Where(p => p.Level == LogLevel.Error).Select(p => p.Text)];
    #endregion

    public void Clear()
    {
        lock (MessageLock)
            Messages.Clear();
    }

    private Task RecordAsync(LogLevel level, string message, CancellationToken cancellationToken)
    {
        lock (MessageLock)
        {
            Messages.Add(new LogMessage(level, message));
            ReceivedToken = cancellationToken;
        }

        if (SourceToCancel is CancellationTokenSource Source)
            return CancelAndCheckAsync(Source, cancellationToken);

        if ((IsThrowing && !TryDelayThrowing()) || (IsThrowingOnError && level == LogLevel.Error))
        {
            CallbackException Failure = new($"Callback failed on: {message}");
            return IsFaulting ? Task.FromException(Failure) : throw Failure;
        }

        return Task.CompletedTask;
    }

    private async Task CancelAndCheckAsync(CancellationTokenSource source, CancellationToken cancellationToken)
    {
        await source.CancelAsync().ConfigureAwait(false);

        if (IsCheckingCancellation)
            cancellationToken.ThrowIfCancellationRequested();
    }

    private bool TryDelayThrowing()
    {
        lock (MessageLock)
        {
            if (CallCountBeforeThrowing == 0)
                return false;

            CallCountBeforeThrowing--;
            return true;
        }
    }

    private readonly Lock MessageLock = new();
    private readonly List<LogMessage> Messages = [];
}
