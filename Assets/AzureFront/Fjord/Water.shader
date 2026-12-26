Shader "AzureFront/FjordWater"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        UsePass "AzureFront/Sunrise Ocean/WaterDepth"
        UsePass "AzureFront/Sunrise Ocean/WaterNormals"
        UsePass "AzureFront/Sunrise Ocean/Water"
    }
}
