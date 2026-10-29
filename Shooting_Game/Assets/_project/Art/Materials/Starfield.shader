Shader "ShootingGame/Starfield Skybox"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Space Image", 2D) = "black" {}
        _Exposure ("Exposure", Range(0, 4)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        _Tiling ("Image Repeats Per Face", Range(1, 8)) = 2
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Exposure;
            float _Rotation;
            float _Tiling;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.direction = input.vertex.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                float angle = _Rotation * UNITY_PI / 180.0;
                float sine, cosine;
                sincos(angle, sine, cosine);
                direction.xz = float2(
                    cosine * direction.x - sine * direction.z,
                    sine * direction.x + cosine * direction.z);

                // Project onto cube faces to avoid stretching at spherical poles.
                float3 axis = abs(direction);
                float2 uv;
                if (axis.z >= axis.x && axis.z >= axis.y)
                    uv = float2(direction.x * sign(direction.z), direction.y) / axis.z;
                else if (axis.x >= axis.y)
                    uv = float2(-direction.z * sign(direction.x), direction.y) / axis.x;
                else
                    uv = float2(direction.x, -direction.z * sign(direction.y)) / axis.y;

                // Equal image-pixel scale on both axes preserves the source aspect ratio.
                float aspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
                uv = (uv * 0.5 + 0.5) * float2(_Tiling / aspect, _Tiling);
                return half4(tex2D(_MainTex, uv).rgb * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
