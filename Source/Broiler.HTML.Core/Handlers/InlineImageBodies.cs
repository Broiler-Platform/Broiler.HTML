using System;
using System.Collections.Concurrent;

namespace Broiler.HTML.Core.Handlers;

/// <summary>
/// The <c>data:</c> images one render tree shows. The body of one it shows again is kept, the same array for
/// every use, so that its frame is copied rather than decoded each time
/// (<see cref="IHtmlContainerInt.ImageFromBody"/>). Thread-safe: images load on thread-pool workers.
/// </summary>
/// <remarks>
/// <b>Kept from the second use, not the first.</b> A frame decoded from a kept body stays in memory beside the
/// copy the image owns. Most inline images are shown once, and for them that would double the memory and
/// save nothing. Until it is shown again, an image costs an entry for its URL.
/// </remarks>
internal sealed class InlineImageBodies
{
    /// <summary>By URL: <see langword="null"/> for an image shown once so far.</summary>
    private readonly ConcurrentDictionary<string, byte[]?> _bodies = new(StringComparer.Ordinal);

    /// <summary>
    /// The body of an image that was shown before, read from its URL by <paramref name="read"/> the second
    /// time; <see langword="null"/> for one shown the first time, or whose URL holds no image.
    /// </summary>
    public byte[]? Repeated(string url, Func<string, byte[]?> read)
    {
        if (_bodies.TryAdd(url, null))
            return null;

        if (_bodies.TryGetValue(url, out var kept) && kept is not null)
            return kept;

        return read(url) is { } body
            ? _bodies.AddOrUpdate(url, body, (_, other) => other ?? body)
            : null;
    }
}
