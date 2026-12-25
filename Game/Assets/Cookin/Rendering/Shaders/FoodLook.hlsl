#ifndef COOKIN_FOOD_LOOK
#define COOKIN_FOOD_LOOK

// Turns the simulated state of the food into colour. Nothing here is a visual effect of its own:
// every colour is worked out from temperature (C), water left (share), firmness (share) and browning.
// The same scales are written in FoodPalette.cs for the legend. Change both together.

float _FoodView;    // 0 food, 1 temperature, 2 water, 3 softness, 4 browning
float4 _HeatRange;  // coldest and hottest temperature on the colour scale

float3 ToLinear(float3 c) { return c <= 0.04045 ? c / 12.92 : pow(max((c + 0.055) / 1.055, 0.0), 2.4); }

float3 HeatRamp(float t)
{
    t = saturate(t);
    const float3 c0 = float3(0.000219, 0.001651, -0.019481), c1 = float3(0.106513, 0.563956, 3.932712);
    const float3 c2 = float3(11.602493, -3.972854, -15.942394), c3 = float3(-41.703996, 17.436399, 44.354145);
    const float3 c4 = float3(77.162936, -33.402359, -81.807309), c5 = float3(-71.319428, 32.626064, 73.209520);
    const float3 c6 = float3(25.131126, -12.242669, -23.070325);
    return ToLinear(saturate(c0 + t * (c1 + t * (c2 + t * (c3 + t * (c4 + t * (c5 + t * c6)))))));
}

// Colours measured on fried potato (Gikundi 2024; Abduh 2021 for the darkest two), as a share of the pale one,
// placed by how much lightness was lost. browning is darkening: lightness falls as exp(-browning).
float3 BrownRamp(float3 pale, float browning)
{
    const float at[6] = { 0.0, 0.149, 0.270, 0.351, 0.859, 1.453 };
    const float3 share[6] =
    {
        float3(1.000, 1.000, 1.000), float3(0.779, 0.668, 0.481), float3(0.629, 0.481, 0.371),
        float3(0.520, 0.397, 0.323), float3(0.166, 0.134, 0.173), float3(0.0585, 0.0465, 0.0704)
    };
    for (int i = 1; i < 6; i++)
        if (browning < at[i]) return pale * lerp(share[i - 1], share[i], (browning - at[i - 1]) / (at[i] - at[i - 1]));
    return pale * share[5];
}

// state: temperature, water left, firmness, browning
float3 FoodColour(float3 raw, float4 state)
{
    if (_FoodView < 0.5)
    {
        // Cooked starch turns the flesh yellower and a little see-through; drying makes it paler again.
        float3 cooked = raw * float3(0.97, 0.90, 0.66);
        float3 c = lerp(raw, cooked, saturate(1.15 * (1.0 - state.z)));
        c = lerp(c, raw * 1.03, saturate(1.0 - state.y) * 0.5);
        return BrownRamp(c, state.w);
    }
    if (_FoodView < 1.5) return HeatRamp((state.x - _HeatRange.x) / (_HeatRange.y - _HeatRange.x));
    if (_FoodView < 2.5) return ToLinear(lerp(float3(0.96, 0.93, 0.86), float3(0.03, 0.29, 0.56), saturate(state.y)));
    if (_FoodView < 3.5) return ToLinear(lerp(float3(0.95, 0.94, 0.88), float3(0.05, 0.38, 0.27), saturate(1.0 - state.z)));
    return BrownRamp(ToLinear(float3(0.97, 0.94, 0.84)), state.w);
}

bool IsMeasuring() { return _FoodView > 0.5; }

#endif
