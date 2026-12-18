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

    // Separate from AFS2 commands and snapshots. The browser sends a limited
    // broadcast; the host answers that ephemeral port without joining a player.
    const int BeaconSize = 22;
    long replyWindow;
    int replies;

    static bool LocalAddress(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || b[0] == 127 ||
            b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 ||
            b[0] == 169 && b[1] == 254);
    }

    void ReplyToBrowser(Match game, IPEndPoint browser)
    {
        var b = input.bytes;
        if (b[0] != 'F' || b[1] != 'S' || b[2] != 'L' || b[3] != 2 ||
            b[4] != 0 || b[5] != 0 || game.Over || game.players.Count >= (game.duel || game.spatial ? 2 : 8) ||
            peers.Count >= MaxClients || !LocalAddress(browser.Address)) return;
        long now = clock.ElapsedMilliseconds;
        if (now >= replyWindow) { replyWindow = now + 1000; replies = 0; }
        if (replies >= 16) return;
        replies++;
        b[4] = (byte)game.players.Count;
        if (game.duel) b[5] = 2;
        if (game.spatial) b[5] = 3;
        foreach (var player in game.players)
            if (player.id < 0) { b[5] = 1; break; }
        // Same-size reply echoes the session nonce. Never send player data.
        try { socket.SendTo(b, BeaconSize, SocketFlags.None, browser); }
        catch (SocketException) { /* Another probe will follow. */ }
    }

    public sealed class Room
    {
        public string Ip { get; internal set; }
        public int Players { get; internal set; }
        public bool Hybrid { get; internal set; }
        public bool Duel { get; internal set; }
        public bool Spatial { get; internal set; }
        internal long seen;
    }

    public sealed class Discovery : IDisposable
    {
        readonly List<Room> rooms = new List<Room>();
        readonly Stopwatch timer = Stopwatch.StartNew();
        readonly byte[] probe = new byte[BeaconSize];
        readonly byte[] buffer = new byte[BeaconSize + 1];
        readonly IPEndPoint destination = new IPEndPoint(IPAddress.Broadcast, Port);
        EndPoint source = new IPEndPoint(IPAddress.Any, 0);
        Socket browser;
        long nextProbe;
        bool closed;

        public IReadOnlyList<Room> Rooms => rooms;
        public bool Unavailable { get; private set; }

        public Discovery()
        {
            probe[0] = (byte)'F'; probe[1] = (byte)'S'; probe[2] = (byte)'L'; probe[3] = 2;
            Guid.NewGuid().ToByteArray().CopyTo(probe, 6);
        }

        public void Poll()
        {
            if (closed) return;
            long now = timer.ElapsedMilliseconds;
            for (int i = rooms.Count - 1; i >= 0; i--)
                if (now - rooms[i].seen > 3200) rooms.RemoveAt(i);
            try
            {
                if (now >= nextProbe)
                {
                    nextProbe = now + 1000;
                    if (browser == null)
                    {
                        browser = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                        browser.Blocking = false;
                        browser.EnableBroadcast = true;
                        browser.Bind(new IPEndPoint(IPAddress.Any, 0));
                    }
                    browser.SendTo(probe, destination);
                    Unavailable = false;
                }
                if (browser == null) return;
                for (int i = 0; i < 16 && browser.Poll(0, SelectMode.SelectRead); i++)
                {
                    int length;
                    try { length = browser.ReceiveFrom(buffer, ref source); }
                    catch (SocketException e) when (e.SocketErrorCode == SocketError.MessageSize) { continue; }
                    if (length == BeaconSize) ReadRoom((IPEndPoint)source, now);
                }
            }
            catch (SocketException)
            {
                Unavailable = true;
                browser?.Dispose();
                browser = null;
            }
        }

        void ReadRoom(IPEndPoint from, long now)
        {
            if (from.Port != Port || buffer[4] < 1 || buffer[4] >= 8 || buffer[5] > 3) return;
            for (int i = 0; i < BeaconSize; i++)
                if (i != 4 && i != 5 && buffer[i] != probe[i]) return;
            if (!LocalAddress(from.Address)) return;
            string ip = from.Address.ToString();
            Room room = null;
            foreach (var r in rooms)
                if (r.Ip == ip) { room = r; break; }
            if (room == null)
            {
                if (rooms.Count >= 32) return;
                room = new Room { Ip = ip };
                rooms.Add(room);
            }
            room.Players = buffer[4];
            room.Hybrid = buffer[5] == 1;
            room.Duel = buffer[5] == 2;
            room.Spatial = buffer[5] == 3;
            room.seen = now;
        }

        public void Dispose()
        {
            closed = true;
            browser?.Dispose();
            browser = null;
            rooms.Clear();
        }
    }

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
    public int ReplayOffer { get; internal set; }
    public bool AcceptOffer { get; internal set; }
    public int AcceptedSeq { get; internal set; }
    public bool OpponentLeft => host && peers.Count == 0;

    // Extra session proof is scoped to a single Wi-Fi duel on a trusted LAN.
    // A previously paired endpoint must keep presenting it, including after loss.
    readonly byte[] proof = Guid.NewGuid().ToByteArray();
    byte[] boundProof;
    bool paired;
    readonly int pin;
    public Lan(string hostIp, int pin = 0)
    {
        this.pin = pin;
        host = hostIp == null;
        IPAddress address = IPAddress.Any;
        if (!host && (!IPAddress.TryParse(hostIp.Trim(), out address) ||
            address.AddressFamily != AddressFamily.InterNetwork ||
            address.Equals(IPAddress.Any) || address.Equals(IPAddress.Broadcast) ||
            address.GetAddressBytes()[0] >= 224 || pin != 0 && !LocalAddress(address)))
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

    int Identify(IPEndPoint address, bool duel)
    {
        long now = clock.ElapsedMilliseconds;
        foreach (var pair in peers)
        {
            if (!pair.Value.address.Equals(address)) continue;
            pair.Value.lastSeen = now;
            return pair.Key;
        }
        if (peers.Count >= (duel ? 1 : MaxClients)) return -1;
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
                if (count == BeaconSize)
                {
                    ReplyToBrowser(game, (IPEndPoint)sender);
                    continue;
                }
                if (pin!=0 && !LocalAddress(((IPEndPoint)sender).Address)) continue;
                bool signed = game.duel && count == 80;
                if (!input.Read(signed ? 64 : count, command,false,pin)) continue;
                if (game.duel && boundProof != null &&
                    (!signed || !input.bytes.AsSpan(64,16).SequenceEqual(boundProof))) continue;
                if (game.duel && game.duelPaused && boundProof == null) continue;
                if (game.duel && signed && command.shotTick == int.MinValue && boundProof != null)
                {
                    foreach (var pair in peers)
                        if (pair.Value.address.Equals(sender)) game.LeavePlayer(pair.Key);
                    continue;
                }
                if (game.Over && game.duel)
                {
                    // An invitation is scoped to the endpoint of this opponent.
                    // Never allocate a new seat on the results screen.
                    foreach (var pair in peers)
                    {
                        if (!pair.Value.address.Equals(sender)) continue;
                        pair.Value.lastSeen = clock.ElapsedMilliseconds;
                        var guest = game.Find(pair.Key);
                        if (guest != null && ReplayOffer > 0 && command.shotTick == -ReplayOffer &&
                            command.seq > guest.seq && command.seq > AcceptedSeq)
                            AcceptedSeq = command.seq;
                        break;
                    }
                    continue;
                }
                if (command.shotTick < 0) continue; // Delayed replay acceptance.
                int id = Identify((IPEndPoint)sender, game.duel || game.spatial);
                if (id >= 0)
                {
                    if (signed && boundProof == null) boundProof = input.bytes.AsSpan(64,16).ToArray();
                    game.Apply(id, command);
                }
            }
            else if (input.Read(count, spare, game.tick,pin))
            {
                (game, spare) = (spare, game);
                paired = game.duel && (paired || input.SupportsProof);
                ReplayOffer = input.Offer;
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
        if (disposed || host) return;
        int tick = command.shotTick;
        if (AcceptOffer && ReplayOffer > 0) command.shotTick = -ReplayOffer;
        int length = output.Write(command,false,pin);
        command.shotTick = tick;
        if (paired) { proof.CopyTo(output.bytes,length); length += proof.Length; }
        Transmit(null, length);
    }

    public void Broadcast(Match game)
    {
        if (disposed || !host) return;
        game.Record();
        if (peers.Count == 0) return;
        int length = output.Write(game, ReplayOffer,pin,proof:true);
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
        if (paired && !host)
        {
            AcceptOffer = false;
            Send(new Command { seq = int.MaxValue, shotTick = int.MinValue });
        }
        disposed = true;
        socket.Dispose();
        peers.Clear();
    }
}
