using UnityEngine;
using UnityEngine.Rendering;

public partial class RoBatchingFeature
{
    internal bool SupportsSpriteBatching(out Shader blitShader)
    {
        blitShader = null;
        if (!SystemInfo.supports2DArrayTextures)
            return false;

        if (Application.platform == RuntimePlatform.WebGLPlayer && SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3)
        {
            blitShader = AtlasBlitShader;
            return blitShader && blitShader.isSupported;
        }

        const CopyTextureSupport required = CopyTextureSupport.Basic | CopyTextureSupport.DifferentTypes;
        return (SystemInfo.copyTextureSupport & required) == required;
    }
}
