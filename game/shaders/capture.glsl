#[compute]
#version 450

// Turns the finished picture into the format of video encoders (NV12, BT.709): brightness for every pixel, followed by colour
// for every two by two. That is less than half the data to bring back from the graphics card. See Capture.cs.

layout(local_size_x = 8, local_size_y = 8) in; // each invocation does 4 x 2 pixels

layout(set = 0, binding = 0) uniform sampler2D picture;
layout(set = 0, binding = 1, std430) restrict writeonly buffer Target { uint words[]; };

layout(push_constant, std430) uniform Params {
    ivec2 size;      // of the video; the width is a multiple of 4, the height of 2
    vec2 pixel;      // of the video, in texture coordinates
};

void main() {
    ivec2 block = ivec2(gl_GlobalInvocationID.xy);
    if (any(greaterThanEqual(block * ivec2(4, 2), size))) return;
    const vec3 weights = vec3(0.2126, 0.7152, 0.0722);
    int row = size.x / 4;
    vec3 sums[2] = vec3[2](vec3(0), vec3(0));
    for (int y = 0; y < 2; y++) {
        vec4 light;
        for (int x = 0; x < 4; x++) {
            vec3 c = textureLod(picture, (vec2(block * ivec2(4, 2) + ivec2(x, y)) + 0.5) * pixel, 0.0).rgb;
            light[x] = dot(c, weights);
            sums[x / 2] += c * 0.25;
        }
        words[(block.y * 2 + y) * row + block.x] = packUnorm4x8((16.0 + 219.0 * light) / 255.0);
    }
    vec4 color;
    for (int i = 0; i < 2; i++) {
        float l = dot(sums[i], weights);
        color[2 * i] = (sums[i].b - l) / 1.8556;
        color[2 * i + 1] = (sums[i].r - l) / 1.5748;
    }
    words[(size.y + block.y) * row + block.x] = packUnorm4x8((128.0 + 224.0 * color) / 255.0);
}
