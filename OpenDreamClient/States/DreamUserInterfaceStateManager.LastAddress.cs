using System.Net;
using OpenDreamShared;
using Robust.Shared.Configuration;

namespace OpenDreamClient.States;

// The connect screen starts out with the server the player was on last, however they joined it
public sealed partial class DreamUserInterfaceStateManager {
    [Dependency] private IConfigurationManager _configurationManager = default!;

    /// <summary>What was entered on the connect screen to join the server that's being connected to, if that's how</summary>
    private string? _enteredAddress;

    /// <summary>
    /// Remembers what the player is about to connect to, even if that fails, so they can correct it or try again
    /// </summary>
    public void RememberEnteredAddress(string address) {
        _enteredAddress = address;
        SaveLastAddress(address);
    }

    private void RememberServer() {
        if (_enteredAddress != null) { // Saved already, and it may be a name rather than an address
            _enteredAddress = null;
            return;
        }

        if (_netManager.ServerChannel?.RemoteEndPoint is { } server)
            SaveLastAddress(FormatAddress(server));
    }

    /// <returns>The address as the connect screen reads it, with the port</returns>
    public static string FormatAddress(IPEndPoint server) {
        var address = server.Address.IsIPv4MappedToIPv6 ? server.Address.MapToIPv4() : server.Address;
        if (IPAddress.IsLoopback(address)) // "localhost" can be either one, and servers always have this one
            address = IPAddress.Loopback;

        return new IPEndPoint(address, server.Port).ToString(); // With an IPv6 address in brackets
    }

    private void SaveLastAddress(string address) {
        if (_configurationManager.GetCVar(OpenDreamCVars.LastAddress) == address)
            return;

        _configurationManager.SetCVar(OpenDreamCVars.LastAddress, address);
        _configurationManager.SaveToFile();
    }
}
