using Soenneker.Extensions.DateTime;
using Soenneker.Utils.PooledStringBuilders;
using Soenneker.Utils.TimeZones;
using System;
using System.Buffers;
using System.Diagnostics.Contracts;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Soenneker.Extensions.Strings.Files;

/// <summary>
/// A collection of helpful file related string extension methods
/// </summary>
public static class StringsFilesExtension
{
    private static readonly SearchValues<char> _safeAscii = SearchValues.Create(
        "!#$%&'()+,-.0123456789;=@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz{}~");

    private const string _timestampFormat = "yyyy-MM-dd--HH-mm-ss";

    /// <summary>
    /// Removes whitespace, appends datetime in file format
    /// </summary>
    /// <returns>Removes whitespace, appends datetime in file format.</returns>
    [Pure]
    public static string AppendDateTime(this string? value, TimeZoneInfo? timeZoneInfo = null, System.DateTime? utcNow = null)
    {
        utcNow ??= System.DateTime.UtcNow;
        timeZoneInfo ??= Tz.Eastern;

        System.DateTime converted = utcNow.Value.ToTz(timeZoneInfo);
        return AppendCore(value, converted);
    }

    /// <summary>
    /// Removes whitespace and appends a DateTimeOffset in file-safe format
    /// </summary>
    /// <returns>Removes whitespace and appends a DateTimeOffset in file-safe format.</returns>
    [Pure]
    public static string AppendDateTimeOffset(this string? value, TimeZoneInfo? timeZoneInfo = null, DateTimeOffset? utcNow = null)
    {
        utcNow ??= DateTimeOffset.UtcNow;
        timeZoneInfo ??= Tz.Eastern;

        DateTimeOffset converted = TimeZoneInfo.ConvertTime(utcNow.Value, timeZoneInfo);
        return AppendCore(value, converted.DateTime);
    }

    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string AppendCore(string? value, System.DateTime timestamp)
    {
        if (string.IsNullOrEmpty(value))
            return string.Create(_timestampFormat.Length, timestamp, static (span, date) => WriteTimestamp(span, date));

        int first = value.AsSpan().IndexOfAnyExcept(_safeAscii);
        if (first < 0)
        {
            return string.Create(value.Length + 1 + _timestampFormat.Length, (value, timestamp), static (span, state) =>
            {
                state.value.AsSpan().CopyTo(span);
                span[state.value.Length] = '-';
                WriteTimestamp(span[(state.value.Length + 1)..], state.timestamp);
            });
        }

        Span<char> initial = stackalloc char[256];
        var sb = new PooledStringBuilder(initial);
        try
        {
            AppendFilteredText(value, first, ref sb);
            if (sb.Length > 0)
                sb.Append('-');

            WriteTimestamp(sb.AppendSpan(_timestampFormat.Length), timestamp);
            return sb.ToString();
        }
        finally
        {
            sb.Dispose();
        }
    }

    /// <summary>
    /// Removes whitespace, appends datetime in file format, and appends the extension
    /// </summary>
    /// <returns>Removes whitespace, appends datetime in file format, and appends the extension.</returns>
    [Pure]
    public static string ToFileName(this string? value, string extension, TimeZoneInfo? timeZoneInfo = null)
    {
        timeZoneInfo ??= Tz.Eastern;
        System.DateTime converted = System.DateTime.UtcNow.ToTz(timeZoneInfo);

        Span<char> initial = stackalloc char[256];
        var sb = new PooledStringBuilder(initial);
        try
        {
            if (value is not null)
            {
                AppendSafeFileNameText(value, ref sb);
                if (sb.Length > 0)
                    sb.Append('-');
            }

            WriteTimestamp(sb.AppendSpan(_timestampFormat.Length), converted);

            sb.Append('-');
            sb.Append(Guid.NewGuid());

            ReadOnlySpan<char> extensionSpan = extension.AsSpan().Trim().TrimStart('.');
            int beforeExtension = sb.Length;
            sb.Append('.');
            AppendSafeFileNameText(extensionSpan, ref sb);

            if (sb.Length == beforeExtension + 1)
                sb.Shrink(1);

            return sb.ToString();
        }
        finally
        {
            sb.Dispose();
        }
    }

    private static void WriteTimestamp(Span<char> destination, System.DateTime timestamp)
    {
        // The sortable format writes yyyy-MM-ddTHH:mm:ss. Shift the time one place to make room for "--".
        timestamp.TryFormat(destination, out _, "s", CultureInfo.InvariantCulture);
        destination.Slice(11, 8).CopyTo(destination[12..]);
        destination[10] = destination[11] = destination[14] = destination[17] = '-';
    }

    private static void AppendSafeFileNameText(scoped ReadOnlySpan<char> value, ref PooledStringBuilder builder)
    {
        int first = value.IndexOfAnyExcept(_safeAscii);
        if (first < 0)
        {
            builder.Append(value);
            return;
        }

        AppendFilteredText(value, first, ref builder);
    }

    private static void AppendFilteredText(scoped ReadOnlySpan<char> value, int first, ref PooledStringBuilder builder)
    {
        // A non-ASCII character can still be legal. Copy the entire valid prefix at once.
        while (first < value.Length && !char.IsWhiteSpace(value[first]) && !IsInvalidFileNameChar(value[first]))
            first++;

        if (first > 0)
            builder.Append(value[..first]);

        if (value.Length - first >= 16 && value[first] == value[first + 1])
        {
            int next = value[first..].IndexOfAnyExcept(value[first]);
            if (next < 0)
                return;

            first += next;
        }

        // Bound speculative capacity when most of a large input is discarded.
        value = value[first..];
        while (!value.IsEmpty)
        {
            int length = Math.Min(value.Length, 4096);
            Span<char> target = builder.AppendSpan(length);
            int written = 0;
            foreach (char c in value[..length])
            {
                if (!char.IsWhiteSpace(c) && !IsInvalidFileNameChar(c))
                    target[written++] = c;
            }

            builder.Shrink(length - written);
            value = value[length..];
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsInvalidFileNameChar(char value)
    {
        return char.IsControl(value) || value is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';
    }
}
