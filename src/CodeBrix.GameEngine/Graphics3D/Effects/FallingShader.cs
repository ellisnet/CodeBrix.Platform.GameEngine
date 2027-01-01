namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>The shader of rain and snow.</summary>
internal static class FallingShader
{
    /// <summary>
    /// Everything that falls is worked out from its number and the clock, with no buffer of its own. It fills boxes around
    /// the camera; what leaves a box at one side comes in at the other, where it is faded out, so the camera may turn and
    /// move as it likes. All positions are relative to the camera.
    /// </summary>
    public const string Source = @"
struct Globals {
    // The camera without its position.
    view_projection: mat4x4<f32>,
    // xyz: the velocity; w: the seconds of motion a streak shows.
    velocity: vec4<f32>,
    // x: the width; y: 1 for snow; z: the opacity; w: how many fall, with a fraction.
    shape: vec4<f32>,
    // x: the size of the smallest box; y: the width of a pixel at distance 1 (or anywhere, for z = 1); z: 1 for a camera
    // without perspective; w: 1 to encode the colour for the target.
    view: vec4<f32>,
    // rgb: the colour; a: the seed.
    color: vec4<f32>,
    // rgb: the light from everywhere; w: how many local lights there are.
    light: vec4<f32>,
    // x: the phase of the sway, in turns times 8; y: how far it goes; z: the clock of the splashes; w: their width.
    motion: vec4<f32>,
    // xyz: the place of the camera in the box of the splashes, 0..1, and the height of the ground; w: the size of the box.
    ground: vec4<f32>,
    // For each box: how far everything has fallen, in boxes (0..8), and the place of the camera in the box (0..1).
    travel: array<vec4<f32>, 3>,
    camera: array<vec4<f32>, 3>,
    // For each local light: xyz its place and w its range; rgb its light.
    light_place: array<vec4<f32>, 4>,
    light_color: array<vec4<f32>, 4>,
};

@group(0) @binding(0) var<uniform> g: Globals;

struct Vertex {
    @builtin(position) clip: vec4<f32>,
    @location(0) corner: vec2<f32>,
    @location(1) color: vec4<f32>,
    @location(2) @interpolate(flat) age: f32,
};

fn pcg3(value: vec3<u32>) -> vec3<u32> {
    var v = value * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v = v ^ (v >> vec3<u32>(16u));
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}

fn random3(index: u32, more: u32) -> vec3<f32> {
    return vec3<f32>(pcg3(vec3<u32>(index, more, u32(g.color.a))) >> vec3<u32>(8u)) / 16777216.0;
}

fn corner_of(index: u32) -> vec2<f32> {
    var corners = array<vec2<f32>, 6>(
        vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, -1.0), vec2<f32>(1.0, 1.0),
        vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, 1.0), vec2<f32>(-1.0, 1.0));
    return corners[index];
}

fn light_at(place: vec3<f32>) -> vec3<f32> {
    var sum = g.light.rgb;
    for (var i = 0u; i < u32(g.light.w); i++) {
        let away = g.light_place[i].xyz - place;
        let squared = dot(away, away);
        let part = squared / (g.light_place[i].w * g.light_place[i].w);
        let window = max(1.0 - part * part, 0.0);
        sum += g.light_color[i].rgb * (window * window / max(squared, 0.25));
    }
    return sum;
}

fn pixel_at(distance: f32) -> f32 {
    return g.view.y * select(distance, 1.0, g.view.z > 0.5);
}

fn nothing() -> Vertex {
    return Vertex(vec4<f32>(0.0, 0.0, -2.0, 1.0), vec2<f32>(0.0), vec4<f32>(0.0), 0.0);
}

@vertex
fn vs_falling(@builtin(vertex_index) index: u32, @builtin(instance_index) instance: u32) -> Vertex {
    // Half of them are near, a quarter farther away and a quarter far away, where each stands for several.
    let part = instance & 3u;
    let box_index = select(part - 1u, 0u, part == 0u);
    let scale = pow(2.3, f32(box_index));
    let box_size = g.view.x * scale;
    let random = random3(instance, 0u);
    let more = random3(instance, 1u);

    // Some fall faster than others. In eighths, so that nothing jumps when the travel starts over at 8 boxes.
    let pace = (6.0 + floor(more.x * 4.99)) / 8.0;
    let inside = fract(random + g.travel[box_index].xyz * pace - g.camera[box_index].xyz);
    var place = (inside - 0.5) * box_size;
    let snow = g.shape.y > 0.5;
    if (snow) {
        let turn = g.motion.x * (6.0 + floor(more.y * 4.99)) / 8.0;
        place += vec3<f32>(sin(6.2831853 * (turn + more.z)), 0.0, cos(6.2831853 * (turn * 0.5 + random.y))) * g.motion.y;
    }

    let distance = length(place);
    var alpha = g.shape.z * (1.0 - smoothstep(0.3, 0.5, distance / box_size));
    alpha *= clamp((g.shape.w - f32(instance)) * 0.02, 0.0, 1.0);
    let corner = corner_of(index);
    var output: Vertex;
    var world: vec3<f32>;
    if (snow) {
        alpha *= smoothstep(0.35, 1.2, distance);
        let wanted = g.shape.x * (0.5 + more.z * more.z) * sqrt(scale);
        let size = max(wanted, 1.5 * pixel_at(distance));
        alpha *= wanted / size;
        let toward = place / max(distance, 0.001);
        let right = normalize(cross(toward, vec3<f32>(0.0, 1.0, 0.0013)));
        world = place + (right * corner.x + cross(right, toward) * corner.y) * (size * 0.5);
    } else {
        alpha *= smoothstep(0.5, 2.5, distance);
        let motion = g.velocity.xyz * pace;
        let speed = max(length(motion), 0.001);
        let along = motion / speed;
        let sideways = cross(along, place);
        let side = sideways / max(length(sideways), 0.001);
        let wanted = g.shape.x * (0.7 + 0.6 * more.y) * scale;
        let width = max(wanted, 1.2 * pixel_at(distance));
        alpha *= clamp(wanted / width, 0.25, 1.0);
        let stretch = speed * g.velocity.w * (0.7 + 0.6 * more.z);
        world = place + along * (corner.y * stretch * 0.5) + side * (corner.x * width * 0.5);
    }

    if (alpha < 0.002) {
        return nothing();
    }

    output.clip = g.view_projection * vec4<f32>(world, 1.0);
    output.corner = corner;
    output.color = vec4<f32>(g.color.rgb * light_at(place), alpha);
    output.age = -1.0;
    return output;
}

@vertex
fn vs_splash(@builtin(vertex_index) index: u32, @builtin(instance_index) instance: u32) -> Vertex {
    // A splash lives for one turn of the clock and is then somewhere else.
    let own = random3(instance, 2u);
    let turn = g.motion.z + own.x;
    let round = u32(floor(turn)) & 1023u;
    let age = fract(turn);
    let random = random3(instance, 16u + round);
    let inside = fract(random.xy - g.ground.xz) - 0.5;
    let place = vec3<f32>(inside.x * g.ground.w, g.ground.y + 0.015, inside.y * g.ground.w);
    let distance = length(place);
    let size = g.motion.w * (0.25 + 0.75 * sqrt(age)) * (0.6 + 0.8 * random.z);
    var alpha = g.shape.z * 1.6 * (1.0 - age) * (1.0 - age) * (1.0 - smoothstep(0.3, 0.5, distance / g.ground.w));
    alpha *= clamp((g.shape.w * 0.25 - f32(instance)) * 0.02, 0.0, 1.0);
    if (alpha < 0.002) {
        return nothing();
    }

    let corner = corner_of(index);
    var output: Vertex;
    output.clip = g.view_projection * vec4<f32>(place + vec3<f32>(corner.x, 0.0, -corner.y) * size, 1.0);
    output.corner = corner;
    output.color = vec4<f32>(g.color.rgb * light_at(place), min(alpha, 1.0));
    output.age = age;
    return output;
}

fn encode(value: vec3<f32>) -> vec3<f32> {
    let c = clamp(value, vec3<f32>(0.0), vec3<f32>(1.0));
    return select(1.055 * pow(c, vec3<f32>(1.0 / 2.4)) - vec3<f32>(0.055), c * 12.92, c <= vec3<f32>(0.0031308));
}

@fragment
fn fs_main(input: Vertex) -> @location(0) vec4<f32> {
    let c = input.corner;
    var cover: f32;
    if (input.age >= 0.0) {
        // A ring, and a bright point in its middle while it is young.
        let r = length(c);
        let ring = max(1.0 - abs(r - 0.8) * 6.0, 0.0);
        let middle = max(1.0 - r * 3.0, 0.0) * max(1.0 - input.age * 3.0, 0.0);
        cover = max(ring * 0.7, middle);
    } else if (g.shape.y > 0.5) {
        let soft = max(1.0 - dot(c, c), 0.0);
        cover = soft * sqrt(soft);
    } else {
        // Thick in front and thin behind, and soft at the sides.
        let behind = 0.5 - c.y * 0.5;
        cover = (1.0 - c.x * c.x) * smoothstep(1.0, 0.75, abs(c.y)) * mix(1.0, 0.45, behind);
    }

    let alpha = cover * input.color.a;
    var rgb = input.color.rgb;
    if (g.view.w > 0.5) {
        rgb = encode(rgb);
    }
    return vec4<f32>(rgb * alpha, alpha);
}
";
}
