using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// Main-thread datagrams for a trusted Wi-Fi network. Only the host assigns
/// peer IDs. Delivery and ordering are not guaranteed. Poll every frame.
/// </summary>
public sealed class Lan : IDisposable
{
    public const int Port = 38471;
    public const int MaxClients = 7;
    public const int MaxPayload = 8192;
    const int TimeoutSeconds = 10;
    const int MaxPacketsPerFrame = 64;
    const string Protocol = "ARFPS/1 ";

    sealed class Peer
    {
        public IPEndPoint address;
        public long lastSeen;
    }

    readonly Socket socket;
    readonly bool host;
    readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
    readonly List<int> expired = new List<int>(MaxClients);
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly UTF8Encoding utf8 = new UTF8Encoding(false, true);
    readonly byte[] input = new byte[Protocol.Length + MaxPayload + 1];
    readonly byte[] output = new byte[Protocol.Length + MaxPayload];
    EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
    int nextId = 1;
    bool disposed;

    public Lan(string hostIp)
    {
        host = hostIp == null;
        IPAddress address = IPAddress.Any;
        if (!host && (!IPAddress.TryParse(hostIp.Trim(), out address) ||
            address.AddressFamily != AddressFamily.InterNetwork ||
            address.Equals(IPAddress.Any) || address.Equals(IPAddress.Broadcast) ||
            address.GetAddressBytes()[0] >= 224))
            throw new ArgumentException("Informe o IPv4 do anfitrião.", nameof(hostIp));

        utf8.GetBytes(Protocol, 0, Protocol.Length, output, 0);
        socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            var endpoint = new IPEndPoint(address, Port);
            if (host) socket.Bind(endpoint);
            else socket.Connect(endpoint); // OS filters packets from other addresses/ports.
            socket.Blocking = false;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    void ExpirePeers()
    {
        long cutoff = clock.ElapsedMilliseconds - TimeoutSeconds * 1000;
        expired.Clear();
        foreach (var pair in peers)
            if (pair.Value.lastSeen <= cutoff) expired.Add(pair.Key);
        foreach (int id in expired) peers.Remove(id);
    }

    int Identify(IPEndPoint address)
    {
        long now = clock.ElapsedMilliseconds;
        foreach (var pair in peers)
        {
            if (!pair.Value.address.Equals(address)) continue;
            pair.Value.lastSeen = now;
            return pair.Key;
        }
        if (peers.Count >= MaxClients) return -1;
        int id = nextId++;
        peers.Add(id, new Peer
        {
            address = new IPEndPoint(address.Address, address.Port),
            lastSeen = now
        });
        return id;
    }

    bool HasHeader()
    {
        for (int i = 0; i < Protocol.Length; i++)
            if (input[i] != output[i]) return false;
        return true;
    }

    public void Poll(Action<int, string> receive)
    {
        if (disposed) return;
        if (host) ExpirePeers();
        for (int i = 0; i < MaxPacketsPerFrame && !disposed; i++)
        {
            int count;
            try
            {
                if (!socket.Poll(0, SelectMode.SelectRead)) return;
                count = host
                    ? socket.ReceiveFrom(input, ref sender)
                    : socket.Receive(input);
            }
            catch (SocketException e)
            {
                if (e.SocketErrorCode == SocketError.MessageSize) continue;
                return; // Retry next frame after transient Wi-Fi errors.
            }

            if (count <= Protocol.Length || count > output.Length || !HasHeader()) continue;
            string data;
            try { data = utf8.GetString(input, Protocol.Length, count - Protocol.Length); }
            catch (DecoderFallbackException) { continue; }

            int id = host ? Identify((IPEndPoint)sender) : 0;
            if (id >= 0) receive(id, data);
        }
    }

    int Encode(string data)
    {
        if (string.IsNullOrEmpty(data) || data.Length > MaxPayload ||
            utf8.GetByteCount(data) > MaxPayload) return 0;
        return Protocol.Length + utf8.GetBytes(data, 0, data.Length, output, Protocol.Length);
    }

    void Transmit(IPEndPoint address, int length)
    {
        if (length == 0) return;
        try
        {
            if (host) socket.SendTo(output, length, SocketFlags.None, address);
            else socket.Send(output, length, SocketFlags.None);
        }
        catch (SocketException) { /* Drop this update. Never stall the game loop. */ }
    }

    public void Send(int peer, string data)
    {
        if (disposed) return;
        if (!host)
        {
            if (peer == 0) Transmit(null, Encode(data));
            return;
        }
        if (peers.TryGetValue(peer, out var target)) Transmit(target.address, Encode(data));
    }

    public void Broadcast(string data)
    {
        if (disposed || !host) return;
        int length = Encode(data);
        foreach (var target in peers.Values) Transmit(target.address, length);
    }

    public void Forget(int peer) => peers.Remove(peer);

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        socket.Dispose();
        peers.Clear();
    }
}
