using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Diagnostic JSONL only: local files can be changed or removed by the user.
public sealed class SecurityEventLogger
{
    private readonly string testPath;

    public SecurityEventLogger() { }

    // Allows controlled tests to use an isolated file or simulate a write failure.
    internal SecurityEventLogger(string path) { testPath = path; }

    public bool TryWrite(SecurityEvent entry)
    {
        try
        {
            string path = testPath ?? Path.Combine(Application.persistentDataPath, "security-events.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.AppendAllText(path, ToJson(entry) + "\n", new UTF8Encoding(false));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string ToJson(SecurityEvent e)
    {
        return "{\"eventId\":" + Quote(e.EventId)
            + ",\"utcTimestamp\":" + Quote(e.UtcTimestamp)
            + ",\"sessionId\":" + Quote(e.SessionId)
            + ",\"eventType\":" + Quote(e.EventType)
            + ",\"severity\":" + Quote(e.Severity)
            + ",\"trustedGold\":" + (e.TrustedGold.HasValue ? e.TrustedGold.Value.ToString(CultureInfo.InvariantCulture) : "null")
            + ",\"observedGold\":" + e.ObservedGold.ToString(CultureInfo.InvariantCulture)
            + ",\"securityState\":" + Quote(e.SecurityState)
            + ",\"action\":" + Quote(e.Action) + "}";
    }

    private static string Quote(string value)
    {
        if (value == null) return "null";
        var result = new StringBuilder("\"");
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': result.Append("\\\""); break;
                case '\\': result.Append("\\\\"); break;
                case '\b': result.Append("\\b"); break;
                case '\f': result.Append("\\f"); break;
                case '\n': result.Append("\\n"); break;
                case '\r': result.Append("\\r"); break;
                case '\t': result.Append("\\t"); break;
                default:
                    if (c < 0x20) result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else result.Append(c);
                    break;
            }
        }
        return result.Append('"').ToString();
    }
}
