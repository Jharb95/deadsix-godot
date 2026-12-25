// The few things the game uses from Unity's render pipeline package, so check.py can compile without it.
using System.Collections.Generic;

namespace UnityEngine.Rendering
{
    public class VolumeProfile : ScriptableObject { }

    public class Volume : MonoBehaviour
    {
        public bool isGlobal { get; set; }
        public VolumeProfile sharedProfile;
    }
}

namespace UnityEngine.Rendering.Universal
{
    public enum CameraRenderType { Base, Overlay }

    public class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing { get; set; }
        public CameraRenderType renderType { get; set; }
        public List<Camera> cameraStack => null;
        public void SetRenderer(int index) { }
    }

    public static class CameraExtensions
    {
        public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null;
    }
}
