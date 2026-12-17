using UnityEngine;

public sealed partial class Arena
{
    static readonly Color Cyan = new Color32(54,245,226,255);
    static readonly Color Red = new Color32(255,130,105,255);
    static readonly Color Dark = new Color32(10,20,30,226);
    GUIStyle type;
    float scale;

    void Panel(Rect rect, Color color, float radius = 12)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius * scale);
    }

    void Caption(Rect rect, string text, int size, Color color)
    {
        type ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        type.fontSize = Mathf.RoundToInt(scale * size);
        type.normal.textColor = color;
        GUI.Label(rect, text, type);
    }

    bool Button(Rect rect, string text, Color fill, Color ink, int size = 20, float radius = 12)
    {
        if (rect.Contains(Event.current.mousePosition) && GUIUtility.hotControl != 0)
            fill = Color.Lerp(fill, Color.white, .35f);
        Panel(rect, fill, radius);
        Caption(rect, text, size, ink);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    void OnGUI()
    {
        if (exploring) { DrawLoot(); return; }
        if (game == null && online == null)
        {
            Menu.Draw(view.Ready, view.Status, error, Begin, view.Room, Time.unscaledTime - scanStarted, discovery, Dual);
            return;
        }
        var area = Screen.safeArea;
        float s = scale = Mathf.Min(area.width/1000f, area.height/540f);
        if (s <= 0) return;
        float left = area.xMin, top = Screen.height - area.yMax, right = area.xMax, bottom = top + area.height;
        float x = Screen.width * .5f, y = Screen.height * .5f;
        Rect Center(float w, float h, float offset) => new Rect(x-w*s/2,y+offset*s-h*s/2,w*s,h*s);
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
        ImpactFX.Draw(death, Mathf.Max(0, (hurt-.5f)/.45f), kick);
        if (Button(new Rect(right-306*s,top+14*s,176*s,52*s),music ? "MÚSICA ON" : "MÚSICA OFF",Dark,Color.white,17))
        {
            music = !music;
            PlayerPrefs.SetInt("DefeatMusic",music ? 1 : 0);
            if (!music) defeat.Stop();
        }
        if (Button(new Rect(right-118*s,top+14*s,104*s,52*s),"SAIR",Dark,Color.white))
        {
            Leave();
            return;
        }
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
            Panel(Center(460,410,0),Dark);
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
            Panel(Center(750,78,0),Dark);
            Caption(Center(750,78,0),WaitingOnline ? "Reconectando à sala…" :
                me == null ? "Conectando a " + address :
                !view.Ready ? view.Status : OutsideRoom ? "PAUSA  •  Volte à posição inicial." :
                "PAUSA  •  Estabilize a câmera para recuperar a profundidade.",20,Color.white);
            return;
        }
        var info = new Rect(left+14*s,top+14*s,298*s,52*s);
        Panel(info,Dark);
        Caption(new Rect(info.x,info.y,info.width,27*s),address + "   /   " + me.Name,17,Cyan);
        Caption(new Rect(info.x,info.y+26*s,info.width,24*s),view.Room.FloorStatus,15,Color.white);
        DrawLaser(right, top, x, y, s);
        var score = new Rect(x-144*s,top+14*s,288*s,52*s);
        Panel(score,Dark);
        Caption(score,$"BAIXAS   {me.score} / 5     •     {game.players.Count} EM JOGO",18,Color.white);
        if (game.players.Count == 1)
        {
            Panel(Center(440,62,0),Dark);
            Caption(Center(440,62,0),online != null && !quick ? "Compartilhe o código  " + online.Code :
                "Aguardando outro jogador…",23,Cyan);
            return;
        }

        foreach (var p in game.players)
        {
            if (p == me || p.hp <= 0 || !actors.TryGetValue(p.id,out var actor)) continue;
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
            if (tag.yMin < top+68*s) continue;
            Panel(tag,Dark,5);
            Caption(tag,p.Name,16,tint);
            Panel(new Rect(tag.x,tag.yMax-3*s,tag.width*p.hp/100f,3*s),tint,1);
        }
        var vitals = new Rect(left+16*s,bottom-92*s,208*s,74*s);
        Panel(vitals,Dark);
        Caption(vitals,"VIDA    " + hp,25,hp<=34 ? Red : Color.white);
        Panel(new Rect(vitals.x+12*s,vitals.yMax-12*s,184*s*hp/100f,5*s),hp<=34 ? Red : Cyan,2);
        var ammo = new Rect(right-365*s,bottom-92*s,186*s,74*s);
        if (Button(ammo,me.reload>0 ? "RECARREGANDO" : $"{me.ammo} / 17\nRECARREGAR",Dark,Cyan,18)) Reload();
        var fire = new Rect(right-156*s,bottom-163*s,138*s,138*s);
        Panel(fire,me.reload>0 ? Color.gray : kick>0 ? Color.white : Red,69);
        Caption(fire,"TIRO",29,Dark);
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 &&
            (Event.current.mousePosition-fire.center).sqrMagnitude <= fire.width*fire.width*.25f)
        {
            Fire();
            Event.current.Use();
        }
        bool blocked = game.cover != null && game.cover.BlockedUntil > Time.unscaledTime;
        if (blocked)
        {
            Panel(Center(240,36,-54),Dark);
            Caption(Center(240,36,-54),"TIRO BLOQUEADO",18,Red);
        }
        Color reticle = blocked ? Red : marker>0 ? Cyan : Color.white;
        for (int i=0; i<4; i++)
        {
            Vector2 delta = (i % 2 == 0 ? Vector2.right : Vector2.up) * ((i<2 ? 1 : -1)*(11+kick*9)*s);
            var bar = Center(i%2==0 ? 10 : 3,i%2==0 ? 3 : 10,0);
            bar.position += delta;
            Panel(new Rect(bar.x-s,bar.y-s,bar.width+2*s,bar.height+2*s),Dark,2);
            Panel(bar,reticle,1);
        }
        Panel(Center(4,4,0),reticle,2);
        if (marker>0)
        {
            var banner = Center(412,40,64);
            Panel(banner,Dark);
            Caption(banner,hitText,19,Cyan);
        }
        if (hurt>0)
        {
            var banner = Center(350,40,110);
            Panel(banner,Dark);
            Caption(banner,damageText,19,Red);
        }
        DrawLoot();
    }
}
