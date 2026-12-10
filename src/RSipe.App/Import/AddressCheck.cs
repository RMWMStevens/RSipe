using System.Net;

namespace RSipe.App.Import;

/// <summary>Decides whether the import may connect to an address.</summary>
public delegate bool AddressCheck(IPAddress address);
