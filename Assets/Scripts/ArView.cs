using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.XR.CoreUtils;
using UnityEngine.SpatialTracking;
using UnityEngine.XR.ARFoundation;
#endif

[DefaultExecutionOrder(-50)]
public sealed class ArView : MonoBehaviour
{
    public Camera Cam { get; private set; }
    public RoomDepth Room { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
    public bool Ready => ARSession.state == ARSessionState.SessionTracking;
    public string Status => ARSession.state switch
    {
        ARSessionState.Unsupported => "AR indisponível neste aparelho.",
        ARSessionState.NeedsInstall => "Instale os Serviços do Google Play para RA.",
        ARSessionState.Installing => "Instalando os serviços de RA…",
        ARSessionState.SessionTracking => Room.FloorStatus,
        _ => UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)
            ? "Mova o celular lentamente em um ambiente iluminado."
            : "Permita o acesso à câmera nas configurações do Android."
    };
#else
    public bool Ready => true;
    public string Status => "Simulação • arraste com o botão direito para mirar";
    Vector3 lastMouse;
    float yaw, pitch;
#endif

    void Awake()
    {
        var rig = new GameObject("XR Origin");
        rig.SetActive(false);
        rig.transform.SetParent(transform, false);
        var offset = new GameObject("Camera Offset");
        offset.transform.SetParent(rig.transform, false);
        var lens = new GameObject("Main Camera");
        lens.tag = "MainCamera";
        lens.transform.SetParent(offset.transform, false);
        Cam = lens.AddComponent<Camera>();
        Cam.nearClipPlane = 0.025f;
        Cam.farClipPlane = 100f;
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = new Color32(20, 35, 48, 255);

#if UNITY_ANDROID && !UNITY_EDITOR
        var origin = rig.AddComponent<XROrigin>();
        origin.CameraFloorOffsetObject = offset;
        origin.CameraYOffset = 0;
        origin.Camera = Cam;
        lens.AddComponent<ARCameraManager>();
        Room = new RoomDepth(Cam, rig);
        lens.AddComponent<ARCameraBackground>();
        var driver = lens.AddComponent<TrackedPoseDriver>();
        driver.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice, TrackedPoseDriver.TrackedPose.ColorCamera);

        var session = new GameObject("AR Session");
        session.transform.SetParent(transform, false);
        session.AddComponent<ARInputManager>();
        session.AddComponent<ARSession>();
#else
        Room = new RoomDepth(Cam, rig);
#endif
        rig.SetActive(true);
    }

#if !UNITY_ANDROID || UNITY_EDITOR
    void Update()
    {
        var mouse = Input.mousePosition;
        if (Input.GetMouseButton(1) && !Input.GetMouseButtonDown(1))
        {
            var delta = (mouse - lastMouse) * (Cam.fieldOfView / Mathf.Max(1, Screen.height));
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            Cam.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
        }
        lastMouse = mouse;
    }
#endif
}
