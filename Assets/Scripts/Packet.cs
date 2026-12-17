using System;
using UnityEngine;

// Fixed-size little-endian fields. A single buffer is reused per direction.
// Commands and authoritative snapshots have different lengths and cannot mix.
public sealed class Packet
{
    public readonly byte[] bytes = new byte[1024];
    const int Magic = 0x32534641;
    const int Header = 20, PlayerSize = 80, CommandSize = 64;
    int cursor;

    void Put(int n)
    {
        bytes[cursor++] = (byte)n;
        bytes[cursor++] = (byte)(n >> 8);
        bytes[cursor++] = (byte)(n >> 16);
        bytes[cursor++] = (byte)(n >> 24);
    }
    int Get()
    {
        int i = cursor;
        cursor += 4;
        return bytes[i] | bytes[i+1]<<8 | bytes[i+2]<<16 | bytes[i+3]<<24;
    }
    void Put(float v) => Put(BitConverter.SingleToInt32Bits(v));
    float Float() => BitConverter.Int32BitsToSingle(Get());
    void Put(Vector3 v) { Put(v.x); Put(v.y); Put(v.z); }
    Vector3 Vector() => new Vector3(Float(),Float(),Float());

    public int Write(Command c)
    {
        cursor = 0;
        Put(Magic); Put(c.seq); Put(c.trigger); Put(c.magazine); Put(c.shotTick); Put(c.life);
        Put(c.lean); Put(c.shotLean); Put(c.aim);
        Put(c.shotLife);
        return cursor;
    }
    public bool Read(int length, Command c)
    {
        cursor = 0;
        if (length != CommandSize || Get() != Magic) return false;
        c.seq = Get(); c.trigger = Get(); c.magazine = Get(); c.shotTick = Get(); c.life = Get();
        c.lean = Vector(); c.shotLean = Vector(); c.aim = Vector();
        c.shotLife = Get();
        return c.seq > 0 && c.lean.sqrMagnitude <= .177f;
    }

    // The last duel snapshot no longer needs the host's trigger count.
    // Bit 30 marks an optional six-digit invitation in that field. Keep
    // winner, tick and the AFS2 layout intact for the relay and older clients.
    const int Invitation = 1 << 30;
    public int Offer { get; private set; }
    public int Write(Match m, int offer = 0)
    {
        cursor = 0;
        Put(Magic); Put(0); Put(m.tick); Put(m.winner); Put(m.players.Count);
        foreach (var p in m.players)
        {
            Put(p.id); Put(p.station); Put(p.hp); Put(p.ammo); Put(p.score); Put(p.hits); Put(p.shots);
            Put(p.taken); Put(p.attacker); Put(p.loss); Put(p.victim); Put(p.dealt); Put(p.remaining);
            Put(p.life); Put(p.reload); Put(p.respawn); Put(p.pos);
            // Host trigger counts are nonnegative. Reserve the sign bit for
            // the private duel flag without changing the AFS2 frame length.
            int trigger = p.trigger;
            if (p.id == 0 && m.duel)
            {
                if (m.Over && offer >= 100000 && offer <= 999999)
                    trigger = Invitation | offer;
                trigger |= int.MinValue;
            }
            Put(trigger);
        }
        return cursor;
    }
    // Only four bytes change per recipient.
    public void Recipient(int id) { cursor = 4; Put(id); }

    // Decode into spare storage so invalid frames never mutate the displayed game.
    public bool Read(int length, Match m, int lastTick)
    {
        cursor = 0;
        if (length < Header || Get()!=Magic) return false;
        m.you = Get(); m.tick = Get(); m.winner = Get();
        int count = Get();
        if (m.tick <= lastTick || m.you <= 0 || count < 1 || count > 8 ||
            length != Header + count * PlayerSize) return false;
        while (m.players.Count < count) m.players.Add(new Pilot());
        if (m.players.Count > count) m.players.RemoveRange(count,m.players.Count-count);
        int stations = 0;
        m.duel = false;
        Offer = 0;
        for (int i=0; i<count; i++)
        {
            var p = m.players[i];
            p.id=Get(); p.station=Get(); p.hp=Get(); p.ammo=Get(); p.score=Get(); p.hits=Get(); p.shots=Get();
            p.taken=Get(); p.attacker=Get(); p.loss=Get(); p.victim=Get(); p.dealt=Get(); p.remaining=Get();
            p.life=Get(); p.reload=Float(); p.respawn=Float(); p.pos=Vector(); p.trigger=Get();
            if (p.id == 0 && p.trigger < 0) { m.duel = true; p.trigger &= int.MaxValue; }
            if (p.id == 0 && m.duel && m.Over && (p.trigger & Invitation) != 0)
            {
                Offer = p.trigger & ~Invitation;
                if (Offer < 100000 || Offer > 999999) return false;
                p.trigger = 0;
            }
            if (p.station<0 || p.station>7 || (stations & (1<<p.station))!=0 ||
                p.hp<0 || p.hp>100 || p.ammo<0 || p.ammo>17 || !(p.pos.sqrMagnitude<25) ||
                !(Mathf.Abs(p.reload)<2) || !(Mathf.Abs(p.respawn)<3)) return false;
            for (int j=0; j<i; j++) if (m.players[j].id == p.id) return false;
            stations |= 1<<p.station;
        }
        return (!m.duel || count <= 2) && m.Find(m.you)!=null && (!m.Over || m.Find(m.winner)!=null);
    }
}
