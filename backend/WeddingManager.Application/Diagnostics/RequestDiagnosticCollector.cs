using System.Collections;
using System.Collections.ObjectModel;
using System.Reflection;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Application.Diagnostics;

/// <summary>
/// Thread-safe, request-scoped diagnostic collector capped at 50 events with immediate immutable metadata snapshots and redaction.
/// Never touches the database; discarded automatically at the end of successful requests.
/// </summary>
public sealed class RequestDiagnosticCollector : IRequestDiagnostics
{
    public const int MaxEvents = 50;
    public const int MaxStringLength = 500;
    private const int MaxCollectionItems = 20;
    private const int MaxDepth = 3;
    private const string TruncatedSuffix = "...[truncated]";
    private const string RedactedValue = "[REDACTED]";
    private const string BinaryOmittedValue = "[BINARY_OMITTED]";

    private static readonly string[] SensitiveKeyFragments =
    [
        "password",
        "token",
        "secret",
        "authorization",
        "cookie",
        "apikey",
        "api_key",
        "api-key",
        "connectionstring",
        "connection_string",
        "connection-string",
        "credential",
        "privatekey",
        "private_key",
        "accesskey",
        "access_key",
        "jwt",
        "bearer"
    ];

    private readonly Lock _sync = new();
    private readonly List<DiagnosticEvent> _events = new(MaxEvents);
    private int _nextSequence;
    private int _droppedCount;

    public void Record(string operation, string description, object? metadata = null)
    {
        var safeOperation = string.IsNullOrWhiteSpace(operation) ? "UnknownOperation" : operation.Trim();
        var safeDescription = TruncateString(description?.Trim() ?? string.Empty);
        var snapshot = SnapshotMetadata(metadata);
        var timestamp = DateTime.UtcNow;

        lock (_sync)
        {
            if (_events.Count < MaxEvents)
            {
                _nextSequence++;
                _events.Add(new DiagnosticEvent(_nextSequence, timestamp, safeOperation, safeDescription, snapshot));
                return;
            }

            // Cap reached: displace the final slot (index MaxEvents - 1) on first overflow and keep a summary event there.
            _droppedCount += _droppedCount == 0 ? 2 : 1;

            var summaryMetadata = new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?>
                {
                    ["maxEvents"] = MaxEvents,
                    ["droppedEvents"] = _droppedCount
                });

            _events[MaxEvents - 1] = new DiagnosticEvent(
                MaxEvents,
                timestamp,
                "DiagnosticsTruncated",
                "Diagnostic event limit reached; additional events were omitted.",
                summaryMetadata);
        }
    }

    public IReadOnlyList<DiagnosticEventDto> GetEvents()
    {
        lock (_sync)
        {
            return _events.Select(e => e.ToDto()).ToArray();
        }
    }

    private static IReadOnlyDictionary<string, object?>? SnapshotMetadata(object? metadata)
    {
        if (metadata is null)
        {
            return null;
        }

        if (metadata is byte[] || metadata is Stream)
        {
            return new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["value"] = BinaryOmittedValue });
        }

        if (metadata is string text)
        {
            return new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["value"] = TruncateString(text) });
        }

        return SnapshotObjectAsDictionary(metadata, depth: 0);
    }

    private static IReadOnlyDictionary<string, object?> SnapshotObjectAsDictionary(object source, int depth)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);

        switch (source)
        {
            case IReadOnlyDictionary<string, object?> roDict:
                foreach (var (key, value) in roDict)
                {
                    AddSanitizedEntry(result, key, value, depth);
                }
                break;

            case IDictionary<string, object?> dict:
                foreach (var (key, value) in dict)
                {
                    AddSanitizedEntry(result, key, value, depth);
                }
                break;

            case IDictionary nonGenericDict:
                foreach (DictionaryEntry entry in nonGenericDict)
                {
                    var key = entry.Key?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        AddSanitizedEntry(result, key, entry.Value, depth);
                    }
                }
                break;

            default:
                var properties = source.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public);
                foreach (var prop in properties)
                {
                    if (!prop.CanRead || prop.GetIndexParameters().Length > 0)
                    {
                        continue;
                    }

                    object? propValue;
                    try
                    {
                        propValue = prop.GetValue(source);
                    }
                    catch
                    {
                        propValue = "[UNREADABLE]";
                    }

                    AddSanitizedEntry(result, prop.Name, propValue, depth);
                }
                break;
        }

        return new ReadOnlyDictionary<string, object?>(result);
    }

    private static void AddSanitizedEntry(
        Dictionary<string, object?> target,
        string key,
        object? value,
        int depth)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        target[key] = IsSensitiveKey(key)
            ? RedactedValue
            : SanitizeValue(value, depth + 1);
    }

    private static object? SanitizeValue(object? value, int depth)
    {
        if (value is null)
        {
            return null;
        }

        if (value is byte[] || value is Stream)
        {
            return BinaryOmittedValue;
        }

        if (value is string str)
        {
            return TruncateString(str);
        }

        if (value is bool or byte or sbyte or short or ushort or int or uint or long or ulong
            or float or double or decimal or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan)
        {
            return value;
        }

        var type = value.GetType();
        if (type.IsEnum)
        {
            return value.ToString();
        }

        if (depth >= MaxDepth)
        {
            return TruncateString(value.ToString() ?? type.Name);
        }

        if (value is IReadOnlyDictionary<string, object?> or IDictionary<string, object?> or IDictionary)
        {
            return SnapshotObjectAsDictionary(value, depth);
        }

        if (value is IEnumerable enumerable)
        {
            var items = new List<object?>();
            var count = 0;
            foreach (var item in enumerable)
            {
                if (count >= MaxCollectionItems)
                {
                    items.Add("...[truncated]");
                    break;
                }

                items.Add(SanitizeValue(item, depth + 1));
                count++;
            }

            return new ReadOnlyCollection<object?>(items);
        }

        if (type.IsClass || (type.IsValueType && !type.IsPrimitive))
        {
            return SnapshotObjectAsDictionary(value, depth);
        }

        return TruncateString(value.ToString() ?? string.Empty);
    }

    private static bool IsSensitiveKey(string key)
    {
        foreach (var fragment in SensitiveKeyFragments)
        {
            if (key.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string TruncateString(string value)
    {
        if (value.Length <= MaxStringLength)
        {
            return value;
        }

        return string.Concat(value.AsSpan(0, MaxStringLength), TruncatedSuffix);
    }
}
