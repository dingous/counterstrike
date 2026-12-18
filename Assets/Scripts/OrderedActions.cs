using System;
using UnityEngine;

// One Command instance per match/replay. The client sends the current pose
// and sequence, but repeats just one discrete action until its snapshot arrives.
public partial class Command
{
    struct ActionFrame
    {
        public int life, id, tick, shots;
        public bool reload, sent;
        public float created, range;
        public Vector3 origin, direction;
    }

    const int Capacity = 6;
    const float ActionLifetime = 1.0f;
    [NonSerialized] ActionFrame[] actions;
    [NonSerialized] Command wire;
    [NonSerialized] int head, count, acknowledged, loaded, observedShots;
    [NonSerialized] float noticeEnd;
    [NonSerialized] string notice;
    public string ActionNotice => Time.unscaledTime < noticeEnd ? notice : null;

    void Notify(string message)
    {
        notice = message;
        noticeEnd = Time.unscaledTime + 1.2f;
    }

    public void CaptureAction(Pilot player, bool reload)
    {
        if (count == Capacity)
        {
            Notify("Rede lenta • ação descartada");
            return;
        }
        actions ??= new ActionFrame[Capacity];
        if (count > 0 && actions[(head + count - 1) % Capacity].reload)
        {
            if (!reload) Notify("Aguardando recarga");
            return;
        }
        observedShots = player.shots;
        actions[(head + count++) % Capacity] = new ActionFrame {
            id = reload ? magazine : trigger, reload = reload, life = player.life,
            tick = shotTick, origin = shotLean, direction = aim, range = shotRange,
            created = Time.unscaledTime
        };
    }

    public void Observe(Pilot player, bool active)
    {
        if (player != null)
        {
            observedShots = player.shots;
            acknowledged = Math.Max(acknowledged,player.trigger);
        }
        if (count == 0) return;
        if (!active || player == null || player.hp <= 0 || player.life != actions[head].life)
        {
            count = 0;
            return;
        }
        ref var first = ref actions[head];
        // AFS2 echoes trigger and accepted shot totals. Reload has no serial
        // in the snapshot, so its authoritative active timer is the receipt.
        if (first.sent && (first.reload ? player.reload > 0 : acknowledged >= first.id))
        {
            if (first.reload) loaded = first.id;
            else if (observedShots <= first.shots) Notify("Tiro não confirmado");
            head = (head+1) % Capacity;
            count--;
        }
        if (player.reload > 0) count = 0;
        ExpireActions();
    }

    void ExpireActions()
    {
        if (count == 0 || Time.unscaledTime - actions[head].created < ActionLifetime) return;
        // Never replay a burst after a stall or assume a missed receipt was
        // a hit. Keep the stream of pose/heartbeat packets alive.
        count = 0;
        Notify("Rede lenta • ação sem confirmação");
    }

    public Command Ordered()
    {
        ExpireActions();
        wire ??= new Command();
        wire.seq = seq;
        wire.lean = lean;
        wire.baseline = baseline;
        wire.sight = sight;
        wire.paused = paused;
        wire.life = life;
        wire.trigger = acknowledged;
        wire.magazine = loaded;
        wire.shotTick = wire.shotLife = 0;
        wire.aim = wire.shotLean = Vector3.zero;
        wire.shotRange = 0;
        if (count == 0 || paused) return wire;
        ref var first = ref actions[head];
        if (first.life != life) return wire;
        if (!first.sent) first.shots = observedShots;
        first.sent = true;
        if (first.reload) wire.magazine = first.id;
        else
        {
            wire.trigger = first.id;
            wire.shotLife = first.life;
            wire.shotTick = first.tick;
            wire.shotLean = first.origin;
            wire.aim = first.direction;
            wire.shotRange = first.range;
        }
        return wire;
    }
}

#if UNITY_EDITOR
public sealed partial class Arena
{
    static void CheckImpairedLink()
    {
        // 100 command packets per direction, 50 ms steps, 100 ms outward and
        // 50 ms return. Drop 3% each way and replay stale packets out of order.
        var host = new Match { duel=true };
        var owner = host.Join(0);
        var remote = host.Join(1);
        var replica = new Match();
        var command = new Command { aim=Vector3.forward };
        var incoming = new Command();
        var sends = new Packet[100];
        var replies = new Packet[100];
        for (int t=0;t<103;t++)
        {
            int ack=t-1, sent=t-2;
            if (ack>=0 && ack<100 && ack!=8 && ack!=26 && ack!=51)
            {
                if (!replies[ack].Read(180,replica,replica.tick)) throw new InvalidOperationException("network snapshot "+ack);
                command.Observe(replica.Find(1),true);
            }
            if (t<100)
            {
                command.seq++;
                if (t==6 || t==24 || t==49)
                {
                    command.trigger++;
                    command.CaptureAction(replica.Find(1),false);
                }
                sends[t]=new Packet();
                sends[t].Write(command.Ordered());
            }
            if (sent>=0 && sent<100 && sent!=6 && sent!=24 && sent!=49)
            {
                sends[sent].Read(64,incoming);
                host.Apply(1,incoming);
                if (sent>0)
                {
                    sends[sent-1].Read(64,incoming);
                    host.Apply(1,incoming);
                }
            }
            host.Advance(.05f,null);
            if (t<100)
            {
                host.Record();
                replies[t]=new Packet();
                replies[t].Write(host);
                replies[t].Recipient(1);
            }
        }
        Check(remote.shots==3 && remote.ammo==14 && remote.score==1 &&
            replica.Find(1).shots==3 && replica.Find(1).score==1 && owner.taken==3,
            "150ms RTT and 3% loss each way, no duplicate damage");
    }

    static void CheckOrderedActions()
    {
        CheckImpairedLink();
        var match = new Match();
        var player = match.Join(0);
        player.ammo = 16;
        var cmd = new Command { seq = 1, trigger = 1, aim = Vector3.up };
        cmd.CaptureAction(player,false);
        cmd.magazine++;
        cmd.CaptureAction(player,true);
        match.Apply(0,cmd.Ordered());
        cmd.seq++;
        match.Apply(0,cmd.Ordered());
        Check(player.shots == 1 && player.ammo == 15 && player.reload == 0,
            "repeated shot before reload consumes one bullet");
        cmd.Observe(player,true);
        cmd.seq++;
        match.Apply(0,cmd.Ordered());
        Check(player.shots == 1 && player.reload > 0, "reload follows acknowledged shot");
        cmd.Observe(player,true);
        var guest = new Pilot();
        var queued = new Command { seq = 1, trigger = 1, aim = Vector3.right, shotTick = 2 };
        queued.CaptureAction(guest,false);
        queued.trigger++;
        queued.aim = Vector3.left;
        queued.shotTick++;
        queued.CaptureAction(guest,false);
        Check(queued.Ordered().aim == Vector3.right && queued.Ordered().shotTick == 2,
            "congested sender preserves original ray");
        guest.trigger = guest.shots = 1;
        queued.Observe(guest,true);
        Check(queued.Ordered().aim == Vector3.left && queued.Ordered().shotTick == 3,
            "acknowledgement releases next captured ray");
        guest.life++;
        queued.life++;
        queued.seq++;
        queued.Observe(guest,true);
        Check(queued.Ordered().trigger == 1 && queued.Ordered().seq == 2 && queued.Ordered().aim == Vector3.zero,
            "respawn drops stale shot and keeps heartbeat");
    }
}
#endif
