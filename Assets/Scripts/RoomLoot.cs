using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#endif

public sealed partial class Arena
{
    // Positions are local to this AR session. Nothing about the room is replicated.
    sealed class Pickup
    {
        public Transform model = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        [System.NonSerialized] public ARPlane plane;
        [System.NonSerialized] public Vector3 local;
#endif
    }

    const float PickupReach = 2.6f;
    readonly Pickup[] pickups = new Pickup[8];
    int pickupCount;
    Pickup selected;
    float aimSince = 0;
    Transform offhand;
    bool Dual { get; set; }
    bool LeftShot => Dual && (input.trigger & 1) != 0;

    bool CanCollect => CanPlay && !Dual && game?.eco == null && game?.spatial != true && (game == null ? exploring :
        !game.Over && game.Find(game.you)?.hp > 0);

#if UNITY_ANDROID && !UNITY_EDITOR
    float nextPlacement;
    ARPlane pendingPlane;
    Vector3 pendingPoint;

    // ARCore polygons are convex. Require room on every side for the 24 cm model.
    static bool InsideSurface(ARPlane plane, Vector3 world)
    {
        var ring = plane.boundary;
        if (!ring.IsCreated || ring.Length < 3) return false;
        var point = plane.transform.InverseTransformPoint(world);
        var previous = ring[ring.Length - 1];
        float winding = 0;
        foreach (var vertex in ring)
        {
            var edge = vertex - previous;
            float cross = edge.x * (point.z - previous.y) - edge.y * (point.x - previous.x);
            if (edge.sqrMagnitude > .000001f)
            {
                if (cross * cross < .16f * .16f * edge.sqrMagnitude || cross * winding < 0) return false;
                winding = cross;
            }
            previous = vertex;
        }
        return winding != 0;
    }

    void FindPickupSurface()
    {
        if (pickupCount >= pickups.Length || Time.unscaledTime < nextPlacement) return;
        nextPlacement = Time.unscaledTime + .25f;
        var cam = view.Cam;
        var ray = cam.ViewportPointToRay(new Vector3(.5f, .4f, 0));
        ARPlane surface = null;
        float nearest = PickupReach;
        foreach (var plane in view.Room.Planes.trackables)
        {
            if (plane.subsumedBy || plane.trackingState != TrackingState.Tracking ||
                plane.alignment != PlaneAlignment.HorizontalUp || plane.normal.y < .98f ||
                plane.center.y > cam.transform.position.y - .3f) continue;
            var support = new UnityEngine.Plane(plane.normal, plane.center);
            if (!support.Raycast(ray, out float distance) || distance >= nearest || distance < .6f ||
                !InsideSurface(plane, ray.GetPoint(distance))) continue;
            nearest = distance;
            surface = plane;
        }
        if (!surface) { pendingPlane = null; return; }
        var point = ray.GetPoint(nearest) + Vector3.up * .14f;
        if (surface != pendingPlane || (point - pendingPoint).sqrMagnitude > .25f * .25f)
        {
            pendingPlane = surface;
            pendingPoint = point;
            return;
        }
        if (game?.cover?.UsesDepth == true && !view.Room.Clear(point)) return;
        for (int i = 0; i < pickupCount; i++)
        {
            Vector3 gap = point - pickups[i].model.position;
            gap.y = 0;
            if (gap.sqrMagnitude < 2.7f * 2.7f) return;
        }
        var item = pickups[pickupCount] ??= new Pickup { model = Actors.Sidearm(transform) };
        pickupCount++;
        item.plane = surface;
        item.local = surface.transform.InverseTransformPoint(point);
        // Present the broad side of the actual pistol above its supporting plane.
        var facing = Vector3.ProjectOnPlane(cam.transform.position - point, Vector3.up);
        var face = facing.sqrMagnitude > .0001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
        item.model.SetPositionAndRotation(point, face * Quaternion.Euler(0,90,0));
        pendingPlane = null;
        nextPlacement = Time.unscaledTime + 1.2f;
    }

    bool FollowSurface(Pickup item)
    {
        if (!item.plane) return false;
        if (item.plane.subsumedBy)
        {
            // When ARCore merges two planes retain the old world pose in the new frame.
            item.plane = item.plane.subsumedBy;
            item.local = item.plane.transform.InverseTransformPoint(item.model.position);
            item.local.y = .14f;
        }
        if (item.plane.trackingState != TrackingState.Tracking) return false;
        var point = item.plane.transform.TransformPoint(item.local);
        item.model.position = point;
        return (point - view.Cam.transform.position).sqrMagnitude <= PickupReach * PickupReach &&
            (game?.cover?.UsesDepth != true || view.Room.Clear(point));
    }
#endif

    void HidePickups()
    {
        selected = null;
        for (int i = 0; i < pickupCount; i++)
            if (pickups[i].model) pickups[i].model.gameObject.SetActive(false);
#if UNITY_ANDROID && !UNITY_EDITOR
        pendingPlane = null;
#endif
    }

    void CloseLoot()
    {
        HidePickups();
        if (offhand) offhand.gameObject.SetActive(false);
        if (game == null) return; // Returning from exploration keeps the loadout.
        Dual = false;
        pickupCount = 0;
    }

    void UpdateLoot()
    {
        if (Dual)
        {
            bool preview = game == null && exploring;
            if (preview) weapon.gameObject.SetActive(view.Ready);
            bool active = CanPlay && weapon.gameObject.activeInHierarchy;
            offhand.gameObject.SetActive(active);
            if (!active) return;
            float reload = game?.Find(game.you)?.reload ?? 0;
            float dip = reload > 0 ? 1 - reload / 1.4f : 0;
            bool left = !preview && LeftShot;
            Actors.AnimateWeapon(weapon, left || preview ? 0 : kick, dip, view.Cam, true, reduceMotion);
            Actors.AnimateWeapon(offhand, left ? kick : 0, dip, view.Cam, true, reduceMotion);
            var position = offhand.localPosition;
            var rotation = offhand.localRotation;
            offhand.localPosition = new Vector3(-position.x, position.y, position.z);
            offhand.localRotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
            return;
        }
        if (!CanCollect) { HidePickups(); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
        // ARCore can retire a plane after tracking loss. Reuse its model and slot.
        for (int i = pickupCount - 1; i >= 0; i--)
        {
            var retired = pickups[i];
            if (retired.plane) continue;
            retired.model.gameObject.SetActive(false);
            pickups[i] = pickups[--pickupCount];
            pickups[pickupCount] = retired;
        }
        FindPickupSurface();
        Pickup aimed = null;
        float closest = .17f;
        var ray = view.Cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
        for (int i = 0; i < pickupCount; i++)
        {
            var item = pickups[i];
            bool visible = FollowSurface(item);
            if (item.model.gameObject.activeSelf != visible) item.model.gameObject.SetActive(visible);
            if (!visible) continue;
            var delta = item.model.position - ray.origin;
            float along = Vector3.Dot(ray.direction, delta);
            if (along < .4f) continue;
            float miss = (delta - along * ray.direction).magnitude;
            if (miss >= closest) continue;
            closest = miss;
            aimed = item;
        }
        if (selected != aimed)
        {
            selected = aimed;
            aimSince = Time.unscaledTime;
        }
#endif
    }

    void DrawLoot(CombatLayout layout)
    {
        var area = layout.Safe;
        float s = layout.Scale;
        var bottom = area.yMax;
        float x = Screen.width * .5f, y = Screen.height * .5f;
        if (game == null && exploring)
        {
            var title = layout.ExploreTitle;
            Panel(title, Dark);
            Caption(title, !view.Ready ? view.Status : Dual ? "GLOCK DUPLA EQUIPADA   •   VOLTE E ESCOLHA UMA PARTIDA" :
                "Em área livre, pare e mire devagar no piso ou numa mesa.", 20, Cyan);
            if (Button(layout.ExploreExit,"VOLTAR",Cyan,Dark))
            {
                Leave();
                return;
            }
            if (CanCollect)
            {
                Panel(new Rect(x-10*s,y-10*s,20*s,20*s),Dark,10);
                Panel(new Rect(x-5*s,y-5*s,10*s,10*s),selected == null ? Color.white : Cyan,5);
            }
        }
        if (!CanCollect) return;
        for (int i = 0; i < pickupCount; i++)
        {
            var item = pickups[i];
            if (!item.model.gameObject.activeInHierarchy) continue;
            var at = view.Cam.WorldToScreenPoint(item.model.position);
            float labelY = Screen.height - at.y - 74*s;
            if (at.z <= 0 || at.x < area.xMin+68*s || at.x > area.xMax-68*s ||
                labelY < (exploring ? layout.ExploreTitle.yMax : layout.Score.yMax) ||
                labelY > bottom-130*s || (selected == item && game != null)) continue;
            var tag = new Rect(at.x-63*s,labelY,126*s,31*s);
            if (!exploring && (tag.Overlaps(layout.Laser) || tag.Overlaps(layout.Effects) ||
                tag.Overlaps(layout.Pickup) || tag.Overlaps(layout.Fire))) continue;
            Panel(tag,Dark,8);
            Caption(tag,"GLOCK 17",17,Cyan);
        }
        var action = exploring ? new Rect(area.center.x-156*s,bottom-91*s,312*s,72*s) : layout.Pickup;
        if (selected == null || Time.unscaledTime - aimSince < .16f)
        {
            if (game == null)
            {
                Panel(action,Dark);
                Caption(action, pickupCount == 0 ? "Procurando superfície…" : "Mire na Glock para pegar",19,Color.white);
            }
            return;
        }
        if (!Button(action,"PEGAR  •  GLOCK 17",Cyan,Dark)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!CanCollect || !FollowSurface(selected)) return;
        EquipSecondPistol();
#endif
    }

    void EquipSecondPistol()
    {
        if (!offhand) offhand = Actors.Weapon(view.Cam, true);
        Dual = true;
        effects.Pickup();
        HidePickups();
        UpdateLoot();
    }
}
