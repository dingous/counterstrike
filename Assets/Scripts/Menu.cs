using System;
using UnityEngine;

public static class Menu
{
    public const float ButtonRadius = 16f;
    static readonly Color Ice = new Color32(54, 245, 226, 255);
    static readonly Color Coral = new Color32(255, 130, 105, 255);
    static readonly Color Ink = new Color32(10, 20, 30, 255);
    static readonly Color Card = new Color32(29, 45, 59, 248);
    static readonly Color Soft = new Color32(196, 215, 227, 255);
    static readonly Color Slate = new Color32(47, 67, 83, 255);
    static string ip = "";
    static string code = "";
    static string selectedIp;
    static string pressedIp;
    static bool lanTab;
    enum Page { Home, Training, Spatial, Online, Coop, Duel, Free, Mixed }
    static Page page;
    static bool hideOldError;
    static bool Competitive => page == Page.Duel || page == Page.Free || page == Page.Mixed;
    public static bool SearchingLan => page == Page.Spatial || lanTab && Competitive;
    static Texture2D logo;
    static bool credits;
    static bool privacy;
    public static bool Options;
    static GUIStyle label, field;
    static float scale, left, top;
    static bool portrait;
    static Rect reticle;

    // The scan crosshair follows the optical centre even with asymmetric insets.
    static void Layout(Rect safe, Vector2 centre, bool hard)
    {
        portrait = safe.height > safe.width;
        float width = portrait ? 694 : 1120, height = portrait ? 1180 : 600;
        var anchor = hard ? centre : safe.center;
        float usableWidth = safe.width - 2 * Mathf.Abs(anchor.x - safe.center.x);
        float usableHeight = safe.height - 2 * Mathf.Abs(anchor.y - safe.center.y);
        scale = Mathf.Min(usableWidth / width, usableHeight / height);
        left = anchor.x - width * scale * .5f;
        top = anchor.y - height * scale * .5f;
        reticle = Box(width * .5f - 18, height * .5f - 18, 36, 36);
    }

    // Scale coordinates in the safe area, keeping font rasterization at native resolution.
    static Rect Box(float x, float y, float w, float h) =>
        new Rect(left + x * scale, top + y * scale, w * scale, h * scale);

    // Dedicated room controls below the mode title or to its right.
    static Rect Net(float x, float y, float w, float h) =>
        portrait ? Box(24 + x, 402 + y * 1.44f, w, h * 1.44f) : Box(450 + x, 116 + y, w, h);

    static void Navigate(Page destination)
    {
        GUI.FocusControl(null);
        page = destination;
        if (page == Page.Spatial || page == Page.Coop || page == Page.Online)
            lanTab = page == Page.Spatial;
        hideOldError = true;
        selectedIp = pressedIp = null;
    }

    static bool Matches(Lan.Room room) => room.Spatial ? page == Page.Spatial : room.Duel ? page == Page.Duel :
        room.Hybrid ? page == Page.Mixed : page == Page.Free;

    static void Fill(Rect rect, Color color, float radius = 0)
    {
#if UNITY_EDITOR
        if (checking) { CheckBounds(rect); return; }
#endif
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill,
            true, 0, color, 0, radius * scale);
    }

    static void Text(Rect rect, string value, int size, Color color,
        bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
    {
#if UNITY_EDITOR
        if (checking) { CheckLeaf(rect); return; }
#endif
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt((portrait ? size + 3 : size) * scale));
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.normal.textColor = color;
        label.alignment = align;
        if (!string.IsNullOrEmpty(value))
        {
            content.text = value;
            while (label.fontSize > 1 && label.CalcHeight(content, rect.width) > rect.height)
                label.fontSize--;
            GUI.Label(rect, content, label);
        }
    }

    static readonly GUIContent content = new GUIContent();

    static bool Button(Rect rect, string value, bool enabled, Color tint)
    {
#if UNITY_EDITOR
        if (checking) { CheckLeaf(rect); return false; }
#endif
        bool previous = GUI.enabled;
        GUI.enabled = enabled && previous;
        bool over = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var color = enabled ? tint : (Color)new Color32(59, 76, 86, 255);
        if (over) color = Color.Lerp(color, GUIUtility.hotControl != 0 ? Ink : Color.white, .22f);
        Fill(rect, color, ButtonRadius);
        Text(rect, value, 22, enabled ? Ink : Soft, true, TextAnchor.MiddleCenter);
        bool hit = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.enabled = previous;
        return hit;
    }

    static void Tab(Rect rect, string name, bool local)
    {
#if UNITY_EDITOR
        if (checking) { CheckLeaf(rect); return; }
#endif
        bool active = lanTab == local;
        bool pressed = GUIUtility.hotControl != 0 && rect.Contains(Event.current.mousePosition);
        Fill(rect, active ? Ice : pressed ? Slate : Ink, ButtonRadius);
        Text(rect, name, 20, active ? Ink : Soft, true, TextAnchor.MiddleCenter);
        if (!GUI.Button(rect, GUIContent.none, GUIStyle.none) || active) return;
        GUI.FocusControl(null);
        lanTab = local;
    }

    // Keep the same host selected when a different room expires or joins.
    static string BrowseRooms(Lan.Discovery discovery, bool ready)
    {
        var rooms = discovery?.Rooms;
        // Keep control ordering stable while someone types a manual address.
        int count = 0, index = 0;
        if (rooms != null)
            for (int i = 0; i < rooms.Count; i++)
            {
                if (!Matches(rooms[i])) continue;
                if (rooms[i].Ip == selectedIp) index = count;
                count++;
            }
        if (Button(Net(24, 82, 64, 64), "<", count > 1, Soft))
            index = (index + count - 1) % count;
        if (Button(Net(558, 82, 64, 64), ">", count > 1, Soft))
            index = (index + 1) % count;
        var join = Net(98, 82, 450, 64);
#if UNITY_EDITOR
        if (checking) { CheckLeaf(join); return null; }
#endif
        Lan.Room room = null;
        if (count > 0)
            for (int i = 0, match = 0; i < rooms.Count; i++)
                if (Matches(rooms[i]) && match++ == index) { room = rooms[i]; break; }
        selectedIp = room?.Ip;
        if (Event.current.type == EventType.MouseDown && join.Contains(Event.current.mousePosition))
            pressedIp = selectedIp;
        bool hit = Button(join, "", ready && room != null, Ice);
        if (room == null)
        {
            bool unavailable = discovery != null && discovery.Unavailable;
            Fill(join, Ink, ButtonRadius);
            Text(Net(98, 85, 450, 29), unavailable ? "Busca indisponível" : "Buscando salas no Wi-Fi…",
                20, unavailable ? Coral : Soft, true, TextAnchor.MiddleCenter);
            Text(Net(98, 114, 450, 28), "Você também pode entrar pelo IP", 17, Soft, false, TextAnchor.MiddleCenter);
            return null;
        }
        string kind = room.Spatial ? "PRESENCIAL" : room.Duel ? "1x1" : room.Hybrid ? "HÍBRIDO" : "PVP";
        var color = ready ? Ink : Soft;
        Text(Net(98, 85, 450, 29), $"ENTRAR   •   {kind}   •   {room.Players}/{(room.Duel || room.Spatial ? 2 : 8)}", 21, color, true, TextAnchor.MiddleCenter);
        Text(Net(98, 114, 450, 28), $"Sala {index + 1} de {count}    /    {room.Ip}", 17, color, false, TextAnchor.MiddleCenter);
        return hit && pressedIp == selectedIp ? selectedIp : null;
    }

    static void EntryField()
    {
        var rect = Net(24, 258, 366, 62);
#if UNITY_EDITOR
        if (checking) { CheckLeaf(rect); return; }
#endif
        string control = lanTab ? "HostIPv4" : "RoomCode";
        string value = lanTab ? ip : code;
        string hint = lanTab ? "IP manual do anfitrião" : "Código de 6 dígitos";
        field.fontSize = Mathf.RoundToInt((portrait ? 27 : 24) * scale);
        field.padding.left = Mathf.RoundToInt(16 * scale);
        field.padding.right = Mathf.RoundToInt(10 * scale);
        GUI.SetNextControlName(control);
        string edited = GUI.TextField(rect, value, lanTab ? 15 : 6, field);
        if (lanTab) ip = edited;
        else if (edited != code)
        {
            // Preserve leading zeroes and accept only the relay's ASCII digits.
            code = "";
            foreach (char c in edited)
                if (c >= '0' && c <= '9' && code.Length < 6) code += c;
        }
        if (edited.Length == 0 && GUI.GetNameOfFocusedControl() != control)
            Text(Net(40, 258, 340, 62), hint, 21, Soft);
    }

    public static void Draw(bool ready, string status, string error, Action<int, string> start,
        RoomDepth room, float scanTime, Lan.Discovery discovery, bool dual, bool floorOnly)
    {
        var safe = Screen.safeArea;
        safe.y = Screen.height - safe.yMax;
        Layout(safe, new Vector2(Screen.width * .5f, Screen.height * .5f), room.Running);
        if (scale <= 0) return;
        label ??= new GUIStyle { wordWrap = true, clipping = TextClipping.Clip };
        field ??= new GUIStyle(GUI.skin.textField)
        {
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            fixedHeight = 0
        };
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color32(5, 14, 24, room.Running ? (byte)50 : (byte)205));
        logo ??= Resources.Load<Texture2D>("FirstShootAR");
        if (!room.Running && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            if (privacy || credits) privacy = credits = false;
            else if (page != Page.Home) Navigate(Competitive ? Page.Online : Page.Home);
            Event.current.Use();
        }
        DrawContent(ready, ready && !room.Running ? "CÂMERA AR PRONTA" : status,
            hideOldError ? null : error, start, room.Running, room.Fresh || floorOnly,
            floorOnly ? "SÓ PISO" : room.Reading, scanTime, discovery, dual, room.FloorReady, floorOnly);
    }

    static void Title(Rect title)
    {
#if UNITY_EDITOR
        if (checking) { CheckLeaf(title); return; }
#endif
        // The 3:1 artwork has generous vertical margins. Keep its centre 60% at 5:1.
        if (logo)
            GUI.DrawTextureWithTexCoords(title, logo, new Rect(0, .2f, 1, .6f));
        else
            Text(title, Application.productName, 44, Color.white, true);
    }

    static void DrawContent(bool ready, string status, string error, Action<int, string> start,
        bool hard, bool mapped, string reading, float scanTime, Lan.Discovery discovery, bool dual,
        bool floorReady = true, bool floorOnly = false)
    {
        if (hard) Fill(portrait ? Box(16,4,662,388) : Box(16,6,1088,244),Card,16);
        Title(portrait ? Box(122, 8, 450, 90) : Box(24, 13, 450, 90));
        Text(portrait ? Box(32,100,630,64) : Box(494, 18, 598, 80), status, 21,
            ready ? Ice : Coral, true, portrait ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight);

        if (hard)
        {
            bool canMap = ready && mapped && floorReady;
            Color signal = canMap ? Ice : Coral;
#if UNITY_EDITOR
            if (checking) CheckLeaf(reticle);
#endif
            Fill(new Rect(reticle.x,reticle.center.y-2*scale,reticle.width,4*scale),signal);
            Fill(new Rect(reticle.center.x-2*scale,reticle.y,4*scale,reticle.height),signal);
            var distance = portrait ? Box(237,632,220,64) : Box(466,342,188,54);
            Fill(distance,Card,14);
            Text(distance,mapped ? reading : "BUSCANDO",21,signal,true,TextAnchor.MiddleCenter);
            Text(portrait ? Box(38,174,618,56) : Box(34,110,1030,55),
                floorOnly ? "TREINO   /   MAPEAR PISO" : "MAPEAMENTO AUTOMÁTICO",31,Ice,true);
            Text(portrait ? Box(38,236,618,144) : Box(34,171,1030,66),
                "Mostre o chão e o espaço à frente. A partida começa sozinha. Para ampliar o mapa, mostre as passagens. Pare de mirar ao caminhar.",22,Color.white);
            Fill(portrait ? Box(24,906,646,250) : Box(24,442,1072,136),Card,20);
            Text(portrait ? Box(48,926,598,94) : Box(45,451,1030,49),!ready ? status :
                !floorReady ? "Incline o celular para baixo e mostre uma área ampla do chão." : !mapped ?
                (scanTime > 10 ? "Sem profundidade. Confira a luz e a compatibilidade com ARCore Depth." :
                "Lendo distâncias… mova o celular devagar.") :
                error ?? (floorOnly ? "Sem profundidade. Treino só com piso, sem cobertura real." :
                "Chão detectado. Mostre um pouco mais de espaço livre à frente."),21,
                canMap && error == null ? Ice : Coral,true,TextAnchor.MiddleCenter);
            if (Button(portrait ? Box(48,1040,184,90) : Box(44,505,320,60),"VOLTAR",true,Soft)) start(6,null);
            Text(portrait ? Box(246,1040,400,90) : Box(380,505,696,60),
                floorOnly ? "TREINO SEM COBERTURA" : "BUSCANDO ESPAÇO…",22,signal,true,TextAnchor.MiddleCenter);
            return;
        }
        if (privacy || credits)
        {
            Fill(portrait ? Box(24,170,646,986) : Box(24,116,1072,462),Card,20);
            Text(portrait ? Box(48,190,598,64) : Box(54,136,1012,52),
                privacy ? "CÂMERA E PRIVACIDADE" : "PERSONAGENS E MOVIMENTOS",28,Ice,true);
            Text(portrait ? Box(48,266,598,646) : Box(54,190,1012,246),privacy ?
                "O jogo usa a câmera para posicionar adversários. Não grava nem envia imagens. O Google processa dados do ARCore conforme sua Política de Privacidade.\n\n" +
                "O anfitrião controla a partida e confirma os acertos. No modo online, o Dingous retransmite movimentos, disparos e placar por conexões criptografadas (WSS).\n\n" +
                "O Wi-Fi local exibe o IP da sala e não usa criptografia. No presencial, os celulares trocam posições relativas, distância A–B, visibilidade e dados de tiro, sem enviar o mapa. Use uma rede de confiança." :
                "Military Soldier — BAMEN   /   Military Tactical Suit — DanlyVostok\n" +
                "Meshy • Quick Walk, Casual Walk e Lower Weapon Look Raise\n" +
                "Modelos CC BY 4.0 adaptados a um esqueleto comum.\n\n" +
                "Universal Animation Library — Quaternius (CC0)\nGlock-17 — rg.royalgaming1 via Meshy (CC0)",21,Soft);
            if (Button(portrait ? Box(48,936,368,86) : Box(54,452,310,74),privacy ? "POLÍTICA DO JOGO" : "FONTES",true,Ice))
                Application.OpenURL(privacy ? "https://www.dingous.com.br/Games/CapivaraWorld/first-shoot-ar-privacidade.html" :
                    "https://github.com/cktang88/3d-fps/blob/a419182a64e71af864233a0122cf9914eec34ec0/README.md#credits--licences");
            if (Button(portrait ? Box(430,936,216,86) : Box(384,452,272,74),privacy ? "ARCORE" : "CC BY 4.0",true,Ice))
                Application.OpenURL(privacy ? "https://support.google.com/ar?p=how-google-play-services-for-ar-handles-your-data" :
                    "https://creativecommons.org/licenses/by/4.0/");
            if (Button(portrait ? Box(48,1038,598,86) : Box(780,452,286,74),"VOLTAR",true,Coral))
                credits = privacy = false;
            return;
        }

        int choice = -1;
        string target = null;
        string guidance = "Escolha um modo. Jogue em uma área livre e mire apenas em alvos virtuais.";
        if (page == Page.Home)
        {
            Text(portrait ? Box(26,174,642,54) : Box(28,108,1064,40),
                "ESCOLHA O MODO", 23, Color.white, true);
            ModeTile(0, Page.Training, "01", "TREINO SOLO", "Bots, AR HARD e Operação Eco", Ice);
            ModeTile(1, Page.Spatial, "02", "PRESENCIAL   •   BETA", "Mesmo local • Wi-Fi e ARCore Depth", Coral);
            ModeTile(2, Page.Online, "03", "ONLINE", "À distância • 1x1, PvP e híbrido", Ice);
            ModeTile(3, Page.Coop, "04", "COOPERATIVO", "Online • 2 a 6 aliados contra bots", Coral);
            if (Button(portrait ? Box(24,912,646,80) : Box(24,427,454,76),
                dual ? "EXPLORAR   •   GLOCK DUPLA EQUIPADA" : "EXPLORAR E PEGAR ARMAS",ready,Soft)) choice = 11;
            if (Button(portrait ? Box(24,1006,185,76) : Box(494,427,184,76),
                "AJUSTES",true,Ice)) Options = true;
            if (Button(portrait ? Box(221,1006,248,76) : Box(690,427,210,76),
                "PRIVACIDADE",true,Soft)) privacy = true;
            if (Button(portrait ? Box(481,1006,189,76) : Box(912,427,184,76),
                "CRÉDITOS",true,Soft)) credits = true;
            if (dual) guidance = "Glock dupla equipada. As mãos alternam os disparos e dividem 17 tiros por recarga.";
        }
        else
        {
            bool training = page == Page.Training, duel = page == Page.Duel, mixed = page == Page.Mixed;
            bool spatial = page == Page.Spatial, coop = page == Page.Coop, online = page == Page.Online;
            string name = spatial ? "PRESENCIAL" : coop ? "COOPERATIVO" : online ? "ONLINE" :
                training ? "TREINO SOLO" : duel ? "DUELO 1x1" : mixed ? "HÍBRIDO" : "PVP LIVRE";
            string summary = training ? "Sozinho contra até 3 bots. O mapa é criado conforme você mostra o ambiente." :
                spatial ? "Dois jogadores no mesmo espaço. Marquem os mesmos pontos A e B no chão, separados por 1 a 3 m." :
                online ? "Joguem de casas diferentes na mesma arena virtual. As paredes da casa não bloqueiam os tiros." :
                coop ? "Internet e chão visível. De 2 a 6 aliados contra três ondas de bots. A equipe perde na quarta morte." :
                duel ? "Só dois jogadores. Um cria a sala e o outro entra para o duelo." :
                mixed ? "Até seis jogadores e dois bots. Mostre o chão para posicionar os bots." :
                "Até oito jogadores, sem bots. Vença ao conseguir cinco eliminações.";
            var tint = duel || mixed || spatial || coop ? Coral : Ice;
            Fill(portrait ? Box(24,174,646,210) : Box(24,116,410,338),Card,20);
            Text(portrait ? Box(48,185,598,70) : Box(50,144,358,65),name,35,tint,true);
            Text(portrait ? Box(48,262,598,100) : Box(50,222,358,190),summary,24,Color.white);
            Fill(Net(0,0,646,338),Card,20);
            bool subpage = Competitive;
            if (online)
            {
                if (Button(Net(24,14,598,62),"DUELO 1x1",true,Coral)) Navigate(Page.Duel);
                Text(Net(24,78,598,36),"Você e um amigo, sem bots.",20,Soft,false,TextAnchor.MiddleCenter);
                if (Button(Net(24,120,598,62),"PVP LIVRE",true,Ice)) Navigate(Page.Free);
                Text(Net(24,184,598,36),"Até 8 jogadores em sala ou partida rápida.",20,Soft,false,TextAnchor.MiddleCenter);
                if (Button(Net(24,226,598,62),"HÍBRIDO",true,Soft)) Navigate(Page.Mixed);
                Text(Net(24,290,598,36),"Até 6 jogadores e 2 bots, todos contra todos.",20,Soft,false,TextAnchor.MiddleCenter);
                guidance = "Escolha a disputa. Para jogar sem internet, abra a aba Wi-Fi local no modo escolhido.";
            }
            else if (training)
            {
                if (Button(Net(24,14,598,62),"TREINO AUTOMÁTICO",ready,Ice)) choice = 0;
                Text(Net(24,78,598,36),"Sem profundidade, só o piso é detectado.",20,Soft,false,TextAnchor.MiddleCenter);
                if (Button(Net(24,120,598,62),"OPERAÇÃO ECO   •   90 s",ready,Coral)) choice = 14;
                Text(Net(24,184,598,36),"Proteja o transmissor com pulso e escudo.",20,Soft,false,TextAnchor.MiddleCenter);
                if (Button(Net(24,226,598,62),"AR HARD",ready,Soft)) choice = 4;
                Text(Net(24,290,598,36),"Coberturas reais. Requer ARCore Depth.",20,Soft,false,TextAnchor.MiddleCenter);
                guidance = "Mostre o chão e depois a área à frente. Fique parado durante o combate.";
            }
            else
            {
                if (spatial || coop)
                    Text(Net(24,14,598,56),spatial ? "WI-FI PRIVADO   •   EXIGE ARCORE DEPTH" :
                        "ONLINE   •   MISSÃO EM EQUIPE",20,Ice,true,TextAnchor.MiddleCenter);
                else
                {
                    Tab(Net(24,14,292,56), "ONLINE", false);
                    Tab(Net(328,14,294,56), "WI-FI LOCAL", true);
                }
                if (lanTab)
                {
                    target = BrowseRooms(discovery,ready);
                    if (target != null) choice = spatial ? 16 : 2;
                    guidance = spatial ? "Usem o mesmo Wi-Fi e PIN. Fiquem parados e mirem só no drone ao lado do rival." :
                        "Conectem os celulares à mesma rede Wi-Fi. Toque na sala encontrada ou digite o IP.";
                }
                else
                {
                    if (page == Page.Free)
                    {
                        if (Button(Net(24,82,598,64), "PARTIDA RÁPIDA", ready, Ice)) choice = 10;
                    }
                    else
                        Text(Net(24,82,598,64), "Crie a sala e compartilhe o código de seis dígitos.",21,
                            Soft,false,TextAnchor.MiddleCenter);
                    guidance = coop ? "Entrem com o mesmo código. Os drones são aliados. Acerte apenas os soldados." :
                        "Para entrar em uma sala existente, digite o código recebido do anfitrião.";
                }
                if (Button(Net(24,158,598,62),spatial ? "CRIAR DUELO PRESENCIAL" : coop ? "CRIAR SALA COOPERATIVA" :
                    duel ? "CRIAR DUELO" : mixed ? "CRIAR SALA HÍBRIDA" : "CRIAR SALA PVP",
                    ready,Coral))
                    choice = spatial ? 15 : coop ? 17 : lanTab ? (duel ? 12 : mixed ? 3 : 1) : (duel ? 13 : mixed ? 8 : 7);
                Text(Net(26,224,590,30),lanTab ? "ENTRAR PELO IP" : "ENTRAR COM CÓDIGO",17,Color.white,true);
                EntryField();
                bool filled = lanTab ? !string.IsNullOrWhiteSpace(ip) : code.Length == 6;
                if (Button(Net(402,258,220,62), "ENTRAR", ready && filled, Soft))
                {
                    choice = spatial ? 16 : coop ? 18 : lanTab ? 2 : 9;
                    target = lanTab ? ip.Trim() : code;
                }
            }
            if (Button(portrait ? Box(24,914,646,86) : Box(24,465,410,50),
                subpage ? "VOLTAR AO ONLINE" : "VOLTAR AOS MODOS",true,Soft))
                Navigate(subpage ? Page.Online : Page.Home);
            Text(portrait ? Box(24,1016,646,60) : Box(450,465,646,50),
                "Usa Google Play Services para RA (ARCore)",18,Soft,false,TextAnchor.MiddleCenter);
        }
        Fill(portrait ? Box(24,1100,646,74) : Box(24,523,1072,66), Ink, 13);
        bool failed = !string.IsNullOrEmpty(error);
        Text(portrait ? Box(38,1102,618,70) : Box(40,525,1040,62), failed ? error : guidance,
            21, failed ? Coral : Ice, false, TextAnchor.MiddleCenter);
        if (choice >= 0)
        {
            GUI.FocusControl(null);
            hideOldError = false;
            start(choice, target);
        }
    }

    static void ModeTile(int index, Page destination, string number, string name, string description, Color tint)
    {
        float x = portrait ? 24 : 24 + (index % 2) * 544;
        float y = portrait ? 242 + index * 167 : 156 + (index / 2) * 135;
        float width = portrait ? 646 : 528, height = portrait ? 150 : 120;
        var bounds = Box(x,y,width,height);
#if UNITY_EDITOR
        if (checking) { CheckLeaf(bounds); return; }
#endif
        bool hover = bounds.Contains(Event.current.mousePosition);
        bool pressed = hover && GUIUtility.hotControl != 0;
        Fill(bounds, pressed ? Slate : hover ? Color.Lerp(Card,Slate,.45f) : Card,22);
        Fill(Box(x+18,y+height*.5f-29,58,58),tint,14);
        Text(Box(x+18,y+height*.5f-29,58,58),number,22,Ink,true,TextAnchor.MiddleCenter);
        Text(Box(x+94,y+height*.10f,width-156,height*.42f),name,30,Color.white,true);
        Text(Box(x+94,y+height*.52f,width-156,height*.38f),description,19,Soft);
        Text(Box(x+width-53,y+10,42,height-20),">",31,tint,true,TextAnchor.MiddleCenter);
        if (GUI.Button(bounds,GUIContent.none,GUIStyle.none)) Navigate(destination);
    }

#if UNITY_EDITOR
    // Dry-run the same layout code without requiring a game camera or GUI event.
    static bool checking;
    static Rect bounds;
    static readonly System.Collections.Generic.List<Rect> leaves = new System.Collections.Generic.List<Rect>();

    static void CheckBounds(Rect rect)
    {
        if (rect.width <= 0 || rect.height <= 0 || rect.xMin < bounds.xMin - .01f ||
            rect.xMax > bounds.xMax + .01f || rect.yMin < bounds.yMin - .01f || rect.yMax > bounds.yMax + .01f)
            throw new InvalidOperationException($"Menu fora da área segura {bounds} em {rect}.");
    }

    static void CheckLeaf(Rect rect)
    {
        CheckBounds(rect);
        foreach (var other in leaves)
            if (other.Overlaps(rect))
                throw new InvalidOperationException($"Menu sobreposto em {bounds} com {rect} e {other}.");
        leaves.Add(rect);
    }

    public static void ValidateLayouts()
    {
        var oldPage = page;
        bool oldLan = lanTab, oldPrivacy = privacy, oldCredits = credits;
        checking = true;
        try
        {
            foreach (var size in new[] { new Vector2(1080,2400), new Vector2(720,1280),
                new Vector2(1536,2048), new Vector2(1080,1080) })
            for (int turn = 0; turn < 2; turn++)
            for (int scenario = 0; scenario < 14; scenario++)
            {
                var screen = turn == 0 ? size : new Vector2(size.y,size.x);
                bounds = new Rect(26,72,screen.x-36,screen.y-98);
                page = scenario < 5 ? (Page)scenario : scenario < 11 ? (Page)(5 + (scenario-5)/2) : Page.Home;
                lanTab = page == Page.Spatial || Competitive && scenario % 2 == 0;
                privacy = scenario == 11;
                credits = scenario == 12;
                bool hard = scenario == 13;
                leaves.Clear();
                Layout(bounds, screen * .5f, hard);
                DrawContent(true, "", null, null, hard, true, "1,5 m", 0, null, false);
                if (hard && Vector2.Distance(reticle.center,screen * .5f) > .01f)
                    throw new InvalidOperationException("Mira do AR HARD fora do centro.");
            }
        }
        finally
        {
            checking = false;
            leaves.Clear();
            page = oldPage;
            lanTab = oldLan;
            privacy = oldPrivacy;
            credits = oldCredits;
        }
    }
#endif
}
