using System.Net;

namespace RSipe.App.Import;

/// <summary>Decides whether the import may connect to a port of an address.</summary>
public delegate bool AddressCheck(IPAddress address, int port);
