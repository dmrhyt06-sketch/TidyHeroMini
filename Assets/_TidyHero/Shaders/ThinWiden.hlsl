// Shared by TidyHero/ThinLit's passes (Forward, DepthOnly, DepthNormals use the same widening, so the ink pass sees
// exactly the drawn shape). Pushes a thin part out so it is never thinner than _ThinMinPx pixels on screen.
// Round parts (_ThinBox 0): along the (smooth) normal, from a real half width _ThinRadius.
// Boxes (_ThinBox 1, Unity's unit cube, centered): each object axis grows on its own, from the object's own half size,
// with every corner moving with its sign, so the box stays closed (no cracks at its hard edges).
// Growth eases in: r' = (r^4 + want^4)^(1/4); close up (wider than the minimum) nothing changes.
#ifndef TIDYHERO_THIN_WIDEN
#define TIDYHERO_THIN_WIDEN

float ThinWant(float3 positionWS)
{
    float depth = max(-mul(UNITY_MATRIX_V, float4(positionWS, 1.0)).z, 0.02);
    float pixel = 2.0 * depth / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);   // m per pixel at that depth
    return 0.5 * _ThinMinPx * pixel;
}

float ThinGrow(float r, float want)
{
    r = max(r, 1e-4);
    return sqrt(sqrt(r * r * r * r + want * want * want * want)) - r;
}

float3 ThinWidenOS(float3 positionOS, float3 normalOS)
{
    float3 positionWS = TransformObjectToWorld(positionOS);
    float want = ThinWant(positionWS);
    if (_ThinBox > 0.5)
    {
        float3x3 m = (float3x3)GetObjectToWorldMatrix();
        float3 axisLength = max(float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)), 1e-5);
        float3 halfSize = 0.5 * axisLength;
        float3 grow = float3(ThinGrow(halfSize.x, want), ThinGrow(halfSize.y, want), ThinGrow(halfSize.z, want));
        return positionOS + sign(positionOS) * grow / axisLength;
    }
    positionWS += SafeNormalize(TransformObjectToWorldNormal(normalOS)) * ThinGrow(_ThinRadius, want);
    return TransformWorldToObject(positionWS);
}

#endif
