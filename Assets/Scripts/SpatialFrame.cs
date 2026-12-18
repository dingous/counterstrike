using UnityEngine;

// Manual, session-local registration. The two phones independently observe
// the same ordered pair of floor marks. Neither images nor planes leave AR.
public sealed class SpatialFrame
{
    enum Step { A, B, Confirm, Playing }
    const float Radius = .07f;
    const float Stability = .045f;
    const int Required = 4;
    readonly RoomDepth room;
    readonly Camera camera;
    Step step;
    Vector3 candidate, first;
    int count, version, sample;
    string confirmation;

    public bool Calibrated => step == Step.Playing;
    public bool Valid { get; private set; }
    public Vector3 Origin { get; private set; }
    public Quaternion Heading { get; private set; }
    public float Baseline { get; private set; }
    public string Hint { get; private set; }
    public string ActionLabel => step switch
    {
        Step.A => "MARCAR A",
        Step.B => "MARCAR B",
        Step.Confirm => "CONFIRMAR A → B",
        _ => ""
    };
    public bool CanMark { get; private set; }

    public SpatialFrame(RoomDepth room, Camera camera)
    {
        this.room = room;
        this.camera = camera;
        Reset();
    }

    public void Reset()
    {
        version = room.MapVersion;
        step = Step.A;
        Origin = Vector3.zero;
        Heading = Quaternion.identity;
        Baseline = 0;
        Valid = CanMark = false;
        confirmation = null;
        Wait("Escolham duas marcas fixas no chão, de 1 a 3 m uma da outra.");
    }

    void Wait(string message)
    {
        Hint = message;
        sample = -1;
        count = 0;
    }

    bool OnFloor(float u, float v, float floor, float error)
    {
        Vector3 p = room.SamplePoint(u,v,out bool valid);
        return valid && Mathf.Abs(p.y-floor) <= error;
    }

    bool FloorHit(float floor, out Vector3 point)
    {
        point = Vector3.zero;
        // The principal point is not necessarily the centre of a cropped AR image.
        var ray = camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
        if (ray.direction.y > -.32f) return false;
        float t = (floor-ray.origin.y)/ray.direction.y;
        if (!(t > .35f && t <= 4f)) return false;
        point = ray.GetPoint(t);
        if (!room.Supports(point,Radius)) return false;

        // Plane intersection sets the mark. Depth confirms a clear line of
        // sight to that floor, and must agree with the current reticle.
        var hit = room.SamplePoint(.5f,.5f,out bool valid);
        Vector3 dir = hit-room.SamplePosition;
        if (!valid || dir.y >= -.01f) return false;
        float error = .055f + .018f*t;
        if (Mathf.Abs(hit.y-floor) > error) return false;
        var projected = room.SamplePosition + dir*((floor-room.SamplePosition.y)/dir.y);
        if ((projected-point).sqrMagnitude > Stability*Stability) return false;
        int neighbours = 0;
        if (OnFloor(.48f,.5f,floor,error)) neighbours++;
        if (OnFloor(.52f,.5f,floor,error)) neighbours++;
        if (OnFloor(.5f,.48f,floor,error)) neighbours++;
        if (OnFloor(.5f,.52f,floor,error)) neighbours++;
        return neighbours >= 3;
    }

    public void Refresh(bool ready)
    {
        Valid = CanMark = false;
        if (version != room.MapVersion) Reset();
        if (!ready) { Wait("Rastreamento pausado. Estabilize o celular."); return; }
        if (!room.HasFloor || !room.FloorReady) { Wait("Mostre o chão em uma área livre e iluminada."); return; }
        float floor = room.EyeOffset(Vector3.zero) - Pilot.EyeHeight;
        if (step != Step.A && Mathf.Abs(floor-Origin.y) > .065f)
        {
            Reset();
            Hint = "A altura do piso mudou. Marque A e B novamente.";
            return;
        }
        if (!room.Fresh) { Wait("O presencial exige profundidade. Estabilize o celular ou use o duelo virtual."); return; }
        if (step != Step.A && (!room.Supports(Origin,Radius) ||
            Baseline > 0 && !room.Supports(Origin+Heading*Vector3.forward*Baseline,Radius)))
        {
            Wait("Mostre novamente as marcas no piso ou refaça a calibração.");
            return;
        }
        if (Calibrated) { Valid = true; Hint = "Alinhado"; return; }
        if (step == Step.Confirm) { Hint = confirmation; CanMark = true; return; }
        if (!FloorHit(floor,out var point))
        {
            Wait(step == Step.A ? "Mire na mesma marca A no chão, sem obstáculos." :
                "Mire em B no chão, a 1–3 m de A. Usem a mesma ordem.");
            return;
        }
        // Count independent depth frames only, even on a 120 Hz display.
        if (count > 0 && (point-first).sqrMagnitude > Stability*Stability) count = 0;
        if (sample != room.SampleVersion)
        {
            sample = room.SampleVersion;
            if (count == 0) first = point;
            count = Mathf.Min(Required,count+1);
            candidate = Vector3.Lerp(candidate,point,1f/count);
        }
        if (count < Required) { Hint = "Segure a mira na marca até estabilizar."; return; }
        if (step == Step.B)
        {
            var delta = Vector3.ProjectOnPlane(candidate-Origin,Vector3.up);
            if (delta.sqrMagnitude < 1 || delta.sqrMagnitude > 9)
            {
                Hint = "B deve ficar de 1 a 3 metros de A.";
                return;
            }
        }
        CanMark = true;
        Hint = step == Step.A ? "Marque A nos dois aparelhos." : "Marque B nos dois aparelhos.";
    }

    public void Mark()
    {
        if (!CanMark || !room.Fresh || version != room.MapVersion) return;
        CanMark = false;
        if (step == Step.A)
        {
            Origin = candidate;
            step = Step.B;
            Wait("Agora mire em B no mesmo piso.");
        }
        else if (step == Step.B)
        {
            var axis = Vector3.ProjectOnPlane(candidate-Origin,Vector3.up);
            Baseline = axis.magnitude;
            Heading = Quaternion.LookRotation(axis,Vector3.up);
            step = Step.Confirm;
            confirmation = $"A → B, {Baseline:0.00} m. Confiram a ordem e a distância nos dois celulares.";
            Wait(confirmation);
        }
        else if (step == Step.Confirm)
        {
            step = Step.Playing;
            Valid = true;
            Hint = "Alinhado";
        }
    }
}
