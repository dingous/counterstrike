#if UNITY_EDITOR
using UnityEngine;

public sealed partial class Arena
{
    static void CheckHouseMap05()
    {
        var rig = new GameObject("Map regression");
        try
        {
            var cam = rig.AddComponent<Camera>();
            cam.enabled = false;
            var room = new RoomDepth(cam,rig);
            room.SimulateRoom(-Pilot.EyeHeight,(u,v)=>6);
            var map = new HouseMap(room,Vector3.zero,false);
            map.Refresh();
            map.SimulateDoor(false);
            var origin = Vector3.zero;
            var destination = Vector3.forward * 4;
            int count = map.ReachableFrom(origin);
            bool alternate = false, crosses = false;
            for (int i=0;i<count;i++)
            {
                var p = map.ReachableCell(i);
                alternate |= p.x>2;
                crosses |= p.z>2;
            }
            Check(alternate && !crosses && !map.NextStep(origin,destination,out _),
                "Closed door excludes isolated room and retains alternative destinations");
            map.SimulateDoor(true);
            Check(map.NextStep(origin,destination,out var step) && map.CanWalk(origin,step),
                "Reopened door restores route");
            var observer = Vector3.right*3;
            var target = observer+destination;
            for (int i=1;i<=50;i++)
            {
                var eye = Vector3.right * (i<=25 ? i : 50-i);
                rig.transform.position = eye;
                map.Refresh();
                if (i==12)
                    Check(map.Hidden(observer,target) && map.Walkable(observer),
                        "Window shift preserves overlapping cover and floor");
                if (i==25)
                    Check(!map.Observed(origin) && map.Walkable(eye) && !map.Observed(eye+Vector3.right*8),
                        "25 m corridor evicts distant cells without inventing new floor");
            }
            Check(map.Walkable(origin) && !map.Hidden(observer,target),
                "Return trip observes floor again without stale occupancy");
        }
        finally { UnityEngine.Object.DestroyImmediate(rig); }
    }
}
#endif
