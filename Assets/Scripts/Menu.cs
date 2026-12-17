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

    // Scale coordinates in the safe area, keeping font rasterization at native resolution.
    static Rect Box(float x, float y, float w, float h) =>
        new Rect(left + x * scale, top + y * scale, w * scale, h * scale);

    static void Fill(Rect rect, Color color, float radius = 0)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill,
            true, 0, color, 0, radius * scale);
    }

    static void Text(Rect rect, string value, int size, Color color,
        bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
    {
        label.fontSize = Mathf.RoundToInt(size * scale);
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.normal.textColor = color;
        label.alignment = align;
        GUI.Label(rect, value, label);
    }

    static bool Button(Rect rect, string value, bool enabled, Color tint)
    {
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
        if (Button(Box(474, 198, 64, 64), "<", count > 1, Soft))
            index = (index + count - 1) % count;
        if (Button(Box(1008, 198, 64, 64), ">", count > 1, Soft))
            index = (index + 1) % count;
        var room = count == 0 ? null : rooms[index];
        selectedIp = room?.Ip;
        var join = Box(548, 198, 450, 64);
        if (Event.current.type == EventType.MouseDown && join.Contains(Event.current.mousePosition))
            pressedIp = selectedIp;
        bool hit = Button(join, "", ready && room != null, Ice);
        if (room == null)
        {
            bool unavailable = discovery != null && discovery.Unavailable;
            Fill(join, Ink, 12);
            Text(Box(548, 201, 450, 31), unavailable ? "Busca indisponível" : "Buscando salas no Wi-Fi…",
                20, unavailable ? Coral : Soft, true, TextAnchor.MiddleCenter);
            Text(Box(548, 230, 450, 28), "Você também pode entrar pelo IP", 17, Soft, false, TextAnchor.MiddleCenter);
            return null;
        }
        string kind = room.Hybrid ? "HÍBRIDO" : "PVP";
        var color = ready ? Ink : Soft;
        Text(Box(548, 201, 450, 31), $"ENTRAR   •   {kind}   •   {room.Players}/8", 21, color, true, TextAnchor.MiddleCenter);
        Text(Box(548, 230, 450, 28), $"Sala {index + 1} de {rooms.Count}    /    {room.Ip}", 17, color, false, TextAnchor.MiddleCenter);
        return hit && pressedIp == selectedIp ? selectedIp : null;
    }

    static void EntryField()
    {
        var rect = Box(474, 374, 366, 62);
        string control = lanTab ? "HostIPv4" : "RoomCode";
        string value = lanTab ? ip : code;
        string hint = lanTab ? "IP manual do anfitrião" : "Código de 6 dígitos";
        field.fontSize = Mathf.RoundToInt(24 * scale);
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
            Text(Box(490, 374, 340, 62), hint, 21, Soft);
    }

    public static void Draw(bool ready, string status, string error, Action<int, string> start,
        RoomDepth room, float scanTime, Lan.Discovery discovery, bool dual)
    {
        var safe = Screen.safeArea;
        scale = Mathf.Min(safe.width / 1120, safe.height / 600);
        if (scale <= 0) return;
        left = safe.center.x - 560 * scale;
        top = Screen.height - safe.center.y - 300 * scale;
        label ??= new GUIStyle { wordWrap = true, clipping = TextClipping.Clip };
        field ??= new GUIStyle(GUI.skin.textField)
        {
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            fixedHeight = 0
        };
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color32(5, 14, 24, room.Running ? (byte)50 : (byte)205));
        if (room.Running) Fill(Box(16,6,1088,252),Card,16);

        // The 3:1 artwork has generous vertical margins. Keep its centre 60% at 5:1.
        logo ??= Resources.Load<Texture2D>("FirstShootAR");
        var title = Box(24, 13, 450, 90);
        if (logo)
            GUI.DrawTextureWithTexCoords(title, logo, new Rect(0, .2f, 1, .6f));
        else
            Text(title, Application.productName, 44, Color.white, true);
        Text(Box(494, 18, 598, 80), status, 21, ready ? Ice : Coral, true, TextAnchor.MiddleRight);

        if (room.Running)
        {
            bool mapped = room.Fresh;
            Color signal = mapped ? Ice : Coral;
            Fill(Box(542,298,36,4),signal);
            Fill(Box(558,282,4,36),signal);
            Fill(Box(466,342,188,54),Card,14);
            Text(Box(466,342,188,54),mapped ? room.Reading : "BUSCANDO",21,signal,true,TextAnchor.MiddleCenter);
            Text(Box(34,120,900,55),"AR HARD   /   MAPEAR COBERTURAS",31,Ice,true);
            Text(Box(34,180,1030,66),
                "Em pé, sem caminhar, mova o celular devagar para os lados. Mostre o piso e a borda de um móvel. Depois nivele a câmera para uma área livre.",22,Color.white);
            Fill(Box(24,442,1072,136),Card,20);
            Text(Box(45,451,1030,49),!ready ? status : !mapped ?
                (scanTime > 10 ? "Sem profundidade. Confira a luz e a compatibilidade com ARCore Depth." :
                "Lendo distâncias… mova o celular devagar.") :
                error ?? "Profundidade ativa. Enquadre um obstáculo com espaço livre ao lado.",21,
                mapped && error == null ? Ice : Coral,true,TextAnchor.MiddleCenter);
            if (Button(Box(44,505,320,60),"VOLTAR",true,Soft)) start(6,null);
            if (Button(Box(380,505,696,60),"MAPEAR E JOGAR",ready && mapped,Ice)) start(5,null);
            return;
        }
        if (privacy)
        {
            Fill(Box(24,116,1072,462),Card,20);
            Text(Box(54,136,1012,52),"CÂMERA E PRIVACIDADE",28,Ice,true);
            Text(Box(54,190,1012,246),
                "O jogo usa a câmera para posicionar adversários. Não grava nem envia imagens. O Google processa dados do ARCore conforme sua Política de Privacidade.\n\n" +
                "O anfitrião controla a partida e confirma os acertos. No modo online, o Dingous retransmite movimentos, disparos e placar por conexões criptografadas (WSS).\n\n" +
                "No Wi-Fi local, a busca mostra o IP das salas disponíveis. Os aparelhos trocam dados da partida sem criptografia. Use uma rede de confiança.",21,Soft);
            if (Button(Box(54,452,310,74),"POLÍTICA DO GOOGLE",true,Ice))
                Application.OpenURL("https://policies.google.com/privacy?hl=pt-BR");
            if (Button(Box(384,452,272,74),"ARCORE",true,Ice))
                Application.OpenURL("https://support.google.com/ar?p=how-google-play-services-for-ar-handles-your-data");
            if (Button(Box(780,452,286,74),"VOLTAR",true,Coral)) privacy = false;
            return;
        }
        if (credits)
        {
            Fill(Box(24,116,1072,462),Card,20);
            Text(Box(54,136,1012,52),"PERSONAGENS E MOVIMENTOS",28,Ice,true);
            Text(Box(54,194,1012,200),
                "Military Soldier — BAMEN   /   Military Tactical Suit — DanlyVostok\n" +
                "100STYLE — Ian Mason, Sebastian Starke e Taku Komura\n" +
                "CC BY 4.0   •   Modelos adaptados e movimentos transferidos para um esqueleto comum.\n\n" +
                "Universal Animation Library — Quaternius (CC0)\nGlock-17 — rg.royalgaming1 via Meshy (CC0)",22,Soft);
            if (Button(Box(54,442,286,78),"FONTES",true,Ice))
                Application.OpenURL("https://github.com/cktang88/3d-fps/blob/a419182a64e71af864233a0122cf9914eec34ec0/README.md#credits--licences");
            if (Button(Box(360,442,286,78),"CC BY 4.0",true,Ice))
                Application.OpenURL("https://creativecommons.org/licenses/by/4.0/");
            if (Button(Box(780,442,286,78),"VOLTAR",true,Coral)) credits = false;
            return;
        }

        int choice = -1;
        Fill(Box(24, 116, 410, 338), Card, 20);
        Text(Box(50, 134, 350, 46), "ARSENAL AR", 18, Ice, true);
        if (Button(Box(48, 188, 362, 64), dual ? "GLOCK DUPLA  •  EQUIPADA" : "EXPLORAR E PEGAR ARMAS", ready, Soft)) choice = 11;
        Text(Box(50, 258, 360, 38), "TREINO   /   3 BOTS", 18, Ice, true);
        if (Button(Box(48, 302, 362, 58), "JOGAR CONTRA BOTS", ready, Ice)) choice = 0;
        if (Button(Box(48, 374, 362, 62), "AR HARD  •  COBERTURA", ready, Coral)) choice = 4;

        Fill(Box(450, 116, 646, 338), Card, 20);
        Text(Box(476, 132, 184, 54), "MULTIPLAYER", 18, Coral, true);
        Tab(Box(662, 132, 197, 54), "ONLINE", false);
        Tab(Box(867, 132, 205, 54), "WI-FI LOCAL", true);
        string target = null;
        if (lanTab)
        {
            target = BrowseRooms(discovery, ready);
            if (target != null) choice = 2;
        }
        else if (Button(Box(474, 198, 598, 64), "PARTIDA RÁPIDA   •   PVP", ready, Ice)) choice = 10;

        Text(Box(476, 264, 230, 37), "CRIAR SALA", 18, Color.white, true);
        Text(Box(708, 264, 362, 37), "Até 8 participantes", 18, Soft, false, TextAnchor.MiddleRight);
        if (Button(Box(474, 302, 292, 58), "Só jogadores", ready, Coral)) choice = lanTab ? 1 : 7;
        if (Button(Box(778, 302, 294, 58), "Jogadores + bots", ready, Coral)) choice = lanTab ? 3 : 8;
        EntryField();
        bool filled = lanTab ? !string.IsNullOrWhiteSpace(ip) : code.Length == 6;
        if (Button(Box(852, 374, 220, 62), "ENTRAR", ready && filled, Soft))
        {
            choice = lanTab ? 2 : 9;
            target = lanTab ? ip.Trim() : code;
        }

        Text(Box(24, 460, 526, 52), "Usa Google Play Services para RA (ARCore)", 20, Color.white, true, TextAnchor.MiddleCenter);
        if (Button(Box(568,460,316,52),"CÂMERA E PRIVACIDADE",true,Ice)) privacy = true;
        if (Button(Box(902,460,194,52),"CRÉDITOS",true,Soft)) credits = true;
        Fill(Box(24, 519, 1072, 65), Ink, 13);
        bool failed = !string.IsNullOrEmpty(error);
        Text(Box(40, 519, 1040, 65), failed ? error :
            "Em área livre, mostre o chão devagar. Depois mire à frente na altura dos olhos e fique parado.",
            21, failed ? Coral : Ice, false, TextAnchor.MiddleCenter);

        if (choice >= 0)
        {
            GUI.FocusControl(null);
            start(choice, target);
        }
    }
}
