Shader "Zoo/Blob"
{
    Properties { _MainTex ("Gradient", 2D) = "white" {} _Tint ("Shadow colour", Color) = (0.42,0.5,0.72,1) _Strength ("Strength", Range(0,1)) = 0.55 }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Offset -2, -2
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Tint; half _Strength;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; UNITY_SETUP_INSTANCE_ID(v); o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target { half a = tex2D(_MainTex, i.uv).r * _Strength; return fixed4(lerp(fixed3(1,1,1), _Tint.rgb, a), 1); }
            ENDCG
        }
    }
    Fallback Off
}
