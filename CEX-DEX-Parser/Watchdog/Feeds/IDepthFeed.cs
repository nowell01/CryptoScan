using System.Threading.Channels;
using CEX_DEX_Parser.Watchdog.Books;

namespace CEX_DEX_Parser.Watchdog.Feeds;

public interface IDepthFeed
{
    /// <summary>Must match Venue.Code in your seed data (compared case-insensitively).</summary>
    string VenueCode { get; }

    /// <summary>Connect, subscribe, write every update into <paramref name="writer"/>.
    /// Returns or throws when the connection ends.</summary>
    Task StreamAsync(string symbol, ChannelWriter<DepthDelta> writer, CancellationToken ct);

    Task<BookSnapshot> GetSnapshotAsync(string symbol, CancellationToken ct);
}