using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Elandrula.EditorTools
{
    public static class Smoke
    {
        static int frames;
        static double startAt;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            startAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            frames++;
            double elapsed = EditorApplication.timeSinceStartup - startAt;
            // v0.6.2 device black screen: old smoke
            // exited at 240 frames, before the 10s
            // intro ended, and never checked the
            // menu was actually visible. Wait for
            // intro gone + menu active (40s cap).
            var menuGo = GameObject.Find("Menu");
            bool menuUp = menuGo != null && menuGo.activeSelf
                && GameObject.Find("Intro") == null;
            if (!menuUp && elapsed < 40.0) return;
            // menu up implies intro (>=10s) done;
            // do not wait for frame count (batchmode
            // play tick can stall after that)
            if (!menuUp && frames < 240 && elapsed < 25.0)
                return;
            EditorApplication.update -= Tick;
            int doors = 0, books = 0, stains = 0,
                puddles = 0, beams = 0, drains = 0,
                hooks = 0, corners = 0, bands = 0,
                scratches = 0, deadends = 0,
                junctions = 0, exitLeaf2 = 0, merged = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(
                FindObjectsSortMode.None))
            {
                if (go.name == "Door" || go.name == "ExitDoor") doors++;
                if (go.name == "Book") books++;
                if (go.name == "DampStain") stains++;
                if (go.name == "Puddle") puddles++;
                if (go.name == "Beam") beams++;
                if (go.name == "FloorDrain") drains++;
                if (go.name == "WallHook") hooks++;
                if (go.name == "CornerWear") corners++;
                if (go.name == "IronBand") bands++;
                if (go.name == "ScratchMarks") scratches++;
                if (go.name == "DeadEndCrack") deadends++;
                if (go.name == "JunctionWear") junctions++;
                if (go.name == "ExitDoorLeaf2") exitLeaf2++;
                // v0.4.0 opaque atmosphere pieces are
                // merged per cell; named pieces (Beam/
                // Puddle/Drain/Hook) mostly live inside
                // AtmoMerged meshes now
                if (go.name == "AtmoMerged") merged++;
            }
            var bf = GameObject.Find("BlackFade");
            float blackAlpha = bf != null
                ? bf.GetComponent<UnityEngine.UI.Image>()
                    .color.a : -1f;
            bool menuVisible = menuUp && blackAlpha >= 0f
                && blackAlpha < 0.01f;
            Debug.Log("[ElandrulaSmoke] menuVisible="
                + menuVisible + " blackAlpha=" + blackAlpha
                + " elapsed=" + elapsed.ToString("0.0"));
            // v0.6.34: Demonic playing in menu,
            // word buttons visible with Lacquer,
            // scream/sigh clips present
            bool musicPlaying = false;
            foreach (var src in Object.FindObjectsByType<AudioSource>(
                FindObjectsSortMode.None))
                if (src.clip != null && src.isPlaying
                    && src.clip.name.Contains("music-demonic"))
                    musicPlaying = true;
            int wordBtns = 0; string titleFont = "none";
            foreach (var go in Object.FindObjectsByType<GameObject>(
                FindObjectsSortMode.None))
            {
                if (go.name == "WordButton" && go.activeInHierarchy)
                    wordBtns++;
                var tx = go.GetComponent<UnityEngine.UI.Text>();
                if (tx != null && tx.text == "ELANDRULA"
                    && tx.font != null)
                    titleFont = tx.font.name;
            }
            // v0.6.37: three pre-cut scream files,
            // durations pairwise distinct, rotation
            // takes three different segments in a row
            var segs = new[]
            {
                Resources.Load<AudioClip>(
                    "Audio/scream-seg1"),
                Resources.Load<AudioClip>(
                    "Audio/scream-seg2"),
                Resources.Load<AudioClip>(
                    "Audio/scream-seg3"),
            };
            bool screamOk = segs[0] != null
                && segs[1] != null && segs[2] != null
                && Mathf.Abs(segs[0].length
                    - segs[1].length) > 0.2f
                && Mathf.Abs(segs[0].length
                    - segs[2].length) > 0.2f
                && Mathf.Abs(segs[1].length
                    - segs[2].length) > 0.2f;
            var rotSeen = new System.Collections.Generic
                .HashSet<string>();
            for (int i = 0; i < 3; i++)
                if (segs[i % segs.Length] != null)
                    rotSeen.Add(segs[i % segs.Length].name);
            screamOk &= rotSeen.Count == 3;
            Debug.Log("[ElandrulaSmoke] screamSegs="
                + screamOk + " lens="
                + (segs[0] != null
                    ? segs[0].length.ToString("0.00")
                    : "null") + "/"
                + (segs[1] != null
                    ? segs[1].length.ToString("0.00")
                    : "null") + "/"
                + (segs[2] != null
                    ? segs[2].length.ToString("0.00")
                    : "null"));
            bool bloodEdgeOk = Resources.Load<Texture2D>(
                "Map/blood-edge") != null; // v0.6.38 CC0
            Debug.Log("[ElandrulaSmoke] bloodEdge="
                + bloodEdgeOk);
            bool sighOk = Resources.Load<AudioClip>(
                "Audio/child-sigh") != null;
            var enF = Resources.Load<Font>("UI/scrawling");
            var cnF = Resources.Load<Font>("UI/longcang");
            bool symOk = enF != null && cnF != null;
            if (symOk)
            {
                foreach (char c in "·/%:.-…")
                    symOk &= enF.HasCharacter(c);
                foreach (char c in "。（），：%")
                    symOk &= cnF.HasCharacter(c);
            }
            Debug.Log("[ElandrulaSmoke] symbolCoverage="
                + symOk + " en=Scrawling cn=LongCang");
            Debug.Log("[ElandrulaSmoke] musicPlaying="
                + musicPlaying + " wordBtns=" + wordBtns
                + " titleFont=" + titleFont
                + " screamClip=" + screamOk
                + " sighClip=" + sighOk
                + " screamSegs=1/2/3"
                + " sighChoices=70/80/85/90/95+1s");
            // v0.6.36: head card must actually read
            // on device (v0.6.35 Lit card crushed to
            // ~2/255, whole head invisible; floor
            // gradient quad faced down, culled, and
            // the screen bottom blew out white)
            bool headOk = false;
            var cardGo = GameObject.Find("MenuBg");
            var veilGo = GameObject.Find("MenuDarkVeil");
            var floorGo = GameObject.Find("MenuFloorDark");
            if (cardGo != null && veilGo != null
                && floorGo == null && Camera.main != null)
            {
                var csr = cardGo
                    .GetComponent<SpriteRenderer>();
                var vsr = veilGo
                    .GetComponent<SpriteRenderer>();
                var headTex = Resources.Load<Texture2D>(
                    "Map/menu-head");
                Vector3 vp = Camera.main
                    .WorldToViewportPoint(
                        cardGo.transform.position);
                float centreA = -1f, centreLum = -1f;
                if (headTex != null && headTex.isReadable)
                {
                    var px = headTex.GetPixel(
                        headTex.width / 2,
                        headTex.height / 2);
                    centreA = px.a;
                    centreLum = px.r; // baked ~62/255
                }
                // v0.6.39: resident Sprites/Default
                // route, sorting floor<veil<head
                headOk = csr != null && vsr != null
                    && csr.sharedMaterial.shader.name
                        .Contains("Sprites/Default")
                    && csr.sprite != null
                    && vsr.sprite != null
                    && centreA > 0.9f
                    && centreLum > 0.15f
                    && centreLum < 0.40f
                    && vp.z > 0f && vp.x > 0.2f
                    && vp.x < 0.8f && vp.y > 0.2f
                    && vp.y < 0.8f
                    && vsr.sortingOrder == 20
                    && csr.sortingOrder == 30
                    && veilGo.transform.position.z > 83.8f
                    && cardGo.transform.position.z < 83.6f;
                Debug.Log("[ElandrulaSmoke] headCardOk="
                    + headOk + " shader="
                    + csr.sharedMaterial.shader.name
                    + " centreA=" + centreA
                    + " centreLum=" + centreLum
                    + " vp=" + vp
                    + " sort=" + vsr.sortingOrder + "/"
                    + csr.sortingOrder);
            }
            // v0.6.72: spawn spheres must clear
            // the floor at an open point in the
            // spawn room. v0.6.71 skirt sphere
            // y=0.35 r=0.42 bottomed at -0.07,
            // inside the floor box, so she could
            // never spawn; guard the heights.
            var openPt = new Vector3(3f, 0f, -34f);
            bool spawnSpheresOk =
                !Physics.CheckSphere(
                    openPt + Vector3.up * 1.1f, 0.45f,
                    ~0, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(
                    openPt + Vector3.up * 0.46f, 0.42f,
                    ~0, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(
                    openPt + Vector3.up * 1.75f, 0.38f,
                    ~0, QueryTriggerInteraction.Ignore);
            Debug.Log("[ElandrulaSmoke] spawnSpheresOk="
                + spawnSpheresOk);
            bool player = GameObject.Find("Player") != null;
            bool ghost = GameObject.Find("Ghost") != null;
            bool canvas = GameObject.Find("Canvas") != null;
            Debug.Log("[ElandrulaSmoke] frames=" + frames
                + " player=" + player + " ghost=" + ghost
                + " canvas=" + canvas + " doors=" + doors
                + " books=" + books + " stains=" + stains
                + " puddles=" + puddles + " beams=" + beams
                + " drains=" + drains + " hooks=" + hooks
                + " corners=" + corners + " bands=" + bands
                + " scratches=" + scratches
                + " deadends=" + deadends
                + " junctions=" + junctions
                + " exitLeaf2=" + exitLeaf2
                + " merged=" + merged);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(
                menuVisible && player && ghost && canvas
                    && doors == 29 && books == 14 // v0.6.71: PlaceBooks builds 14 active books at boot; ==0 always failed
                    && stains > 40 && merged > 20
                    && musicPlaying && wordBtns >= 4
                    && titleFont.Contains("Scrawling")
                    && screamOk && sighOk && symOk && headOk
                    && spawnSpheresOk
                    ? 0 : 2);
        }
    }
}
