using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class BossRoarDistortionFeature : FullScreenPassRendererFeature
{
    Material runtimeMaterial;
    public override void Create()
    {
        base.Create();
        CoreUtils.Destroy(runtimeMaterial);
        runtimeMaterial=passMaterial!=null?new Material(passMaterial){hideFlags=HideFlags.HideAndDontSave}:null;
    }
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData)
    {
        Camera camera=renderingData.cameraData.camera;
        var effect=BossRoarDistortion.Active;
        if(effect==null||!effect.IsVisible||passMaterial==null||camera!=Camera.main||camera.cameraType!=CameraType.Game) return;
        if(runtimeMaterial==null||runtimeMaterial.shader!=passMaterial.shader) Create();
        effect.Prepare(camera,runtimeMaterial);
        Material assetMaterial=passMaterial;
        try { passMaterial=runtimeMaterial;base.AddRenderPasses(renderer,ref renderingData); }
        finally { passMaterial=assetMaterial; }
    }
    protected override void Dispose(bool disposing)
    { CoreUtils.Destroy(runtimeMaterial);runtimeMaterial=null;base.Dispose(disposing); }
}
