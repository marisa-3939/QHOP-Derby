using UnityEngine.Rendering.Universal;

namespace QHop.Sky
{
    public sealed class SkyRouteHazeFeature : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data){
            if(passMaterial && data.cameraData.camera.TryGetComponent<SkyRouteHaze>(out var haze)
                && haze.isActiveAndEnabled && haze.Bind(passMaterial))
                base.AddRenderPasses(renderer,ref data);
        }
    }
}
