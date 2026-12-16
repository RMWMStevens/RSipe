namespace RSipe.DAL.Entities;

/// <summary>The server's VAPID key pair, made at first need. One row: <see cref="SingleId"/>.</summary>
public sealed class PushKey
{
    public const int SingleId = 1;

    public int Id { get; set; }

    public string PublicKey { get; set; } = "";

    public string PrivateKey { get; set; } = "";
}
