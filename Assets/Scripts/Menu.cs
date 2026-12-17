using System;
using UnityEngine;

public static class Menu
{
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
    public static bool SearchingLan => lanTab && !credits && !privacy;
    static Texture2D logo;
    static bool credits;
    static bool privacy;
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

    // Multiplayer always has 646 design units of width. Stretch its touch targets
    // in portrait, where it occupies a row of its own above the training card.
    static Rect Net(float x, float y, float w, float h) =>
        portrait ? Box(24 + x, 170 + y * 1.35f, w, h * 1.35f) : Box(450 + x, 116 + y, w, h);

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
        Fill(rect, color, 12);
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
        Fill(rect, active ? Ice : pressed ? Slate : Ink, 11);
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
        int count = rooms?.Count ?? 0;
        int index = 0;
        for (int i = 0; i < count; i++)
            if (rooms[i].Ip == selectedIp) { index = i; break; }
        if (Button(Net(24, 82, 64, 64), "<", count > 1, Soft))
            index = (index + count - 1) % count;
        if (Button(Net(558, 82, 64, 64), ">", count > 1, Soft))
            index = (index + 1) % count;
        var join = Net(98, 82, 450, 64);
#if UNITY_EDITOR
        if (checking) { CheckLeaf(join); return null; }
#endif
        var room = count == 0 ? null : rooms[index];
        selectedIp = room?.Ip;
        if (Event.current.type == EventType.MouseDown && join.Contains(Event.current.mousePosition))
            pressedIp = selectedIp;
        bool hit = Button(join, "", ready && room != null, Ice);
        if (room == null)
        {
            bool unavailable = discovery != null && discovery.Unavailable;
            Fill(join, Ink, 12);
            Text(Net(98, 85, 450, 29), unavailable ? "Busca indisponível" : "Buscando salas no Wi-Fi…",
                20, unavailable ? Coral : Soft, true, TextAnchor.MiddleCenter);
            Text(Net(98, 114, 450, 28), "Você também pode entrar pelo IP", 17, Soft, false, TextAnchor.MiddleCenter);
            return null;
        }
        string kind = room.Hybrid ? "HÍBRIDO" : "PVP";
        var color = ready ? Ink : Soft;
        Text(Net(98, 85, 450, 29), $"ENTRAR   •   {kind}   •   {room.Players}/8", 21, color, true, TextAnchor.MiddleCenter);
        Text(Net(98, 114, 450, 28), $"Sala {index + 1} de {rooms.Count}    /    {room.Ip}", 17, color, false, TextAnchor.MiddleCenter);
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
        RoomDepth room, float scanTime, Lan.Discovery discovery, bool dual)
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
        DrawContent(ready, status, error, start, room.Running, room.Fresh, room.Reading, scanTime, discovery, dual);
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
        bool hard, bool mapped, string reading, float scanTime, Lan.Discovery discovery, bool dual)
    {
        if (hard) Fill(portrait ? Box(16,4,662,388) : Box(16,6,1088,244),Card,16);
        Title(portrait ? Box(122, 8, 450, 90) : Box(24, 13, 450, 90));
        Text(portrait ? Box(32,100,630,64) : Box(494, 18, 598, 80), status, 21,
            ready ? Ice : Coral, true, portrait ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight);

        if (hard)
        {
            Color signal = mapped ? Ice : Coral;
#if UNITY_EDITOR
            if (checking) CheckLeaf(reticle);
#endif
            Fill(new Rect(reticle.x,reticle.center.y-2*scale,reticle.width,4*scale),signal);
            Fill(new Rect(reticle.center.x-2*scale,reticle.y,4*scale,reticle.height),signal);
            var distance = portrait ? Box(237,632,220,64) : Box(466,342,188,54);
            Fill(distance,Card,14);
            Text(distance,mapped ? reading : "BUSCANDO",21,signal,true,TextAnchor.MiddleCenter);
            Text(portrait ? Box(38,174,618,56) : Box(34,110,1030,55),"AR HARD   /   MAPEAR COBERTURAS",31,Ice,true);
            Text(portrait ? Box(38,236,618,144) : Box(34,171,1030,66),
                "Sem caminhar, mova o celular devagar para os lados. Mostre o piso e a borda de um móvel. Depois nivele a câmera para uma área livre.",22,Color.white);
            Fill(portrait ? Box(24,906,646,250) : Box(24,442,1072,136),Card,20);
            Text(portrait ? Box(48,926,598,94) : Box(45,451,1030,49),!ready ? status : !mapped ?
                (scanTime > 10 ? "Sem profundidade. Confira a luz e a compatibilidade com ARCore Depth." :
                "Lendo distâncias… mova o celular devagar.") :
                error ?? "Profundidade ativa. Enquadre um obstáculo com espaço livre ao lado.",21,
                mapped && error == null ? Ice : Coral,true,TextAnchor.MiddleCenter);
            if (Button(portrait ? Box(48,1040,184,90) : Box(44,505,320,60),"VOLTAR",true,Soft)) start(6,null);
            if (Button(portrait ? Box(246,1040,400,90) : Box(380,505,696,60),"MAPEAR E JOGAR",ready && mapped,Ice)) start(5,null);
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
                "No Wi-Fi local, a busca mostra o IP das salas disponíveis. Os aparelhos trocam dados da partida sem criptografia. Use uma rede de confiança." :
                "Military Soldier — BAMEN   /   Military Tactical Suit — DanlyVostok\n" +
                "100STYLE — Ian Mason, Sebastian Starke e Taku Komura\n" +
                "CC BY 4.0   •   Modelos adaptados e movimentos transferidos para um esqueleto comum.\n\n" +
                "Universal Animation Library — Quaternius (CC0)\nGlock-17 — rg.royalgaming1 via Meshy (CC0)",21,Soft);
            if (Button(portrait ? Box(48,936,368,86) : Box(54,452,310,74),privacy ? "POLÍTICA DO GOOGLE" : "FONTES",true,Ice))
                Application.OpenURL(privacy ? "https://policies.google.com/privacy?hl=pt-BR" :
                    "https://github.com/cktang88/3d-fps/blob/a419182a64e71af864233a0122cf9914eec34ec0/README.md#credits--licences");
            if (Button(portrait ? Box(430,936,216,86) : Box(384,452,272,74),privacy ? "ARCORE" : "CC BY 4.0",true,Ice))
                Application.OpenURL(privacy ? "https://support.google.com/ar?p=how-google-play-services-for-ar-handles-your-data" :
                    "https://creativecommons.org/licenses/by/4.0/");
            if (Button(portrait ? Box(48,1038,598,86) : Box(780,452,286,74),"VOLTAR",true,Coral))
                credits = privacy = false;
            return;
        }

        int choice = -1;
        Fill(portrait ? Box(24,642,646,322) : Box(24,116,410,338),Card,20);
        Text(portrait ? Box(48,648,250,40) : Box(50,134,350,46),"ARSENAL AR",18,Ice,true);
        if (Button(portrait ? Box(48,692,598,78) : Box(48,188,362,64),
            dual ? "GLOCK DUPLA  •  EQUIPADA" : "EXPLORAR E PEGAR ARMAS",ready,Soft)) choice = 11;
        Text(portrait ? Box(310,648,336,40) : Box(50,258,360,38),"TREINO   /   3 BOTS",18,Ice,true,
            portrait ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        if (Button(portrait ? Box(48,782,598,78) : Box(48,302,362,58),"JOGAR CONTRA BOTS",ready,Ice)) choice = 0;
        if (Button(portrait ? Box(48,872,598,78) : Box(48,374,362,62),"AR HARD  •  COBERTURA",ready,Coral)) choice = 4;

        Fill(Net(0,0,646,338), Card, 20);
        Text(Net(26,16,184,54), "MULTIPLAYER", 18, Coral, true);
        Tab(Net(212,16,197,54), "ONLINE", false);
        Tab(Net(417,16,205,54), "WI-FI LOCAL", true);
        string target = null;
        if (lanTab)
        {
            target = BrowseRooms(discovery, ready);
            if (target != null) choice = 2;
        }
        else if (Button(Net(24,82,598,64), "PARTIDA RÁPIDA   •   PVP", ready, Ice)) choice = 10;

        Text(Net(26,148,230,37), "CRIAR SALA", 18, Color.white, true);
        Text(Net(258,148,362,37), "Até 8 participantes", 18, Soft, false, TextAnchor.MiddleRight);
        if (Button(Net(24,186,292,58), "Só jogadores", ready, Coral)) choice = lanTab ? 1 : 7;
        if (Button(Net(328,186,294,58), "Jogadores + bots", ready, Coral)) choice = lanTab ? 3 : 8;
        EntryField();
        bool filled = lanTab ? !string.IsNullOrWhiteSpace(ip) : code.Length == 6;
        if (Button(Net(402,258,220,62), "ENTRAR", ready && filled, Soft))
        {
            choice = lanTab ? 2 : 9;
            target = lanTab ? ip.Trim() : code;
        }

        Text(portrait ? Box(24,1056,646,40) : Box(24,460,526,52), "Usa Google Play Services para RA (ARCore)", 20, Color.white, true, TextAnchor.MiddleCenter);
        if (Button(portrait ? Box(24,976,414,76) : Box(568,460,316,52),"CÂMERA E PRIVACIDADE",true,Ice)) privacy = true;
        if (Button(portrait ? Box(450,976,220,76) : Box(902,460,194,52),"CRÉDITOS",true,Soft)) credits = true;
        Fill(portrait ? Box(24,1100,646,74) : Box(24,519,1072,65), Ink, 13);
        bool failed = !string.IsNullOrEmpty(error);
        Text(portrait ? Box(38,1102,618,70) : Box(40,519,1040,65), failed ? error :
            "Em área livre, mostre o chão devagar. Depois mire à frente na altura dos olhos e fique parado.",
            21, failed ? Coral : Ice, false, TextAnchor.MiddleCenter);

        if (choice >= 0)
        {
            GUI.FocusControl(null);
            start(choice, target);
        }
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
        bool oldLan = lanTab, oldPrivacy = privacy, oldCredits = credits;
        checking = true;
        try
        {
            foreach (var size in new[] { new Vector2(1080,2400), new Vector2(720,1280),
                new Vector2(1536,2048), new Vector2(1080,1080) })
            for (int turn = 0; turn < 2; turn++)
            for (int page = 0; page < 5; page++)
            {
                var screen = turn == 0 ? size : new Vector2(size.y,size.x);
                bounds = new Rect(26,72,screen.x-36,screen.y-98);
                lanTab = page == 1;
                privacy = page == 2;
                credits = page == 3;
                bool hard = page == 4;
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
            lanTab = oldLan;
            privacy = oldPrivacy;
            credits = oldCredits;
        }
    }
#endif
}
