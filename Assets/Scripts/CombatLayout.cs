using UnityEngine;

// GUI coordinates start at the top. Camera rays still use the full viewport.
public readonly struct CombatLayout
{
    public readonly Rect Safe, Info, Music, Exit, Score, Laser, Health, Ammo, Fire, Pickup, ExploreTitle, ExploreExit;
    public readonly Rect Effects;
    public readonly float Scale;
    public readonly bool Compact;

    public CombatLayout(Rect area, float screenHeight, bool leftHand = false)
    {
        Safe = new Rect(area.xMin, screenHeight - area.yMax, area.width, area.height);
        Compact = area.width < area.height * 1.3f;
        float s = Scale = Compact ? Mathf.Min(area.width / 560, area.height / 800)
            : Mathf.Min(area.width / 1000, area.height / 540);
        float left = Safe.xMin, right = Safe.xMax, top = Safe.yMin, bottom = Safe.yMax;
        Rect Box(float x, float y, float w, float h) =>
            new Rect((x < 0 ? right : left) + x*s, (y < 0 ? bottom : top) + y*s, w*s, h*s);
        if (Compact)
        {
            Info = Box(14,14,282,62);
            Music = Box(-254,14,144,62);
            Exit = Box(-100,14,86,62);
            Score = Box(14,86,282,52);
            Effects = Box(-254,86,110,56);
            Laser = Box(-134,86,120,56);
            Health = Box(14,-102,164,84);
            Ammo = Box(-364,-102,178,84);
            Fire = Box(-170,-170,152,152);
            Pickup = Box(14,-186,312,72);
            ExploreExit = Box(-142,14,128,70);
            ExploreTitle = new Rect(left+14*s,top+14*s,Safe.width-166*s,86*s);
        }
        else
        {
            Info = Box(14,14,298,52);
            Music = Box(-306,14,176,52);
            Exit = Box(-118,14,104,52);
            Score = new Rect(Safe.center.x-144*s,top+14*s,288*s,52*s);
            Laser = Box(-174,74,160,48);
            Effects = Box(-306,74,122,48);
            Health = Box(16,-92,208,74);
            Ammo = Box(-365,-92,186,74);
            Fire = Box(-156,-163,138,138);
            Pickup = Box(246,-91,312,72);
            ExploreExit = Box(-180,14,164,58);
            ExploreTitle = new Rect(left+16*s,top+14*s,Safe.width-212*s,58*s);
        }
        if (leftHand)
        {
            Rect Flip(Rect r) => new Rect(left+right-r.xMax,r.y,r.width,r.height);
            Health = Flip(Health);
            Ammo = Flip(Ammo);
            Fire = Flip(Fire);
            Pickup = Flip(Pickup);
        }
    }

    public Rect Center(float w, float h, float offset = 0) => new Rect(
        Safe.center.x - w*Scale/2, Safe.center.y + (offset-h/2)*Scale, w*Scale, h*Scale);
}
