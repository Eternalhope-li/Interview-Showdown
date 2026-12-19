param(
    [switch]$OnlyMissing,
    [string]$Filter = "",
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$endpoint = "https://ark.cn-beijing.volces.com/api/v3/images/generations"
$model = "doubao-seedream-5-5-261028"
$outDir = Join-Path (Split-Path -Parent $PSScriptRoot) "Assets\Resources\Art\Seedream"
$manifestPath = Join-Path $PSScriptRoot "seedream-assets.json"

if ([string]::IsNullOrWhiteSpace($env:ARK_API_KEY)) {
    throw "ARK_API_KEY is not configured."
}

New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$style = @"
Premium 2D cartoon strategy game illustration made for a polished Steam release.
Cute satirical workplace comedy, chunky rounded silhouettes, exaggerated caricature proportions,
oversized expressive eyes, lively eyebrows, elastic poses, simple noses and mouths, rounded hands.
Thick dark-navy marker outlines, clean flat cel shading with one crisp shadow shape per form,
bright candy palette of cobalt blue, sky blue, tangerine coral, lemon yellow, mint green,
warm cream and deep navy. Sparse halftone dots only in shadow shapes, toy-like office props,
playful board-game energy, clean readable silhouettes, highly polished indie game key art.
Unmistakably cartoon and stylized: no realism, no photo, no painterly anatomy, no 3D rendering,
no cinematic noir, no horror, no gradients, no logos, no brand names, no watermarks,
no UI frames, no readable written text.
"@

$steamStyle = @"
Premium 2D cartoon strategy game key art for a Steam release. The whole scene must read as a
colorful playable cartoon game, never as a movie poster or realistic illustration. Chunky rounded
forms, exaggerated caricature props, thick dark-navy ink outlines, flat cel shading, crisp shadow
blocks, bright cobalt blue, sky blue, tangerine coral, lemon yellow, mint green, warm cream and
deep navy. Playful satirical office energy, toy-like furniture, simple readable shapes.
No realism, no photographic texture, no noir, no heavy film grain, no gradients, no text,
no logos and no watermarks.
"@

$sharpStyle = @"
Premium 2D cartoon card-battler illustration for a Steam release, drawn in a sharp-edged editorial
comic style. Stylized angular silhouettes, crisp triangular planes, pointed hair shapes, strong
diagonals, dramatic foreshortening, confident tapered ink lines and flat cel shading with hard
geometric shadow wedges. Expressive and colorful, with a bright cobalt blue, sky blue, tangerine,
lemon yellow, mint green, warm cream and deep navy palette. Satirical workplace energy, theatrical
boss-character presence and readable poster composition. Cartoon and clearly game-art, but not
chibi, not blobby, not soft toy-like or overly round; avoid pill shapes and marshmallow proportions.
No photorealism, no 3D rendering, no gradients, no logos, no brand names, no readable text and
no watermarks.
"@

$bossStandee = @"
CRITICAL CAMERA AND COMPOSITION: this is an isolated FRONT-FACING CHARACTER STANDEE, not a poster or
office scene. Show the entire head down to mid-thigh or hips. The character stands squarely and faces
the camera head-on: both shoulders at the same depth, chest and hips frontal, nose pointing straight
at the viewer, and both eyes making direct confrontational eye contact. Use a slightly low camera at
chest level with subtle upward foreshortening, shoulders forward, chin tucked and eyes looking straight
through the viewer, so the mature interviewer physically dominates the frame and seems to lean across
a desk toward the candidate. No three-quarter turn, no side angle, no seated pose, no looking away.
Give each character a tall, wide, unmistakable frontal silhouette with elbows and hands visible outside
or beside the torso. Fill about 90 percent of the image height. The character is alone against a perfectly
flat, solid, pure magenta #FF00FF chroma-key background for clean cutout. No desk, chair, laptop, papers
or props resting on a surface, no office, windows, spotlight, shield, emblem, floor, cast shadow,
backdrop pattern or other scenery. Handheld signature props must stay at the side or chest and must
not hide the face or torso. No magenta on the character. Closed crisp ink contours, hard flat cel
shading, sharp triangular cloth folds, expressive but age-appropriate adult anatomy, intimidating
front-facing boss presence, premium hand-inked strategy game character art.
"@

$groundedInterviewerStyle = @"
Premium 2D cartoon character illustration for a realistic workplace strategy game on Steam.
Sharp mature editorial-comic stylization: angular faces, crisp tapered ink contours, clean flat cel
shading, controlled geometric shadows and restrained halftone only in small shadow areas. Clearly
cartoon game art, but with believable adult proportions and real hiring-manager presence, not chibi,
not mascots, not superheroes, not fantasy villains. Clothing must look like clothing senior
professionals could actually wear to work: tailored blazers, knitwear, shirts, trousers and modest
accessories in a restrained palette of charcoal, navy, slate, burgundy, forest green, warm gray and
cream, with at most one small accent colour. Calm, closed or lightly clasped hand poses; no dramatic
pointing, no giant open palms, no pushing hands toward the camera, no wide elbows, no theatrical
scarves, no oversized jewellery, no armor-like shoulders, no sci-fi workwear, no fantasy coats, no
weapon-like props, no gavels or stamps. The pressure comes from posture, direct eye contact, facial
character and professional stillness. No photorealism, no 3D rendering, no painterly texture, no
gradients, no logos, no brand names, no readable text and no watermarks.
"@

$groundedBossStandee = @"
CRITICAL CAMERA AND COMPOSITION: isolated FRONT-FACING CHARACTER STANDEE, head down to mid-thigh.
The character faces the camera squarely with level shoulders, frontal chest and direct eye contact.
Use a slightly low chest-level camera, a subtle forward lean and a lowered chin to create quiet,
adult workplace pressure. Keep both arms connected to the body in a natural, restrained pose with
elbows close to the torso. Fill about 86 percent of the image height. The character is alone against
a perfectly flat, solid, pure magenta #FF00FF chroma-key background for clean cutout. No desk, chair,
laptop, papers resting on a surface, office, window, floor, spotlight, cast shadow, emblem, backdrop
pattern or other scenery. A hand may lightly hold a single plausible work item such as a slim pen or
a closed neutral folder near the waist, but never aim it at the viewer and never let it cover the
face, chest or body silhouette. No magenta on the character. Crisp closed ink contours, hard flat
cel shading, believable adult anatomy, restrained expressions, premium hand-inked character art.
"@

$assets = @(
    @{
        name = "hero_steam_title";
        size = "2048x1152";
        prompt = @"
Wide 16:9 cartoon Steam key art for a playful interview strategy game. On the right, a charming larger-than-life
Chinese woman interviewer with an oversized head, big expressive eyes behind round glasses, a high bun and a
chunky cobalt blazer leans over a toy-like rounded desk. She holds an enormous coral marker like a friendly game
boss, one eyebrow raised, mischievous and impossible to fool. On the left, a giant cream resume card flies
through the air with rounded corners, abstract colored bars, simple geometric charts and one red circular stamp;
do not draw readable writing on it. Fun props around the desk: a chunky microphone, a bright telephone, a
steaming sky-blue mug, a potted plant and stacked folders. Background is a sunny sky-blue office window with
simple geometric city blocks and lemon-yellow light shapes. Generous uncluttered sky-blue creative space on
the left. Strong foreground and background overlap, dynamic diagonal motion, thick navy outlines, flat cel
shading, halftone shadow dots, premium colorful cartoon strategy game cover. Absolutely no readable text,
letters, numbers, logos, interface frames or watermarks. All papers contain only abstract bars and shapes.
%STEAMSTYLE%
"@
    },
    @{
        name = "stage_steam_result";
        size = "2048x1152";
        prompt = @"
Wide 16:9 cartoon ending background for an interview strategy game. A whimsical office stage after the
final question: a chunky cobalt chair pushed back from a toy-like desk, oversized cream resume cards
frozen midair with abstract bars and simple geometric charts, a giant lemon-yellow circular stamp,
coral and mint confetti, thick stacked folders, a smiling desk lamp, and a bright window with rounded
city buildings. One side has open sky-blue color blocks where result UI can sit; the other side has
energetic diagonal shapes and paper planes. No people, no readable text, letters, numbers, logos,
interface frames or watermarks. Every paper and stamp is blank or contains only abstract marks.
Joyful, theatrical, premium colorful cartoon strategy game art with thick navy outlines and flat cel shading.
%STEAMSTYLE%
"@
    },
    @{
        name = "candidate_lin_xiaoman";
        size = "1024x1024";
        prompt = @"
Square portrait, chest-up, centered. Chinese woman age 25 applying for growth operations.
Short practical bob haircut, confident small smile, sharp attentive eyes, cobalt blue blazer over a warm white shirt,
holding a folded campus coffee flyer. Background is a flat pale sky-blue circle on warm white.
%STYLE%
"@
    },
    @{
        name = "candidate_zhou_yuan";
        size = "1024x1024";
        prompt = @"
Square portrait, chest-up, centered. Chinese man age 27 applying for frontend developer.
Neat side-parted black hair, round glasses, calm technical expression with a slight smile,
navy hoodie and cobalt overshirt, carrying a small laptop under one arm.
Background is a flat butter-yellow circle on warm white.
%STYLE%
"@
    },
    @{
        name = "candidate_chen_kesong";
        size = "1024x1024";
        prompt = @"
Square portrait, chest-up, centered. Chinese woman age 24 applying for brand planner.
Long dark wavy hair, playful observant eyes, coral scarf over a navy jacket, holding a small
unbranded notebook with a pencil tucked behind one ear. Background is a flat coral-red circle on warm white.
%STYLE%
"@
    },
    @{
        name = "candidate_xu_jiamu";
        size = "1024x1024";
        prompt = @"
Square portrait, chest-up, centered. Chinese man age 26 applying for data analyst.
Clean side-parted hair, rectangular glasses, quietly thoughtful expression, teal sweater under
a navy coat, holding a compact tablet showing only simple chart shapes. Background is a flat acid-lime circle on warm white.
%STYLE%
"@
    },
    @{
        name = "candidate_gu_nanxing";
        size = "1024x1024";
        prompt = @"
Square portrait, chest-up, centered. Chinese nonbinary game designer age 23 with short curly hair,
bright curious smile, purple utility jacket with enamel pins shaped like simple geometric game pieces,
holding a handheld game controller prototype. Background is a flat violet-blue circle on warm white.
%STYLE%
"@
    },
    @{
        name = "stage_card_battle";
        size = "2048x1152";
        prompt = @"
Wide 16:9 premium sharp-edged cartoon background plate for a face-to-face interview card-battler.
The actual interior of a high-stakes modern job interview room viewed from the candidate's chair:
a long polished walnut conference table runs from the bottom foreground straight toward an empty high-backed
interviewer chair centered across the table, dramatic one-point perspective, leaving space in front of that
chair for a large boss character standee. Glass meeting-room partition on the left with etched geometric
lines, floor-to-ceiling city office windows across the back, blinds casting hard diagonal shadows, a bright
wall clock, a slim presentation screen showing only blank geometric bars, stacked folders and blank resumes,
two angular interview lamps, a glass water bottle and a small mint plant. Late-afternoon cobalt and teal
office tones with warm tangerine window light, lemon practical lights and mint reflections. Sharp angular
architectural planes and diagonal perspective, strong flat color blocking, tapered navy ink outlines,
hard geometric cel shadows, subtle halftone dots, layered foreground/midground/background depth, polished
indie strategy-game background art. Keep the middle upper area calm enough for a giant character overlay and
keep the bottom third dark for a hand of cards. No people, no characters, no hands, no cards, no interface
panels, no readable text, letters, numbers, logos or watermarks. All papers and screens contain abstract
shapes and bars only.
%STEAMSTYLE%
"@
    },
    @{
        name = "stage_interview_clean";
        size = "2048x1152";
        prompt = @"
Wide 16:9 clean, calm background plate for a face-to-face job-interview card game. STRICT FRONTAL
SYMMETRICAL ONE-POINT-OF-VIEW COMPOSITION: the camera sits exactly on the candidate's center line and
looks straight across a desk at the interviewer seat. The empty high-backed dark navy interviewer chair
is DEAD CENTER on the vertical axis, facing the viewer head-on, perfectly symmetrical, with both armrests
equally visible, absolutely no side view, no three-quarter turn, no angled chair, no diagonal backrest.
A perfectly horizontal dark walnut desk edge spans the bottom foreground, with its left and right edges
equidistant from the frame center and no diagonal tabletop perspective. Behind the chair is a straight-on
muted slate-teal office wall with evenly balanced simple architectural panels. Put matching tall window
bays at the far left and far right, both vertical and facing the camera straight on, each with the same
clean pale-blue daylight and only two simplified distant skyline blocks. A restrained warm cream ceiling
panel is centered above the chair. Keep the scene spacious, low contrast and uncluttered, with broad
negative space around the centered chair for a large front-facing character standee. One small muted
plant on each side of the chair, evenly placed. Quiet premium modern interview room in sharp-edged 2D
cartoon style, flat clean color blocks, soft even lighting, strong bilateral symmetry, serious polished
Steam production value. No perspective slant, no skewed furniture, no coffee-table corner, no side-view
desk, no off-center chair. No people, no characters, no hands, no cards, no floating papers, no extra
lamps, no bright screens, no wall clock, no blinds stripes, no busy panoramic city, no clutter, no
interface, no readable text, letters, numbers, logos or watermarks.
%STEAMSTYLE%
"@
    },
    @{
        name = "card_art_water";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky clear glass of
sky-blue water with a lemon slice and mint leaf, little round ripples and three calm steam curls,
floating over a saturated coral-orange radial backdrop. Thick dark-navy ink outline, crisp flat cel shading,
bright candy colors, playful toy-like shapes, simple bold silhouette that reads at thumbnail size.
No people, no texture noise, no gradients, no card frame, no UI, no readable text, letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_portfolio";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky open coral portfolio
book with blank cream pages, simple geometric bar charts, a little mint trophy and two oversized creative
props popping out, over a saturated cobalt-blue radial backdrop. Thick dark-navy ink outline, crisp flat
cel shading, bright candy colors, playful toy-like shapes, simple bold silhouette readable at thumbnail size.
Pages contain abstract bars and shapes only. No people, no gradients, no card frame, no UI, no readable text,
letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_rehearse";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A bright lemon-yellow paper
airplane looping through three round speech-bubble shapes and a tiny toy stopwatch, with coral motion ribbons,
over a saturated teal radial backdrop. Thick dark-navy ink outline, crisp flat cel shading, bright candy
colors, playful toy-like shapes, simple bold silhouette readable at thumbnail size. No words in bubbles,
only dots and abstract shapes. No people, no gradients, no card frame, no UI, no readable text, letters,
numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_breather";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky rounded hourglass
with mint sand, a plump cloud blowing one curving sky-blue breath ribbon, and a tiny lemon clock shape,
over a saturated violet-blue radial backdrop. Thick dark-navy ink outline, crisp flat cel shading, bright
candy colors, playful toy-like shapes, calm rhythm, simple bold silhouette readable at thumbnail size.
No people, no gradients, no card frame, no UI, no readable text, letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_composure";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky lemon-yellow
shield with a simple mint checkmark shape, balanced on a tiny round pedestal, with two coral sparkles
and one steady glowing lamp shape, over a saturated sea-green radial backdrop. Thick dark-navy ink outline,
crisp flat cel shading, bright candy colors, playful toy-like shapes, simple bold silhouette readable at
thumbnail size. No people, no gradients, no card frame, no UI, no readable text, letters, numbers, logos
or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_steady";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. Two bold friendly cartoon eyes
inside oversized round royal-blue glasses, framed by a bright lemon spotlight and a tiny calm mint heart,
floating over a saturated tangerine radial backdrop. Thick dark-navy ink outline, crisp flat cel shading,
bright candy colors, playful mascot energy, simple bold silhouette readable at thumbnail size. No human face
or body, no gradients, no card frame, no UI, no readable text, letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_reply_a";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. Three chunky overlapping
speech bubbles in cream, sky blue and coral with abstract dots, crossed by one oversized yellow pencil
like a playful baton, over a saturated cobalt-blue radial backdrop. Thick dark-navy ink outline, crisp flat
cel shading, bright candy colors, playful toy-like shapes, simple bold silhouette readable at thumbnail
size. No people, no gradients, no card frame, no UI, no readable text, letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_reply_b";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky cream blank resume
card passes between two simple rounded cartoon hands, with a coral arrow ribbon and three mint dots,
over a saturated golden-yellow radial backdrop. Thick dark-navy ink outline, crisp flat cel shading,
bright candy colors, playful toy-like shapes, simple bold silhouette readable at thumbnail size. The card
is blank with abstract bars only. No full people, no gradients, no card frame, no UI, no readable text,
letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_reply_c";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. A chunky cream blank resume
card under a bright lemon spotlight beside a rounded coral megaphone and three sky-blue sound shapes,
over a saturated coral-red radial backdrop. Thick dark-navy ink outline, crisp flat cel shading, bright
candy colors, playful toy-like shapes, simple bold silhouette readable at thumbnail size. The card has
abstract bars only. No people, no gradients, no card frame, no UI, no readable text, letters, numbers,
logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "card_art_reply_d";
        size = "1024x1024";
        prompt = @"
Square premium cartoon card illustration, centered single-subject composition. Two chunky puzzle pieces
shaped like rounded speech bubbles clicking together, one mint and one lemon, with cobalt connector arrows
and a tiny coral spark, over a saturated teal radial backdrop. Thick dark-navy ink outline, crisp flat
cel shading, bright candy colors, playful toy-like shapes, simple bold silhouette readable at thumbnail
size. No people, no gradients, no card frame, no UI, no readable text, letters, numbers, logos or watermarks.
%STYLE%
"@
    },
    @{
        name = "boss_v3_tang_lan";
        size = "1024x1024";
        prompt = @"
TANG LAN, a 43-year-old Chinese woman growth director conducting a demanding job interview. Head to
mid-thigh. She has a lean, natural adult build, a long angular face, high cheekbones, tired hooded
eyes, fine crow's feet, subtle nasolabial lines, one slightly raised brow and a closed, skeptical
half-smile. Her natural black shoulder-length hair is tucked behind one ear, with a few restrained
silver strands at the temple and tiny silver stud earrings. She wears a well-tailored deep burgundy
single-breasted blazer, a plain black fine-knit mock-neck and charcoal trousers: believable senior
manager office clothing with normal shoulders and no costume exaggeration. Both shoulders face the
viewer; she leans forward only slightly, elbows stay close to her sides, and both hands are loosely
clasped at her lower waist while one hand naturally holds a slim black pen pointing down. Chin slightly
lowered, eyes locked straight on the candidate with calm, forensic suspicion. Approachable as a real
professional, but impossible to bluff. Clearly age 43. No glasses, no oversized earrings, no cropped
jacket, no raised palm, no hand on hip, no elbow wings, no color blocking.
"@
    },
    @{
        name = "boss_v3_cheng_fang";
        size = "1024x1024";
        prompt = @"
CHENG FANG, a 47-year-old Chinese man front-end architect and systems engineer conducting a technical
interview. Head to mid-thigh. Tall and naturally thin with a long torso, ordinary adult shoulders,
long calm arms and bony wrists. Short salt-and-pepper hair cut as a neat flat crop, clean-shaven.
A narrow serious face with deep forehead lines, heavy under-eye shadows, sharp cheekbones and tightly
closed lips. He wears a slate-navy unstructured tailored blazer over a plain charcoal merino crew-neck
and dark straight trousers, like a senior engineer dressed appropriately for a formal panel. Both
shoulders square and level; he leans very slightly forward with elbows close to his body. One hand
quietly grips a slim closed charcoal document folder beside his thigh, the other hand rests loosely
over the wrist, both below the waist and away from the camera. Dry, tired, exacting eyes look straight
at the candidate as if silently checking an unspoken edge case. Quietly intimidating through patience
and stillness, clearly age 47. No glasses, no parka, no funnel collar, no gloves, no cargo pockets,
no cable, no blueprint tube, no pointing finger, no spread stance, no comic-action pose.
"@
    },
    @{
        name = "boss_v3_ye_zhiqiu";
        size = "1024x1024";
        prompt = @"
YE ZHIQIU, a 51-year-old Chinese woman brand and creative director conducting a portfolio interview.
Head to mid-thigh. A poised, average-tall adult figure with natural shoulders and a long neck. Her
angular face has a high nose bridge, visible eyelid folds, laugh lines, mature cheek contours and a
strong jaw. Her shoulder-length black hair, streaked modestly with silver at the front, is tucked
into a neat low bun; she has small pearl studs and a simple thin silver watch. She wears a dark
forest-green tailored single-breasted blazer over an ivory silk blouse and charcoal straight trousers;
one folded burgundy pocket square is the only accent. Everything is restrained, elegant and plausible
for a senior creative executive. Facing straight ahead with level shoulders and a barely perceptible
forward weight shift. Both elbows remain close to the torso; hands are loosely folded at the waist,
one hand resting over the other, no prop. Chin very slightly raised, steady intelligent eyes meeting
the candidate's gaze with composed skepticism and a faint closed half-smile. Warm enough to be a real
leader, sharp enough to test every claim. Clearly age 51. No sculpted coat, no high collar, no braids,
no shaved temple, no brooch, no orange dress, no colour swatches, no slicing hand, no wide elbows.
"@
    },
    @{
        name = "boss_v3_luo_heng";
        size = "1024x1024";
        prompt = @"
LUO HENG, a 55-year-old Chinese man data director and former actuary conducting a senior analytics
interview. Head to mid-thigh. Heavyset and solid with a short neck, broad ordinary shoulders, a barrel
chest and naturally large hands. Mostly bald crown with close-cropped gray sides, square heavy-jawed
face, soft aging cheeks, thick uneven salt-and-pepper eyebrows, deep forehead folds and small
unimpressed eyes. Clean-shaven; no glasses. He wears an ordinary dark charcoal two-piece tailored suit
with a plain white shirt and a deep bottle-green silk tie, understated black shoes not visible. The suit
fits a stocky body properly and looks like real senior-management clothing. Square frontal posture,
shoulders level, feet planted naturally, elbows close to the torso, both hands loosely clasped over his
lower abdomen with no prop. Chin tucked, mouth flat, eyes looking directly at the candidate with
patient old-school scrutiny. Still and unreadable rather than aggressive; a senior interviewer who
waits for evidence. Clearly age 55. No rubber stamp, no raised palm, no pushing hand, no wide elbows,
no mustard accent, no watch chain, no three-piece costume, no caricature villain.
"@
    },
    @{
        name = "boss_v3_bai_jing";
        size = "1024x1024";
        prompt = @"
BAI JING, a 39-year-old Chinese game producer conducting a production interview. Head to mid-thigh.
Average-height, compact adult build with slightly soft waist, ordinary shoulders and a relaxed stance:
unmistakably a working creative professional, never a fashion model or handsome idol. Short, slightly
messy dark wavy hair with visible gray at the roots and a simple natural side part, no styled spikes.
A real, unglamorous late-thirties face with a broad forehead, small alert eyes, prominent late-night
eye bags, crow's feet, light laugh lines, freckles, fuller cheeks and a somewhat square jaw. No glasses,
no earrings, no ear jewelry, no piercings. They wear a plain dark charcoal overshirt open over a muted forest-green
crew-neck T-shirt and dark straight jeans: a credible creative-office outfit with no graphics. One
hand rests naturally in a trouser pocket, the other loosely holds a slim closed plain charcoal sketch
notebook at the side of the thigh. Torso faces forward and leans only slightly toward the candidate;
shoulders stay level, elbows stay close, and the notebook never rises in front of the torso. Clever
but tired eyes look straight ahead, testing trade-offs with a quiet crooked closed-mouth smile.
Age 39 must be obvious. No flight jacket, no bomber, no bright panels, no scarf, no badges, no gloves,
no handheld controller, no hands on hips, no wide elbows, no orange glasses, no multiple rings, no
ear jewelry, no earring, no earrings, no piercings, no anime face, no idol beauty, no sharp V-shaped actor jawline.
"@
    }
)

$manifest = @()
foreach ($asset in $assets) {
    $resolvedPrompt = $asset.prompt.Trim().Replace("%STYLE%", $style.Trim()).Replace("%STEAMSTYLE%", $steamStyle.Trim())
    if ($asset.name.StartsWith("boss_v3_")) {
        $resolvedPrompt = $asset.prompt.Trim() + "`n" + $groundedInterviewerStyle.Trim() + "`n" + $groundedBossStandee.Trim()
    }
    elseif ($asset.name -eq "stage_card_battle" -or $asset.name -eq "stage_interview_clean" -or $asset.name.StartsWith("card_art_") -or $asset.name.StartsWith("boss_")) {
        $resolvedPrompt = $asset.prompt.Trim().Replace("%STYLE%", "").Replace("%STEAMSTYLE%", "").Replace("%SHARPCARTOON%", "").Trim() + "`n" + $sharpStyle.Trim()
        if ($asset.name.StartsWith("boss_")) {
            $resolvedPrompt = $resolvedPrompt + "`n" + $bossStandee.Trim()
        }
    }
    $manifest += @{
        file = "Assets/Resources/Art/Seedream/$($asset.name).png"
        model = $model
        size = $asset.size
        prompt = $resolvedPrompt
    }
    if (-not [string]::IsNullOrWhiteSpace($Filter) -and $asset.name -ne $Filter) {
        continue
    }
    $target = Join-Path $outDir ($asset.name + ".png")
    if ((-not $Force) -and $OnlyMissing -and (Test-Path -LiteralPath $target)) {
        Write-Host "SKIP $($asset.name)"
    } else {
        $prompt = $resolvedPrompt
        $body = @{
            model = $model
            prompt = $prompt
            size = $asset.size
            response_format = "url"
            watermark = $false
        } | ConvertTo-Json -Depth 5

        Write-Host "GENERATE $($asset.name) ($($asset.size))"
        $response = Invoke-RestMethod -Uri $endpoint -Method Post -Headers @{
            Authorization = "Bearer $env:ARK_API_KEY"
            "Content-Type" = "application/json"
        } -Body $body -TimeoutSec 180

        $url = $response.data[0].url
        if ([string]::IsNullOrWhiteSpace($url)) {
            throw "Seedream returned no image URL for $($asset.name)."
        }
        Invoke-WebRequest -Uri $url -OutFile $target -TimeoutSec 180
        Write-Host "SAVED $target"
    }

}

$manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
Write-Host "Manifest: $manifestPath"
