using System.Threading.Channels;

namespace RSipe.App.Push;

/// <summary>An invitation that was made: the invited member and the group.</summary>
public readonly record struct InviteMade(int UserId, int GroupId);

/// <summary>
/// The invitations that wait for their notice. The call that makes an invitation adds it here and goes on; the
/// <see cref="InviteNoticeService"/> sends the notices. One per app. An invitation that is still queued when the app
/// stops gets no notice: the start screen's line and the account button's badge still show it.
/// </summary>
public sealed class InviteNoticeQueue
{
    private readonly Channel<InviteMade> _channel = Channel.CreateUnbounded<InviteMade>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>True when no invitation waits for its notice.</summary>
    public bool IsEmpty => !_channel.Reader.TryPeek(out _);

    public void Add(int userId, int groupId) => _channel.Writer.TryWrite(new InviteMade(userId, groupId));

    public IAsyncEnumerable<InviteMade> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}
