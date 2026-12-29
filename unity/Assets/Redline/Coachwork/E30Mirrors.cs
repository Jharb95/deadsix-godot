using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DeadSix;

namespace Redline
{
    // The centre mirror and both door mirrors have their own reversed UV crops
    // on Coupe's shared shell. One texture covers all three views.
    public static partial class Coupe
    {
        internal static Material RearGlass => materials[Mirror];
    }

    [DisallowMultipleComponent, DefaultExecutionOrder(9200)]
    public sealed class E30Mirrors : MonoBehaviour
    {
        static readonly int Live = Shader.PropertyToID("_Live");
        readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        Car car;
        Camera rear;
        Material glass;
        RenderTexture target;
        double nextCapture;
        bool capturing;

        void Awake()
        {
            car=GetComponentInParent<Car>();
            glass=Coupe.RearGlass;
        }

        void LateUpdate()
        {
            if (capturing) return;
            if (!car || car != Car.Mine || !car.Seated || car.SeenFromBehind || !Player.Here)
            {
                Release();
                return;
            }
            Camera eye=Player.Here.view;
            if (!eye || !eye.isActiveAndEnabled || eye.stereoEnabled ||
                !(RenderPipelineManager.currentPipeline is UniversalRenderPipeline)) return;
            if (target && target.IsCreated() && (Time.timeScale==0 || Time.unscaledTimeAsDouble<nextCapture)) return;

            // Submit outside the render callbacks so this never nests with the
            // street reflection, post-processing, UI or the player's gun camera.
            capturing=true;
            try
            {
                if (!rear)
                {
                    var rig = new GameObject("E30 rear glass") { hideFlags=HideFlags.HideAndDontSave };
                    rear=rig.AddComponent<Camera>();
                    rear.enabled=false;
                    var data=rear.GetUniversalAdditionalCameraData();
                    data.renderType=CameraRenderType.Base;
                    data.renderPostProcessing=false;
                    data.renderShadows=false;
                    data.allowXRRendering=false;
                    data.requiresDepthOption=CameraOverrideOption.Off;
                    data.requiresColorOption=CameraOverrideOption.Off;
                    rear.nearClipPlane=2.55f; // omit the rear window and boot
                    rear.fieldOfView=25;
                    rear.aspect=4;
                    rear.allowHDR=false;
                    rear.allowMSAA=false;
                }
                if (!target)
                {
                    target=new RenderTexture(1024,256,24,RenderTextureFormat.ARGB32)
                    {
                        name="E30 rear view",hideFlags=HideFlags.HideAndDontSave,
                        filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
                        useMipMap=true,autoGenerateMips=false
                    };
                    request.destination=target;
                }
                if (!target.IsCreated() && !target.Create()) throw new System.InvalidOperationException("No rear view texture");
                rear.transform.SetPositionAndRotation(transform.TransformPoint(0,1.212f,.16f),
                    transform.rotation*Quaternion.Euler(5.2f,180,0));
                rear.farClipPlane=eye.farClipPlane;
                rear.backgroundColor=eye.backgroundColor;
                rear.clearFlags=eye.clearFlags==CameraClearFlags.Skybox?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
                rear.cullingMask=eye.cullingMask & ~(1 << 5) & ~(1 << DeadSix.Layers.Gun);
                if (!RenderPipeline.SupportsRenderRequest(rear,request)) throw new System.NotSupportedException("No URP single-camera rendering");
                RenderPipeline.SubmitRenderRequest(rear,request);
                target.GenerateMips();
                glass.mainTexture=target;
                glass.SetFloat(Live,1);
                nextCapture=Time.unscaledTimeAsDouble+1d/30;
            }
            catch(System.Exception e)
            {
                Debug.LogWarning("E30 rear mirrors using ambient reflection. "+e.Message,this);
                enabled=false;
            }
            finally { capturing=false; }
        }

        void OnDisable() => Release();

        void Release()
        {
            if (rear) { Destroy(rear.gameObject); rear=null; }
            if (!target) return;
            if (glass && glass.mainTexture==target)
            {
                glass.SetFloat(Live,0);
                glass.mainTexture=null;
            }
            request.destination=null;
            target.Release();
            Destroy(target);
            target=null;
            nextCapture=0;
        }
    }
}

