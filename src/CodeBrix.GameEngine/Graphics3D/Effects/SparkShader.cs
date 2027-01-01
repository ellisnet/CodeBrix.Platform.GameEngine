namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>The shader of the sparks, the fire and the smoke of an explosion.</summary>
internal static class SparkShader
{
    /// <summary>
    /// The whole way of a spark is worked out from its number and the age of the explosion, with no buffer of its own. That
    /// is what lets it shoot out, hang and float up: a particle that is pushed on from picture to picture has one pull for
    /// its whole life. All positions are relative to the camera.
    /// </summary>
    public const string Source = @"
struct Globals {
    // The camera without its position.
    view_projection: mat4x4<f32>,
    // xyz: the middle of the explosion; w: its age.
    place: vec4<f32>,
    // x: how far the sparks shoot; y: the force; z: how long they hang; w: how fast they rise.
    way: vec4<f32>,
    // x: how fast they circle; y: how far they sway; z: how strongly they twinkle; w: the part that floats.
    play: vec4<f32>,
    // x: the shortest life; y: the longest; z: the width; w: the brightness.
    spark: vec4<f32>,
    // rgb: the colour at the bang; a: the seed.
    hot: vec4<f32>,
    // rgb: the colour in the air; a: the strength of the fire.
    color: vec4<f32>,
    // rgb: the colour at the end; a: the size of the explosion.
    cold: vec4<f32>,
    // xyz: how far the wind has carried everything; w: the height of the ground, from the camera.
    blown: vec4<f32>,
    // x: the width of a pixel at distance 1 (or anywhere, for y = 1); y: 1 for a camera without perspective; z: 1 to encode
    // the colour for the target; w: the strength.
    view: vec4<f32>,
};

@group(0) @binding(0) var<uniform> g: Globals;

struct Vertex {
    @builtin(position) clip: vec4<f32>,
    // In half widths, from the middle.
    @location(0) corner: vec2<f32>,
    // rgb: the light; a: how much is hidden behind it.
    @location(1) color: vec4<f32>,
    // How far the middle line goes to both sides, in half widths; less than 0 for a puff.
    @location(2) @interpolate(flat) line: f32,
};

fn pcg3(value: vec3<u32>) -> vec3<u32> {
    var v = value * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v = v ^ (v >> vec3<u32>(16u));
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}

fn random3(index: u32, more: u32) -> vec3<f32> {
    return vec3<f32>(pcg3(vec3<u32>(index, more, u32(g.hot.a))) >> vec3<u32>(8u)) / 16777216.0;
}

fn corner_of(index: u32) -> vec2<f32> {
    var corners = array<vec2<f32>, 6>(
        vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, -1.0), vec2<f32>(1.0, 1.0),
        vec2<f32>(-1.0, -1.0), vec2<f32>(1.0, 1.0), vec2<f32>(-1.0, 1.0));
    return corners[index];
}

fn nothing() -> Vertex {
    return Vertex(vec4<f32>(0.0, 0.0, -2.0, 1.0), vec2<f32>(0.0), vec4<f32>(0.0), 0.0);
}

fn direction_of(random: vec2<f32>) -> vec3<f32> {
    let y = random.x * 2.0 - 1.0;
    let round = sqrt(max(1.0 - y * y, 0.0));
    let angle = 6.2831853 * random.y;
    return vec3<f32>(round * cos(angle), y, round * sin(angle));
}

// 0 before its time and then the time itself, with a soft bend between them.
fn softly_from(time: f32) -> f32 {
    return select(log(1.0 + exp(3.0 * min(time, 8.0))) / 3.0, time, time > 8.0);
}

struct Spark {
    direction: vec3<f32>,
    floats: bool,
    one: vec3<f32>,
    two: vec3<f32>,
};

fn way_of(spark: Spark, time: f32) -> vec3<f32> {
    let size = g.cold.a;
    let t = max(time, 0.0);
    let force = g.way.y * (0.8 + 0.5 * spark.one.y);

    // Most of them go far, and a few stay near the middle.
    let far = g.way.x * size * (0.16 + 0.84 * sqrt(spark.one.x));
    let gone = 1.0 - exp(-force * t);
    var place = spark.direction * far * gone;
    if (spark.floats) {
        let up = softly_from(t - g.way.z * (0.6 + 0.8 * spark.two.x));
        let close = 1.0 - 0.4 * (1.0 - exp(-0.4 * up));
        let angle = g.play.x * up * (0.5 + spark.two.y);
        let c = cos(angle);
        let s = sin(angle);
        place = vec3<f32>((place.x * c - place.z * s) * close, place.y, (place.x * s + place.z * c) * close);
        let phase = 6.2831853 * spark.two.z;
        let sway = g.play.y * size * (1.0 - exp(-up));
        place += vec3<f32>(sin(phase + 1.3 * up), 0.35 * sin(phase * 3.0 + 1.9 * up), cos(phase * 2.0 + 1.1 * up)) * sway;
        place.y += size * (g.way.w * up * (0.55 + 0.9 * spark.one.z) - 0.3 * (1.0 - exp(-1.2 * t)));
    } else {
        // It falls, and the air holds it back.
        place.y -= size * (6.0 / force) * (t - gone / force);
    }

    place += g.blown.xyz * (0.7 + 0.6 * spark.two.y) + g.place.xyz;
    if (place.y < g.blown.w) {
        place.y = g.blown.w + 0.4 * (g.blown.w - place.y);
    }

    return place;
}

@vertex
fn vs_spark(@builtin(vertex_index) index: u32, @builtin(instance_index) instance: u32) -> Vertex {
    let first = random3(instance, 0u);
    let more = random3(instance, 3u);
    var spark: Spark;
    spark.floats = first.z < g.play.w;
    spark.one = random3(instance, 1u);
    spark.two = random3(instance, 2u);

    // More of them fly up than down.
    spark.direction = normalize(direction_of(first.xy) + vec3<f32>(0.0, 0.36, 0.0));
    let life = select(0.45 + 1.2 * more.x * more.x, mix(g.spark.x, g.spark.y, more.x), spark.floats);
    let time = g.place.w;
    if (time <= 0.0 || time >= life) {
        return nothing();
    }

    // It is drawn from where it was a moment ago: a streak at the bang, and a round light when it floats.
    let head = way_of(spark, time);
    let tail = way_of(spark, time - min(0.045, time));
    let middle = (head + tail) * 0.5;
    let distance = length(middle);
    let pixel = g.view.x * select(distance, 1.0, g.view.y > 0.5);
    let part = time / life;
    var light = g.spark.w * g.view.w;
    var wanted = g.spark.z * g.cold.a * (0.55 + 0.9 * more.y * more.y) * mix(1.0, 0.6, part);
    light *= 1.0 - smoothstep(0.6, 1.0, part);
    light *= smoothstep(0.25, 1.4, distance);
    light *= 1.0 + 0.6 * exp(-5.0 * time);
    if (spark.floats) {
        let calm = smoothstep(0.5, 1.6, time);
        let wave = 0.5 + 0.5 * sin(time * (2.5 + 5.0 * more.z) + 6.2831853 * spark.one.x);
        light *= mix(1.0, mix(1.0, 0.15 + 1.7 * wave * wave * wave, g.play.z) * 1.25, calm);

        // Once in its life it crackles: a short, bright blink.
        let blink = (time - mix(0.9, life * 0.8, spark.one.y)) / 0.07;
        let bright = exp(-blink * blink) * calm * g.play.z;
        light *= 1.0 + 7.0 * bright;
        wanted *= 1.0 + 0.9 * bright;
    }

    // What is thinner than a pixel is drawn as wide as one, and darker.
    let width = max(wanted, 1.5 * pixel);
    light *= clamp(wanted / width, 0.0, 1.0);
    if (light < 0.002) {
        return nothing();
    }

    let toward = middle / max(distance, 0.001);
    let way = head - tail;
    var along = way - toward * dot(way, toward);
    let length_seen = length(along);
    if (length_seen < 0.0001) {
        along = normalize(cross(toward, vec3<f32>(0.0013, 1.0, 0.0)));
    } else {
        along = along / length_seen;
    }

    let side = cross(along, toward);
    let corner = corner_of(index);
    let line = length_seen / width;
    let world = middle + (along * (corner.y * (1.0 + line)) + side * corner.x) * (width * 0.5);

    // Each has its own shade between the two colours, and all of them cool down.
    let cooling = clamp(part * 1.1 + 0.9 * spark.two.z * spark.two.z, 0.0, 1.0);
    var color = mix(g.color.rgb, g.cold.rgb, cooling);
    color = mix(color, g.hot.rgb, 0.85 * exp(-5.0 * time));
    var output: Vertex;
    output.clip = g.view_projection * vec4<f32>(world, 1.0);
    output.corner = vec2<f32>(corner.x, corner.y * (1.0 + line));
    output.color = vec4<f32>(color * light / (1.0 + 0.7 * line), 0.0);
    output.line = line;
    return output;
}

@vertex
fn vs_puff(@builtin(vertex_index) index: u32, @builtin(instance_index) instance: u32) -> Vertex {
    let first = random3(instance, 7u);
    let more = random3(instance, 8u);
    let time = g.place.w;
    let life = 1.1 + 1.5 * more.x;
    if (time <= 0.0 || time >= life) {
        return nothing();
    }

    let size = g.cold.a;
    let gone = 1.0 - exp(-5.0 * time);
    let direction = normalize(direction_of(first.xy) + vec3<f32>(0.0, 0.5, 0.0));
    let center = g.place.xyz + g.blown.xyz + (direction * (0.25 + 0.85 * first.z) * gone + vec3<f32>(0.0, 0.7 * time, 0.0)) * size;
    let distance = length(center);
    let toward = center / max(distance, 0.001);
    let right = normalize(cross(toward, vec3<f32>(0.0, 1.0, 0.0013)));
    let corner = corner_of(index);
    let width = size * (0.35 + 1.0 * gone + 0.35 * time) * (0.7 + 0.6 * more.y);
    let world = center + (right * corner.x + cross(right, toward) * corner.y) * (width * 0.5);

    // First it is fire, and then the smoke that is left.
    let fire = exp(-(4.5 + 3.0 * more.z) * time);
    let fade = 1.0 - smoothstep(0.35, 1.0, time / life);
    let near = smoothstep(0.4, 2.0, distance);
    let strength = g.color.a * near * min(g.view.w, 1.0);
    let smoke = 0.24 * strength * fade * smoothstep(0.0, 0.25, time);
    let glow = mix(g.color.rgb, g.hot.rgb, fire) * fire * 1.5 * strength;
    var output: Vertex;
    output.clip = g.view_projection * vec4<f32>(world, 1.0);
    output.corner = corner;
    output.color = vec4<f32>(glow + (vec3<f32>(0.035) + g.color.rgb * 0.05 * fade) * smoke, smoke);
    output.line = -1.0;
    return output;
}

fn encode(value: vec3<f32>) -> vec3<f32> {
    let c = clamp(value, vec3<f32>(0.0), vec3<f32>(1.0));
    return select(1.055 * pow(c, vec3<f32>(1.0 / 2.4)) - vec3<f32>(0.055), c * 12.92, c <= vec3<f32>(0.0031308));
}

@fragment
fn fs_main(input: Vertex) -> @location(0) vec4<f32> {
    let beyond = max(abs(input.corner.y) - max(input.line, 0.0), 0.0);
    let soft = max(1.0 - input.corner.x * input.corner.x - beyond * beyond, 0.0);
    var cover = soft * soft;
    if (input.line > 0.0) {
        // Bright in front and thin behind.
        cover *= mix(0.3, 1.0, 0.5 + 0.5 * input.corner.y / (1.0 + input.line));
    }

    var rgb = input.color.rgb * cover;
    if (g.view.z > 0.5) {
        rgb = encode(rgb);
    }
    return vec4<f32>(rgb, input.color.a * cover);
}
";
}
