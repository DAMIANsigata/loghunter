using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Security.Principal;
using LogHunter.Core.Models;

namespace LogHunter.Core.Events;

/// <summary>Raised when a channel cannot be read (access denied, channel missing, service unavailable).</summary>
public sealed class EventLogAccessException : Exception
{
    public string Channel { get; }
    public bool IsAccessDenied { get; }

    public EventLogAccessException(string channel, string message, bool accessDenied, Exception? inner = null)
        : base(message, inner)
    {
        Channel = channel;
        IsAccessDenied = accessDenied;
    }
}

/// <summary>Reads Windows event logs through the Windows Event Log (Eventing) API.</summary>
public sealed class EventLogService
{
    public static readonly string[] DefaultChannels = { "System", "Application", "Security" };

    private static readonly Dictionary<int, int> UserNamePropertyByEventId = new()
    {
        [4624] = 5, [4625] = 4, [4648] = 4, [4672] = 1, [4720] = 0, [4728] = 0, [4732] = 0, [4740] = 0, [4771] = 0, [4688] = 1, [7045] = 4
    };

    public static bool IsElevated { get; } = CheckElevated();

    private static bool CheckElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<string> GetAvailableChannels()
    {
        try
        {
            var logs = System.Diagnostics.EventLog.GetEventLogs();
            return logs.Select(l => l.LogDisplayName).Where(n => !string.IsNullOrWhiteSpace(n)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception ex)
        {
            Log.Warn("Could not enumerate event logs: " + ex.Message);
            return DefaultChannels.ToList();
        }
    }

    /// <summary>Reads events from one channel between two UTC instants, newest-first from the API but returned oldest-first.</summary>
    public IReadOnlyList<LogEvent> ReadEvents(string channel, DateTime fromUtc, DateTime toUtc, int maxEvents, CancellationToken ct = default)
    {
        if (maxEvents < 1) maxEvents = 1;
        var from = fromUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var to = toUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        // A single time range filter keeps the query portable across Windows versions.
        var xpath = $"*[System[TimeCreated[@SystemTime >= '{from}' and @SystemTime <= '{to}']]]";

        EventLogQuery query;
        try
        {
            query = new EventLogQuery(channel, PathType.LogName, xpath) { TolerateQueryErrors = true };
        }
        catch (Exception ex)
        {
            throw new EventLogAccessException(channel, $"Could not build a query for '{channel}': {ex.Message}", false, ex);
        }

        EventLogReader reader;
        try
        {
            reader = new EventLogReader(query);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new EventLogAccessException(channel, AccessDeniedMessage(channel), true, ex);
        }
        catch (EventLogNotFoundException ex)
        {
            throw new EventLogAccessException(channel, $"The event log '{channel}' was not found on this computer.", false, ex);
        }
        catch (EventLogException ex)
        {
            var denied = IsAccessDenied(ex);
            throw new EventLogAccessException(channel, denied ? AccessDeniedMessage(channel) : $"The event log '{channel}' could not be opened: {ex.Message}", denied, ex);
        }

        var events = new List<LogEvent>();
        try
        {
            using (reader)
            {
                while (events.Count < maxEvents)
                {
                    ct.ThrowIfCancellationRequested();
                    EventRecord? record;
                    try
                    {
                        record = reader.ReadEvent();
                    }
                    catch (EventLogException ex)
                    {
                        if (IsAccessDenied(ex)) throw new EventLogAccessException(channel, AccessDeniedMessage(channel), true, ex);
                        break;
                    }
                    if (record == null) break;
                    using (record)
                    {
                        events.Add(MapRecord(record, channel));
                    }
                }
            }
        }
        catch (EventLogAccessException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warn($"Event read stopped early on {channel}: {ex.Message}");
        }

        events.Reverse(); // The Eventing API returns newest first; the app works with chronological order.
        return events;
    }

    private static string AccessDeniedMessage(string channel) =>
        $"Access to the '{channel}' event log was denied. Run LogHunter as administrator to read this channel.";

    private static bool IsAccessDenied(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is UnauthorizedAccessException) return true;
            if (e.Message.Contains("denied", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static LogEvent MapRecord(EventRecord record, string channel)
    {
        var props = new List<string>();
        try
        {
            if (record.Properties != null)
            {
                foreach (var p in record.Properties)
                {
                    props.Add(FormatProperty(p?.Value));
                }
            }
        }
        catch (Exception)
        {
            // Some forwarded/archived events have unreadable properties.
        }

        var message = "";
        try { message = record.FormatDescription() ?? ""; }
        catch (Exception) { message = ""; }

        var xml = "";
        try { xml = record.ToXml() ?? ""; }
        catch (Exception) { xml = ""; }

        var ev = new LogEvent
        {
            Channel = channel,
            EventId = record.Id,
            Level = record.Level ?? 0,
            Provider = record.ProviderName ?? "",
            TimeCreatedUtc = record.TimeCreated?.ToUniversalTime() ?? DateTime.UnixEpoch,
            Computer = record.MachineName ?? Environment.MachineName,
            RecordId = record.RecordId ?? 0,
            Message = message,
            Properties = props,
            RawXml = xml,
            UserName = null
        };

        if (UserNamePropertyByEventId.TryGetValue(ev.EventId, out var index) && index < props.Count)
        {
            var name = props[index];
            if (!string.IsNullOrWhiteSpace(name) && name != "-") ev.UserName = name;
        }
        return ev;
    }

    private static string FormatProperty(object? value)
    {
        return value switch
        {
            null => "",
            string s => s,
            byte[] bytes => Convert.ToHexString(bytes),
            string[] arr => string.Join(", ", arr),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
    }
}
