Shader "ShootingGame/Starfield Skybox"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Space Image", 2D) = "black" {}
        _Exposure ("Exposure", Range(0, 4)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        _Tiling ("Image Repeats Per Face", Range(1, 8)) = 2
        _BlendSharpness ("Face Blend Sharpness", Range(1, 32)) = 6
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
            float _BlendSharpness;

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

            // The photo is not tileable, so plain repeats show a line where its left and right edges meet.
            // Mirroring every other repeat keeps neighbouring tiles continuous at the joins.
            half3 SampleMirrored(float2 faceUv)
            {
                // Equal image-pixel scale on both axes preserves the source aspect ratio.
                float aspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
                float2 uv = (faceUv * 0.5 + 0.5) * float2(_Tiling / aspect, _Tiling);
                float2 mirrored = 1.0 - abs(frac(uv * 0.5) * 2.0 - 1.0);
                // Use the derivatives of the unfolded coordinates so mip selection stays smooth across folds.
                return tex2Dgrad(_MainTex, mirrored, ddx(uv), ddy(uv)).rgb;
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

                // Project onto the three axis planes (cube faces) to avoid stretching at spherical poles.
                // Instead of switching faces abruptly, blend the projections by how directly the view faces
                // each axis, so cube edges fade into each other instead of showing a hard line.
                float3 axis = abs(direction);
                float3 weights = pow(axis, _BlendSharpness);
                weights /= weights.x + weights.y + weights.z;

                // Limit the projection where a plane is seen edge-on; its weight is negligible there anyway.
                float3 safeAxis = max(axis, 0.25);
                float2 uvX = float2(-direction.z * sign(direction.x), direction.y) / safeAxis.x;
                float2 uvY = float2(direction.x, -direction.z * sign(direction.y)) / safeAxis.y;
                float2 uvZ = float2(direction.x * sign(direction.z), direction.y) / safeAxis.z;

                half3 color =
                    SampleMirrored(uvX) * weights.x +
                    SampleMirrored(uvY) * weights.y +
                    SampleMirrored(uvZ) * weights.z;
                return half4(color * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
