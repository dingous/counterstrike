using UnityEngine;
using UnityEngine.Rendering;

// Only camera-local weapons receive these parts. Poses are sampled from combat
// time, so an interrupted reload needs no coroutine or deferred reset.
public sealed class FirstPersonGrip : MonoBehaviour
{
    static Material fabric;
    Transform support, magazine;

    Transform Part(string resource)
    {
        var part = new GameObject(resource);
        part.transform.SetParent(transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>(resource);
        var surface = part.AddComponent<MeshRenderer>();
        surface.sharedMaterial = fabric;
        surface.shadowCastingMode = ShadowCastingMode.Off;
        surface.receiveShadows = false;
        return part.transform;
    }

    public void Equip(bool left)
    {
        if (!fabric)
            fabric = new Material(Resources.Load<Shader>("Grip")) {
                mainTexture = Resources.Load<Texture2D>("GloveAtlas")
            };
        var hand = Part("FiringHand");
        if (left) hand.localScale = new Vector3(-1,1,1);
        else support = Part("SupportHand");
        magazine = Part("SpareMagazine");
        magazine.gameObject.SetActive(false);
    }

    static float Ease(float start, float end, float phase) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start,end,phase));

    public void Pose(float phase, bool dual, bool reduced)
    {
        bool assist = support && !dual;
        if (support && support.gameObject.activeSelf != assist)
            support.gameObject.SetActive(assist);

        float release = Ease(.04f,.27f,phase) - Ease(.72f,.96f,phase);
        float travel = Ease(.24f,.43f,phase) - Ease(.46f,.70f,phase);
        float distance = travel * (reduced ? .055f : .117f);
        var axis = Quaternion.Euler(14,0,0);
        var slide = axis * Vector3.down * distance;
        bool visible = distance > .001f;
        if (magazine.gameObject.activeSelf != visible)
            magazine.gameObject.SetActive(visible);
        if (visible)
            magazine.SetLocalPositionAndRotation(new Vector3(0,-.151f,-.076f)+slide, axis);

        if (!assist) return;
        // Clear the knuckles before moving under the magazine well.
        float arc = 4 * release * (1-release);
        var turn = Quaternion.Euler(12*release, -9*release, -14*arc);
        var pivot = new Vector3(0,-.10f,-.02f);
        var offset = new Vector3(-.047f*arc, -.060f*release, -.033f*release);
        support.SetLocalPositionAndRotation(pivot - turn*pivot + offset + slide, turn);
    }
}
