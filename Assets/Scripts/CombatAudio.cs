using UnityEngine;

// Transient sounds only. The match and the network never depend on audio playback.
public sealed class CombatAudio
{
    const string Preference = "CombatEffects";
    static AudioClip Load(string name) => Resources.Load<AudioClip>("CombatAudio/" + name);
    readonly AudioClip[] shots = { Load("Shot1"), Load("Shot2"), Load("Shot3") };
    readonly AudioClip[] wounds = { Load("Damage1"), Load("Damage2") };
    readonly AudioClip reload = Load("Reload"), equip = Load("Equip"), cover = Load("Cover");
    readonly AudioClip confirm = Load("Confirm"), eliminate = Load("Eliminate");
    readonly AudioClip[] cues = { Load("EcoPulse"), Load("EcoAlert"), Load("EcoWin") };
    public void EcoCue(int index)
    {
        if (Enabled && cues[index]) feedback.PlayOneShot(cues[index], .32f);
    }
    readonly AudioSource right, left, action, feedback;
    readonly AudioSource[] opponents = new AudioSource[8];
    int nextShot, nextWound;
    float lastBlock;
    bool reloading;
    public bool Enabled { get; private set; }

    public CombatAudio(GameObject root)
    {
        Enabled = PlayerPrefs.GetInt(Preference, 1) == 1;
        right = Source(root);
        left = Source(root);
        action = Source(root);
        feedback = Source(root);
        for (int i = 0; i < opponents.Length; i++)
        {
            var emitter = new GameObject("Opponent audio " + i);
            emitter.transform.SetParent(root.transform, false);
            var source = opponents[i] = Source(emitter);
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2.4f;
            source.maxDistance = 12;
            source.priority = 170;
        }
    }

    static AudioSource Source(GameObject obj)
    {
        var source = obj.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.priority = 70;
        return source;
    }

    public void Toggle()
    {
        Enabled = !Enabled;
        PlayerPrefs.SetInt(Preference, Enabled ? 1 : 0);
        if (!Enabled) Stop();
    }

    public void Stop()
    {
        left.Stop();
        right.Stop();
        action.Stop();
        feedback.Stop();
        foreach (var source in opponents) source.Stop();
        reloading = false;
        lastBlock = 0;
    }

    public void Shoot(bool dual, bool offhand)
    {
        if (!Enabled) return;
        var source = offhand ? left : right;
        source.panStereo = dual ? (offhand ? -.23f : .23f) : 0;
        source.PlayOneShot(shots[nextShot], .56f);
        nextShot = (nextShot+1) % shots.Length;
    }

    public void Remote(Pilot player, Vector3 position)
    {
        if (!Enabled) return;
        var source = opponents[player.station];
        source.transform.position = position;
        source.pitch = .92f + .018f * player.station;
        int variant = (int)(((uint)player.shots + (uint)player.station) % 3);
        source.PlayOneShot(shots[variant], .29f);
    }

    public void Pickup()
    {
        if (Enabled) feedback.PlayOneShot(equip, .32f);
    }

    public void Observe(Pilot me, bool hit, bool hurt, bool active, float blockedUntil)
    {
        // Both manual and empty-magazine reloads come from the authoritative timer.
        bool loading = active && me.hp > 0 && me.reload > 0;
        if (reloading && !loading) action.Stop();
        if (Enabled && loading && !reloading && reload)
        {
            action.clip = reload;
            action.volume = .38f;
            action.time = Mathf.Clamp(reload.length - me.reload, 0, reload.length - .001f);
            action.Play();
        }
        reloading = loading;
        if (Enabled && hit) feedback.PlayOneShot(me.remaining == 0 ? eliminate : confirm, .235f);
        if (Enabled && hurt)
        {
            feedback.PlayOneShot(wounds[nextWound], .34f);
            nextWound ^= 1;
        }
        if (Enabled && blockedUntil > Time.unscaledTime && blockedUntil != lastBlock)
            feedback.PlayOneShot(cover, .22f);
        lastBlock = blockedUntil;
    }
}
