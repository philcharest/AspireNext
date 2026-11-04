using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AspireNext.ImageGenerator
{
    // Pairs a subject's text with the canvas orientation its composition actually suits (a wide
    // horizon reads better as Landscape, a tall branch as Portrait, a centered motif as Square) -
    // so the generation resolution and the final print shape follow from the subject itself
    // instead of every image being forced into the same fixed portrait frame.
    public record PromptSubject(string Text, CanvasOrientation Orientation);

    // A trend package now locks the aesthetic, subject, palette AND the render recipe together,
    // so each art trend renders with settings suited to its texture goals.
    public class ArtTrend
    {
        public string Name { get; set; } = string.Empty;
        public string Aesthetic { get; set; } = string.Empty;
        public PromptSubject[] Subjects { get; set; } = Array.Empty<PromptSubject>();
        public string ColorPalette { get; set; } = string.Empty;

        // ---- Per-trend render recipe (injected into the ComfyUI workflow) ----
        public string Upscaler { get; set; } = "4x-UltraSharp.pth"; // -> node 402 model_name
        public double RefineDenoise { get; set; } = 0.45;           // -> node 401 denoise
        public double Cfg { get; set; } = 5.5;                      // -> nodes 294 + 401 cfg
        public string NegativeAdds { get; set; } = string.Empty;    // appended to node 71's base negative
        public string LoraName { get; set; } = string.Empty;        // file in models/loras (empty = no LoRA)
        public double LoraStrength { get; set; } = 0.8;             // LoRA weight when one is set
        public string LoraTrigger { get; set; } = string.Empty;     // trigger word prepended to the prompt
        public double TiledDenoise { get; set; } = 0.20;

        // False keeps a trend out of the random 10-minute rotation - it only runs when asked for by
        // name (Program's --trend test mode), e.g. while comparing candidate looks for a collection.
        public bool InRotation { get; set; } = true;
        // TiledDenoise is now set per-trend below (e.g. 0.10 Japandi, 0.20 Cyberpunk,
        // 0.12 for the soft earth-tone/abstract trends to protect grain and texture).
    }

    // Carries the final prompt, the trend recipe, and the canvas format (orientation + physical
    // size + matching native resolution) chosen for this subject back to the caller.
    public record GenerationRequest(string Prompt, ArtTrend Trend, CanvasFormat Format);

    public class TextGenerator
    {
        private static readonly HttpClient client = new HttpClient();

        // Read the token from the environment. Rotate the old hardcoded one — it is compromised.
        private static readonly string HfToken =
            Environment.GetEnvironmentVariable("HF_TOKEN") ?? string.Empty;

        private static readonly List<ArtTrend> TrendLibrary = new()
        {
            new ArtTrend {
                Name = "Japandi Ink Wash",
                // FIXES vs before: (1) medium ("sumi-e ink wash painting") now LEADS the aesthetic so the
                // style anchors the image instead of trailing after the subject; (2) NegativeAdds now kills
                // photorealism explicitly (this is why the teapot came out as a photo); (3) dropped the
                // concrete still-life / figurative subjects that pull JuggernautXL back toward photography,
                // keeping nature subjects the ink LoRA handles well; (4) LoRA strength 0.8 -> 0.9.
                Aesthetic = "sumi-e ink wash painting, japandi wabi-sabi minimalism, loose expressive brush "
                          + "strokes, soft bleeding ink gradients, visible rice-paper texture, generous empty "
                          + "negative space, hand-painted, matte",
                ColorPalette = "sumi ink black and soft grey, warm beige, faded terracotta, muted sage green, aged cream paper",
                Subjects = new[] {
                    new PromptSubject("a single gnarled plum branch with a few pink cherry blossoms sweeping in from one corner, asymmetric", CanvasOrientation.Portrait),
                    new PromptSubject("one lone windswept pine on a misty ridge with vast open sky", CanvasOrientation.Landscape),
                    new PromptSubject("three overlapping mountain silhouettes dissolving into pale mist", CanvasOrientation.Landscape),
                    new PromptSubject("a solitary crane wading in still shallow water among sparse reeds", CanvasOrientation.Portrait),
                    new PromptSubject("a few koi drifting beneath loosely suggested ripples", CanvasOrientation.Square),
                    new PromptSubject("a stand of bamboo bending in the wind, dry-brush strokes on blank paper", CanvasOrientation.Portrait),
                    new PromptSubject("a small wooden boat on a glassy lake under a low pale moon", CanvasOrientation.Landscape),
                    new PromptSubject("layered fog over distant hills with a thin crescent moon, quiet and sparse", CanvasOrientation.Landscape),
                    new PromptSubject("tall wild grasses arcing from the lower corner into empty space", CanvasOrientation.Portrait)
                },
                Upscaler = "remacri_original.safetensors",
                RefineDenoise = 0.30,
                Cfg = 5.5,
                NegativeAdds = "photograph, photorealistic, realistic, photo, dslr, 3d render, cgi, octane, "
                             + "depth of field, bokeh, sharp focus, glossy, plastic, hyperrealistic, high "
                             + "contrast, neon, cluttered, busy, oversaturated, kanji, hanzi, hanko, red seal "
                             + "stamp, chop mark, chinese characters, artist signature, seal, stamp, square, red square",
                LoraName = "ink-style_A3.1_XL.safetensors",
                LoraStrength = 0.8,
                LoraTrigger = "ink-style, ink_wash_painting",
                TiledDenoise = 0.10,
            },
            new ArtTrend {
                Name = "Warm Earth-Tone Abstract",
                // RESTORED and LoRA-free on JuggernautXL. Your strongest result so far (the boho botanical-
                // abstract image) came from exactly this look, so we lean into layered organic shapes + fine
                // line-art botanicals in full earthy colour, NOT empty texture fields. No LoRA = no attribution
                // or licensing questions, and the base model does flat illustration well once photo is negated.
                Aesthetic = "flat matte boho illustration, hand-painted minimalist abstract, layered translucent "
                          + "organic shapes, fine single-line botanical drawings, gouache and watercolour "
                          + "washes, subtle grain and paper texture, elegant negative space, mid-century modern",
                ColorPalette = "terracotta, burnt sienna, clay, warm ochre, sage green, olive, sand beige, cream",
                Subjects = new[] {
                    new PromptSubject("overlapping translucent circles behind a few tall single-line botanical stems and leaves", CanvasOrientation.Portrait),
                    new PromptSubject("large sage and terracotta arch shapes with delicate line-art grasses in the foreground", CanvasOrientation.Square),
                    new PromptSubject("simplified abstract leaves and seed pods on thin arcing stems with scattered dots", CanvasOrientation.Portrait),
                    new PromptSubject("three or four floating pebble shapes linked by fine hand-drawn lines", CanvasOrientation.Square),
                    new PromptSubject("an abstract sun disc above soft layered hills with a sprig of minimal foliage", CanvasOrientation.Landscape),
                    new PromptSubject("abstract flowers reduced to flat circles and single-line stems, airy composition", CanvasOrientation.Portrait),
                    new PromptSubject("a bold half-circle balanced against a thin leaf branch and wide open space", CanvasOrientation.Square),
                    new PromptSubject("stacked abstract landscape bands topped with one delicate botanical line drawing", CanvasOrientation.Landscape)
                },
                Upscaler = "remacri_original.safetensors",
                RefineDenoise = 0.32,
                Cfg = 6.0,
                NegativeAdds = "photograph, photorealistic, realistic, photo, dslr, 3d render, cgi, depth of "
                             + "field, bokeh, glossy, plastic, harsh shadows, hard black outlines, ultra sharp, "
                             + "high contrast, neon, cluttered, busy, messy, text, letters, watermark, "
                             + "human face, people",
                LoraName = "",          // no LoRA — runs on JuggernautXL directly
                LoraStrength = 0.8,     // (only used if you later set a LoraName)
                LoraTrigger = "",
                TiledDenoise = 0.12,
            },
            new ArtTrend {
                Name = "Abstract Pattern (Lines & Texture)",
                // Keeps the AbstractPatternStyle SDXL LoRA (Civitai models/346675). The OLD version literally
                // put "no subject" in the prompt, which is why it rendered as flat, boring texture swatches.
                // Now we ask for a real abstract COMPOSITION with a focal point (bold gestural lines + shapes),
                // so there is something to look at while staying non-representational. Photo negatives added.
                // TODO: LoraName must match your downloaded file in models/loras, else this trend errors.
                Aesthetic = "abstract expressionist composition, bold gestural brush lines beside fine delicate "
                          + "linework, layered flat organic shapes, torn-paper collage edges, rich hand-painted "
                          + "texture, matte, mid-century modern abstraction, strong asymmetric focal point",
                ColorPalette = "warm muted earth tones, terracotta, ochre, sand, clay, sage and cream",
                Subjects = new[] {
                    new PromptSubject("a bold sweeping calligraphic gesture crossed by clusters of fine parallel lines and a few flat circles", CanvasOrientation.Square),
                    new PromptSubject("layered torn-paper shapes in warm earth tones with dark linework threading between them", CanvasOrientation.Square),
                    new PromptSubject("thick and thin arcs, dots and hand-drawn grids arranged in off-center balance", CanvasOrientation.Square),
                    new PromptSubject("intersecting fine line networks over soft blocks of terracotta and sage with open negative space", CanvasOrientation.Landscape)
                },
                Upscaler = "remacri_original.safetensors",
                RefineDenoise = 0.32,
                Cfg = 6.0,
                NegativeAdds = "photograph, photorealistic, realistic, 3d render, dslr, glossy, person, people, "
                             + "face, portrait, figure, eyes, hands, animal, recognizable object, still life, "
                             + "vase, bottle, landscape, building, text, letters, logo, watermark",
                LoraName = "AbstractPatternStyleXL.safetensors",  // <-- match your downloaded filename
                LoraStrength = 0.85,                              // test 0.85 vs 1.0 (creator recommends 1)
                LoraTrigger = "AbstractPatternStyle",
                TiledDenoise = 0.12,
            },
            new ArtTrend {
                Name = "Vibrant Palette Knife",
                // Eldritch Palette Knife Painting — SDXL 1.0 LoRA (Civitai models/336656). Commercially clean:
                // trained on the palette-knife TECHNIQUE, not a named artist, so no estate overhang. This is the
                // safe way to get the vivid, high-colour Afremov-style rainy-street / bold-subject look.
                // TRIGGER: "palette knife painting" is set as LoraTrigger (Program.cs prepends it to the very
                // front of the prompt) AND repeated at the start of the Aesthetic, so the LoRA fires reliably
                // no matter whether the prompt came from the fallback template or the LLM.
                // Creator notes: Clip Skip 1 (already what this workflow runs — no CLIPSetLastLayer needed) and
                // strength 1.0; it works down to ~0.5, so 0.9 here is a strong-but-controlled default.
                // TODO: set LoraName to match the file you saved into models/loras.
                Aesthetic = "palette knife painting, heavy impasto oil painting, thick textured knife strokes, "
                          + "bold expressive brushwork, vivid impressionistic colour, luminous light "
                          + "reflections, rich saturated pigment, gallery oil on canvas, hand-painted",
                ColorPalette = "vivid saturated jewel tones, electric blue, violet, magenta, emerald, gold and "
                             + "warm orange, bold complementary contrasts",
                Subjects = new[] {
                    new PromptSubject("a rainy city street at night, glowing lamplight reflected on wet cobblestones, figures with umbrellas", CanvasOrientation.Portrait),
                    new PromptSubject("an autumn park path lined with trees blazing in red and gold", CanvasOrientation.Portrait),
                    new PromptSubject("a lone tree on a hill beneath a swirling sunset sky", CanvasOrientation.Landscape),
                    new PromptSubject("a Venetian canal with gondolas at dusk, shimmering coloured reflections", CanvasOrientation.Landscape),
                    new PromptSubject("a powerful bull mid-stride rendered in bold expressive colour", CanvasOrientation.Landscape),
                    new PromptSubject("a horse galloping through tall grass, energetic knife strokes", CanvasOrientation.Landscape),
                    new PromptSubject("a Parisian cafe street after rain, warm light pooling on the pavement", CanvasOrientation.Portrait),
                    new PromptSubject("a field of wildflowers under a dramatic multicoloured sky", CanvasOrientation.Landscape),
                    new PromptSubject("a small sailboat on a glittering sea at sunset", CanvasOrientation.Landscape),
                    new PromptSubject("a couple walking arm in arm under one umbrella down a tree-lined avenue", CanvasOrientation.Portrait)
                },
                // Preserve the thick knife texture: gentle upscaler (UltraSharp crunches the paint ridges),
                // a touch more refine to sharpen strokes, low tiled denoise so the upscale doesn't smooth paint.
                Upscaler = "remacri_original.safetensors",
                RefineDenoise = 0.35,
                Cfg = 6.0,
                NegativeAdds = "photograph, photorealistic, realistic, photo, dslr, 3d render, cgi, smooth, "
                             + "flat shading, airbrushed, digital art, plastic, blurry, low contrast, dull, "
                             + "washed out, watermark, text, signature",
                LoraName = "EldritchPaletteKnife.safetensors",  // <-- match your downloaded filename
                LoraStrength = 0.9,                                  // creator rec 1.0; works down to ~0.5
                LoraTrigger = "palette knife painting",
                TiledDenoise = 0.15,
            },
            new ArtTrend {
                Name = "Moody Botanicals",
                // ClassipeintXL v2.1 — SDXL 1.0 LoRA (Civitai models/127139, eldritchadam). Permissions
                // checked 2026-10-28: selling generated images allowed, no credit required, not trained on a
                // named artist. Its own page suggests adding Klimt/Mucha to prompts - deliberately NOT done.
                // Chosen over the softer Eldritch Impressionism for crisp, defined brushwork. The workflow has
                // one LoRA slot, so the chiaroscuro comes from the prompt rather than a lighting slider LoRA.
                // Dark backgrounds suit image-wrapped canvases: what wraps onto the frame sides is shadow.
                // Flowers growing in nature, never arranged: test renders kept producing a vase on a stone
                // ledge (the classical-oil LoRA + "old master floral" lean hard on tabletop still lifes), and
                // writing "no vase" in the positive prompt only added the word "vase". So vases, tables and
                // ledges are in NegativeAdds and no subject mentions a container. Foliage that fills the
                // frame also wraps around the canvas edges far better than a ledge does.
                Aesthetic = "oil painting, dark romantic botanical oil painting, flowers growing in nature, "
                          + "dramatic chiaroscuro, low-key lighting, deep dark background, confident visible "
                          + "brushstrokes, crisp painted edges, rich layered glazes, fine canvas texture, gallery "
                          + "oil on canvas, hand-painted",
                ColorPalette = "near-black umber background, deep forest green, plum, burgundy, muted rose, "
                             + "antique gold, ivory highlights",
                Subjects = new[] {
                    new PromptSubject("close-up of lush dark peonies and trailing ivy filling the whole frame", CanvasOrientation.Portrait),
                    new PromptSubject("wild roses and blackberry brambles climbing through a dark overgrown garden", CanvasOrientation.Portrait),
                    new PromptSubject("a single flowering magnolia branch reaching diagonally across the frame, caught in a shaft of light", CanvasOrientation.Portrait),
                    new PromptSubject("tall purple irises and unfurling ferns growing wild from the shadows of a forest floor", CanvasOrientation.Portrait),
                    new PromptSubject("close-up of dense dahlias and ranunculus blooms filling the frame edge to edge", CanvasOrientation.Portrait),
                    new PromptSubject("dark tropical foliage, monstera and banana leaves layered in moody light, filling the frame", CanvasOrientation.Portrait),
                    new PromptSubject("foxgloves and wild poppies rising from a shadowy meadow at dusk", CanvasOrientation.Portrait),
                    new PromptSubject("a cascade of white jasmine and dark leaves tumbling down a shadowed garden wall", CanvasOrientation.Portrait)
                },
                Upscaler = "remacri_original.safetensors",  // gentle on paint texture, like Palette Knife
                RefineDenoise = 0.35,
                Cfg = 6.0,
                NegativeAdds = "photograph, photorealistic, realistic, photo, dslr, 3d render, cgi, digital art, "
                             + "airbrushed, plastic, blurry, soft focus, hazy, out of focus, flat lighting, bright "
                             + "background, white background, washed out, watermark, text, (vase:1.4), urn, jug, "
                             + "pot, flowerpot, (table:1.3), tabletop, stone ledge, shelf, still life arrangement, "
                             + "drapery, cloth, (picture frame:1.4), (gilded frame:1.4), ornate frame, painted "
                             + "border, vignette edge",
                LoraName = "ClassipeintXL2.1.safetensors",
                LoraStrength = 0.9,
                LoraTrigger = "oil painting",
                TiledDenoise = 0.15,
            },
            new ArtTrend {
                Name = "Coastal Calm",
                // The Palette Knife LoRA already used by Vibrant Palette Knife, at low strength with a muted
                // palette - the calm sibling of that collection. Chosen over ClassipeintXL oils, which came out
                // too close to realistic illustration for a painting gallery (test renders 2026-10-28).
                // Horizons, sand and water continue naturally around an image-wrapped canvas's frame edges.
                Aesthetic = "palette knife painting, impasto oil painting, textured knife strokes, calm serene "
                          + "seascape, soft diffused light, muted tonal harmony, gallery oil on canvas, hand-painted",
                ColorPalette = "muted sea-glass blue, slate blue, soft sage, sand beige, driftwood grey, fog white, "
                             + "pale pearl",
                Subjects = new[] {
                    new PromptSubject("a quiet beach at low tide, gentle waves and tide pools reflecting the sky", CanvasOrientation.Portrait),
                    new PromptSubject("sand dunes with tall beach grass above a calm sea", CanvasOrientation.Portrait),
                    new PromptSubject("a rocky shoreline with soft rolling surf in morning mist", CanvasOrientation.Portrait),
                    new PromptSubject("a weathered wooden boardwalk winding through the dunes to the sea", CanvasOrientation.Portrait),
                    new PromptSubject("gentle waves washing over smooth pebbles on a quiet shore", CanvasOrientation.Portrait),
                    new PromptSubject("a distant lighthouse on a headland in soft morning fog", CanvasOrientation.Portrait),
                    new PromptSubject("a small rowboat pulled up on the sand of a wide calm bay", CanvasOrientation.Portrait),
                    new PromptSubject("seagrass and wildflowers on a coastal bluff above a pale sea", CanvasOrientation.Portrait)
                },
                Upscaler = "remacri_original.safetensors",
                RefineDenoise = 0.35,
                Cfg = 6.0,
                NegativeAdds = "photograph, photorealistic, realistic, photo, dslr, 3d render, cgi, digital art, "
                             + "airbrushed, plastic, blurry, soft focus, hazy, out of focus, harsh saturated colour, "
                             + "neon, watermark, text",
                LoraName = "EldritchPaletteKnife.safetensors",
                LoraStrength = 0.6,
                LoraTrigger = "palette knife painting",
                TiledDenoise = 0.15,
            }
        };

        public static IEnumerable<string> TrendNames => TrendLibrary.Select(t => t.Name);

        // Subjects each trend hasn't used yet this run. Every subject is drawn once before any repeats,
        // so back-to-back renders of a trend never spend GPU time on the same subject.
        private static readonly Dictionary<string, List<PromptSubject>> UnusedSubjects = new();

        private static PromptSubject NextSubject(ArtTrend trend, Random rand)
        {
            if (!UnusedSubjects.TryGetValue(trend.Name, out var unused) || unused.Count == 0)
                UnusedSubjects[trend.Name] = unused = trend.Subjects.ToList();

            var subject = unused[rand.Next(unused.Count)];
            unused.Remove(subject);
            return subject;
        }

        // trendName picks a specific trend (test mode, matched case-insensitively); null picks a random
        // trend from those in rotation.
        public static async Task<GenerationRequest> GetPerfectlyMatchedPromptAsync(string? trendName = null)
        {
            var rand = Random.Shared;

            // Pick one locked trend package, then a subject that belongs to it. The subject carries
            // the orientation its composition actually suits, and that picks which canvas format
            // (physical size + matching native resolution) this generation renders at - see
            // CanvasFormats.cs.
            var rotation = TrendLibrary.Where(t => t.InRotation).ToList();
            ArtTrend selectedTrend = trendName is null
                ? rotation[rand.Next(rotation.Count)]
                : TrendLibrary.FirstOrDefault(t => t.Name.Equals(trendName, StringComparison.OrdinalIgnoreCase))
                  ?? throw new ArgumentException($"Unknown trend '{trendName}'. Known: {string.Join(", ", TrendNames)}");
            PromptSubject selectedSubject = NextSubject(selectedTrend, rand);
            CanvasFormat format = CanvasFormats.PickRandom(selectedSubject.Orientation);

            // Front-load the aesthetic/MEDIUM so it anchors the image (the old template trailed it after
            // the subject, letting JuggernautXL's photo prior win). This template is what actually runs
            // whenever HF_TOKEN is unset, so it has to be strong on its own.
            string fallback =
                $"{selectedTrend.Aesthetic}, {selectedSubject.Text}, "
                + $"color palette of {selectedTrend.ColorPalette}, "
                + "fine art wall print, rich texture, intricate detail, masterpiece";

            // No token configured -> skip the LLM and use the curated template (reliable + free).
            if (string.IsNullOrEmpty(HfToken))
                return new GenerationRequest(fallback, selectedTrend, format);

            // OpenAI-compatible router endpoint. Verify the current path in Hugging Face's docs.
            string apiUrl = "https://router.huggingface.co/v1/chat/completions";
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", HfToken);

            var payload = new
            {
                model = "meta-llama/Llama-3.1-8B-Instruct", // 8B writes far better prompts than 1B
                messages = new[]
                {
                    // Old system prompt told the model to write one "interior design" sentence, which produced
                    // flat, photographic descriptions that dropped the art medium. This one keeps the medium
                    // front and centre and asks for keyword-style prompts SDXL responds to.
                    new { role = "system", content =
                        "You write prompts for a Stable Diffusion XL model that makes gallery-quality WALL ART, "
                        + "never photographs. Return ONE prompt as a comma-separated list of visual tags. Front-load "
                        + "the artistic MEDIUM and technique from the aesthetic (e.g. 'sumi-e ink wash painting', "
                        + "'flat matte gouache illustration') and keep every style, texture and medium word you are "
                        + "given — never swap them for photographic terms. Then add 3-5 concrete tags for composition "
                        + "(negative space, asymmetry, off-center focal point), brushwork or texture, and lighting "
                        + "mood that fit the medium. Keep the given colour palette. Output only the tags — no "
                        + "sentences, no quotes, no preamble." },
                    new { role = "user", content =
                        $"Aesthetic/medium: {selectedTrend.Aesthetic}. Subject: {selectedSubject.Text}. Colour "
                        + $"palette: {selectedTrend.ColorPalette}. Canvas orientation: {format.Orientation} "
                        + $"({format.WidthCm}x{format.HeightCm}cm) - include 1-2 composition tags that suit that "
                        + "shape (e.g. a wide horizon for landscape, a tall vertical arrangement for portrait, a "
                        + "centered balanced focal point for square)." }
                },
                max_tokens = 160,
                temperature = 0.7
            };

            try
            {
                var resp = await client.PostAsync(
                    apiUrl,
                    new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

                if (!resp.IsSuccessStatusCode)
                    return new GenerationRequest(fallback, selectedTrend, format);

                string json = await resp.Content.ReadAsStringAsync();
                using JsonDocument doc = JsonDocument.Parse(json);

                // choices is an ARRAY in OpenAI-compatible responses — index [0] first.
                string text = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString()?.Trim() ?? "";

                return new GenerationRequest(string.IsNullOrEmpty(text) ? fallback : text, selectedTrend, format);
            }
            catch
            {
                return new GenerationRequest(fallback, selectedTrend, format);
            }
        }
    }
}
