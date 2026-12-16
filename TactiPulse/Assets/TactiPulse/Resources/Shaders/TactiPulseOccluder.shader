// Writes depth and no colour. Arena pictures are flat, so these invisible boxes let the
// cover drawn in them hide characters and shots that pass behind it.
Shader "TactiPulse/Occluder"
{
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On
            ZTest LEqual
            ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 vert(float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
            fixed4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
