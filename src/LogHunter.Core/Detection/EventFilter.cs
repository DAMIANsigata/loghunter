using System.Text.RegularExpressions;
using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Compiled event filter shared by rules and correlation steps.</summary>
public sealed class EventFilter
{
    private readonly string[] _channels;
    private readonly int[] _eventIds;
    private readonly Regex? _messageRegex;
    private readonly PropertyCondition[] _conditions;
    private readonly (int Index, Regex Regex)?[] _compiledConditions;
    private readonly string[] _predicates;

    private EventFilter(string[] channels, int[] eventIds, Regex? messageRegex, PropertyCondition[] conditions, (int, Regex)?[] compiled, string[] predicates)
    {
        _channels = channels;
        _eventIds = eventIds;
        _messageRegex = messageRegex;
        _conditions = conditions;
        _compiledConditions = compiled;
        _predicates = predicates;
    }

    public static EventFilter Create(string[]? channels, int[]? eventIds, string? messageRegex, PropertyCondition[]? conditions, string[]? predicates)
    {
        var ch = channels ?? Array.Empty<string>();
        var ids = eventIds ?? Array.Empty<int>();
        Regex? msg = null;
        if (!string.IsNullOrEmpty(messageRegex))
        {
            msg = new Regex(messageRegex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromSeconds(2));
        }

        var conds = conditions ?? Array.Empty<PropertyCondition>();
        var compiled = new (int, Regex)?[conds.Length];
        for (var i = 0; i < conds.Length; i++)
        {
            if (!string.IsNullOrEmpty(conds[i].Regex))
            {
                compiled[i] = (conds[i].Index, new Regex(conds[i].Regex!, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromSeconds(2)));
            }
        }
        return new EventFilter(ch, ids, msg, conds, compiled, predicates ?? Array.Empty<string>());
    }

    public bool Matches(LogEvent ev)
    {
        if (_channels.Length > 0 && !ChannelMatches(ev.Channel)) return false;
        if (_eventIds.Length > 0 && Array.IndexOf(_eventIds, ev.EventId) < 0) return false;
        if (_messageRegex != null)
        {
            try
            {
                if (!_messageRegex.IsMatch(ev.Message)) return false;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        for (var i = 0; i < _conditions.Length; i++)
        {
            var c = _conditions[i];
            var value = ev.Property(c.Index);
            if (c.ValueEquals != null && !string.Equals(value, c.ValueEquals, StringComparison.OrdinalIgnoreCase)) return false;
            if (c.NotEquals != null && string.Equals(value, c.NotEquals, StringComparison.OrdinalIgnoreCase)) return false;
            var compiled = _compiledConditions[i];
            if (compiled.HasValue)
            {
                try
                {
                    if (!compiled.Value.Regex.IsMatch(value)) return false;
                }
                catch (RegexMatchTimeoutException)
                {
                    return false;
                }
            }
        }

        foreach (var p in _predicates)
        {
            if (!Predicates.Matches(p, ev)) return false;
        }
        return true;
    }

    private bool ChannelMatches(string channel)
    {
        foreach (var c in _channels)
        {
            if (c == "*" || string.Equals(c, channel, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
