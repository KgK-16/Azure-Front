Shader "AzureFront/NorthernSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        UsePass "AzureFront/Dawn/Sky"
    }
}
