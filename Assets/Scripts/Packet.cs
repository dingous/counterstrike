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

    public int Write(Command c, bool cooperative = false, int pin = 0)
    {
        cursor = 0;
        Put(pin == 0 ? Magic : LocalMagic); Put(c.seq); Put(c.trigger);
        Put(cooperative ? ~c.magazine : c.magazine); Put(c.shotTick); Put(c.life);
        Put(c.lean); Put(c.shotLean); Put(c.aim);
        Put(cooperative && c.paused ? ~c.shotLife : c.shotLife);
        if (pin != 0)
        {
            Put(pin); Put(c.baseline); Put(c.shotRange); Put(c.sight);
        }
        return cursor;
    }
    const int LocalMagic = 0x33534641;
    public bool Read(int length, Command c, bool cooperative = false, int pin = 0)
    {
        cursor = 0;
        if (length != CommandSize+(pin==0 ? 0 : 16) || Get() != (pin==0 ? Magic : LocalMagic)) return false;
        c.seq = Get(); c.trigger = Get(); c.magazine = Get(); c.shotTick = Get(); c.life = Get();
        c.lean = Vector(); c.shotLean = Vector(); c.aim = Vector();
        c.shotLife = Get();
        c.paused=cooperative && c.shotLife<0;
        if (c.paused) c.shotLife=~c.shotLife;
        if ((c.magazine<0) != cooperative) return false;
        if (cooperative) c.magazine = ~c.magazine;
        if (pin != 0)
        {
            if (Get()!=pin) return false;
            c.baseline=Float(); c.shotRange=Float(); c.sight=Get();
            return c.seq>0 && c.trigger>=0 && c.shotTick>=0 && c.lean.sqrMagnitude<=100 &&
                c.shotLean.sqrMagnitude<=100 && c.aim.sqrMagnitude<=1.01f &&
                c.shotRange>=0 && c.shotRange<=10 && c.sight>=0 && c.sight<=2 &&
                (c.baseline==0 || c.baseline>=1 && c.baseline<=3);
        }
        return c.seq > 0 && c.lean.sqrMagnitude <= .177f;
    }

    public bool IsCoop(int length)
    {
        if (length < Header+PlayerSize) return false;
        cursor = Header+PlayerSize-4;
        int flag = Get();
        return flag>=0 && (flag & Coop.Flag)!=0;
    }

    // The last duel snapshot no longer needs the host's trigger count.
    // Bit 30 marks an optional six-digit invitation in that field. Keep
    // winner, tick and the AFS2 layout intact for the relay and older clients.
    const int Invitation = 1 << 30;
    const int Reconnecting = 1 << 29, Abandoned = 1 << 28;
    public bool SupportsProof { get; private set; }
    const int ProofFlag = 1 << 27;
    public int Offer { get; private set; }
    public int Write(Match m, int offer = 0, int pin = 0, bool proof = false)
    {
        cursor = 0;
        Put(pin==0 ? Magic : LocalMagic); Put(0); Put(m.tick); Put(m.winner); Put(m.players.Count);
        if (pin!=0) Put(pin);
        foreach (var p in m.players)
        {
            Put(p.id); Put(p.station); Put(p.hp); Put(p.ammo); Put(p.score); Put(p.hits); Put(p.shots);
            Put(p.taken); Put(p.attacker); Put(p.loss); Put(p.victim); Put(p.dealt); Put(p.remaining);
            Put(p.life); Put(p.reload); Put(p.respawn); Put(p.pos);
            // Host trigger counts are nonnegative. Reserve the sign bit for
            // the private duel flag without changing the AFS2 frame length.
            int trigger = p.trigger;
            if (p.id==0 && m.coop!=null) trigger=m.coop.Encode();
            if (p.id == 0 && m.duel)
            {
                if (m.Over && offer >= 100000 && offer <= 999999)
                    trigger = Invitation | offer;
                if (proof && !m.Over) trigger |= ProofFlag;
                if (m.abandoned) trigger = Abandoned;
                else if (!m.Over && m.duelPaused) trigger |= Reconnecting;
                trigger |= int.MinValue;
            }
            Put(trigger);
            if (pin!=0) { Put(p.baseline); Put(p.sight); }
        }
        return cursor;
    }
    // Only four bytes change per recipient.
    public void Recipient(int id) { cursor = 4; Put(id); }

    // Decode into spare storage so invalid frames never mutate the displayed game.
    public bool Read(int length, Match m, int lastTick, int pin = 0)
    {
        cursor = 0;
        if (length < Header || Get()!=(pin==0 ? Magic : LocalMagic)) return false;
        m.you = Get(); m.tick = Get(); m.winner = Get();
        int count = Get();
        if (m.tick <= lastTick || m.you <= 0 || count < 1 || count > 8 ||
            length != Header + count * PlayerSize + (pin==0 ? 0 : 4+count*8)) return false;
        if (pin!=0 && (Get()!=pin || count!=2)) return false;
        m.spatial = pin!=0;
        var previousCoop = m.coop;
        m.coop = null;
        while (m.players.Count < count) m.players.Add(new Pilot());
        if (m.players.Count > count) m.players.RemoveRange(count,m.players.Count-count);
        int stations = 0;
        m.duel = m.duelPaused = m.abandoned = false;
        SupportsProof = false;
        Offer = 0;
        for (int i=0; i<count; i++)
        {
            var p = m.players[i];
            p.id=Get(); p.station=Get(); p.hp=Get(); p.ammo=Get(); p.score=Get(); p.hits=Get(); p.shots=Get();
            p.taken=Get(); p.attacker=Get(); p.loss=Get(); p.victim=Get(); p.dealt=Get(); p.remaining=Get();
            p.life=Get(); p.reload=Float(); p.respawn=Float(); p.pos=Vector(); p.trigger=Get();
            if (m.spatial)
            {
                p.baseline=Float(); p.sight=Get();
                if (p.id<0 || p.trigger<0 || p.sight<0 || p.sight>2 ||
                    !(p.baseline==0 || p.baseline>=1 && p.baseline<=3)) return false;
            }
            else if (p.id==0 && p.trigger>=0 && (p.trigger & Coop.Flag)!=0)
            {
                m.coop=Coop.Decode(p.trigger,previousCoop);
                if (m.coop==null) return false;
                p.trigger=0;
            }
            if (p.id == 0 && p.trigger < 0) { m.duel = true; p.trigger &= int.MaxValue; }
            if (p.id == 0 && m.duel)
            {
                SupportsProof = !m.Over && (p.trigger & ProofFlag) != 0;
                p.trigger &= ~ProofFlag;
                m.duelPaused = !m.Over && (p.trigger & Reconnecting) != 0;
                m.abandoned = m.Over && p.trigger == Abandoned;
                p.trigger &= ~(Reconnecting | Abandoned);
            }
            if (p.id == 0 && m.duel && m.Over && (p.trigger & Invitation) != 0)
            {
                Offer = p.trigger & ~Invitation;
                if (Offer < 100000 || Offer > 999999) return false;
                p.trigger = 0;
            }
            if (p.station<0 || p.station>7 || (stations & (1<<p.station))!=0 ||
                p.hp<0 || p.hp>100 || p.ammo<0 || p.ammo>17 || !(p.pos.sqrMagnitude<(m.spatial ? 101 : 25)) ||
                !(Mathf.Abs(p.reload)<2) || !(Mathf.Abs(p.respawn)<3)) return false;
            for (int j=0; j<i; j++) if (m.players[j].id == p.id) return false;
            stations |= 1<<p.station;
        }
        if (m.coop!=null && (m.Find(-1)==null || m.Find(-2)==null)) return false;
        return m.Find(0)!=null && (!m.duel || count <= 2) && m.Find(m.you)!=null && (!m.Over || m.Find(m.winner)!=null);
    }
}
