#version 450
layout(location=0) in vec3 vL; layout(location=0) out vec4 couleur;
void main() { couleur = vec4(vL, 1.0); }
