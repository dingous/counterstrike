using System;
using UnityEngine;

public static class Menu
{
    static readonly Color Ice = new Color32(54, 245, 226, 255);
    static readonly Color Coral = new Color32(255, 130, 105, 255);
    static readonly Color Ink = new Color32(10, 20, 30, 255);
    static readonly Color Card = new Color32(29, 45, 59, 248);
    static readonly Color Soft = new Color32(196, 215, 227, 255);
    static string ip = "";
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

    public static void Draw(bool ready, string status, string error, Action<int, string> start,
        RoomDepth room, float scanTime)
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
            Text(Box(54,190,1012,238),
                "A câmera permite posicionar os adversários no ambiente. O jogo não grava nem envia as imagens aos outros jogadores.\n\n" +
                "O Google fornece o Google Play Services para RA (ARCore). O Google trata dados desse serviço conforme a Política de Privacidade do Google.\n\n" +
                "No multiplayer, os aparelhos trocam dados de movimento e da partida pela rede local, sem criptografia. Use apenas Wi-Fi de confiança.",22,Soft);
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
        Text(Box(50, 135, 350, 34), "INDIVIDUAL", 18, Ice, true);
        Text(Box(50, 171, 360, 60), "Treino com bots", 38, Color.white, true);
        Text(Box(50, 226, 354, 46), "Três soldados   /   5 eliminações", 21, Soft);
        if (Button(Box(48, 278, 362, 68), "JOGAR CONTRA BOTS", ready, Ice)) choice = 0;
        if (Button(Box(48, 359, 362, 70), "AR HARD  •  COBERTURA", ready, Coral)) choice = 4;

        Fill(Box(450, 116, 646, 338), Card, 20);
        Text(Box(476, 135, 593, 34), "MULTIPLAYER   /   MESMA REDE WI-FI", 18, Coral, true);
        Text(Box(476, 175, 590, 40), "Criar partida", 28, Color.white, true);
        if (Button(Box(474, 224, 286, 70), "Só jogadores", ready, Coral)) choice = 1;
        if (Button(Box(774, 224, 298, 70), "Jogadores + bots", ready, Coral)) choice = 3;
        Text(Box(476, 305, 580, 46), "Entrar pelo IP do anfitrião", 22, Color.white, true);

        field.fontSize = Mathf.RoundToInt(24 * scale);
        field.padding = new RectOffset((int)(16 * scale), (int)(10 * scale), 0, 0);
        Rect input = Box(474, 359, 338, 70);
        GUI.SetNextControlName("HostIPv4");
        ip = GUI.TextField(input, ip, 15, field);
        if (ip.Length == 0 && GUI.GetNameOfFocusedControl() != "HostIPv4")
            Text(Box(490, 359, 306, 70), "Ex. 192.168.0.12", 22, Soft);
        if (Button(Box(826, 359, 246, 70), "ENTRAR", ready && ip.Trim().Length > 0, Ice)) choice = 2;

        Text(Box(24, 460, 526, 52), "Usa Google Play Services para RA (ARCore)", 20, Color.white, true, TextAnchor.MiddleCenter);
        if (Button(Box(568,460,316,52),"CÂMERA E PRIVACIDADE",true,Ice)) privacy = true;
        if (Button(Box(902,460,194,52),"CRÉDITOS",true,Soft)) credits = true;
        Fill(Box(24, 519, 1072, 65), Ink, 13);
        bool failed = !string.IsNullOrEmpty(error);
        Text(Box(40, 519, 1040, 65), failed ? error :
            "Em área livre, fique parado. Aponte à frente, na altura dos olhos, para centralizar ao iniciar.",
            21, failed ? Coral : Ice, false, TextAnchor.MiddleCenter);

        if (choice >= 0)
        {
            GUI.FocusControl(null);
            start(choice, choice == 2 ? ip.Trim() : null);
        }
    }
}
