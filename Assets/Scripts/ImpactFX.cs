using UnityEngine;

/// <summary>One screen pass below the HUD. Values are normalized, zero means inactive.</summary>
public static class ImpactFX
{
    static readonly int Pulse = Shader.PropertyToID("_Pulse");
    static readonly int Flash = Shader.PropertyToID("_Flash");
    static Material overlay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Prepare()
    {
        if (overlay) return;
        var shader = Resources.Load<Shader>("Impact");
        if (!shader || !shader.isSupported)
        {
            Debug.LogWarning("Efeitos de impacto indisponíveis neste dispositivo.");
            return;
        }
        overlay = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        Application.quitting += Release;
    }

    static void Release()
    {
        Application.quitting -= Release;
        if (overlay) Object.Destroy(overlay);
        overlay = null;
    }

    public static void Draw(float death, float damage, float shot, Camera camera, Transform gun)
    {
        if ((death <= 0 && damage <= 0 && shot <= 0) || !overlay ||
            Event.current.type != EventType.Repaint) return;

        if (shot > 0 && gun)
        {
            var muzzle = camera.WorldToViewportPoint(gun.GetChild(0).position);
            overlay.SetVector(Flash,new Vector4(muzzle.x,1-muzzle.y,0,0));
        }
        Render(new Rect(0,0,Screen.width,Screen.height),death,damage,shot);
    }

    internal static void Render(Rect bounds, float death, float damage, float shot)
    {
        float aspect = bounds.width / Mathf.Max(1, bounds.height);
        overlay.SetVector(Pulse, new Vector4(Mathf.Clamp01(death), Mathf.Clamp01(damage),
            Mathf.Clamp01(shot), aspect));
        Graphics.DrawTexture(bounds,Texture2D.whiteTexture,overlay);
    }
}
