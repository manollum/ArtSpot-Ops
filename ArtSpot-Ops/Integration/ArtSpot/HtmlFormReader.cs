using System.Net;

namespace ArtSpot_Ops.Integration.ArtSpot;

internal sealed record HtmlField(
    string Name,
    string Id,
    string Type,
    string Value,
    string SelectedText = "");

internal sealed record HtmlForm(
    string Action,
    string Method,
    IReadOnlyList<HtmlField> Fields);

internal static class HtmlFormReader
{
    public static IReadOnlyList<HtmlForm> ReadForms(string html)
    {
        var forms = new List<HtmlForm>();
        var position = 0;

        while (TryFindOpeningTag(html, "form", position, out var start, out var openEnd))
        {
            var close = html.IndexOf("</form", openEnd, StringComparison.OrdinalIgnoreCase);
            if (close < 0)
            {
                close = html.Length;
            }

            var attributes = ReadAttributes(html.AsSpan(start, openEnd - start + 1), "form");
            var body = html.Substring(openEnd + 1, Math.Max(0, close - openEnd - 1));
            forms.Add(new HtmlForm(
                Get(attributes, "action"),
                Get(attributes, "method", "get").ToLowerInvariant(),
                ReadFields(body)));
            position = close < html.Length ? close + 6 : html.Length;
        }

        return forms;
    }

    public static IReadOnlyList<HtmlField> ReadFields(string html)
    {
        var fields = new List<HtmlField>();
        ReadInputs(html, fields);
        ReadTextAreas(html, fields);
        ReadSelects(html, fields);
        return fields;
    }

    private static void ReadInputs(string html, ICollection<HtmlField> fields)
    {
        var position = 0;
        while (TryFindOpeningTag(html, "input", position, out var start, out var end))
        {
            var attributes = ReadAttributes(html.AsSpan(start, end - start + 1), "input");
            var type = Get(attributes, "type", "text").ToLowerInvariant();
            var value = type is "checkbox" or "radio"
                ? attributes.ContainsKey("checked").ToString()
                : Get(attributes, "value");
            fields.Add(new HtmlField(
                Get(attributes, "name"),
                Get(attributes, "id"),
                type,
                value));
            position = end + 1;
        }
    }

    private static void ReadTextAreas(string html, ICollection<HtmlField> fields)
    {
        var position = 0;
        while (TryFindOpeningTag(html, "textarea", position, out var start, out var end))
        {
            var attributes = ReadAttributes(html.AsSpan(start, end - start + 1), "textarea");
            var close = html.IndexOf("</textarea", end, StringComparison.OrdinalIgnoreCase);
            var value = close < 0 ? string.Empty : WebUtility.HtmlDecode(html[(end + 1)..close]);
            fields.Add(new HtmlField(
                Get(attributes, "name"),
                Get(attributes, "id"),
                "textarea",
                ArtSpotDetailParser.NormalizeText(value)));
            position = close < 0 ? end + 1 : close + 10;
        }
    }

    private static void ReadSelects(string html, ICollection<HtmlField> fields)
    {
        var position = 0;
        while (TryFindOpeningTag(html, "select", position, out var start, out var end))
        {
            var attributes = ReadAttributes(html.AsSpan(start, end - start + 1), "select");
            var close = html.IndexOf("</select", end, StringComparison.OrdinalIgnoreCase);
            var body = close < 0 ? string.Empty : html.Substring(end + 1, close - end - 1);
            var options = ReadOptions(body);
            var selected = options.FirstOrDefault(option => option.Selected);
            if (string.IsNullOrEmpty(selected.Value) &&
                string.IsNullOrEmpty(selected.Text) &&
                options.Count > 0)
            {
                selected = options[0];
            }
            fields.Add(new HtmlField(
                Get(attributes, "name"),
                Get(attributes, "id"),
                "select",
                selected.Value ?? string.Empty,
                selected.Text ?? string.Empty));
            position = close < 0 ? end + 1 : close + 8;
        }
    }

    private static IReadOnlyList<(string Value, string Text, bool Selected)> ReadOptions(string html)
    {
        var options = new List<(string, string, bool)>();
        var position = 0;
        while (TryFindOpeningTag(html, "option", position, out var start, out var end))
        {
            var attributes = ReadAttributes(html.AsSpan(start, end - start + 1), "option");
            var close = html.IndexOf("</option", end, StringComparison.OrdinalIgnoreCase);
            var text = close < 0 ? string.Empty : WebUtility.HtmlDecode(html[(end + 1)..close]);
            options.Add((
                Get(attributes, "value"),
                ArtSpotDetailParser.NormalizeText(text),
                attributes.ContainsKey("selected")));
            position = close < 0 ? end + 1 : close + 8;
        }

        return options;
    }

    private static bool TryFindOpeningTag(
        string html,
        string tagName,
        int position,
        out int start,
        out int end)
    {
        var needle = $"<{tagName}";
        start = html.IndexOf(needle, position, StringComparison.OrdinalIgnoreCase);
        while (start >= 0)
        {
            var followingIndex = start + needle.Length;
            if (followingIndex >= html.Length ||
                char.IsWhiteSpace(html[followingIndex]) ||
                html[followingIndex] is '>' or '/')
            {
                end = FindTagEnd(html, followingIndex);
                return end >= 0;
            }

            start = html.IndexOf(needle, followingIndex, StringComparison.OrdinalIgnoreCase);
        }

        end = -1;
        return false;
    }

    private static int FindTagEnd(string html, int position)
    {
        char quote = '\0';
        for (var index = position; index < html.Length; index++)
        {
            var current = html[index];
            if (quote == '\0' && current is '\'' or '"')
            {
                quote = current;
            }
            else if (quote != '\0' && current == quote)
            {
                quote = '\0';
            }
            else if (quote == '\0' && current == '>')
            {
                return index;
            }
        }

        return -1;
    }

    private static Dictionary<string, string> ReadAttributes(ReadOnlySpan<char> tag, string tagName)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var position = 1 + tagName.Length;

        while (position < tag.Length)
        {
            while (position < tag.Length && (char.IsWhiteSpace(tag[position]) || tag[position] == '/'))
            {
                position++;
            }

            if (position >= tag.Length || tag[position] == '>')
            {
                break;
            }

            var nameStart = position;
            while (position < tag.Length &&
                   !char.IsWhiteSpace(tag[position]) &&
                   tag[position] is not '=' and not '>' and not '/')
            {
                position++;
            }

            var name = tag[nameStart..position].ToString();
            while (position < tag.Length && char.IsWhiteSpace(tag[position]))
            {
                position++;
            }

            var value = string.Empty;
            if (position < tag.Length && tag[position] == '=')
            {
                position++;
                while (position < tag.Length && char.IsWhiteSpace(tag[position]))
                {
                    position++;
                }

                if (position < tag.Length && tag[position] is '\'' or '"')
                {
                    var quote = tag[position++];
                    var valueStart = position;
                    while (position < tag.Length && tag[position] != quote)
                    {
                        position++;
                    }
                    value = tag[valueStart..position].ToString();
                    if (position < tag.Length)
                    {
                        position++;
                    }
                }
                else
                {
                    var valueStart = position;
                    while (position < tag.Length &&
                           !char.IsWhiteSpace(tag[position]) &&
                           tag[position] is not '>' and not '/')
                    {
                        position++;
                    }
                    value = tag[valueStart..position].ToString();
                }
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                attributes[name] = WebUtility.HtmlDecode(value);
            }
        }

        return attributes;
    }

    private static string Get(
        IReadOnlyDictionary<string, string> attributes,
        string key,
        string fallback = "") =>
        attributes.TryGetValue(key, out var value) ? value : fallback;
}
