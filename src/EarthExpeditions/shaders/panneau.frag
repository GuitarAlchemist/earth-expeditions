#version 450
layout(set=0,binding=1) uniform sampler2D tLettres; layout(set=0,binding=2) uniform sampler2D tLogo;
layout(location=0) in vec2 u; layout(location=1) in vec4 t; layout(location=2) flat in int genre;
layout(location=0) out vec4 couleur;
// genre 0 : lettre ; 1 : logo, sans aucune retouche ; 2 : fond uni
void main() { vec4 l = texture(tLogo, u); float a = t.a * texture(tLettres, u).a; couleur = genre == 1 ? vec4(l.rgb * l.a, l.a) * t.a : genre == 2 ? vec4(t.rgb * t.a, t.a) : vec4(t.rgb * a, a); }
