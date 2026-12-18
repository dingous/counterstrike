using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// Small SignalR JSON client. Direct WebSocket transport, no negotiation or URL credentials.
public sealed class OnlineRoom : IDisposable
{
    const string Endpoint = "wss://www.dingous.com.br/hubs/game/first-shoot";
    const string Separator = "\u001e";
    const string Open = "{\"type\":1,\"target\":\"Open\",\"arguments\":[\"";
    const string Frame = "{\"type\":1,\"target\":\"Frame\",\"arguments\":[\"";
    const string ExitMessage = "{\"type\":1,\"target\":\"Exit\",\"arguments\":[]}";
    const string Handshake = "{\"protocol\":\"json\",\"version\":1}";
    [Serializable] public class Payload
    {
        public string code, token, data, reason;
        public int id;
        public bool mixed;
    }
    [Serializable] class Message
    {
        public int type = 0;
        public string target = null, error = null;
        public Payload[] arguments = null;
    }

    readonly ConcurrentQueue<Payload> messages = new ConcurrentQueue<Payload>();
    readonly SemaphoreSlim pending = new SemaphoreSlim(0, 1);
    readonly CancellationTokenSource shutdown = new CancellationTokenSource();
    readonly Packet incoming = new Packet(), outgoing = new Packet();
    readonly Command command = new Command();
    Match spare = new Match();
    string latest;
    volatile bool closing, connected;
    volatile string failure;
    volatile Payload seat;
    public bool Connected => connected;
    public string Error => failure;
    public string Code => seat?.code;
    public int Id => seat?.id ?? -1;
    public bool Mixed => seat != null && seat.mixed;
    public bool DuelHost { get; }
    public bool Cooperative { get; }
    public int ReplayOffer { get; internal set; }
    public bool OpponentLeft { get; private set; }

    public OnlineRoom(int mode, string code)
    {
        Cooperative = mode == 17 || mode == 18;
        if (Cooperative) mode = mode == 17 ? 8 : 9;
        if (mode == 9 && (code == null || code.Length != 6 || code.Trim('0','1','2','3','4','5','6','7','8','9').Length != 0))
            throw new ArgumentException("Informe os seis números da sala.");
        DuelHost = mode == 13;
        string kind = mode == 7 || DuelHost ? "host" : mode == 8 ? "mixed" : mode == 9 ? "join" : "quick";
        string number = mode == 9 ? code : "";
        _ = Task.Run(() => Run(kind, number));
    }

    async Task Run(string kind, string code)
    {
        var clock = Stopwatch.StartNew();
        long deadline = 10000;
        while (!closing && failure == null)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
            try
            {
                using var ws = new ClientWebSocket();
                stop.CancelAfter(6000);
                await ws.ConnectAsync(new Uri(Endpoint), stop.Token);
                await Write(ws, Handshake, stop.Token);
                var last = seat;
                string args = last == null ? kind + "\",\"" + code + "\",\"" :
                    "resume\",\"" + last.code + "\",\"" + last.token;
                await Write(ws, Open + args + "\"]}", stop.Token);
                var read = Receive(ws, stop);
                var send = SendLoop(ws, stop.Token);
                await Task.WhenAny(read, send);
                stop.Cancel();
                await Task.WhenAll(read, send);
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is WebSocketException ||
                ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                // A broken transport is resumable. Server-side rejections are final.
            }
            catch (Exception) { failure = "Não foi possível iniciar a conexão online."; }
            finally
            {
                if (connected) deadline = clock.ElapsedMilliseconds + 11000;
                connected = false;
                Interlocked.Exchange(ref latest, null);
            }
            if (closing || failure != null) return;
            if (clock.ElapsedMilliseconds >= deadline || seat == null)
            {
                failure = "Dingous indisponível. Tente novamente ou escolha Wi-Fi.";
                return;
            }
            await Task.Delay(500);
        }
    }

    async Task Receive(ClientWebSocket ws, CancellationTokenSource stop)
    {
        byte[] buffer = new byte[4096];
        int used = 0;
        bool handshake = true;
        while (!stop.IsCancellationRequested)
        {
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer, used, buffer.Length-used), stop.Token);
            if (result.MessageType != WebSocketMessageType.Text) return;
            int end = used + result.Count, start = 0;
            for (int i = used; i < end; i++)
            {
                if (buffer[i] != 30) continue;
                var msg = JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(buffer, start, i-start));
                start = i+1;
                if (msg == null || !string.IsNullOrEmpty(msg.error) || msg.type == 7) return;
                if (handshake) { handshake = false; continue; }
                if (connected) stop.CancelAfter(6000);
                if (msg.type == 6) continue;
                if (msg.type != 1 || msg.arguments == null || msg.arguments.Length != 1) return;
                var item = msg.arguments[0];
                switch (msg.target)
                {
                    case "Room":
                        if (string.IsNullOrEmpty(item.token) || string.IsNullOrEmpty(item.code) ||
                            (seat != null && (item.id != seat.id || item.code != seat.code))) return;
                        seat = item;
                        connected = true;
                        stop.CancelAfter(6000);
                        break;
                    case "Fail":
                        failure = string.IsNullOrEmpty(item.reason) ? "Sala indisponível." : item.reason;
                        return;
                    case "Left":
                    case "Data":
                        if (!connected && msg.target == "Data") continue;
                        if (messages.Count >= 256) return;
                        messages.Enqueue(item);
                        break;
                }
            }
            used = end-start;
            if (used == buffer.Length) return;
            if (used > 0 && start > 0) Buffer.BlockCopy(buffer, start, buffer, 0, used);
        }
    }

    static Task Write(ClientWebSocket ws, string body, CancellationToken stop) =>
        ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(body + Separator)), WebSocketMessageType.Text, true, stop);

    async Task SendLoop(ClientWebSocket ws, CancellationToken stop)
    {
        while (!closing)
        {
            await pending.WaitAsync(2000, stop);
            if (closing) break;
            var data = Interlocked.Exchange(ref latest, null);
            await Write(ws, data == null ? "{\"type\":6}" : Frame + data + "\"]}", stop);
        }
        await Write(ws, ExitMessage, stop);
        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", stop);
    }

    // Command.Ordered repeats the oldest outstanding action even when a
    // newer pose supersedes the pending frame. Snapshots remain replaceable.
    void Queue(int length)
    {
        if (!connected || closing) return;
        Interlocked.Exchange(ref latest, Convert.ToBase64String(outgoing.bytes, 0, length));
        if (pending.CurrentCount == 0) pending.Release();
    }
    public void Send(Command input) => Queue(outgoing.Write(input,Cooperative));
    public void Broadcast(Match game)
    {
        game.Record();
        Queue(outgoing.Write(game, ReplayOffer));
    }

    // The relay seals the old lobby once it sees a winner. A new private
    // lobby waits for a specific replay acknowledgement, never a normal join.
    internal int ReplayGuest(int previousCode)
    {
        for (int i = 0; i < 64 && messages.TryDequeue(out var item); i++)
        {
            if (item.id <= 0 || string.IsNullOrEmpty(item.data)) continue;
            if (Convert.TryFromBase64String(item.data, incoming.bytes, out int length) &&
                incoming.Read(length, command) && command.shotTick == -previousCode)
                return item.id;
        }
        return 0;
    }

    public void Poll(ref Match game, ref float lastUpdate)
    {
        for (int i = 0; i < 64 && messages.TryDequeue(out var item); i++)
        {
            if (string.IsNullOrEmpty(item.data))
            {
                if (Id == 0 && item.id > 0 && game.duel && game.Over && game.Find(item.id) != null)
                    OpponentLeft = true;
                if (Id == 0 && item.id > 0 && !game.Over)
                {
                    game.LeavePlayer(item.id);
                    if (game.abandoned) OpponentLeft = true;
                }
                continue;
            }
            if (!Convert.TryFromBase64String(item.data, incoming.bytes, out int length)) continue;
            if (Id == 0)
            {
                if (item.id > 0 && incoming.Read(length, command,Cooperative) && command.shotTick >= 0)
                    game.Apply(item.id, command);
            }
            else if (item.id == 0)
            {
                incoming.Recipient(Id);
                if (incoming.IsCoop(length) != Cooperative)
                {
                    failure = Cooperative ? "O código não é de uma sala cooperativa." :
                        "Entre pelo modo Cooperativo com este código.";
                    return;
                }
                if (!incoming.Read(length, spare, game.tick))
                {
                    if (spare.duel && spare.players.Count == 2 && spare.Find(Id) == null)
                        failure = "Duelo 1×1 lotado. Peça outro código.";
                    continue;
                }
                (game, spare) = (spare, game);
                ReplayOffer = incoming.Offer;
                lastUpdate = Time.time;
            }
        }
    }

    public void Dispose()
    {
        if (closing) return;
        closing = true;
        if (pending.CurrentCount == 0) pending.Release();
        shutdown.CancelAfter(750);
    }
}
