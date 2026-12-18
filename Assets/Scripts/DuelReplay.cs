using UnityEngine;

public sealed partial class Arena
{
    bool replayWanted;
    OnlineRoom replayRoom;
    Match replayState;
    float replaySend, replayUpdate, replayDeadline;
    string replayError;
    readonly Command replayAck = new Command { seq = 1 };

    int Invitation => online?.ReplayOffer ?? lan?.ReplayOffer ?? 0;
    bool PartnerGone => online != null ? online.OpponentLeft || online.Error != null :
        lan == null || lan.OpponentLeft || client && Time.time - lastUpdate > 7f;

    void DrawReplay(CombatLayout layout)
    {
        string status = replayError;
        if (status == null && replayRoom == null && PartnerGone) status = "O rival saiu da sala.";
        if (status == null)
        {
            if (!replayWanted && Button(layout.Center(320,58,60),"REVANCHE",Color.white,Dark))
                RequestReplay();
            status = replayWanted ? client ? "Aguardando o anfitrião…" : "Aguardando o rival…"
                : client && Invitation != 0 ? "O rival pediu revanche." : "A revanche troca os lados.";
            if (replayRoom != null && client) status = "Entrando na nova sala…";
            else if (replayRoom != null && replayRoom.Connected)
                status = "Nova sala " + replayRoom.Code + "  •  aguardando o rival";
        }
        Caption(layout.Center(420,56,-12),status,19,Color.white);
    }

    void RequestReplay()
    {
        if (game == null || game.abandoned || !game.duel || !game.Over || replayWanted || PartnerGone ||
            replayError != null || game.players.Count != 2) return;
        replayWanted = true;
        replayDeadline = Time.unscaledTime + 60f;
        if (client)
        {
            if (lan != null) lan.AcceptOffer = true;
        }
        else if (online != null) replayRoom = new OnlineRoom(13,null);
        else lan.ReplayOffer = Random.Range(100000,1000000);
        nextSync = 0;
    }

    void CloseReplay()
    {
        replayRoom?.Dispose();
        replayRoom = null;
        replayState = null;
        replayWanted = false;
        replayError = null;
        replayUpdate = replaySend = 0;
        if (online != null) online.ReplayOffer = 0;
        if (lan == null) return;
        lan.ReplayOffer = lan.AcceptedSeq = 0;
        lan.AcceptOffer = false;
    }

    Match NextDuel(int peerId, int seq)
    {
        // Recreate players and the lag compensation ring. Keep monotonic UDP
        // ticks and command sequence numbers so delayed packets are harmless.
        var next = new Match { duel=true, tick=lan == null ? 0 : game.tick, dirty=true };
        var host = next.Join(0);
        var guest = next.Join(peerId);
        host.station = game.Find(0).station == 0 ? 4 : 0;
        guest.station = 4 - host.station;
        host.pos = host.Home;
        guest.pos = guest.Home;
        guest.seq = seq;
        return next;
    }

    void CommitReplay(Match next)
    {
        if (replayRoom != null)
        {
            online.Dispose();
            online = replayRoom;
            replayRoom = null;
            address = "SALA " + online.Code;
        }
        CloseReplay();
        CloseLoot();
        effects.Stop();
        defeat.Stop();
        ResetDuelLog();
        game = next;
        input = new Command { seq = lan != null ? input.seq : 1 };
        kick = marker = hurt = nextSync = nextFire = hits = taken = 0;
        ClearDamageNumbers();
        hitText = damageText = null;
        hp = 100;
        deathStart = -100;
        lastUpdate = Time.time;
    }

    void UpdateReplay()
    {
        if (!replayWanted) return;
        if (lan != null)
        {
            if (client && !game.Over) { CommitReplay(game); return; }
            if (!client && lan.AcceptedSeq > 0)
            {
                int guest = game.players[0].id == 0 ? game.players[1].id : game.players[0].id;
                CommitReplay(NextDuel(guest,lan.AcceptedSeq));
                return;
            }
        }
        else if (online != null)
        {
            if (client && replayRoom == null && Invitation > 0)
            {
                replayRoom = new OnlineRoom(9,Invitation.ToString("D6"));
                replayState = new Match();
                replayAck.shotTick = -int.Parse(online.Code);
            }
            if (replayRoom != null && replayRoom.Connected)
            {
                if (client)
                {
                    replayRoom.Poll(ref replayState,ref replayUpdate);
                    if (replayState.duel && replayState.you > 0 && replayState.players.Count == 2)
                    {
                        CommitReplay(replayState);
                        return;
                    }
                    if (Time.unscaledTime >= replaySend)
                    {
                        replaySend = Time.unscaledTime + .2f;
                        replayRoom.Send(replayAck);
                    }
                }
                else
                {
                    if (Invitation == 0)
                    {
                        online.ReplayOffer = int.Parse(replayRoom.Code);
                        nextSync = 0;
                    }
                    int guest = replayRoom.ReplayGuest(int.Parse(online.Code));
                    if (guest > 0) { CommitReplay(NextDuel(guest,0)); return; }
                }
            }
        }
        if (replayRoom?.Error != null || Time.unscaledTime > replayDeadline ||
            (replayRoom == null || !client) && PartnerGone)
        {
            CloseReplay();
            replayError = "Revanche indisponível. Volte ao menu.";
        }
    }
}
