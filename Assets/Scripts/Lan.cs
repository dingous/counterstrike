using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

/// <summary>
/// Main-thread datagrams for a trusted Wi-Fi network. Only the host assigns
/// peer IDs. Delivery and ordering are not guaranteed. Poll every frame.
/// </summary>
public sealed class Lan : IDisposable
{
    public const int Port = 38471;
    public const int MaxClients = 7;

    const int TimeoutSeconds = 10;
    const int MaxPacketsPerFrame = 64;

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
    readonly Packet input = new Packet(), output = new Packet();
    readonly Command command = new Command();
    Match spare = new Match();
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

    public void Poll(ref Match game, ref float lastUpdate)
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
                    ? socket.ReceiveFrom(input.bytes, ref sender)
                    : socket.Receive(input.bytes);
            }
            catch (SocketException e)
            {
                if (e.SocketErrorCode == SocketError.MessageSize) continue;
                return; // Retry next frame after transient Wi-Fi errors.
            }

            if (host)
            {
                if (!input.Read(count, command)) continue;
                int id = Identify((IPEndPoint)sender);
                if (id >= 0) game.Apply(id, command);
            }
            else if (input.Read(count, spare, game.tick))
            {
                (game, spare) = (spare, game);
                lastUpdate = UnityEngine.Time.time;
            }
        }
    }

    void Transmit(IPEndPoint address, int length)
    {
        if (length == 0) return;
        try
        {
            if (host) socket.SendTo(output.bytes, length, SocketFlags.None, address);
            else socket.Send(output.bytes, length, SocketFlags.None);
        }
        catch (SocketException) { /* Drop this update. Never stall the game loop. */ }
    }

    public void Send(Command command)
    {
        if (!disposed && !host) Transmit(null, output.Write(command));
    }

    public void Broadcast(Match game)
    {
        if (disposed || !host) return;
        game.Record();
        if (peers.Count == 0) return;
        int length = output.Write(game);
        foreach (var p in game.players)
        {
            if (p.id <= 0 || !peers.TryGetValue(p.id, out var peer)) continue;
            output.Recipient(p.id);
            Transmit(peer.address, length);
        }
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
