using UnityEngine;

public sealed partial class Arena
{
    static readonly Color Cyan = new Color32(54,245,226,255);
    static readonly Color Red = new Color32(255,130,105,255);
    static readonly Color Dark = new Color32(10,20,30,226);
    GUIStyle type;
    float scale;
    readonly EcoView ecoView = new EcoView();
    float fireFeedbackUntil;
    string attackSide;

    // Use the known virtual attacker when the damage is received. Do not
    // track it afterwards, or expose the position of an occluded opponent.
    string DamageDirection(int id)
    {
        var enemy = game.Find(id);
        if (enemy == null || !actors.TryGetValue(id,out var actor) || !actor.gameObject.activeInHierarchy ||
            (game.cover != null && !game.cover.Visible(enemy))) return null;
        var lens = view.Cam.transform;
        var delta = Vector3.ProjectOnPlane(actor.position-lens.position,Vector3.up);
        var forward = Vector3.ProjectOnPlane(lens.forward,Vector3.up);
        if (delta.sqrMagnitude < .01f || forward.sqrMagnitude < .01f) return null;
        float angle = Vector3.SignedAngle(forward,delta,Vector3.up);
        if (Mathf.Abs(angle) < 45) return "FRENTE";
        if (Mathf.Abs(angle) > 135) return "ATRÁS";
        return angle < 0 ? "< ESQUERDA" : "DIREITA >";
    }

    void Panel(Rect rect, Color color, float radius = 12)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius * scale);
    }

    void Caption(Rect rect, string text, int size, Color color)
    {
        type ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        type.fontSize = Mathf.RoundToInt(scale * size);
        type.normal.textColor = color;
        GUI.Label(rect, text, type);
    }

    bool Button(Rect rect, string text, Color fill, Color ink, int size = 20, float radius = Menu.ButtonRadius)
    {
        if (rect.Contains(Event.current.mousePosition) && GUIUtility.hotControl != 0)
            fill = Color.Lerp(fill, Color.white, .35f);
        Panel(rect, fill, radius);
        Caption(rect, text, size, ink);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    void DrawEcoReady(CombatLayout layout)
    {
        Panel(layout.Center(510,376,14),Dark);
        Caption(layout.Center(482,46,-135),"OPERAÇÃO ECO   •   90 s",28,Cyan);
        Caption(layout.Center(470,70,-70),"Proteja o transmissor. Acerte o bot durante o aviso para interromper o ataque.",21,Color.white);
        Caption(layout.Center(460,42,-2),"PULSO   •   Veja pegadas por 3 s.",19,Cyan);
        Caption(layout.Center(460,42,42),"ESCUDO   •   Bloqueie um impacto em 5 s.",19,Color.white);
        Caption(layout.Center(480,40,85),game.cover?.UsesDepth == true ?
            "Fique parado. Você ganha energia a cada 15 s." :
            "Só piso, sem cobertura real. Fique parado.",17,Red);
        if (Button(layout.Center(438,66,144),"INICIAR MISSÃO",Cyan,Dark)) StartEco();
    }

    void DrawEcoResult(CombatLayout layout, EcoMission eco)
    {
        Panel(layout.Center(510,392,14),Dark);
        Caption(layout.Center(488,54,-138),eco.won ? "TRANSMISSOR PROTEGIDO" :
            "TRANSMISSOR PERDIDO",27,eco.won ? Cyan : Red);
        Caption(layout.Center(482,46,-84),
            $"INTEGRIDADE   {eco.integrity}/3     •     {Mathf.FloorToInt(EcoMission.Duration-eco.remaining)} s",20,Color.white);
        Caption(layout.Center(482,42,-35),
            $"Interrupções   {eco.interruptions}     •     Bloqueios   {eco.blocks}",19,Cyan);
        Caption(layout.Center(470,64,20),eco.integrity == 3 ?
            "Defesa perfeita. O transmissor ficou intacto." : eco.blocks == 0 ?
            "Ative o escudo durante o aviso para bloquear um impacto." :
            "Acerte o atacante durante o aviso para poupar energia.",18,Color.white);
        if (Button(layout.Center(438,60,94),"JOGAR DE NOVO",Cyan,Dark)) ReplayEco();
        else if (Button(layout.Center(438,60,164),"VOLTAR AO MENU",Color.white,Dark)) Leave();
    }

    void OnGUI()
    {
        if (game?.eco == null) ecoView.Clear();
        if (Menu.Options) { DrawOptions(); return; }
        var layout = new CombatLayout(Screen.safeArea, Screen.height, leftHand);
        float s = scale = layout.Scale;
        if (s <= 0) return;
        if (DrawSpatial(layout)) return;
        if (exploring) { DrawLoot(layout); return; }
        if (game == null && online == null)
        {
            Menu.Draw(view.Ready, view.Status, error, Begin, view.Room, Time.unscaledTime - scanStarted, discovery, Dual, FloorOnly);
            return;
        }
        float left = layout.Safe.xMin, right = layout.Safe.xMax;
        float x = Screen.width * .5f, y = Screen.height * .5f;
        Rect Center(float w, float h, float offset) => layout.Center(w,h,offset);
        if (game == null)
        {
            Panel(Center(490,160,0),Dark);
            Caption(Center(460,58,-35),"Conectando ao Dingous…",24,Cyan);
            if (Button(Center(260,56,34),"CANCELAR",Cyan,Dark)) Leave();
            return;
        }
        var me = game.Find(game.you);
        float elapsed = Time.unscaledTime - deathStart;
        bool dying = me != null && me.hp == 0 && (!game.Over || elapsed < Pilot.ReturnDelay);
        float death = dying ? Mathf.Clamp(elapsed / Pilot.ReturnDelay,.001f,1) : 0;
        ImpactFX.Draw(blood && !reduceMotion ? death : 0,
            !blood ? 0 : reduceMotion ? (hurt>0 ? .22f : 0) : Mathf.Max(0, (hurt-.5f)/.45f),
            reduceMotion ? 0 : kick, view.Cam, LeftShot ? offhand : weapon);
        if (Button(layout.Music,music ? "MÚSICA ON" : "MÚSICA OFF",Dark,Color.white,17))
        {
            music = !music;
            PlayerPrefs.SetInt("DefeatMusic",music ? 1 : 0);
            if (!music) defeat.Stop();
        }
        if (Button(layout.Exit,"SAIR",Dark,Color.white))
        {
            Leave();
            return;
        }
        if (game.duel && !dying && DrawDuelOverlay(layout)) return;
        var eco = game.eco;
        var coop = game.coop;
        if (eco?.done == true) { DrawEcoResult(layout,eco); return; }
        if (eco?.paused == true && CanPlay) { DrawEcoReady(layout); return; }
        if (coop != null && game.Over)
        {
            bool won = game.winner == 0;
            Panel(Center(494,366,14),Dark);
            Caption(Center(470,58,-114),won ? "VITÓRIA DA EQUIPE" : "MISSÃO PERDIDA",29,won ? Cyan : Red);
            Caption(Center(454,48,-52),$"ONDA   {coop.wave}/{Coop.Waves}     •     BOTS   {coop.kills}/{Coop.Goal}",21,Color.white);
            Caption(Center(454,42,-3),$"Mortes da equipe   {coop.losses}/{Coop.MaxLosses}",20,Red);
            Caption(Center(454,50,50),$"Suas eliminações   {me?.score ?? 0}",20,Cyan);
            if (Button(Center(398,64,130),"VOLTAR AO MENU",Cyan,Dark)) Leave();
            return;
        }
        if (coop?.waiting == true && !WaitingOnline && online != null)
        {
            Panel(Center(496,252,10),Dark);
            Caption(Center(462,40,-74),NeedsFloor ? "MOSTRE O CHÃO" : OutOfHeight ?
                "AJUSTE A ALTURA DO CELULAR" : "AGUARDANDO ALIADO",21,Color.white);
            Caption(Center(462,58,-18),"SALA   " + online.Code,35,Cyan);
            Caption(Center(462,86,63),"Compartilhe o código. Cada aliado entra em Cooperativo. Mostrem o chão e mirem só nos soldados.",19,Color.white);
            return;
        }
        if (!game.Over && !dying && Button(layout.Effects,effects.Enabled ? "SOM ON" : "SOM OFF",
            Dark,effects.Enabled ? Cyan : Color.white,17)) effects.Toggle();
        if (dying)
        {
            Panel(Center(464,128,0),Dark);
            Caption(Center(440,50,-22),damageText,29,Red);
            Caption(Center(440,42,25),game.Over ? "FIM DA PARTIDA" :
                $"Retorno em {Mathf.Max(0,me.respawn):0.0} s",21,Color.white);
            return;
        }
        if (game.Over)
        {
            Panel(Center(460,400,6),Dark);
            var winner = game.Find(game.winner);
            if (winner == me && marker > 0) Caption(Center(440,32,-222),hitText,20,Cyan);
            Caption(Center(440,60,-158),me == winner ? "VITÓRIA" : (winner?.Name ?? "Rival") + " venceu",34,Cyan);
            int row = 0;
            foreach (var p in game.players)
                Caption(Center(390,28,-106+row++*28),$"{p.Name}{(p == me ? "   (você)" : "")}     /     {p.score} de 5",20,p==me ? Cyan : Color.white);
            if (Button(Center(320,58,155),"VOLTAR AO MENU",Cyan,Dark)) Leave();
            return;
        }
        if (me == null || !CanPlay)
        {
            var message = Center(layout.Compact ? 520 : 750,88,0);
            Panel(message,Dark);
            Caption(message,WaitingOnline ? "Reconectando à sala…" :
                me == null ? "Conectando a " + address :
                !view.Ready ? view.Status : NeedsFloor ? "Mostre o chão até o AR reconhecer o piso." :
                OutOfHeight ? "Mantenha a câmera entre 1,22 e 2,06 m do chão." :
                "PAUSA  •  Estabilize a câmera para recuperar a profundidade.",20,Color.white);
            return;
        }
        var score = layout.Score;
        if (eco != null)
        {
            ecoView.leftHand = leftHand;
            ecoView.depth = game.cover?.UsesDepth == true ? view.Room : null;
            ecoView.Draw(eco,view.Cam,ecoTransmitter,actors,layout.Safe);
        }
        else
        {
            var info = layout.Info;
            Panel(info,Dark);
            Caption(new Rect(info.x,info.y,info.width,info.height/2),
                game.spatial ? "PRESENCIAL   /   "+me.Name : address + "   /   " + me.Name,17,Cyan);
            bool protectedDrone = game.spatial && game.players.Count==2 &&
                (game.players[0]==me ? game.players[1] : game.players[0]).sight==2;
            Caption(new Rect(info.x,info.center.y,info.width,info.height/2),
                protectedDrone ? "SEU DRONE TEM COBERTURA" : game.spatial ? "PRESENCIAL   •   BETA" :
                coop != null ? "ALIADOS   •   SEM FOGO AMIGO" :
                online != null || lan != null ? "ARENA VIRTUAL" : view.Room.FloorStatus,15,Color.white);
            Panel(score,Dark);
            if (coop != null)
                Caption(score,$"ONDA  {coop.wave}/{Coop.Waves}    •    BOTS  {coop.kills}/{Coop.Goal}\nMORTES DA EQUIPE  {coop.losses}/{Coop.MaxLosses}",17,Color.white);
            else
                Caption(score,$"BAIXAS   {me.score} / 5     •     {game.players.Count} EM JOGO",18,Color.white);
        }
        DrawLaser(layout.Laser, x, y, s);
        if (game.players.Count == 1)
        {
            Panel(Center(440,62,0),Dark);
            Caption(Center(440,62,0),online != null && !quick ? "Compartilhe o código  " + online.Code :
                "Aguardando outro jogador…",23,Cyan);
            return;
        }

        foreach (var p in game.players)
        {
            if (p == me || p.hp <= 0 || !actors.TryGetValue(p.id,out var actor) || !actor.gameObject.activeInHierarchy) continue;
            if (game.cover != null && !game.cover.Visible(p)) continue;
            var at = view.Cam.WorldToScreenPoint(actor.position + Vector3.up*(p.id < 0 ? .25f : .32f));
            var tint = p.id < 0 ? Red : Cyan;
            if (at.z <= 0 || at.x < left || at.x > right)
            {
                bool west = at.x < x ^ at.z < 0;
                Caption(new Rect(west ? left : right-60*s,y-24*s,60*s,48*s),west ? "<" : ">",36,tint);
                continue;
            }
            var tag = new Rect(at.x-44*s,Screen.height-at.y-28*s,88*s,27*s);
            if (tag.yMin < score.yMax || tag.yMax > layout.Health.yMin ||
                tag.Overlaps(layout.Laser) || tag.Overlaps(layout.Effects) ||
                tag.Overlaps(layout.Fire) || tag.Overlaps(layout.Pickup)) continue;
            tag.x = Mathf.Clamp(tag.x,left,right-tag.width);
            bool threat = eco?.attacker == p.id;
            Panel(tag,threat ? Red : Dark,5);
            Caption(tag,threat ? "!  " + p.Name : coop != null && p.id >= 0 ? "ALIADO" : p.Name,16,threat ? Dark : tint);
            Panel(new Rect(tag.x,tag.yMax-3*s,tag.width*p.hp/100f,3*s),tint,1);
        }
        if (eco == null)
        {
            var vitals = layout.Health;
            Panel(vitals,Dark);
            Caption(vitals,"VIDA    " + hp,25,hp<=34 ? Red : Color.white);
            Panel(new Rect(vitals.x+12*s,vitals.yMax-12*s,(vitals.width-24*s)*hp/100f,5*s),hp<=34 ? Red : Cyan,2);
        }
        var ammo = layout.Ammo;
        string ammoLabel = me.reload>0 ? "RECARREGANDO" :
            Dual ? $"{me.ammo} / 17  •  DUPLA\nRECARREGAR" : $"{me.ammo} / 17\nRECARREGAR";
        if (Button(ammo,ammoLabel,Dark,Cyan,18)) Reload();
        var fire = layout.Fire;
        bool feedback = Time.unscaledTime < fireFeedbackUntil;
        Panel(fire,me.reload>0 ? Color.gray : !reduceMotion && feedback ? Color.white : Red,fire.width/(2*s));
        Caption(fire,feedback ? "• TIRO •" : "TIRO",feedback ? 25 : 29,Dark);
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            (Event.current.mousePosition-fire.center).sqrMagnitude <= fire.width*fire.width*.25f)
        {
            int previous = input.trigger;
            Fire();
            if (input.trigger != previous) fireFeedbackUntil = Time.unscaledTime + .16f;
            Event.current.Use();
        }
        bool blocked = game.spatial && Time.unscaledTime < spatialBlockedUntil ||
            game.cover != null && game.cover.BlockedUntil > Time.unscaledTime;
        string notice = input?.ActionNotice;
        if (blocked || !string.IsNullOrEmpty(notice))
        {
            var message = Center(400,40,-86);
            Panel(message,Dark);
            Caption(message,!string.IsNullOrEmpty(notice) ? notice :
                game.spatial ? "COBERTURA" : "TIRO BLOQUEADO",18,Red);
        }
        Color reticle = blocked ? Red : marker>0 ? Cyan : Color.white;
        for (int i=0; i<4; i++)
        {
            Vector2 delta = (i % 2 == 0 ? Vector2.right : Vector2.up) * ((i<2 ? 1 : -1)*(11+(reduceMotion ? 0 : kick*9))*s);
            var bar = new Rect(0,0,(i%2==0 ? 10 : 3)*s,(i%2==0 ? 3 : 10)*s);
            bar.center = new Vector2(x,y);
            bar.position += delta;
            Panel(new Rect(bar.x-s,bar.y-s,bar.width+2*s,bar.height+2*s),Dark,2);
            Panel(bar,reticle,1);
        }
        Panel(new Rect(x-2*s,y-2*s,4*s,4*s),reticle,2);
        if (marker>0)
        {
            var banner = Center(412,40,64);
            Panel(banner,Dark);
            Caption(banner,hitText,19,Cyan);
        }
        if (hurt>0)
        {
            var banner = Center(410,40,110);
            Panel(banner,Dark);
            if (attackSide == null) Caption(banner,damageText,19,Red);
            else
            {
                Caption(new Rect(banner.x,banner.y,282*s,banner.height),damageText,17,Red);
                Caption(new Rect(banner.x+282*s,banner.y,128*s,banner.height),attackSide,16,Color.white);
            }
        }
        if (eco == null) DrawLoot(layout);
    }
}
