#version 450
layout(location=0) out vec2 u;
void main() { u = vec2(float((gl_VertexIndex << 1) & 2), float(gl_VertexIndex & 2)); gl_Position = vec4(u * 2.0 - 1.0, 0.0, 1.0); }
