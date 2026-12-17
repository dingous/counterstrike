using System;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class BotRoomCheck
{
    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("Bot AR: " + reason);
    }

    static void Measure(Pilot pilot)
    {
        var view = BotView.Create(pilot);
        var mesh = new Mesh();
        try
        {
            var renderer = view.GetComponentInChildren<SkinnedMeshRenderer>();
            var animation = view.GetComponentInChildren<Animation>();
            // BakeMesh includes the root bone scale for this rig. Sample at
            // unit scale, then convert to metres once for either skin.
            float scale = renderer.transform.localScale.y;
            renderer.transform.localScale = Vector3.one;
            foreach (string name in new[] { "Aim", "Left", "Right", "Forward" })
            {
                var clip = animation.GetClip(name);
                float min = 10, max = 0, miss = 0;
                for (int frame = 0; frame < 48; frame++)
                {
                    clip.SampleAnimation(renderer.gameObject, frame * clip.length / 48);
                    renderer.BakeMesh(mesh, false);
                    mesh.RecalculateBounds();
                    miss = Mathf.Max(miss, Mathf.Abs(mesh.bounds.min.y * scale));
                    min = Mathf.Min(min, mesh.bounds.max.y * scale);
                    max = Mathf.Max(max, mesh.bounds.max.y * scale);
                }
                Debug.Log($"Bot AR {renderer.sharedMesh.name} {name}: height={min:F3}..{max:F3} sole={miss:F4}");
                Require(miss < .015f && min > 1.70f && max < 1.86f, "altura ou sola fora do limite");
            }
        }
        finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(view.gameObject); }
    }

    public static void Validate()
    {
        var rig = new GameObject("Room simulation");
        var state = UnityEngine.Random.state;
        try
        {
            var cam = rig.AddComponent<Camera>();
            cam.fieldOfView = 70;
            cam.aspect = 1.6f;
            var room = new RoomDepth(cam, rig);
            var match = new Match();
            var host = match.Join(0);
            var cover = new HardCover(room, Vector3.zero, Quaternion.identity, host.Home);
            foreach (float height in new[] { 1.07f, 1.64f, 1.98f })
            {
                room.SimulateRoom(-height, (x,y) => 6);
                Require(cover.Scan(cam) && cover.Capacity == 3, "sala livre");
                var p = new Pilot { id = -1 };
                cover.Place(p);
                Require(Mathf.Abs(cover.World(p.pos).y - Pilot.EyeHeight + height) < .001f, "piso");
            }
            UnityEngine.Random.InitState(41);
            room.SimulateRoom(-1.5f, (x,y) => 1);
            Require(!cover.Scan(cam), "parede pr�xima");
            cam.transform.rotation = Quaternion.Euler(15, 0, 0);
            room.SimulateRoom(-1.5f, (x,y) => x > .42f && x < .58f ? 6 : 1);
            cover = new HardCover(room,Vector3.zero,Quaternion.identity,host.Home);
            Require(cover.Scan(cam), "passagem estreita");
            cam.transform.rotation = Quaternion.identity;
            room.SimulateRoom(-1.5f, (x,y) => x > .36f && x < .64f ? 2 : 6);
            var map = new HouseMap(room,Vector3.zero);
            map.Refresh();
            var target = Vector3.forward * 4;
            Require(map.Hidden(Vector3.zero,target), "oclus�o da parede");
            Require(!map.CanWalk(Vector3.zero,target), "caminho direto atravessa parede");
            cover.Capture(Vector3.zero,Vector3.forward);
            Require(cover.Blocks(4), "tiro atravessou parede");
            var point = Vector3.zero;
            for (int i=0; i<20 && (point-target).sqrMagnitude > .01f; i++)
            {
                Require(map.NextStep(point,target,out var step) && map.CanWalk(point,step), "contorno de obst�culo");
                step.y = 0;
                point = step;
            }
            Require((point-target).sqrMagnitude < .01f,"n�o chegou ao destino");
            cam.transform.position = new Vector3(2,0,3);
            room.SimulateRoom(-1.5f,(x,y)=>6);
            map.Refresh();
            Require(map.Hidden(Vector3.zero,target), "parede esquecida fora da tela");
            Require(map.Walkable(new Vector3(2,0,7)), "segundo c�modo");
            cam.transform.position = Vector3.zero;
            cam.aspect = .45f;
            room.SimulateRoom(-1.35f, (x,y) => 2.6f);
            cover = new HardCover(room,Vector3.zero,Quaternion.identity,host.Home);
            Require(cover.Scan(cam), "sala curta em retrato");
            var first = match.Join(-1);
            match.Join(-2);
            cover.Place(first);
            var start = first.pos;
            for (int i = 0; i < 120; i++)
            {
                var before = first.pos;
                if (cover.MoveAndAim(first, 1f / 60)) Require(cover.Visible(first),"disparo escondido");
                Require(Vector3.Distance(first.pos,before)<.016f, "salto de posi��o");
            }
            Require(Vector3.Distance(first.pos,start) > .10f, "sem deslocamento em retrato");
            Debug.Log("Bot AR cover OK");
            Measure(match.Find(-1));
            Measure(match.Find(-2));
        }
        finally { UnityEngine.Random.state = state; Object.DestroyImmediate(rig); }
    }
}
