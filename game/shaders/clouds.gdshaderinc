// The clouds, shared by the sky, which draws them, and the land, which lies in their shadow. Noise octaves tied to the plane,
// like those in noise.gdshaderinc but larger. They fade in and out with their size, see Terrain.SetClouds.

const int CLOUD_OCTAVES = 8;
const float CLOUD_CELLS = 64.0; // period of the texture; that of cloud_base is a multiple of it
uniform sampler3D cloud_texture : filter_linear, repeat_enable; // a random number for each cell
uniform vec2 cloud_base[CLOUD_OCTAVES];
uniform float cloud_size[CLOUD_OCTAVES];
uniform float cloud_weight[CLOUD_OCTAVES]; // for where clouds are; sum 1
uniform float cloud_detail[CLOUD_OCTAVES]; // for their outline; sum 1
uniform float cloud_amount = 0.0; // 0 to 1
uniform float cloud_shadow = 0.0; // 0 to 1
uniform float cloud_lid = 360.0;  // height above the viewer at which the clouds block the sun
uniform vec2 cloud_shift;         // from a point at the height of the viewer to where the light of the sun passes the clouds

float cloud_value(vec3 p) {
    vec3 i = floor(p), f = p - i;
    return textureLod(cloud_texture, (i + f * f * (3.0 - 2.0 * f) + 0.5) / CLOUD_CELLS, 0.0).r;
}

// How thick the clouds are above a point, 0 to 1
float cloud_cover(vec2 p) {
    if (cloud_amount <= 0.0) return 0.0;
    float sum = 0.0;
    for (int i = 0; i < CLOUD_OCTAVES; i++) {
        if (cloud_weight[i] < 0.001) continue;
        vec2 q = p / cloud_size[i] + cloud_base[i] + TIME * vec2(0.012, 0.005); // the same for all octaves, see octave_level
        sum += cloud_weight[i] * cloud_value(vec3(q.x, 3.0, q.y));
    }
    return clamp((sum - 0.72 + 0.45 * cloud_amount) * 3.2, 0.0, 1.0);
}

// 1 in the sun, less in the shadow
float sunlit(vec2 p) {
    return cloud_shadow <= 0.0 ? 1.0 : 1.0 - 0.62 * cloud_shadow * smoothstep(0.05, 0.6, cloud_cover(p + cloud_shift));
}

// Share of a line of sight that lies in the sun; "eye" is relative to the scene, "far" its length. Gaps between clouds become shafts of light.
float sunny_way(vec3 eye, vec3 dir, float far) {
    if (cloud_amount <= 0.0) return 1.0;
    float sum = 0.0;
    for (int i = 0; i < 8; i++) {
        vec3 way = dir * far * (float(i) + 0.5) / 8.0;
        sum += 1.0 - smoothstep(0.05, 0.45, cloud_cover(eye.xz + way.xz + cloud_shift * (1.0 - way.y / cloud_lid)));
    }
    return sum / 8.0;
}
