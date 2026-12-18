using UnityEngine;

public partial class Match
{
    public bool duelPaused, abandoned;

    public void LeavePlayer(int id)
    {
        var gone = Find(id);
        if (gone == null || id <= 0 || Over) return;
        if (!duel) { players.Remove(gone); return; }
        // Retain the original pair and their actual scores for the result.
        winner = 0;
        abandoned = dirty = true;
        duelPaused = false;
    }

    public void CheckGuest(float now, bool remote)
    {
        if (!duel || Over || players.Count != 2) return;
        var guest = players[0].id == 0 ? players[1] : players[0];
        float age = now - guest.seen;
        if (age >= (remote ? 18f : 6f)) { LeavePlayer(guest.id); return; }
        bool wait = age > 1.5f;
        if (wait != duelPaused) dirty = true;
        duelPaused = wait;
    }
}

public sealed partial class Arena
{
    struct Exchange
    {
        public int shooter, shots, damage, hp;
        public float at;
        public bool gap;
    }
    readonly Exchange[] exchanges = new Exchange[4];
    readonly int[] previousShots = new int[2], previousHits = new int[2];
    int exchangeCount;
    bool reviewing;
    float duelStart, lostSince = -1;
    bool DuelWaiting => game?.duel == true && !game.Over &&
        (game.duelPaused || client && Time.time-lastUpdate > 1.5f || online != null && !online.Connected);

    void ResetDuelLog()
    {
        exchangeCount = 0;
        reviewing = false;
        previousShots[0] = previousShots[1] = previousHits[0] = previousHits[1] = 0;
        duelStart = Time.unscaledTime;
        lostSince = -1;
    }

    void UpdateDuelConnection()
    {
        if (!game.duel || game.Over) return;
        if (!client && (online == null || online.Connected)) game.CheckGuest(Time.time,online != null);
        if (!DuelWaiting) lostSince = -1;
        else if (lostSince < 0) lostSince = Time.unscaledTime;
    }

    void ObserveDuel(Pilot me)
    {
        if (game.players.Count != 2) return;
        foreach (var p in game.players)
        {
            int slot = p == me ? 0 : 1;
            int shots = p.shots - previousShots[slot];
            int hits = p.hits - previousHits[slot];
            previousShots[slot] = p.shots;
            previousHits[slot] = p.hits;
            if (shots <= 0) continue;
            exchanges[exchangeCount++ % exchanges.Length] = new Exchange {
                shooter=p.id, shots=p.shots, damage=hits == 1 ? p.dealt : 0,
                hp=p.remaining, at=Time.unscaledTime-duelStart, gap=shots!=1 || hits<0 || hits>1
            };
        }
    }

    bool DrawDuelOverlay(CombatLayout l)
    {
        Rect Box(float w,float h,float dy=0) => l.Center(w,h,dy);
        if (DuelWaiting)
        {
            float window = online == null ? (client ? 5.5f : 4.5f) : 12;
            int seconds = Mathf.Max(0,Mathf.CeilToInt(window - (Time.unscaledTime-lostSince)));
            Panel(Box(480,152),Dark);
            Caption(Box(454,54,-31),seconds>0 ? "RECONECTANDO  •  ~"+seconds+" s" : "VERIFICANDO A SALA",24,Cyan);
            Caption(Box(448,64,29),"Duelo pausado. Aguarde o retorno da conexão ou toque em Sair.",18,Color.white);
            return true;
        }
        if (!game.Over) return false;
        Panel(Box(492,420),Dark);
        if (reviewing)
        {
            Caption(Box(460,48,-175),"ÚLTIMOS DISPAROS",25,Cyan);
            Caption(Box(460,44,-133),"Tempo local da confirmação  •  dano  •  vida restante",16,Color.white);
            if (exchangeCount == 0) Caption(Box(440,100),"Revisão indisponível.",22,Color.white);
            int row=0;
            for(int i=Mathf.Max(0,exchangeCount-4);i<exchangeCount;i++,row++)
            {
                var e = exchanges[i%4];
                bool mine = e.shooter == game.you;
                float y=-81+row*48;
                var color = mine ? Cyan : Red;
                Caption(Box(460,38,y),$"{e.at:0.0}s   {(mine ? "Você  →  Rival" : "Rival  →  Você")}    "+
                    (e.gap ? "Dados parciais" : e.damage>0 ? $"−{e.damage}   •   {e.hp} PV" : "Sem dano"),19,color);
                if (!e.gap && e.damage>0)
                {
                    var bar=Box(400,4,y+21);
                    Panel(bar,Color.gray,0);
                    bar.width*=Mathf.Clamp01(e.hp/100f);
                    if (bar.width>0) Panel(bar,color,0);
                }
            }
            Caption(Box(460,36,107),"Cobertura e latência exata indisponíveis.",16,Color.white);
            if (Button(Box(346,56,161),"VOLTAR AO RESULTADO",Cyan,Dark)) reviewing=false;
            return true;
        }
        var minePilot = game.Find(game.you);
        var rival = game.players.Count!=2 ? null : game.players[0]==minePilot ? game.players[1] : game.players[0];
        Caption(Box(450,48,-171),game.abandoned ? "DUELO ENCERRADO" :
            game.winner==game.you ? "VITÓRIA" : "DERROTA",29,Cyan);
        Caption(Box(460,38,-123),$"Você   {minePilot?.score}   ×   {rival?.score}   Rival",22,Color.white);
        if (Button(Box(346,50,-77),"REVER DISPAROS",Dark,Cyan)) reviewing=true;
        if (game.abandoned)
            Caption(Box(450,70,10),"O rival saiu ou perdeu a conexão. A vaga foi fechada.",20,Color.white);
        else DrawReplay(l);
        if (Button(Box(346,58,148),"VOLTAR AO MENU",Cyan,Dark)) Leave();
        return true;
    }
}
