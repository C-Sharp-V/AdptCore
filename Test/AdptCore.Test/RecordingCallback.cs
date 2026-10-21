namespace CSharpV.Adpt.Core.Test;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;

internal sealed class RecordingCallback
{
    #region Properties
    public bool IsThrowing { get; set; }

    public int CallCountBeforeThrowing { get; set; }

    public bool IsThrowingOnError { get; set; }

    public Action<LogLevel, string> Callback => Record;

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

    private void Record(LogLevel level, string message)
    {
        lock (MessageLock)
            Messages.Add(new LogMessage(level, message));

        if ((IsThrowing && !TryDelayThrowing()) || (IsThrowingOnError && level == LogLevel.Error))
            throw new CallbackException($"Callback failed on: {message}");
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
