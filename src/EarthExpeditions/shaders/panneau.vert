#version 450
// Lettres, logo et fonds : un rectangle par entrée, en pixels.
struct Case { vec4 place, coin, teinte, genre; };
layout(set=0,binding=0,std430) readonly buffer Cases { Case c[]; };
layout(push_constant) uniform Ecran { vec4 e; } P;
layout(location=0) out vec2 u; layout(location=1) out vec4 t; layout(location=2) flat out int genre;
void main()
{
    Case k = c[gl_InstanceIndex]; int s = gl_VertexIndex; vec2 v = vec2(s == 1 || s == 4 || s == 5 ? 1.0 : 0.0, s == 2 || s == 3 || s == 5 ? 1.0 : 0.0);
    u = mix(k.coin.xy, k.coin.zw, v); t = k.teinte; genre = int(k.genre.x + 0.5); gl_Position = vec4((k.place.xy + k.place.zw * v) / P.e.xy * 2.0 - 1.0, 0.0, 1.0);
}
