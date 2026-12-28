using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Elandrula.EditorTools
{
    [InitializeOnLoad]
    public static class Smoke
    {
        static int frames;
        static double startAt;
        static bool subscribed;

        // v0.6.95 audit: Run subscribed Tick
        // then entered Play Mode, but the
        // project reloads domain + scene on
        // play entry and the reload clears
        // static delegates -- Tick never ran,
        // no ElandrulaSmoke summary in any
        // log since v0.6.77, every smoke run
        // died on the 420s timeout kill with
        // the assertions compiled but never
        // executed. SessionState survives the
        // reload; the static ctor re-subscribes.
        static Smoke()
        {
            if (SessionState.GetBool(
                    "ElandrulaSmokeRunning", false))
            {
                startAt = SessionState.GetFloat(
                    "ElandrulaSmokeStartAt", 0f);
                EnsureSubscribed();
            }
        }

        static void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            startAt = EditorApplication.timeSinceStartup;
            SessionState.SetBool(
                "ElandrulaSmokeRunning", true);
            SessionState.SetFloat(
                "ElandrulaSmokeStartAt",
                (float)startAt);
            EnsureSubscribed();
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
            subscribed = false;
            SessionState.SetBool(
                "ElandrulaSmokeRunning", false);
            int doors = 0, books = 0, stains = 0,
                puddles = 0, beams = 0, drains = 0,
                hooks = 0, corners = 0, bands = 0,
                scratches = 0, deadends = 0,
                junctions = 0, exitLeaf2 = 0, merged = 0,
                shelfCount = 0;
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
                if (go.name == "Shelf") shelfCount++;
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
            // v0.6.145: the hidden ELANDRULA
            // title text this font check used
            // to read is removed with the dead
            // title chain; the live word
            // buttons carry the same hand font
            foreach (var go in Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None))
            {
                if (go.name == "WordButton" && go.activeInHierarchy)
                {
                    wordBtns++;
                    var tx = go.GetComponentInChildren<
                        UnityEngine.UI.Text>();
                    if (tx != null && tx.font != null)
                        titleFont = tx.font.name;
                }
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
            // v0.6.74 audit: this block still
            // asserted the v0.6.40 3D menu (head
            // SpriteRenderer, MenuDarkVeil,
            // Map/menu-head pixels); since
            // v0.6.41 the menu is the target
            // picture as a UI RawImage and the
            // 3D menu scene is off, so headOk
            // was permanently false and the
            // smoke assert meant nothing. Assert
            // the picture menu that ships: bg
            // RawImage textured, no 3D veil.
            bool headOk = false;
            var cardGo = GameObject.Find("MenuBg");
            var veilGo = GameObject.Find("MenuDarkVeil");
            if (cardGo != null && veilGo == null)
            {
                var raw = cardGo
                    .GetComponent<UnityEngine.UI.RawImage>();
                headOk = raw != null
                    && raw.texture != null
                    && raw.texture.name == "menu-bg"
                    && cardGo.activeInHierarchy;
                Debug.Log("[ElandrulaSmoke] menuBgOk="
                    + headOk + " tex="
                    + (raw != null && raw.texture != null
                        ? raw.texture.name : "null"));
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
            // v0.6.75: west1 is Rooms[55], one rect
            // before RoomStart=56; RoomOf missed it
            // and preset 2/4/6 west1 books landed
            // mid-room instead of a corner. The
            // preset-2 west1 point (raw -30.3,1.6,
            // scaled x1.3) must resolve to a room.
            bool west1RoomOk = false;
            var game = Object.FindFirstObjectByType
                <Elandrula.ElandrulaGame>();
            if (game != null)
            {
                var roomOf = typeof(Elandrula
                    .ElandrulaGame).GetMethod("RoomOf",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                if (roomOf != null)
                    west1RoomOk = roomOf.Invoke(game,
                        new object[] { -39.39f, 2.08f })
                        != null;
            }
            Debug.Log("[ElandrulaSmoke] west1RoomOk="
                + west1RoomOk);
            // v0.6.76 user device: opaque merge
            // used CombineMeshes(..., false), so
            // merged walls collapsed to unit cubes
            // at the origin -- invisible walls with
            // live colliders map-wide. Merged
            // bounds must span the map and cover
            // the spawn north wall + exit lintel.
            var mergedBounds = new Bounds(
                Vector3.zero, Vector3.zero);
            bool haveMergedBounds = false;
            foreach (var go in
                Object.FindObjectsByType<GameObject>(
                    FindObjectsSortMode.None))
            {
                if (go.name != "AtmoMerged") continue;
                var rd = go.GetComponent<Renderer>();
                // opaque groups only: transparent
                // decals merge manually (always
                // correct) and span the map even
                // when the opaque merge collapsed
                if (rd == null || rd.sharedMaterial
                    == null || rd.sharedMaterial
                        .renderQueue >= 2900)
                    continue;
                if (!haveMergedBounds)
                {
                    mergedBounds = rd.bounds;
                    haveMergedBounds = true;
                }
                else mergedBounds.Encapsulate(
                    rd.bounds);
            }
            bool wallsMergedOk = haveMergedBounds
                && mergedBounds.size.x > 60f
                && mergedBounds.size.z > 60f
                && mergedBounds.Contains(
                    new Vector3(-3f, 1.5f, -28.6f))
                && mergedBounds.Contains(
                    new Vector3(0f, 2.5f, -36.4f));
            Debug.Log("[ElandrulaSmoke] wallsMergedOk="
                + wallsMergedOk + " bounds="
                + mergedBounds.size
                + " shelfCount=" + shelfCount);
            // v0.6.76 user: exit door locked dead
            // short of 8 books, one press at 8
            // opens it and it never toggles shut.
            bool exitLockOk = false;
            if (game != null)
            {
                var rbf = System.Reflection.BindingFlags
                    .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var gt = typeof(Elandrula
                    .ElandrulaGame);
                var exitDoor = gt.GetField("exitDoor",
                    rbf).GetValue(game);
                var depF = gt.GetField("deposited", rbf);
                var nearF = gt.GetField("nearDoor", rbf);
                var stateF = gt.GetField("state", rbf);
                var pausedF = gt.GetField("paused", rbf);
                var targetF = exitDoor.GetType()
                    .GetField("target");
                var onInteract = gt.GetMethod(
                    "OnInteract", rbf);
                stateF.SetValue(game, System.Enum.Parse(
                    stateF.FieldType, "Playing"));
                pausedF.SetValue(game, false);
                nearF.SetValue(game, exitDoor);
                depF.SetValue(game, 0);
                targetF.SetValue(exitDoor, 0f);
                onInteract.Invoke(game, null);
                float t0 = (float)targetF.GetValue(
                    exitDoor);
                depF.SetValue(game, 8);
                onInteract.Invoke(game, null);
                float t8 = (float)targetF.GetValue(
                    exitDoor);
                onInteract.Invoke(game, null);
                float t8b = (float)targetF.GetValue(
                    exitDoor);
                exitLockOk = t0 == 0f && t8 > 1f
                    && t8b > 1f;
                depF.SetValue(game, 0);
                targetF.SetValue(exitDoor, 0f);
            }
            Debug.Log("[ElandrulaSmoke] exitLockOk="
                + exitLockOk);
            // v0.6.77: merged opaque groups culled
            // by a flat 32+9.2 radius from the cell
            // centre, but long pieces reach 11.1m
            // past it, so walls/beams popped in
            // ~30.1m from the player instead of
            // the 32m design line. Every cull
            // radius must cover 32m plus the
            // farthest horizontal bounds corner
            // from its cull point (transparent
            // whole-map groups carry 999).
            bool cullRadOk = false;
            if (game != null)
            {
                var rbf2 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var gt2 = typeof(Elandrula
                    .ElandrulaGame);
                var rends = gt2.GetField("atmoRends",
                    rbf2).GetValue(game) as System
                    .Collections.Generic
                    .List<Renderer>;
                var posArr = gt2.GetField("atmoPos",
                    rbf2).GetValue(game) as Vector3[];
                var radArr = gt2.GetField(
                    "atmoCullR", rbf2)
                    .GetValue(game) as float[];
                cullRadOk = rends != null
                    && posArr != null
                    && radArr != null
                    && rends.Count == posArr.Length
                    && rends.Count == radArr.Length
                    && rends.Count > 100;
                int cullBad = 0;
                if (cullRadOk)
                for (int i = 0; i < rends.Count; i++)
                {
                    if (rends[i] == null) continue;
                    Bounds b = rends[i].bounds;
                    float far = 0f;
                    foreach (float bx in new[]
                        { b.min.x, b.max.x })
                    foreach (float bz in new[]
                        { b.min.z, b.max.z })
                    {
                        float dx = bx - posArr[i].x;
                        float dz = bz - posArr[i].z;
                        float d = Mathf.Sqrt(
                            dx * dx + dz * dz);
                        if (d > far) far = d;
                    }
                    if (radArr[i] + 0.01f < 32f + far)
                        cullBad++;
                }
                cullRadOk &= cullBad == 0;
                Debug.Log("[ElandrulaSmoke] cullRadOk="
                    + cullRadOk + " bad=" + cullBad
                    + " rends=" + (rends != null
                        ? rends.Count : -1));
            }
            // v0.6.78: latch knob pulse is its own
            // timer (was knobTurn=0.18, snapping the
            // knob 0->55deg in one frame and slowing
            // the panel via the swing delay). Field
            // must exist on every door and start 0;
            // pulse continuity is sim-checked.
            bool knobLatchOk = false;
            if (game != null)
            {
                var rbf3 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var doorsF = typeof(Elandrula
                    .ElandrulaGame).GetField("doors",
                    rbf3).GetValue(game) as System
                    .Collections.IList;
                knobLatchOk = doorsF != null
                    && doorsF.Count == 29;
                if (knobLatchOk)
                foreach (var dobj in doorsF)
                {
                    var lf = dobj.GetType()
                        .GetField("knobLatch");
                    if (lf == null
                        || (float)lf.GetValue(dobj)
                            != 0f)
                    { knobLatchOk = false; break; }
                }
                Debug.Log("[ElandrulaSmoke] "
                    + "knobLatchOk=" + knobLatchOk);
            }
            // v0.6.79: GuardedButton must override
            // OnPointerClick (the far-release /
            // second-finger suppression used to sit
            // in OnPointerUp, which runs before the
            // click and could never stop it) and
            // carry the suppressed-pointer set.
            bool guardedClickOk = false;
            foreach (var btn in Object
                .FindObjectsByType<UnityEngine.UI.Button>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None))
            {
                var bt = btn.GetType();
                if (bt.Name != "GuardedButton") continue;
                var clickM = bt.GetMethod(
                    "OnPointerClick");
                var supF = bt.GetField(
                    "suppressedClicks",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                guardedClickOk = clickM != null
                    && clickM.DeclaringType == bt
                    && supF != null
                    && supF.GetValue(btn) != null;
                break;
            }
            Debug.Log("[ElandrulaSmoke] "
                + "guardedClickOk=" + guardedClickOk);
            // v0.6.80: occlusion rays stop 0.15m
            // short of her axis (was 0.45/0.5m, a
            // closed door in that band read as
            // clear line of sight) and proximity
            // end/death requires line of sight.
            // v0.6.81 effects: exact world-scale
            // UV (wall 2.6m long, 3m high at 2.4m
            // tile = 1.083x1.25, no 0.5 rounding)
            // and faint beam dust config
            bool tileUvOk = false;
            try
            {
                var gt2 = typeof(Elandrula.ElandrulaGame);
                var mTile = gt2.GetMethod("TileUv",
                    System.Reflection.BindingFlags.Static
                    | System.Reflection.BindingFlags.NonPublic);
                var uv = (Vector2)mTile.Invoke(null,
                    new object[] { 2.4f, false,
                        new Vector3(2.6f, 3f, 0.25f) });
                var dustF = gt2.GetField("dust",
                    System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.NonPublic);
                var dust = dustF.GetValue(game)
                    as ParticleSystem;
                tileUvOk = mTile != null
                    && Mathf.Abs(uv.x - 2.6f / 2.4f)
                        < 0.001f
                    && Mathf.Abs(uv.y - 1.25f) < 0.001f
                    && dust != null
                    && dust.main.maxParticles <= 36
                    && dust.emission.rateOverTime
                        .constant <= 1.8f
                    && !dust.emission.enabled;
            }
            catch { tileUvOk = false; }
            // Assert the decision table.
            bool losRayOk = false;
            {
                var gt = typeof(Elandrula.ElandrulaGame);
                var rbf4 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags.Static;
                var lenM = gt.GetMethod("LosRayLength", rbf4);
                var proxM = gt.GetMethod("ProximityEnds", rbf4);
                if (lenM != null && proxM != null)
                {
                    float l1 = (float)lenM.Invoke(null,
                        new object[] { 1.2f });
                    float l2 = (float)lenM.Invoke(null,
                        new object[] { 0.1f });
                    bool p1 = (bool)proxM.Invoke(null,
                        new object[] { 0.8f, true });
                    bool p2 = (bool)proxM.Invoke(null,
                        new object[] { 0.8f, false });
                    bool p3 = (bool)proxM.Invoke(null,
                        new object[] { 0.9f, true });
                    losRayOk = Mathf.Abs(l1 - 1.05f) < 0.001f
                        && l2 == 0f && p1 && !p2 && !p3;
                }
                Debug.Log("[ElandrulaSmoke] losRayOk="
                    + losRayOk);
            }
            // v0.6.82: twitch amplitudes ramp over
            // 0.12s after she is seen (binary
            // lbSeen switch snapped the pose a
            // median ~9.8deg in one frame).
            bool twitchRampOk = false;
            try
            {
                var mK = typeof(Elandrula.ElandrulaGame)
                    .GetMethod("TwitchSeenK",
                        System.Reflection.BindingFlags
                            .Static
                        | System.Reflection.BindingFlags
                            .NonPublic);
                float k0 = (float)mK.Invoke(null,
                    new object[] { false, -1f, 10f });
                float k1 = (float)mK.Invoke(null,
                    new object[] { true, 10f, 10f });
                float k2 = (float)mK.Invoke(null,
                    new object[] { true, 10f, 10.06f });
                float k3 = (float)mK.Invoke(null,
                    new object[] { true, 10f, 10.12f });
                float k4 = (float)mK.Invoke(null,
                    new object[] { true, -1f, 10f });
                // v0.6.95: k3 exact ==1 was float-
                // brittle ((10.12f-10f)/0.12f lands
                // a hair under 1); tolerance it
                twitchRampOk = mK != null && k0 == 0f
                    && k1 == 0f
                    && Mathf.Abs(k2 - 0.5f) < 0.001f
                    && k3 > 0.999f && k4 == 1f;
                Debug.Log("[ElandrulaSmoke] "
                    + "twitchRampOk=" + twitchRampOk);
            }
            catch { twitchRampOk = false; }
            // v0.6.83: model placement reports
            // success, so fallbacks hide only
            // once a clone really landed (and
            // async loads bail after a restart
            // scene reload instead of touching
            // destroyed objects).
            bool modelPlaceOk = false;
            try
            {
                var gt5 = typeof(Elandrula.ElandrulaGame);
                var rbf5 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var pm = gt5.GetMethod(
                    "PlaceModelByHeight", rbf5);
                modelPlaceOk = pm != null
                    && pm.ReturnType == typeof(bool)
                    && gt5.GetMethod(
                        "LoadBookKeyModels", rbf5)
                        != null
                    && gt5.GetMethod("BuildGhost", rbf5)
                        != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "modelPlaceOk=" + modelPlaceOk);
            }
            catch { modelPlaceOk = false; }
            // v0.6.84: long-tail sigh / door-air
            // audio stops at Die/Win instead of
            // sounding over the settlement.
            bool endAudioOk = false;
            try
            {
                var gt6 = typeof(Elandrula.ElandrulaGame);
                var rbf6 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                endAudioOk = gt6.GetMethod(
                        "StopEndAudio", rbf6) != null
                    && gt6.GetMethod("Die", rbf6)
                        != null
                    && gt6.GetMethod("Win", rbf6)
                        != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "endAudioOk=" + endAudioOk);
            }
            catch { endAudioOk = false; }
            // v0.6.85: threshold material writes
            // land the terminal zero (144Hz lens
            // glow stuck at 0.00972) and page-open
            // scroll reset kills leftover inertia.
            bool terminalWriteOk = false;
            try
            {
                var gt7 = typeof(Elandrula.ElandrulaGame);
                var rbf7 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mT = gt7.GetMethod(
                    "TerminalWrite", rbf7);
                bool w0 = (bool)mT.Invoke(null,
                    new object[] { 0f, 0.00972f });
                bool w1 = (bool)mT.Invoke(null,
                    new object[] { 0f, 0f });
                bool w2 = (bool)mT.Invoke(null,
                    new object[] { 0.5f, 0.495f });
                bool w3 = (bool)mT.Invoke(null,
                    new object[] { 0.5f, 0.48f });
                terminalWriteOk = mT != null && w0
                    && !w1 && !w2 && w3
                    && gt7.GetMethod(
                        "ResetScroll", rbf7) != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "terminalWriteOk="
                    + terminalWriteOk);
            }
            catch { terminalWriteOk = false; }
            // v0.6.86: camera stops behind the
            // opaque pause panel / end sheet
            // (v0.6.58 family), and an adopted
            // joystick finger gets the pressed
            // visual. Decision table + helper
            // behaviour on throwaway Images.
            bool overlayCamOk = false;
            bool joyVisualOk = false;
            try
            {
                var gt8 = typeof(Elandrula.ElandrulaGame);
                var rbf8 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mC = gt8.GetMethod(
                    "OverlayCamEnabled", rbf8);
                bool c0 = (bool)mC.Invoke(null,
                    new object[] { true, true });
                bool c1 = (bool)mC.Invoke(null,
                    new object[] { false, true });
                bool c2 = (bool)mC.Invoke(null,
                    new object[] { true, false });
                bool c3 = (bool)mC.Invoke(null,
                    new object[] { false, false });
                overlayCamOk = mC != null && !c0
                    && c1 && !c2 && !c3;
                var mJ = gt8.GetMethod(
                    "ShowJoyVisual", rbf8);
                var jb = new GameObject("SmokeJoyBase",
                    typeof(UnityEngine.UI.Image));
                var jk = new GameObject("SmokeJoyKnob",
                    typeof(UnityEngine.UI.Image));
                var jbi = jb.GetComponent<
                    UnityEngine.UI.Image>();
                var jki = jk.GetComponent<
                    UnityEngine.UI.Image>();
                jbi.color = new Color(1f, 1f, 1f,
                    0.92f);
                jki.color = new Color(1f, 1f, 1f,
                    0.97f);
                jb.SetActive(false);
                jk.SetActive(false);
                mJ.Invoke(null,
                    new object[] { jbi, jki });
                joyVisualOk = mJ != null
                    && jb.activeSelf && jk.activeSelf
                    && jbi.color.a == 1f
                    && jki.color.a == 1f;
                Object.Destroy(jb);
                Object.Destroy(jk);
                Debug.Log("[ElandrulaSmoke] "
                    + "overlayCamOk=" + overlayCamOk
                    + " joyVisualOk=" + joyVisualOk);
            }
            catch
            {
                overlayCamOk = false;
                joyVisualOk = false;
            }
            // v0.6.87: touch clear restores the
            // joystick resting dim (pressed white
            // used to survive pause/menu/new run),
            // and GuardedButton tracks drag
            // excursion, not just release distance
            // (drag away and back still clicked).
            bool joyRestOk = false;
            bool guardedDragOk = false;
            try
            {
                var gt9 = typeof(Elandrula.ElandrulaGame);
                var rbf9 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mR = gt9.GetMethod(
                    "RestJoyVisual", rbf9);
                var rb = new GameObject("SmokeJoyBase2",
                    typeof(UnityEngine.UI.Image));
                var rk = new GameObject("SmokeJoyKnob2",
                    typeof(UnityEngine.UI.Image));
                var rbi = rb.GetComponent<
                    UnityEngine.UI.Image>();
                var rki = rk.GetComponent<
                    UnityEngine.UI.Image>();
                rbi.color = Color.white;
                rki.color = Color.white;
                rb.SetActive(false);
                rk.SetActive(false);
                mR.Invoke(null,
                    new object[] { rbi, rki });
                joyRestOk = mR != null
                    && rb.activeSelf && rk.activeSelf
                    && Mathf.Abs(rbi.color.a - 0.92f)
                        < 0.001f
                    && Mathf.Abs(rki.color.a - 0.97f)
                        < 0.001f;
                Object.Destroy(rb);
                Object.Destroy(rk);
                foreach (var btn in Object
                    .FindObjectsByType<
                        UnityEngine.UI.Button>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                {
                    var bt = btn.GetType();
                    if (bt.Name != "GuardedButton")
                        continue;
                    var pf = bt.GetField("pressFar",
                        System.Reflection.BindingFlags
                            .NonPublic
                        | System.Reflection.BindingFlags
                            .Instance);
                    var upM = bt.GetMethod("Update",
                        System.Reflection.BindingFlags
                            .NonPublic
                        | System.Reflection.BindingFlags
                            .Instance);
                    guardedDragOk = pf != null
                        && upM != null
                        && upM.DeclaringType == bt;
                    break;
                }
                Debug.Log("[ElandrulaSmoke] "
                    + "joyRestOk=" + joyRestOk
                    + " guardedDragOk="
                    + guardedDragOk);
            }
            catch
            {
                joyRestOk = false;
                guardedDragOk = false;
            }
            // v0.6.88: vein escape fade starts
            // from the current pulse alpha (no
            // jump brighter at the trough), and
            // a word button hidden mid-press
            // restores its base colour/scale
            // OnDisable (uGUI never delivers
            // PointerUp to inactive objects)
            bool veinFadeOk = false;
            bool wordVisualOk = false;
            try
            {
                var gtA = typeof(Elandrula.ElandrulaGame);
                var rbfA = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mV = gtA.GetMethod(
                    "VeinFadeStart", rbfA);
                float v0 = (float)mV.Invoke(null,
                    new object[] { 0.92f });
                float v1 = (float)mV.Invoke(null,
                    new object[] { 0.92f * 0.82f });
                float v2 = (float)mV.Invoke(null,
                    new object[] { 0f });
                float v3 = (float)mV.Invoke(null,
                    new object[] { 2f });
                veinFadeOk = mV != null
                    && Mathf.Abs(v0 - 1f) < 0.001f
                    && Mathf.Abs(v1 - 0.82f) < 0.001f
                    && v2 == 0f && v3 == 1f;
                System.Type wpvType = null;
                foreach (var go in Object
                    .FindObjectsByType<GameObject>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                {
                    if (go.name != "WordButton")
                        continue;
                    foreach (var c in
                        go.GetComponents<Component>())
                        if (c.GetType().Name
                            == "WordPressVisual")
                            wpvType = c.GetType();
                    if (wpvType != null) break;
                }
                if (wpvType != null)
                {
                    var wg = new GameObject(
                        "SmokeWordVisual",
                        typeof(UnityEngine.UI.Text));
                    var wt = wg.GetComponent<
                        UnityEngine.UI.Text>();
                    var wc = wg.AddComponent(wpvType);
                    var baseCol = new Color(
                        1f, 0.24f, 0.16f, 0f);
                    wpvType.GetField("label")
                        .SetValue(wc, wt);
                    wpvType.GetField("baseCol")
                        .SetValue(wc, baseCol);
                    wt.color = new Color(
                        1f, 0.24f, 0.16f, 0.12f);
                    wg.transform.localScale =
                        new Vector3(0.97f, 0.97f, 1f);
                    wg.SetActive(false);
                    wordVisualOk =
                        wt.color == baseCol
                        && wg.transform.localScale
                            == Vector3.one;
                    Object.Destroy(wg);
                }
                Debug.Log("[ElandrulaSmoke] "
                    + "veinFadeOk=" + veinFadeOk
                    + " wordVisualOk="
                    + wordVisualOk);
            }
            catch
            {
                veinFadeOk = false;
                wordVisualOk = false;
            }
            // v0.6.89: adoption verdict table --
            // free same-side role adopts, occupied
            // role or over a button is dead until
            // lift (Began-path guards, v0.6.53/8)
            bool adoptOk = false;
            try
            {
                var gtB = typeof(Elandrula.ElandrulaGame);
                var rbfB = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mA = gtB.GetMethod(
                    "AdoptVerdict", rbfB);
                int A(bool l, bool j, bool k,
                    bool o) => (int)mA.Invoke(null,
                    new object[] { l, j, k, o });
                adoptOk = mA != null
                    && A(true, true, true, false) == 0
                    && A(true, true, false, false) == 0
                    && A(true, false, true, false) == 2
                    && A(false, true, true, false) == 1
                    && A(false, false, true, false) == 1
                    && A(false, true, false, false) == 2
                    && A(true, true, true, true) == 2
                    && A(false, true, true, true) == 2;
                Debug.Log("[ElandrulaSmoke] "
                    + "adoptOk=" + adoptOk);
            }
            catch { adoptOk = false; }
            // v0.6.90: latch re-arms at the
            // fire line (small re-open still
            // latches on close). v0.6.136:
            // PuddleStepFlags removed with the
            // retired puddle chain; assert it
            // stays gone.
            bool latchStepOk = false;
            try
            {
                var gtC = typeof(Elandrula.ElandrulaGame);
                var rbfC = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mL = gtC.GetMethod(
                    "LatchRearmed", rbfC);
                var mP = gtC.GetMethod(
                    "PuddleStepFlags", rbfC);
                bool L(float a) => (bool)mL.Invoke(
                    null, new object[] { a });
                latchStepOk = mL != null && mP == null
                    && !L(0f) && !L(0.059f)
                    && L(0.06f) && L(0.2f) && L(1.75f);
                Debug.Log("[ElandrulaSmoke] "
                    + "latchStepOk=" + latchStepOk);
            }
            catch { latchStepOk = false; }
            // v0.6.91: menu hotspots scale with
            // the picture (span fractions), so
            // HELP/SETTINGS cannot overlap below
            // 16:9; HELP repo-link centre follows
            // the 12-line body
            bool menuHelpOk = false;
            try
            {
                var gtD = typeof(Elandrula.ElandrulaGame);
                var rbfD = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mS = gtD.GetMethod(
                    "MenuWordSpan", rbfD);
                var mH = gtD.GetMethod(
                    "HelpRepoCentreY", rbfD);
                Vector2 S(float w, float h) =>
                    (Vector2)mS.Invoke(null,
                        new object[] {
                            new Vector2(w, h) });
                float H(int n) => (float)mH.Invoke(
                    null, new object[] { n });
                var helpSpan = S(480f, 210f);
                var setSpan = S(620f, 170f);
                menuHelpOk = mS != null && mH != null
                    && Mathf.Abs(helpSpan.x
                        - 0.25f) < 0.001f
                    && Mathf.Abs(helpSpan.y
                        - 210f / 1080f) < 0.001f
                    // HELP bottom edge stays above
                    // SETTINGS top edge in picture
                    // fractions at any aspect
                    && 0.512f - helpSpan.y * 0.5f
                        > 0.330f + setSpan.y * 0.5f
                    && H(12) == -591f
                    && H(10) == -491f;
                Debug.Log("[ElandrulaSmoke] "
                    + "menuHelpOk=" + menuHelpOk);
            }
            catch { menuHelpOk = false; }
            // v0.6.92: door prompt scoring (facing
            // beats edge-of-view nearer door, hold
            // bonus, much nearer edge door still
            // wins) and pickup segment sweep
            // (hitch step over the radius edge)
            bool interactPickOk = false;
            bool pickupSweepOk = false;
            try
            {
                var gtE = typeof(Elandrula.ElandrulaGame);
                var rbfE = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mP = gtE.GetMethod(
                    "DoorPickScore", rbfE);
                var mC = gtE.GetMethod(
                    "SegmentClosestXZ", rbfE);
                float P(float d, float a, bool h) =>
                    (float)mP.Invoke(null,
                        new object[] { d, a, h });
                Vector3 C(Vector3 a, Vector3 b,
                    Vector3 q) => (Vector3)mC.Invoke(
                        null, new object[] { a, b, q });
                interactPickOk = mP != null
                    && P(2.2f, 0f, false)
                        < P(2.1f, 54f, false)
                    && P(2.3f, 0f, false)
                        < P(1.0f, 180f, false)
                    && P(1.5f, 55f, false)
                        < P(2.3f, 0f, false)
                    && P(2.0f, 10f, true)
                        < P(2.0f, 10f, false)
                    && P(2.0f, 30f, false)
                        > P(2.0f, 10f, false);
                var mid = C(new Vector3(0f, 0f, 0f),
                    new Vector3(1.17f, 0f, 0f),
                    new Vector3(0.585f, 0f, 1.05f));
                var still = C(new Vector3(0f, 0f, 0f),
                    new Vector3(0f, 0f, 0f),
                    new Vector3(0.5f, 0f, 0.5f));
                var past = C(new Vector3(0f, 0f, 0f),
                    new Vector3(1f, 0f, 0f),
                    new Vector3(2f, 0f, 0.3f));
                pickupSweepOk = mC != null
                    && Mathf.Abs(mid.x - 0.585f) < 0.001f
                    && Mathf.Abs(mid.z) < 0.001f
                    && still == Vector3.zero
                    && past == new Vector3(1f, 0f, 0f);
                Debug.Log("[ElandrulaSmoke] "
                    + "interactPickOk=" + interactPickOk
                    + " pickupSweepOk=" + pickupSweepOk);
            }
            catch
            {
                interactPickOk = false;
                pickupSweepOk = false;
            }
            // v0.6.93: ghost clearance table holds
            // waist/skirt/head (glide shares it)
            // and knob turn axis follows door
            // orientation (Z horiz, X vertical)
            bool ghostClearOk = false;
            bool knobAxisOk = false;
            try
            {
                var gtF = typeof(Elandrula.ElandrulaGame);
                var rbfF = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var fS = gtF.GetField(
                    "GhostClearSpheres", rbfF);
                var spheres = fS != null
                    ? (float[][])fS.GetValue(null)
                    : null;
                ghostClearOk = spheres != null
                    && spheres.Length == 3
                    && spheres[0][0] == 1.1f
                    && spheres[0][1] == 0.45f
                    && spheres[1][0] == 0.46f
                    && spheres[1][1] == 0.42f
                    // v0.6.98: head centre 1.66,
                    // top 2.04 under the 2.05
                    // lintel underside, so a
                    // doorway-centre candidate
                    // can clear
                    && spheres[2][0] == 1.66f
                    && spheres[2][1] == 0.38f
                    && spheres[2][0] + spheres[2][1]
                        < 2.05f;
                var mK = gtF.GetMethod(
                    "KnobTurnEuler", rbfF);
                Vector3 K(bool h, float t) =>
                    (Vector3)mK.Invoke(null,
                        new object[] { h, t });
                knobAxisOk = mK != null
                    && K(true, 30f)
                        == new Vector3(0f, 0f, 30f)
                    && K(false, 30f)
                        == new Vector3(30f, 0f, 0f)
                    && K(false, -30f)
                        == new Vector3(-30f, 0f, 0f)
                    && K(true, 0f) == Vector3.zero;
                Debug.Log("[ElandrulaSmoke] "
                    + "ghostClearOk=" + ghostClearOk
                    + " knobAxisOk=" + knobAxisOk);
            }
            catch
            {
                ghostClearOk = false;
                knobAxisOk = false;
            }
            // v0.6.94: steady-state writes are
            // change-only (prompt label, post
            // values); same value never rewrites
            bool steadyWriteOk = false;
            try
            {
                var gtG = typeof(Elandrula.ElandrulaGame);
                var rbfG = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mT = gtG.GetMethod(
                    "TextNeedsWrite", rbfG);
                var mV = gtG.GetMethod(
                    "ValueNeedsWrite", rbfG);
                bool T(string a, string b) =>
                    (bool)mT.Invoke(null,
                        new object[] { a, b });
                bool V(float a, float b) =>
                    (bool)mV.Invoke(null,
                        new object[] { a, b });
                steadyWriteOk = mT != null
                    && mV != null
                    && !T("开门", "开门")
                    && T("开门", "关门")
                    && T("", "正在打开地窖… ")
                    && !V(0.42f, 0.42f)
                    && V(0.42f, 0.43f)
                    && !V(72f, 72f);
                Debug.Log("[ElandrulaSmoke] "
                    + "steadyWriteOk=" + steadyWriteOk);
            }
            catch
            {
                steadyWriteOk = false;
            }
            // v0.6.95: seen admission shares the
            // 11m escape line -- past it the
            // jumpscare fired and she vanished
            // the same frame, never rendered
            bool seenAdmitOk = false;
            try
            {
                var gtH = typeof(Elandrula.ElandrulaGame);
                var mS = gtH.GetMethod(
                    "SeenAdmitted",
                    System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags
                            .Static);
                bool S(bool on, bool los, float d) =>
                    (bool)mS.Invoke(null,
                        new object[] { on, los, d });
                seenAdmitOk = mS != null
                    && S(true, true, 2.4f)
                    && S(true, true, 11f)
                    && !S(true, true, 11.01f)
                    && !S(true, true, 20f)
                    && !S(false, true, 2.4f)
                    && !S(true, false, 2.4f);
                Debug.Log("[ElandrulaSmoke] "
                    + "seenAdmitOk=" + seenAdmitOk);
            }
            catch
            {
                seenAdmitOk = false;
            }
            // v0.6.96: half-open sway settled was
            // unreachable (target only 0 / 1.75);
            // rest is angle + stillness. Locked
            // rattle offset starts at zero.
            bool doorSwayOk = false;
            bool doorShakeOk = false;
            try
            {
                var gtI = typeof(Elandrula.ElandrulaGame);
                var rbfI = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mW = gtI.GetMethod(
                    "DoorSwaySettled", rbfI);
                var mK = gtI.GetMethod(
                    "DoorShakeOffset", rbfI);
                bool W(float a, float v,
                        bool pl, bool pa) =>
                    (bool)mW.Invoke(null,
                        new object[] { a, v, pl, pa });
                float K(float l, float ph) =>
                    (float)mK.Invoke(null,
                        new object[] { l, ph });
                doorSwayOk = mW != null
                    && W(0.8f, 0f, true, false)
                    && W(0.27f, 0.02f, true, false)
                    && W(1.21f, -0.02f, true, false)
                    && !W(0.8f, 0.5f, true, false)
                    && !W(0f, 0f, true, false)
                    && !W(1.75f, 0f, true, false)
                    && !W(0.8f, 0f, false, false)
                    && !W(0.8f, 0f, true, true);
                doorShakeOk = mK != null
                    && K(0.55f, 0f) == 0f
                    && K(0f, 1.57f) == 0f
                    && K(0.55f, 1.5707963f) > 0.049f
                    && K(0.275f, 1.5707963f) > 0.024f
                    && K(0.275f, 1.5707963f) < 0.026f;
                Debug.Log("[ElandrulaSmoke] "
                    + "doorSwayOk=" + doorSwayOk
                    + " doorShakeOk=" + doorShakeOk);
            }
            catch
            {
                doorSwayOk = false;
                doorShakeOk = false;
            }
            // v0.6.97: slider handle sizeDelta.y
            // must be 0 (Slider stretches handle
            // anchors full-height over the 48-tall
            // HandleArea; 48 there rendered 96
            // tall). Restart cover label carries
            // the boot stage, empty stage bare.
            bool sliderHandleOk = false;
            bool bootLabelOk = false;
            try
            {
                var gtJ = typeof(Elandrula.ElandrulaGame);
                var rbfJ = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mH = gtJ.GetMethod(
                    "SliderHandleSizeDelta", rbfJ);
                var mB = gtJ.GetMethod(
                    "BootLoadLabel", rbfJ);
                var sd = mH != null
                    ? (Vector2)mH.Invoke(null, null)
                    : Vector2.zero;
                string B(string s) => mB != null
                    ? (string)mB.Invoke(null,
                        new object[] { s }) : null;
                sliderHandleOk = mH != null
                    && sd.x == 48f && sd.y == 0f;
                bootLabelOk = mB != null
                    && B("") == "正在打开地窖…"
                    && B(null) == "正在打开地窖…"
                    && B("地窖")
                        == "正在打开地窖… 地窖";
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderHandleOk=" + sliderHandleOk
                    + " bootLabelOk=" + bootLabelOk);
            }
            catch
            {
                sliderHandleOk = false;
                bootLabelOk = false;
            }
            // v0.6.98: win line decision table
            // (full deposit + past z=-37 + inside
            // the exit strip; tested before the
            // encounter update in production)
            bool winLineOk = false;
            try
            {
                var gtK = typeof(Elandrula.ElandrulaGame);
                var mW2 = gtK.GetMethod(
                    "WinReached",
                    System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags
                            .Static);
                bool W2(int dep, float z, float x) =>
                    mW2 != null && (bool)mW2.Invoke(
                        null, new object[] { dep, z, x });
                winLineOk = mW2 != null
                    && W2(8, -37.01f, 0f)
                    && W2(8, -37.5f, 1.29f)
                    && W2(8, -37.5f, -1.29f)
                    && W2(14, -37.5f, 0f)
                    && !W2(7, -37.5f, 0f)
                    && !W2(0, -37.5f, 0f)
                    && !W2(8, -37.0f, 0f)
                    && !W2(8, -36.9f, 0f)
                    && !W2(8, -37.5f, 1.3f)
                    && !W2(8, -37.5f, -2f);
                Debug.Log("[ElandrulaSmoke] "
                    + "winLineOk=" + winLineOk);
            }
            catch
            {
                winLineOk = false;
            }
            // v0.6.99: glide advance is rate-
            // capped per frame (blocked glide
            // cannot bank distance and jump the
            // wall corner); vein pulse waveform
            // bounds (phase accumulates in
            // production, never Time.time*Hz)
            bool glideOk = false;
            bool veinPulseOk = false;
            try
            {
                var gtL = typeof(Elandrula.ElandrulaGame);
                var rbfL = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mG = gtL.GetMethod(
                    "GlideAdvance", rbfL);
                var mP2 = gtL.GetMethod(
                    "VeinPulse", rbfL);
                float G(float c, float tg, float dt) =>
                    mG != null ? (float)mG.Invoke(
                        null, new object[] { c, tg, dt })
                        : -1f;
                float P2(float ph) =>
                    mP2 != null ? (float)mP2.Invoke(
                        null, new object[] { ph }) : -1f;
                glideOk = mG != null
                    && G(0f, 0.3f, 1f / 60f) < 0.006f
                    && G(0f, 0.3f, 0.1f) <= 0.0301f
                    && G(0.29f, 0.3f, 1f) == 0.3f
                    && G(0.1f, 0.1f, 0.1f) == 0.1f
                    && G(0f, 0f, 0.1f) == 0f
                    && G(0f, 0.3f, 0f) == 0f;
                veinPulseOk = mP2 != null
                    && P2(1.5707963f) > 0.999f
                    && P2(4.712389f) > 0.819f
                    && P2(4.712389f) < 0.821f
                    && P2(0f) > 0.86f && P2(0f) < 0.87f;
                Debug.Log("[ElandrulaSmoke] "
                    + "glideOk=" + glideOk
                    + " veinPulseOk=" + veinPulseOk);
            }
            catch
            {
                glideOk = false;
                veinPulseOk = false;
            }
            // v0.6.100: knob visual snaps to
            // its target inside 0.0005 (was an
            // asymptotic lerp + unconditional
            // anchoredPosition write); creak
            // volume snaps inside 0.001 and
            // reverb/creak writes are
            // change-only via ValueNeedsWrite
            bool knobVecOk = false;
            bool creakVolOk = false;
            try
            {
                var gtM = typeof(Elandrula.ElandrulaGame);
                var rbfM = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mKn = gtM.GetMethod(
                    "KnobVecNext", rbfM);
                var mCv = gtM.GetMethod(
                    "CreakVolumeNext", rbfM);
                Vector2 Kn(Vector2 c, Vector2 tg,
                        float dt) =>
                    mKn != null ? (Vector2)mKn.Invoke(
                        null, new object[] { c, tg, dt })
                        : new Vector2(-9f, -9f);
                float Cv(float c, float w, float dt) =>
                    mCv != null ? (float)mCv.Invoke(
                        null, new object[] { c, w, dt })
                        : -1f;
                var far = Kn(Vector2.zero,
                    new Vector2(1f, 0f), 1f / 60f);
                knobVecOk = mKn != null
                    && far.x > 0.2f && far.x < 0.25f
                    && far.y == 0f
                    && Kn(new Vector2(0.0004f, 0f),
                        Vector2.zero, 1f / 60f)
                        == Vector2.zero
                    && Kn(Vector2.zero, Vector2.zero,
                        1f / 60f) == Vector2.zero
                    && Kn(new Vector2(0.5f, -0.5f),
                        new Vector2(0.5f, -0.5f),
                        1f / 60f)
                        == new Vector2(0.5f, -0.5f);
                creakVolOk = mCv != null
                    && Cv(0f, 0.55f, 1f / 60f) > 0.07f
                    && Cv(0f, 0.55f, 1f / 60f) < 0.1f
                    && Cv(0.0009f, 0f, 1f / 60f) == 0f
                    && Cv(0f, 0f, 1f / 60f) == 0f
                    && Cv(0.3f, 0.3f, 1f / 60f) == 0.3f;
                Debug.Log("[ElandrulaSmoke] "
                    + "knobVecOk=" + knobVecOk
                    + " creakVolOk=" + creakVolOk);
            }
            catch
            {
                knobVecOk = false;
                creakVolOk = false;
            }
            // v0.6.101: occlusion judges the
            // real leaf segment (barely-open
            // panel blocks, latch slit and full
            // open pass, own centre never
            // self-blocks); shake/sway offset
            // capped by clearance left
            bool doorOcclusionOk = false;
            bool doorOffsetOk = false;
            try
            {
                var gtN = typeof(Elandrula.ElandrulaGame);
                var rbfN = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mL = gtN.GetMethod(
                    "DoorLineBlocked", rbfN);
                var mO = gtN.GetMethod(
                    "DoorOffsetCapped", rbfN);
                bool L(Vector2 a, Vector2 b,
                        bool h, float ang, bool ex) =>
                    mL != null && (bool)mL.Invoke(
                        null, new object[] { a, b,
                            Vector2.zero, h, ang, ex });
                float O(float off, float pd,
                        bool ex) =>
                    mO != null ? (float)mO.Invoke(
                        null, new object[] { off, pd,
                            ex }) : -9f;
                doorOcclusionOk = mL != null
                    // closed ordinary, centre line
                    && L(new Vector2(0f, -1f),
                        new Vector2(0f, 1f),
                        true, 0f, false)
                    // barely open 0.36: leaf still
                    // covers the centre line
                    && L(new Vector2(0f, -1f),
                        new Vector2(0f, 1f),
                        true, 0.36f, false)
                    // latch-side slit at 0.36 passes
                    && !L(new Vector2(0.52f, -1f),
                        new Vector2(0.52f, 1f),
                        true, 0.36f, false)
                    // fully open centre passes
                    && !L(new Vector2(0f, -1f),
                        new Vector2(0f, 1f),
                        true, 1.75f, false)
                    // vertical door, barely open
                    && L(new Vector2(-1f, 0f),
                        new Vector2(1f, 0f),
                        false, 0.36f, false)
                    // exit closed centre blocked,
                    // exit open centre passes
                    && L(new Vector2(0f, -1f),
                        new Vector2(0f, 1f),
                        true, 0f, true)
                    && !L(new Vector2(0f, -1f),
                        new Vector2(0f, 1f),
                        true, 1.75f, true)
                    // own centre never self-blocks
                    && !L(Vector2.zero,
                        new Vector2(0f, 1f),
                        true, 0f, false)
                    // open leaf swung into the room
                    // blocks a line off the wall
                    && L(Vector2.zero,
                        new Vector2(-1f, -0.5f),
                        true, 1.75f, false);
                // v0.6.104: contact distance
                // includes skinWidth (0.44)
                doorOffsetOk = mO != null
                    && O(0.05f, 0.44f, false) == 0f
                    && O(-0.05f, 0.40f, false) == 0f
                    && O(0.05f, 0.495f, false) == 0.05f
                    && O(-0.05f, 1f, false) == -0.05f
                    && O(0.0105f, 0.495f, false)
                        == 0.0105f
                    && O(0.05f, 0.48f, false) > 0.036f
                    && O(0.05f, 0.48f, false) < 0.037f
                    && O(0.05f, 0.4675f, true) == 0.05f
                    && O(0.05f, 0.44f, true) == 0f;
                Debug.Log("[ElandrulaSmoke] "
                    + "doorOcclusionOk="
                    + doorOcclusionOk
                    + " doorOffsetOk=" + doorOffsetOk);
            }
            catch
            {
                doorOcclusionOk = false;
                doorOffsetOk = false;
            }
            // v0.6.102: retained one-shots are
            // decoded under the boot cover (was
            // door/creak/flash/sigh only, first
            // step/pickup/locked/exit/thud paid
            // synchronous decode in game); loop
            // levels rescale by the sfx slider
            // ratio both ways, cap kept.
            // v0.6.170: the retained loops join
            // them -- music/breathing/heartbeat
            // were gate-Play()ed undecoded since
            // v0.6.155 (menu reveal / first
            // Playing frame / first seen frame)
            // v0.6.173: the door-air whoosh
            // joins them -- its decode lived
            // only in Start's cold-start intro
            // branch, so the Restart reload
            // route (introPlayed static, intro
            // skipped) never decoded it and
            // the first door after a restart
            // paid it on the opening frame
            bool preloadOk = true;
            foreach (var nm in new[]
                {
                    "Audio/sfx-book", "Audio/sfx-key",
                    "Audio/sfx-unlock",
                    "Audio/sfx-locked",
                    "Audio/sfx-exit", "Audio/low-thud",
                    "Audio/sfx-step1",
                    "Audio/sfx-step2",
                    "Audio/sfx-step3",
                    "Audio/music-demonic",
                    "Audio/breathing",
                    "Audio/sfx-heart",
                    "Audio/intro-whoosh",
                })
            {
                var c = Resources.Load<AudioClip>(nm);
                preloadOk &= c != null
                    && c.loadState
                        == AudioDataLoadState.Loaded;
            }
            bool loopVolOk = false;
            try
            {
                var gtO = typeof(Elandrula.ElandrulaGame);
                var mR = gtO.GetMethod(
                    "LoopVolumeRescaled",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                float R(float cur, float o, float n,
                        float cap) =>
                    mR != null ? (float)mR.Invoke(
                        null, new object[]
                            { cur, o, n, cap }) : -9f;
                loopVolOk = mR != null
                    // raise in pause: exact ratio
                    && Mathf.Abs(R(0.15f, 0.5f, 1f,
                        0.52f) - 0.30f) < 0.0001f
                    // lower: exact ratio, no tail
                    && Mathf.Abs(R(0.30f, 1f, 0.5f,
                        0.52f) - 0.15f) < 0.0001f
                    // cap still binds
                    && R(0.5f, 0.5f, 1f, 0.52f)
                        == 0.52f
                    // from zero old: cap only
                    && R(0.2f, 0f, 1f, 0.52f) == 0.2f
                    && R(0.9f, 0f, 0.5f, 0.52f)
                        == 0.26f
                    // unchanged slider: identity
                    && R(0.3f, 0.7f, 0.7f, 0.52f)
                        == 0.3f;
                Debug.Log("[ElandrulaSmoke] "
                    + "preloadOk=" + preloadOk
                    + " loopVolOk=" + loopVolOk);
            }
            catch
            {
                loopVolOk = false;
            }
            // v0.6.103: joyVec snaps to the held
            // vector inside 0.0005 (was asymptotic,
            // wish velocity micro-adjusted every
            // frame; zero-target <0.004 cutoff
            // kept); loop levels land exactly via
            // LoopLevelNext and write on change
            // only, pipe-flow pitch only audible
            bool joyVecOk = false;
            bool loopLevelOk = false;
            try
            {
                var gtP = typeof(Elandrula.ElandrulaGame);
                var rbfP = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mJ = gtP.GetMethod(
                    "JoyVecNext", rbfP);
                var mLL = gtP.GetMethod(
                    "LoopLevelNext", rbfP);
                Vector2 J(Vector2 c, Vector2 tg,
                        float dt) =>
                    mJ != null ? (Vector2)mJ.Invoke(
                        null, new object[] { c, tg, dt })
                        : new Vector2(-9f, -9f);
                float LL(float c, float tg,
                        float st) =>
                    mLL != null ? (float)mLL.Invoke(
                        null, new object[]
                            { c, tg, st }) : -9f;
                var start = J(Vector2.zero,
                    new Vector2(0f, 1f), 1f / 60f);
                joyVecOk = mJ != null
                    // starting rate 8.5/s kept
                    && start.y > 0.12f
                    && start.y < 0.14f
                    && start.x == 0f
                    // near held vector: lands exact
                    && J(new Vector2(0f, 0.9997f),
                        new Vector2(0f, 1f),
                        1f / 60f)
                        == new Vector2(0f, 1f)
                    // zero target cutoff kept
                    && J(new Vector2(0.003f, 0f),
                        Vector2.zero, 1f / 60f)
                        == Vector2.zero
                    // steady held: identity
                    && J(new Vector2(0.5f, -0.5f),
                        new Vector2(0.5f, -0.5f),
                        1f / 60f)
                        == new Vector2(0.5f, -0.5f)
                    // stopping rate 11/s kept
                    && J(new Vector2(0f, 1f),
                        Vector2.zero, 1f / 60f).y
                        > 0.82f
                    && J(new Vector2(0f, 1f),
                        Vector2.zero, 1f / 60f).y
                        < 0.84f;
                loopLevelOk = mLL != null
                    // lands exact, no overshoot
                    && LL(0.10f, 0.12f, 0.05f) == 0.12f
                    && LL(0.12f, 0.10f, 0.05f) == 0.10f
                    // partial step toward target
                    && Mathf.Abs(LL(0f, 0.24f,
                        0.8f / 60f) - 0.8f / 60f)
                        < 0.00001f
                    // steady: identity (no write)
                    && LL(0.18f, 0.18f, 0.01f) == 0.18f
                    && LL(0f, 0f, 0.01f) == 0f
                    // negative step never reverses
                    && LL(0.1f, 0.2f, -1f) == 0.1f;
                Debug.Log("[ElandrulaSmoke] "
                    + "joyVecOk=" + joyVecOk
                    + " loopLevelOk=" + loopLevelOk);
            }
            catch
            {
                joyVecOk = false;
                loopLevelOk = false;
            }
            // v0.6.104: fast-swipe escape is
            // direction-aware (AwayRate): turning
            // toward her counts negative, away
            // positive, centred axis either way
            // away; pitch axis likewise
            bool awaySwipeOk = false;
            try
            {
                var gtQ = typeof(Elandrula.ElandrulaGame);
                var mA = gtQ.GetMethod("AwayRate",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                float A(float yr, float pr,
                        float yt, float pt) =>
                    mA != null ? (float)mA.Invoke(
                        null, new object[]
                            { yr, pr, yt, pt }) : -9f;
                awaySwipeOk = mA != null
                    // she is +60 yaw away, whipping
                    // toward her (+200) is not escape
                    // (v0.6.110: net rate, signed)
                    && A(200f, 0f, 60f, 0f) == -200f
                    // whipping away (-200) is
                    && A(-200f, 0f, 60f, 0f) == 200f
                    // mirrored side
                    && A(-200f, 0f, -60f, 0f) == -200f
                    && A(200f, 0f, -60f, 0f) == 200f
                    // pitch: face below centre
                    // (pitchToTarget +30), flicking
                    // down toward her is not away,
                    // flicking up away is
                    && A(0f, 200f, 0f, 30f) == -200f
                    && A(0f, -200f, 0f, 30f) == 200f
                    // v0.6.110: centred yaw, ang
                    // from pitch -- a yaw turn does
                    // not grow the offset angle
                    && A(200f, 0f, 0f, 60f) == 0f
                    && A(-200f, 0f, 0f, 60f) == 0f
                    // v0.6.110: side band (yaw
                    // offset 70, pitch centred), a
                    // vertical flick either way is
                    // not turning away from her
                    && A(0f, 250f, 70f, 0f) == 0f
                    && A(0f, -250f, 70f, 0f) == 0f
                    // v0.6.110: diagonal flick
                    // counts its combined rate
                    && A(-130f, -130f, 40f, 40f)
                        > 170f
                    // dead centre: any flick away
                    && A(200f, 0f, 0f, 0f) == 200f
                    && A(0f, -200f, 0f, 0f) == 200f
                    // slow turn back: negative
                    && A(30f, 0f, 60f, 0f) == -30f
                    // still: zero
                    && A(0f, 0f, 60f, 30f) == 0f;
                var mT = gtQ.GetMethod("TowardRate",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                float T(float yr, float pr,
                        float yt, float pt) =>
                    mT != null ? (float)mT.Invoke(
                        null, new object[]
                            { yr, pr, yt, pt }) : -9f;
                awaySwipeOk &= mT != null
                    // turning back toward her
                    && T(30f, 0f, 60f, 0f) == 30f
                    && T(0f, -45f, 0f, -30f) == 45f
                    // turning away: negative net
                    // (v0.6.110); centred axis: none
                    && T(-30f, 0f, 60f, 0f) == -30f
                    && T(200f, 0f, 0f, 60f) == 0f
                    // side-band vertical flick is
                    // neither toward nor away
                    && T(0f, 250f, 70f, 0f) == 0f;
                Debug.Log("[ElandrulaSmoke] "
                    + "awaySwipeOk=" + awaySwipeOk);
            }
            catch
            {
                awaySwipeOk = false;
            }
            // v0.6.105: occlusion counted-door
            // set is one reused list (was a fresh
            // HashSet per call on the per-frame
            // interact/creak path); a fresh run
            // starts at the spawn space's reverb
            // decay, not the previous run's last
            // space (spawn 2.1, small room 1.15,
            // long corridor 2.6)
            bool occlusionReuseOk = false;
            bool reverbResetOk = false;
            bool doorDecayOk = false; // v0.6.141
            bool introWriteOk = false; // v0.6.142
            bool spaceCacheOk = false; // v0.6.143
            bool veinWriteOk = false; // v0.6.144
            bool titleDeadOk = false; // v0.6.145
            bool encounterWriteOk = false; // v0.6.146
            bool hideClickOk = false; // v0.6.147
            bool staleClickOk = false; // v0.6.149
            bool sliderScrollOk = false; // v0.6.150
            bool templateOk = false; // v0.6.148
            bool doorTierDeadOk = false; // v0.6.148
            bool counterDeadOk = false; // v0.6.151
            bool wordStaleOk = false; // v0.6.152
            bool sliderGlideOk = false; // v0.6.153
            bool pipeDeadOk = false; // v0.6.154
            bool bootLoopOk = false; // v0.6.155
            bool sliderPageMovedOk = false; // v0.6.156
            bool fallbackDeadOk = false; // v0.6.157
            bool menuTapOk = false; // v0.6.158
            bool pauseLeaveOk = false; // v0.6.159
            bool rawTableDeadOk = false; // v0.6.160
            bool hudFadeOk = false; // v0.6.161
            bool coverClickOk = false; // v0.6.162
            bool fpsWindowOk = false; // v0.6.163
            bool screamSegOk = false; // v0.6.165
            bool stepAntiRepeatOk = false; // v0.6.166
            bool musicResumeOk = false; // v0.6.167
            bool sliderMapOk = false; // v0.6.168
            bool sliderUpdateOk = false; // v0.6.169
            bool spawnSweepOk = false; // v0.6.172
            bool wordOwnerOk = false; // v0.6.174
            bool volSteadyOk = false; // v0.6.175
            bool occCacheOk = false; // v0.6.176
            bool quitGuardOk = false; // v0.6.177
            bool postDeadOk = false; // v0.6.178
            try
            {
                var gtR = typeof(Elandrula.ElandrulaGame);
                var gameR = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var fC = gtR.GetField(
                    "occlusionCounted",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                occlusionReuseOk = gameR != null
                    && fC != null
                    && fC.GetValue(gameR) != null
                    && fC.FieldType.IsGenericType
                    && fC.FieldType
                        .GetGenericTypeDefinition()
                        == typeof(System.Collections
                            .Generic.List<>);
                var rbfR = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mRun = gtR.GetMethod(
                    "RunStartReverbDecay", rbfR);
                var mSpace = gtR.GetMethod(
                    "SpaceDecay", rbfR);
                float D(System.Reflection.MethodInfo m,
                        Vector3 p) =>
                    m != null ? (float)m.Invoke(
                        null, new object[] { p }) : -9f;
                var spawn = new Vector3(
                    0f, 0.05f, -32.5f);
                reverbResetOk = mRun != null
                    && mSpace != null
                    && Mathf.Abs(D(mRun, spawn)
                        - 2.1f) < 0.001f
                    && D(mRun, spawn)
                        == D(mSpace, spawn)
                    && Mathf.Abs(D(mSpace,
                        new Vector3(-50.7f, 0f, 3.9f))
                        - 1.15f) < 0.01f
                    && Mathf.Abs(D(mSpace,
                        new Vector3(0f, 0f, -18f))
                        - 2.6f) < 0.001f;
                // v0.6.141: door side decays are
                // cached on the door (computed
                // once, not rescanned per creak
                // frame) and the occlusion cutoff
                // table is unchanged
                var mCut = gtR.GetMethod(
                    "OcclusionCutoff", rbfR);
                float C(int occ) =>
                    mCut != null ? (float)mCut.Invoke(
                        null, new object[] { occ })
                        : -9f;
                var fDoors = gtR.GetField(
                    "doors",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                var doorList = gameR != null
                    && fDoors != null
                    ? fDoors.GetValue(gameR)
                        as System.Collections.IList
                    : null;
                var mDecay = gtR.GetMethod(
                    "DoorSpaceDecay",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                bool decayCacheOk = false;
                if (doorList != null
                    && doorList.Count > 0
                    && mDecay != null)
                {
                    var d0 = doorList[0];
                    float v1 = (float)mDecay.Invoke(
                        gameR, new object[] { d0 });
                    float v2 = (float)mDecay.Invoke(
                        gameR, new object[] { d0 });
                    var dt0 = d0.GetType();
                    float dA = (float)dt0.GetField(
                        "decayA").GetValue(d0);
                    float dB = (float)dt0.GetField(
                        "decayB").GetValue(d0);
                    decayCacheOk = v1 == v2
                        && !float.IsNaN(dA)
                        && !float.IsNaN(dB)
                        && (v1 == dA || v1 == dB)
                        && dA >= 0.85f && dA <= 2.6f
                        && dB >= 0.85f && dB <= 2.6f;
                }
                doorDecayOk = C(0) == 16000f
                    && C(1) == 900f
                    && C(2) == 450f
                    && C(5) == 450f
                    && decayCacheOk;
                Debug.Log("[ElandrulaSmoke] "
                    + "occlusionReuseOk="
                    + occlusionReuseOk
                    + " reverbResetOk="
                    + reverbResetOk
                    + " doorDecayOk=" + doorDecayOk);
                // v0.6.142: intro writes are
                // change-only (same value = no
                // write, different = write)
                var mCol = gtR.GetMethod(
                    "ColorNeedsWrite", rbfR);
                var mAct = gtR.GetMethod(
                    "ActiveNeedsWrite", rbfR);
                bool CW(Color a, Color b) =>
                    mCol != null && (bool)mCol.Invoke(
                        null, new object[] { a, b });
                bool AW(bool a, bool b) =>
                    mAct != null && (bool)mAct.Invoke(
                        null, new object[] { a, b });
                introWriteOk = mCol != null
                    && mAct != null
                    && !CW(Color.black, Color.black)
                    && CW(Color.black,
                        new Color(0f, 0f, 0f, 0.5f))
                    && !CW(new Color(1f, 1f, 1f, 0f),
                        new Color(1f, 1f, 1f, 0f))
                    && CW(new Color(1f, 1f, 1f, 0f),
                        new Color(1f, 1f, 1f, 0.25f))
                    && !AW(true, true)
                    && !AW(false, false)
                    && AW(false, true)
                    && AW(true, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "introWriteOk=" + introWriteOk);
                // v0.6.143: space-decay cache hits
                // only on valid + exact same xz
                var mHit = gtR.GetMethod(
                    "SpaceDecayCacheHit", rbfR);
                bool Hit(bool v, float cx, float cz,
                        float x, float z) =>
                    mHit != null && (bool)mHit.Invoke(
                        null, new object[]
                            { v, cx, cz, x, z });
                spaceCacheOk = mHit != null
                    && Hit(true, 1.5f, -25f, 1.5f, -25f)
                    && !Hit(true, 1.5f, -25f, 1.6f, -25f)
                    && !Hit(true, 1.5f, -25f, 1.5f, -24f)
                    && !Hit(false, 1.5f, -25f, 1.5f, -25f)
                    && Hit(true, 0f, 0f, 0f, 0f);
                Debug.Log("[ElandrulaSmoke] "
                    + "spaceCacheOk=" + spaceCacheOk);
                // v0.6.144: vein fade colour table
                // + same colour never rewrites
                // (paused dt=0), changed alpha does
                var mVein = gtR.GetMethod(
                    "VeinFadeColor", rbfR);
                Color VC(float k) => mVein != null
                    ? (Color)mVein.Invoke(null,
                        new object[] { k })
                    : Color.magenta;
                veinWriteOk = mVein != null
                    && mCol != null
                    && Mathf.Abs(VC(1f).a - 0.92f)
                        < 0.0001f
                    && VC(0f).a == 0f
                    && VC(-0.5f).a == 0f
                    && Mathf.Abs(VC(0.5f).a - 0.46f)
                        < 0.0001f
                    && Mathf.Abs(VC(1f).r - 0.72f)
                        < 0.0001f
                    && Mathf.Abs(VC(1f).g - 0.03f)
                        < 0.0001f
                    && Mathf.Abs(VC(1f).b - 0.03f)
                        < 0.0001f
                    && !CW(VC(0.5f), VC(0.5f))
                    && CW(VC(0.5f), VC(0.4f));
                Debug.Log("[ElandrulaSmoke] "
                    + "veinWriteOk=" + veinWriteOk);
                // v0.6.145: dead menu title chain
                // gone (both fields), picture
                // rect still resident
                var rbfI = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                titleDeadOk =
                    gtR.GetField("menuTitleText",
                        rbfI) == null
                    && gtR.GetField(
                        "menuTitleFlickerUntil",
                        rbfI) == null
                    && gtR.GetField("menuBgRt",
                        rbfI) != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "titleDeadOk=" + titleDeadOk);
                // v0.6.146: encounter steady-state
                // write helpers, value tables
                var rbfS2 = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mPitch = gtR.GetMethod(
                    "ScreamFadePitch", rbfS2);
                var mVol = gtR.GetMethod(
                    "ScreamFadeVolume", rbfS2);
                var mSize = gtR.GetMethod(
                    "VeinSize", rbfS2);
                float FP(float fk) => mPitch != null
                    ? (float)mPitch.Invoke(null,
                        new object[] { fk }) : -9f;
                float FV(float v, float fk) =>
                    mVol != null
                    ? (float)mVol.Invoke(null,
                        new object[] { v, fk }) : -9f;
                Vector2 VS(int i, float c) =>
                    mSize != null
                    ? (Vector2)mSize.Invoke(null,
                        new object[] { i, c })
                    : Vector2.zero;
                encounterWriteOk = mPitch != null
                    && mVol != null && mSize != null
                    && FP(0f) == 1f
                    && Mathf.Abs(FP(1f) - 0.55f)
                        < 0.0001f
                    && Mathf.Abs(FP(0.5f) - 0.775f)
                        < 0.0001f
                    && FV(0.8f, 0f) == 0.8f
                    && FV(0.8f, 1f) == 0f
                    && Mathf.Abs(FV(0.8f, 0.25f)
                        - 0.6f) < 0.0001f
                    && VS(0, 0f) == new Vector2(
                        820f, 600f)
                    && VS(7, 0f) == new Vector2(
                        900f, 520f)
                    && VS(0, 1f) == new Vector2(
                        820f * 1.4f, 600f * 1.4f)
                    && VS(4, 0.5f) == new Vector2(
                        900f * 1.2f, 520f * 1.2f);
                Debug.Log("[ElandrulaSmoke] "
                    + "encounterWriteOk="
                    + encounterWriteOk);
                // v0.6.147: hide-while-held click
                // suppression verdict table;
                // v0.6.149: renamed verdict shared
                // with the stale-owner cleanup
                var mHide = gtR.GetMethod(
                    "OwnerLossSuppressesClick",
                    rbfS2);
                bool HS(int id) => mHide != null
                    && (bool)mHide.Invoke(null,
                        new object[] { id });
                hideClickOk = mHide != null
                    && !HS(int.MinValue)
                    && HS(0) && HS(1) && HS(-1);
                Debug.Log("[ElandrulaSmoke] "
                    + "hideClickOk=" + hideClickOk);
                // v0.6.149: stale-owner cleanup
                // suppresses the queued click
                // with the same verdict; the old
                // hide-only name stays gone.
                staleClickOk = hideClickOk
                    && gtR.GetMethod(
                        "HideSuppressesClick",
                        rbfS2) == null;
                Debug.Log("[ElandrulaSmoke] "
                    + "staleClickOk="
                    + staleClickOk);
                // v0.6.150: slider/page ownership
                // verdict table (free page and
                // own claim pass, another
                // finger's page blocks) plus the
                // claim/release surface exists
                var mScrollBegin = gtR.GetMethod(
                    "ScrollBeginAccepted", rbfS2);
                bool SB(int owner, int id) =>
                    mScrollBegin != null
                    && (bool)mScrollBegin.Invoke(
                        null,
                        new object[] { owner, id });
                var gsrT = gtR.Assembly.GetType(
                    "Elandrula.GuardedScrollRect");
                var bfI = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection
                        .BindingFlags.Instance;
                sliderScrollOk =
                    mScrollBegin != null
                    && SB(int.MinValue, 0)
                    && SB(0, 0)
                    && !SB(0, 1)
                    && !SB(1, 0)
                    && gsrT != null
                    && gsrT.GetMethod(
                        "ClaimPointer", bfI) != null
                    && gsrT.GetMethod(
                        "ReleasePointer", bfI)
                        != null
                    && gsrT.GetProperty(
                        "ActivePointer", bfI)
                        != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderScrollOk="
                    + sliderScrollOk);
                // v0.6.152: word stale-check
                // verdict table (any pointer
                // down defers, real-mouse
                // hover keeps, touch-only
                // mousePosition on the word
                // still resets)
                var mWord = gtR.GetMethod(
                    "WordStaleVerdict", rbfS2);
                int WS(int tc, bool mh,
                    bool mp, bool hv) =>
                    mWord != null
                    ? (int)mWord.Invoke(null,
                        new object[]
                        { tc, mh, mp, hv })
                    : -9;
                wordStaleOk = mWord != null
                    && WS(1, false, false,
                        false) == 1
                    && WS(2, false, true,
                        true) == 1
                    && WS(0, true, true,
                        false) == 1
                    && WS(0, false, true,
                        true) == 2
                    && WS(0, false, false,
                        true) == 0
                    && WS(0, false, true,
                        false) == 0
                    && WS(0, false, false,
                        false) == 0;
                Debug.Log("[ElandrulaSmoke] "
                    + "wordStaleOk="
                    + wordStaleOk);
                // v0.6.174: word press-visual
                // ownership verdict (no owner
                // accepts any pointer incl.
                // mouse hover, the owner
                // accepts itself, a second
                // finger is refused) plus the
                // EventTrigger wiring routed
                // through the guarded visual
                var mWv = gtR.GetMethod(
                    "WordVisualEventAccepted",
                    rbfS2);
                bool WV(int owner, int id) =>
                    mWv != null
                    && (bool)mWv.Invoke(null,
                        new object[]
                        { owner, id });
                string wvSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                wordOwnerOk = mWv != null
                    && WV(int.MinValue, 0)
                    && WV(int.MinValue, -1)
                    && WV(0, 0)
                    && WV(1, 1)
                    && !WV(0, 1)
                    && !WV(1, 0)
                    && !WV(0, -1)
                    && wvSrc.Contains(
                        "wpv.OnWordDown(")
                    && wvSrc.Contains(
                        "wpv.OnWordUp(")
                    && wvSrc.Contains(
                        "WordVisualEventAccepted(");
                Debug.Log("[ElandrulaSmoke] "
                    + "wordOwnerOk="
                    + wordOwnerOk);
                // v0.6.175: volume-slider drag
                // steady-state verdict (label
                // writes only on a percent
                // change) plus the wiring: the
                // dormant mute list is cached,
                // no per-call array, and
                // ApplySfxVolume skips dormant
                // volume writes under the gate
                var mVolLbl = gtR.GetMethod(
                    "VolLabelNeedsWrite", rbfS2);
                bool VLb(int shown, int pct) =>
                    mVolLbl != null
                    && (bool)mVolLbl.Invoke(null,
                        new object[] { shown, pct });
                string volSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                volSteadyOk = mVolLbl != null
                    && VLb(-1, 0)
                    && VLb(-1, 100)
                    && !VLb(0, 0)
                    && !VLb(57, 57)
                    && !VLb(100, 100)
                    && VLb(57, 58)
                    && VLb(58, 57)
                    && volSrc.Contains(
                        "dormantMute == null")
                    && !volSrc.Contains(
                        "AudioSource[] mute = {")
                    && volSrc.Contains(
                        "SilenceDormant(m);")
                    && volSrc.Contains(
                        "musicPctShown = musicPct;")
                    && volSrc.Contains(
                        "sfxPctShown = sfxPct;");
                Debug.Log("[ElandrulaSmoke] "
                    + "volSteadyOk="
                    + volSteadyOk);
                // v0.6.176: occlusion-cache
                // verdict table (only a valid
                // entry with src/from/exclude/
                // angle-version all unchanged
                // hits) plus the wiring: the
                // cache lookup, the scan split,
                // and both angle-version bumps
                // (door sim + run-start reset)
                var mOccHit = gtR.GetMethod(
                    "OcclusionCacheHit", rbfS2);
                bool OCH(bool v, bool a, bool b,
                        bool c, bool d) =>
                    mOccHit != null
                    && (bool)mOccHit.Invoke(null,
                        new object[]
                        { v, a, b, c, d });
                string occSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                occCacheOk = mOccHit != null
                    && OCH(true, true, true,
                        true, true)
                    && !OCH(false, true, true,
                        true, true)
                    && !OCH(true, false, true,
                        true, true)
                    && !OCH(true, true, false,
                        true, true)
                    && !OCH(true, true, true,
                        false, true)
                    && !OCH(true, true, true,
                        true, false)
                    && occSrc.Contains(
                        "OcclusionCacheHit(e.valid,")
                    && occSrc.Contains(
                        "OcclusionCountScan(src,")
                    && occSrc.Contains(
                        "if (d.angle != prevAngle)")
                    && occSrc.Split(new[]
                        { "doorAngleVersion++;" },
                        System.StringSplitOptions
                            .None).Length - 1 >= 2;
                Debug.Log("[ElandrulaSmoke] "
                    + "occCacheOk="
                    + occCacheOk);
                // v0.6.177: Back -> Quit
                // double-tap guard verdict
                // table (inside the guard
                // window Quit is refused, at
                // or past it / no guard it
                // fires) plus the wiring:
                // HELP Back, SETTINGS Back
                // and both back-key page
                // closes arm the guard, the
                // Quit callback checks it
                var mQuit = gtR.GetMethod(
                    "QuitTapAllowed", rbfS2);
                bool QT(float a, float b) =>
                    mQuit != null
                    && (bool)mQuit.Invoke(null,
                        new object[] { a, b });
                string quitSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                quitGuardOk = mQuit != null
                    && !QT(10f, 10.45f)
                    && !QT(10.44f, 10.45f)
                    && QT(10.45f, 10.45f)
                    && QT(11f, 10.45f)
                    && QT(0f, 0f)
                    && quitSrc.Contains(
                        "QuitTapAllowed(")
                    && quitSrc.Split(new[]
                        { "quitGuardUntil =" },
                        System.StringSplitOptions
                            .None).Length - 1 >= 4;
                Debug.Log("[ElandrulaSmoke] "
                    + "quitGuardOk="
                    + quitGuardOk);
                // v0.6.178: dead post-tone
                // blend fields stay gone, the
                // live postWhite field and the
                // constant-0 insurance writes
                // stay in the production source
                var bfPost = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                string postSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                postDeadOk =
                    gtR.GetField("darkAdapt",
                        bfPost) == null
                    && gtR.GetField("regionTemp",
                        bfPost) == null
                    && gtR.GetField("regionTint",
                        bfPost) == null
                    && gtR.GetField("regionSat",
                        bfPost) == null
                    && gtR.GetField("postWhite",
                        bfPost) != null
                    && gtR.GetField("postColor",
                        bfPost) != null
                    && postSrc.Contains(
                        "postWhite.temperature.value = 0f;")
                    && postSrc.Contains(
                        "postWhite.tint.value = 0f;")
                    && postSrc.Contains(
                        "postColor.saturation.value = 0f;")
                    && postSrc.Contains(
                        "RenderSettings.ambientLight = ambT;");
                Debug.Log("[ElandrulaSmoke] "
                    + "postDeadOk="
                    + postDeadOk);
                // v0.6.153: slider glide-block
                // verdict table (still/slow
                // page tap-sets, gliding or
                // damaged velocity blocks)
                var mGlide = gtR.GetMethod(
                    "SliderGlideBlocks", rbfS2);
                bool SG(float v) =>
                    mGlide != null
                    && (bool)mGlide.Invoke(null,
                        new object[] { v });
                sliderGlideOk = mGlide != null
                    && !SG(0f)
                    && !SG(10f)
                    && SG(10.1f)
                    && SG(500f)
                    && SG(float.NaN)
                    && SG(float.PositiveInfinity);
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderGlideOk="
                    + sliderGlideOk);
                // v0.6.156: slider page-moved
                // verdict table (still/small
                // displacement tap-sets, page
                // scrolled under the held
                // finger or damaged value
                // blocks); the press capture
                // and both call sites stay in
                // the production source
                var mMoved = gtR.GetMethod(
                    "SliderPageMovedBlocks",
                    rbfS2);
                bool SM(float v) =>
                    mMoved != null
                    && (bool)mMoved.Invoke(null,
                        new object[] { v });
                string movedSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                sliderPageMovedOk =
                    mMoved != null
                    && !SM(0f)
                    && !SM(10f)
                    && SM(10.1f)
                    && SM(160f)
                    && SM(float.NaN)
                    && SM(float.PositiveInfinity)
                    && movedSrc.Contains(
                        "pressContentPos = "
                        + "parentScroll")
                    && movedSrc.Contains(
                        "if (PageMovedSincePress())")
                    && movedSrc.Contains(
                        "&& !PageMovedSincePress())");
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderPageMovedOk="
                    + sliderPageMovedOk);
                // v0.6.154: pipe knock/flow dead
                // chain stays gone (point list
                // was never filled); the live
                // door pools beside it stay.
                var bfPipe = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                pipeDeadOk =
                    gtR.GetField("pipeKnockPts",
                        bfPipe) == null
                    && gtR.GetField("pipeKnockSrc",
                        bfPipe) == null
                    && gtR.GetField("pipeFlowSrc",
                        bfPipe) == null
                    && gtR.GetField("nextPipeKnockAt",
                        bfPipe) == null
                    && gtR.GetField("pipeFlowDist",
                        bfPipe) == null
                    && gtR.GetField("doorPool",
                        bfPipe) != null
                    && gtR.GetField("doorAirPool",
                        bfPipe) != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "pipeDeadOk=" + pipeDeadOk);
                // v0.6.155: live loops are not
                // Play()ed at build (the silent
                // gates own start/stop, and they
                // only run after bootDone); the
                // gate functions stay, and in the
                // menu the music bed is playing
                // while creak/breath/heart rest.
                string bootSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                var bfBoot = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                AudioSource BootSrc(string n)
                {
                    var f = gtR.GetField(n, bfBoot);
                    return gameR != null && f != null
                        ? f.GetValue(gameR)
                            as AudioSource : null;
                }
                var musicB = BootSrc("musicSrc");
                var fHold = gtR.GetField(
                    "bootMusicPaused", bfBoot);
                bool introHold = gameR != null
                    && fHold != null
                    && (bool)fHold.GetValue(gameR);
                var creakB = BootSrc("doorCreakSrc");
                var breathB = BootSrc("breathSrc");
                var heartB = BootSrc("heartSrc");
                bootLoopOk =
                    !bootSrc.Contains(
                        "if (musicSrc.clip != null)"
                        + " musicSrc.Play();")
                    && !bootSrc.Contains(
                        "doorCreakSrc.Play()")
                    && !bootSrc.Contains(
                        "breathSrc.Play()")
                    && !bootSrc.Contains(
                        "heartSrc.Play()")
                    && bootSrc.Contains(
                        "GateMusicLoop(musicTarget)")
                    && bootSrc.Contains(
                        "GateSilentLoop(doorCreakSrc")
                    && musicB != null
                    && (musicB.isPlaying || introHold)
                    && creakB != null
                    && !creakB.isPlaying
                    && breathB != null
                    && !breathB.isPlaying
                    && heartB != null
                    && !heartB.isPlaying;
                Debug.Log("[ElandrulaSmoke] "
                    + "bootLoopOk=" + bootLoopOk);
                // v0.6.158: menu taps are dead
                // during the PLAY fade-out and
                // the back-to-menu fade-in (see
                // MenuTapAllowed); decision
                // table plus all four menu
                // callbacks guarded in source.
                var mTap = gtR.GetMethod(
                    "MenuTapAllowed",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool MT(bool a, bool b) =>
                    mTap != null
                    && (bool)mTap.Invoke(null,
                        new object[] { a, b });
                int tapGuards = bootSrc.Split(
                    new[] { "startingGame," },
                    System.StringSplitOptions
                        .None).Length - 1;
                menuTapOk = mTap != null
                    && MT(false, false)
                    && !MT(true, false)
                    && !MT(false, true)
                    && !MT(true, true)
                    && tapGuards >= 4;
                Debug.Log("[ElandrulaSmoke] "
                    + "menuTapOk=" + menuTapOk);
                // v0.6.159: pause-page controls
                // are dead while the page leaves
                // (back-to-menu fade), alive in
                // normal pause/settings use (see
                // PauseControlAllowed); verdict
                // table plus all three callbacks
                // guarded in source.
                var mLeave = gtR.GetMethod(
                    "PauseControlAllowed",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool PL(bool a) =>
                    mLeave != null
                    && (bool)mLeave.Invoke(null,
                        new object[] { a });
                int leaveGuards = bootSrc.Split(
                    new[] { "PauseControlAllowed(" },
                    System.StringSplitOptions
                        .None).Length - 1;
                pauseLeaveOk = mLeave != null
                    && PL(false) && !PL(true)
                    && leaveGuards >= 4;
                Debug.Log("[ElandrulaSmoke] "
                    + "pauseLeaveOk="
                    + pauseLeaveOk);
                // v0.6.161: HUD flashlight /
                // interact are dead under the
                // PLAY fade-in sheet, alive in
                // normal play (see
                // HudControlAllowed); verdict
                // table plus both callbacks
                // guarded in source.
                // v0.6.171: the gear joins them
                // (TogglePause is the fourth
                // HudControlAllowed site: the
                // pause page it opened sat
                // under the black sheet).
                var mHud = gtR.GetMethod(
                    "HudControlAllowed",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool HC(bool a) =>
                    mHud != null
                    && (bool)mHud.Invoke(null,
                        new object[] { a });
                int hudGuards = bootSrc.Split(
                    new[] { "HudControlAllowed(" },
                    System.StringSplitOptions
                        .None).Length - 1;
                hudFadeOk = mHud != null
                    && HC(false) && !HC(true)
                    && hudGuards >= 4;
                Debug.Log("[ElandrulaSmoke] "
                    + "hudFadeOk=" + hudFadeOk);
                // v0.6.162: a held button covered
                // by an overlay (pause panel over
                // the gear, SETTINGS over Quit)
                // or scrolled out from under the
                // finger must not fire on lift
                // (see OwnerExitSuppressesClick);
                // verdict table plus the
                // OnPointerExit guard in source.
                var mCover = gtR.GetMethod(
                    "OwnerExitSuppressesClick",
                    rbfS2);
                bool CE(int owner, int id) =>
                    mCover != null
                    && (bool)mCover.Invoke(null,
                        new object[] { owner, id });
                coverClickOk = mCover != null
                    && CE(0, 0) && CE(1, 1)
                    && CE(-1, -1)
                    && !CE(int.MinValue, 0)
                    && !CE(0, 1) && !CE(1, 0)
                    && bootSrc.Contains(
                        "OwnerExitSuppressesClick(");
                Debug.Log("[ElandrulaSmoke] "
                    + "coverClickOk="
                    + coverClickOk);
                // v0.6.163: FPS window only
                // while Playing (HUD live);
                // menu/intro/end publish
                // nothing into the hidden HUD,
                // and PointerOwnerGoneNow
                // routes through the asserted
                // PointerOwnerGone verdict
                // (no dead duplicate table).
                var mFps = gtR.GetMethod(
                    "FpsWindowLive", rbfS2);
                bool FW(bool a) =>
                    mFps != null
                    && (bool)mFps.Invoke(null,
                        new object[] { a });
                fpsWindowOk = mFps != null
                    && FW(true) && !FW(false)
                    && bootSrc.Contains(
                        "FpsWindowLive(")
                    && bootSrc.Contains(
                        "return PointerOwnerGone(")
                    && bootSrc.Contains(
                        "heldFingerBuf");
                Debug.Log("[ElandrulaSmoke] "
                    + "fpsWindowOk="
                    + fpsWindowOk);
                // v0.6.165: scream rotation
                // index must stay static so
                // the Restart scene reload
                // keeps the rotation (never
                // repeats back to back) like
                // the menu route
                var fSeg = gtR.GetField(
                    "screamSegIdx", rbfR);
                screamSegOk = fSeg != null
                    && fSeg.IsStatic
                    && fSeg.GetValue(null) is int;
                Debug.Log("[ElandrulaSmoke] "
                    + "screamSegOk="
                    + screamSegOk);
                // v0.6.166: footstep anti-repeat
                // index must stay static so the
                // Restart scene reload keeps
                // the no-repeat guard like the
                // menu route
                var fStep = gtR.GetField(
                    "lastStep", rbfR);
                stepAntiRepeatOk = fStep != null
                    && fStep.IsStatic
                    && fStep.GetValue(null) is int;
                Debug.Log("[ElandrulaSmoke] "
                    + "stepAntiRepeatOk="
                    + stepAntiRepeatOk);
                // v0.6.167: the music bed must
                // stay continuous across the
                // Restart scene reload like the
                // menu route: capture field
                // static, resume position wraps
                // by the elapsed cover time, no
                // capture / bad clip = no seek
                var fMus = gtR.GetField(
                    "musicResumeSamples", rbfR);
                var mMus = gtR.GetMethod(
                    "MusicResumeSamples", rbfR);
                int MR(int c, float e, int f,
                        int t) =>
                    mMus != null ? (int)mMus.Invoke(
                        null, new object[]
                        { c, e, f, t }) : -99;
                musicResumeOk = fMus != null
                    && fMus.IsStatic
                    && MR(100, 0f, 44100, 1000)
                        == 100
                    && MR(900, 0.5f, 882, 1000)
                        == 341
                    && MR(-1, 1f, 44100, 1000)
                        == -1
                    && MR(100, 1f, 0, 1000) == -1
                    && MR(100, -5f, 44100, 1000)
                        == 100
                    && bootSrc.Contains(
                        "musicResumeSamples =")
                    && bootSrc.Contains(
                        "musicSrc.timeSamples = seek");
                Debug.Log("[ElandrulaSmoke] "
                    + "musicResumeOk="
                    + musicResumeOk);
                // v0.6.168: slider tap/drag map
                // must follow the real handle-
                // centre travel (inset 24, see
                // SliderValueFromLocalX): a tap
                // on the handle centre keeps the
                // value at every quarter, both
                // page widths; past the ends
                // clamps; damaged width/pos
                // returns -1 (value kept)
                var mMap = gtR.GetMethod(
                    "SliderValueFromLocalX", rbfR);
                float SM2(float x, float w) =>
                    mMap != null ? (float)mMap.Invoke(
                        null, new object[]
                        { x, -w / 2f, w }) : -99f;
                bool Centre(float v, float w) =>
                    System.Math.Abs(SM2(
                        -w / 2f + 24f
                        + v * (w - 48f), w) - v)
                        < 0.0001f;
                sliderMapOk = mMap != null
                    && Centre(0f, 760f)
                    && Centre(0.25f, 760f)
                    && Centre(0.5f, 760f)
                    && Centre(0.75f, 760f)
                    && Centre(1f, 760f)
                    && Centre(0.25f, 980f)
                    && Centre(0.75f, 980f)
                    && SM2(-760f, 760f) == 0f
                    && SM2(760f, 760f) == 1f
                    && SM2(0f, 48f) == -1f
                    && SM2(float.NaN, 760f) == -1f
                    && bootSrc.Contains(
                        "SliderValueFromLocalX(");
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderMapOk="
                    + sliderMapOk);
                // v0.6.169: the slider stale-
                // owner Update must override
                // Slider.Update, not hide it
                // (CS0114), and run the base
                // delayed-visuals flush
                var sfsT = gtR.Assembly.GetType(
                    "Elandrula.ScrollFriendlySlider");
                var mUpd = sfsT != null
                    ? sfsT.GetMethod("Update",
                        System.Reflection.BindingFlags
                            .NonPublic
                        | System.Reflection.BindingFlags
                            .Instance
                        | System.Reflection.BindingFlags
                            .DeclaredOnly)
                    : null;
                sliderUpdateOk = mUpd != null
                    && mUpd.GetBaseDefinition()
                        != mUpd
                    && bootSrc.Contains(
                        "protected override void Update()")
                    && bootSrc.Contains(
                        "base.Update();");
                Debug.Log("[ElandrulaSmoke] "
                    + "sliderUpdateOk="
                    + sliderUpdateOk);
                // v0.6.172: the spawn sweep
                // tables must stay static
                // readonly (no per-spawn array
                // allocation on the encounter
                // frame), values/order pinned
                var fOffs = gtR.GetField(
                    "SpawnSweepOffs", rbfR);
                var fDists = gtR.GetField(
                    "SpawnSweepDists", rbfR);
                var offsV = fOffs != null
                    ? fOffs.GetValue(null)
                        as float[] : null;
                var distsV = fDists != null
                    ? fDists.GetValue(null)
                        as float[] : null;
                spawnSweepOk = fOffs != null
                    && fOffs.IsStatic
                    && fOffs.IsInitOnly
                    && fDists != null
                    && fDists.IsStatic
                    && fDists.IsInitOnly
                    && offsV != null
                    && offsV.Length == 15
                    && offsV[0] == 180f
                    && offsV[9] == 65f
                    && offsV[14] == -75f
                    && distsV != null
                    && distsV.Length == 4
                    && distsV[0] == 1.6f
                    && distsV[3] == 2.4f
                    && bootSrc.Contains(
                        "SpawnSweepOffs")
                    && !bootSrc.Contains(
                        "float[] offs");
                Debug.Log("[ElandrulaSmoke] "
                    + "spawnSweepOk="
                    + spawnSweepOk);
                // v0.6.160: the four Raw tables
                // only feed the scaled copies at
                // static init and IntroBoxes is
                // read once building the intro;
                // all five must be released, the
                // scaled tables intact (6 presets,
                // 14 books / 4 keys each, 29
                // doors, rooms non-empty).
                System.Array SA(string n) =>
                    gtR.GetField(n, rbfR)
                        ?.GetValue(null)
                        as System.Array;
                var roomsS = SA("Rooms");
                var doorsS = SA("MapDoors");
                var bookS = SA("BookPresets");
                var keyS = SA("KeyPresets");
                rawTableDeadOk =
                    SA("RoomsRaw") == null
                    && SA("MapDoorsRaw") == null
                    && SA("BookPresetsRaw") == null
                    && SA("KeyPresetsRaw") == null
                    && (!menuUp
                        || SA("IntroBoxes") == null)
                    && roomsS != null
                    && roomsS.Length > 56
                    && doorsS != null
                    && doorsS.Length == 29
                    && bookS != null
                    && bookS.Length == 6
                    && (bookS.GetValue(0)
                        as System.Array)?.Length
                        == 14
                    && keyS != null
                    && keyS.Length == 6
                    && (keyS.GetValue(0)
                        as System.Array)?.Length
                        == 4;
                Debug.Log("[ElandrulaSmoke] "
                    + "rawTableDeadOk="
                    + rawTableDeadOk);
                // v0.6.148: prop templates are
                // destroyed after their clones
                // land. Group invariant, checked
                // at a frame boundary: if any
                // clone of a group exists, no
                // template root of that group
                // may still exist (placement and
                // destroy are one synchronous
                // block per group). Groups whose
                // async load has not landed yet
                // pass without a verdict; the
                // log line shows what landed.
                var tmplNames = new[]
                {
                    "FlashlightTemplate",
                    "BookEyeTemplate",
                    "BookCrossTemplate",
                    "KeyOctTemplate",
                    "KeyTreTemplate",
                    "HookTemplate",
                    "ExitFrameTemplate",
                    "ExitLeafLTemplate",
                    "ExitLeafRTemplate",
                };
                var tmplGroup = new[]
                    { 0, 1, 1, 1, 1, 2, 3, 3, 3 };
                var tmplAlive = new bool[4];
                var cloneAlive = new bool[4];
                foreach (var goT in Object
                    .FindObjectsByType<GameObject>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                {
                    for (int i = 0;
                        i < tmplNames.Length; i++)
                    {
                        if (goT.name == tmplNames[i])
                            tmplAlive[tmplGroup[i]]
                                = true;
                        else if (goT.name
                            == tmplNames[i]
                                + "(Clone)")
                            cloneAlive[tmplGroup[i]]
                                = true;
                    }
                }
                templateOk = true;
                for (int g = 0; g < 4; g++)
                    if (cloneAlive[g]
                        && tmplAlive[g])
                        templateOk = false;
                Debug.Log("[ElandrulaSmoke] "
                    + "templateOk=" + templateOk
                    + " clones="
                    + (cloneAlive[0] ? "F" : "-")
                    + (cloneAlive[1] ? "B" : "-")
                    + (cloneAlive[2] ? "H" : "-")
                    + (cloneAlive[3] ? "E" : "-")
                    + " templates="
                    + (tmplAlive[0] ? "F" : "-")
                    + (tmplAlive[1] ? "B" : "-")
                    + (tmplAlive[2] ? "H" : "-")
                    + (tmplAlive[3] ? "E" : "-"));
                // v0.6.157: geometry fallbacks
                // are destroyed once their model
                // clone lands (invariant: a root
                // whose Model holder has a clone
                // child must have no Fallback;
                // roots whose async load has not
                // landed keep theirs), and the
                // atmo build lists are released
                // after the cull freeze.
                {
                    var bfFb = System.Reflection
                        .BindingFlags.NonPublic
                        | System.Reflection
                            .BindingFlags.Instance;
                    System.Collections.IList
                        GetList(string n)
                    {
                        var f = gtR.GetField(n, bfFb);
                        return gameR != null
                            && f != null
                            ? f.GetValue(gameR)
                                as System.Collections
                                    .IList
                            : null;
                    }
                    bool RootOk(Transform root)
                    {
                        if (root == null) return false;
                        var model = root.Find("Model");
                        bool landed = model != null
                            && model.childCount > 0;
                        return !landed
                            || root.Find("Fallback")
                                == null;
                    }
                    fallbackDeadOk = gameR != null;
                    foreach (var n in new[]
                        { "books", "keys" })
                    {
                        var list = GetList(n);
                        if (list == null
                            || list.Count == 0)
                            fallbackDeadOk = false;
                        else
                            foreach (var item in list)
                            {
                                var go = item
                                    as GameObject;
                                if (go == null
                                    || !RootOk(
                                        go.transform))
                                    fallbackDeadOk
                                        = false;
                            }
                    }
                    var fHeld = gtR.GetField(
                        "heldFlashT", bfFb);
                    var heldT = gameR != null
                        && fHeld != null
                        ? fHeld.GetValue(gameR)
                            as Transform
                        : null;
                    if (!RootOk(heldT))
                        fallbackDeadOk = false;
                    var posList = GetList(
                        "atmoPosList");
                    var radList = GetList("atmoRad");
                    if (posList == null
                        || posList.Count != 0
                        || radList == null
                        || radList.Count != 0)
                        fallbackDeadOk = false;
                    Debug.Log("[ElandrulaSmoke] "
                        + "fallbackDeadOk="
                        + fallbackDeadOk);
                }
                // v0.6.148: Door.tier dead field
                // stays gone; the live Door
                // fields beside it stay.
                var doorT = gtR.GetNestedType(
                    "Door",
                    System.Reflection.BindingFlags
                        .NonPublic);
                var bfD = System.Reflection
                    .BindingFlags.Public
                    | System.Reflection.BindingFlags
                        .Instance;
                doorTierDeadOk = doorT != null
                    && doorT.GetField("tier", bfD)
                        == null
                    && doorT.GetField("horiz", bfD)
                        != null
                    && doorT.GetField("pivot", bfD)
                        != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "doorTierDeadOk="
                    + doorTierDeadOk);
                // v0.6.151: retired atmosphere
                // counters stay gone (locals,
                // so read the production
                // source in the editor); live
                // counters beside them stay.
                string gameSrc = System.IO.File
                    .ReadAllText(
                        Application.dataPath
                        + "/Scripts/"
                        + "ElandrulaGame.cs");
                counterDeadOk = true;
                foreach (string deadName in
                    new[]
                    {
                        "pipeCount", "valveCount",
                        "flangeCount", "clampCount",
                        "drainCount", "hookCount",
                        "rubbleCount", "skirtCount",
                        "ceilTrimCount",
                        "cornerGuardCount",
                        "beadCount", "archCount",
                        "pilasterCount",
                        "grilleCount", "nicheCount",
                        "ventCount", "cofferCount",
                        "ceilSlotCount",
                        "chainCount", "slabLipCount",
                        "courseCount", "patchCount",
                        "quoinCount",
                    })
                    if (gameSrc.Contains(deadName))
                        counterDeadOk = false;
                counterDeadOk = counterDeadOk
                    && gameSrc.Contains(
                        "stainCount")
                    && gameSrc.Contains(
                        "hardwareCount")
                    && gameSrc.Contains(
                        "exitMarkCount");
                Debug.Log("[ElandrulaSmoke] "
                    + "counterDeadOk="
                    + counterDeadOk);
            }
            catch
            {
                occlusionReuseOk = false;
                reverbResetOk = false;
                doorDecayOk = false;
                introWriteOk = false;
                spaceCacheOk = false;
                veinWriteOk = false;
                titleDeadOk = false;
                encounterWriteOk = false;
                hideClickOk = false;
                staleClickOk = false;
                sliderScrollOk = false;
                templateOk = false;
                doorTierDeadOk = false;
                counterDeadOk = false;
                wordStaleOk = false;
                sliderGlideOk = false;
                pipeDeadOk = false;
                sliderPageMovedOk = false;
                fallbackDeadOk = false;
                menuTapOk = false;
                pauseLeaveOk = false;
                hudFadeOk = false;
                coverClickOk = false;
                fpsWindowOk = false;
                screamSegOk = false;
                stepAntiRepeatOk = false;
                musicResumeOk = false;
                sliderMapOk = false;
                sliderUpdateOk = false;
                spawnSweepOk = false;
                wordOwnerOk = false;
                volSteadyOk = false;
                occCacheOk = false;
                quitGuardOk = false;
                postDeadOk = false;
            }
            // v0.6.106: slow sines ride one
            // wrapped phase (period 200pi; every
            // frequency is a multiple of 0.01, so
            // each sine is continuous across the
            // wrap), and steady transforms are
            // written on change only
            bool slowPhaseOk = false;
            bool steadyTransformOk = false;
            try
            {
                var gtS = typeof(Elandrula.ElandrulaGame);
                var rbfS = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mSlow = gtS.GetMethod(
                    "SlowPhaseNext", rbfS);
                float SP(float cur, float dt) =>
                    mSlow != null ? (float)mSlow.Invoke(
                        null, new object[]
                            { cur, dt }) : -9f;
                float period = Mathf.PI * 200f;
                slowPhaseOk = mSlow != null
                    && SP(1f, 0.5f) == 1.5f
                    && SP(1f, 0f) == 1f
                    && SP(1f, -1f) == 1f
                    && Mathf.Abs(SP(period - 0.01f,
                        0.02f) - 0.01f) < 0.001f;
                // wrap continuity for every
                // frequency the game feeds it
                foreach (float k in new float[]
                    { 0.07f, 0.11f, 0.19f, 0.21f,
                      0.22f, 0.23f, 0.31f, 0.35f,
                      0.5f, 1.05f, 2.2f, 4.3f,
                      4.5f })
                    slowPhaseOk &= Mathf.Abs(
                        Mathf.Sin(k * (period
                            - 0.01f))
                        - Mathf.Sin(k * SP(
                            period - 0.01f, 0.02f)
                            - k * 0.02f)) < 0.001f;
                var mVec = gtS.GetMethod(
                    "VecNeedsWrite", rbfS);
                var mQuat = gtS.GetMethod(
                    "QuatNeedsWrite", rbfS);
                bool VW(Vector3 a, Vector3 b) =>
                    mVec != null && (bool)mVec.Invoke(
                        null, new object[] { a, b });
                bool QW(Quaternion a, Quaternion b) =>
                    mQuat != null && (bool)mQuat
                        .Invoke(null,
                            new object[] { a, b });
                steadyTransformOk = mVec != null
                    && mQuat != null
                    && !VW(new Vector3(0f, 1.62f, 0f),
                        new Vector3(0f, 1.62f, 0f))
                    && VW(new Vector3(0f, 1.62f, 0f),
                        new Vector3(0f, 1.63f, 0f))
                    && !QW(Quaternion.Euler(0f, 30f, 0f),
                        Quaternion.Euler(0f, 30f, 0f))
                    && QW(Quaternion.Euler(0f, 30f, 0f),
                        Quaternion.Euler(0f, 31f, 0f));
                Debug.Log("[ElandrulaSmoke] "
                    + "slowPhaseOk=" + slowPhaseOk
                    + " steadyTransformOk="
                    + steadyTransformOk);
            }
            catch
            {
                slowPhaseOk = false;
                steadyTransformOk = false;
            }
            // v0.6.107: range escape (11m) and
            // proximity death (0.85m + los) wait
            // for the forced lock-on like every
            // other escape/death check; values
            // and the unseen paths unchanged
            bool lockGuardOk = false;
            try
            {
                var gtL = typeof(Elandrula.ElandrulaGame);
                var rbfL = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mRange = gtL.GetMethod(
                    "RangeEscapeEnds", rbfL);
                var mProx = gtL.GetMethod(
                    "ProximityDeathEnds", rbfL);
                bool RE(float d, bool lk) =>
                    mRange != null && (bool)mRange
                        .Invoke(null, new object[]
                            { d, lk });
                bool PD(float d, bool los, bool lk) =>
                    mProx != null && (bool)mProx
                        .Invoke(null, new object[]
                            { d, los, lk });
                lockGuardOk = mRange != null
                    && mProx != null
                    // range: past 11m ends it,
                    // unless the lock is running
                    && RE(11.01f, false)
                    && !RE(11.01f, true)
                    && !RE(11f, false)
                    && !RE(5f, false)
                    // proximity: close + los dies,
                    // unless the lock is running;
                    // no los never dies
                    && PD(0.84f, true, false)
                    && !PD(0.84f, true, true)
                    && !PD(0.84f, false, false)
                    && !PD(0.85f, true, false)
                    && !PD(2f, true, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "lockGuardOk=" + lockGuardOk);
            }
            catch { lockGuardOk = false; }
            // v0.6.108: the door prompt excludes
            // the candidate door itself (its own
            // swung leaf hid the close prompt;
            // geometry: horiz door fully open,
            // player at (-1,-1) rel. centre, the
            // line to centre crosses the leaf),
            // and TouchOverButton reuses one
            // PointerEventData (held third
            // finger re-ran it every frame)
            bool promptSelfOk = false;
            bool touchPedOk = false;
            try
            {
                var gtP = typeof(Elandrula.ElandrulaGame);
                var rbfP = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mOcc = gtP.GetMethod(
                    "DoorPromptOccluded", rbfP);
                var mBlk = gtP.GetMethod(
                    "DoorLineBlocked", rbfP);
                bool PO(int occ) =>
                    mOcc != null && (bool)mOcc.Invoke(
                        null, new object[] { occ });
                bool BL(Vector2 a, Vector2 b,
                        float ang) =>
                    mBlk != null && (bool)mBlk.Invoke(
                        null, new object[]
                        { a, b, Vector2.zero, true,
                          ang, false });
                promptSelfOk = mOcc != null
                    && mBlk != null
                    && !PO(0) && PO(1) && PO(2)
                    // own leaf really does cross
                    // the centre line from the
                    // leaf side, fully open and
                    // half open; from the other
                    // side it does not
                    && BL(Vector2.zero,
                        new Vector2(-1f, -1f), 1.75f)
                    && BL(Vector2.zero,
                        new Vector2(-1f, -1f), 1.0f)
                    && !BL(Vector2.zero,
                        new Vector2(0.5f, -1.5f),
                        1.75f)
                    && !BL(Vector2.zero,
                        new Vector2(0f, -1.5f), 0f);
                var fPed = gtP.GetField("uiPed",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Instance);
                touchPedOk = fPed != null
                    && fPed.FieldType == typeof(
                        UnityEngine.EventSystems
                            .PointerEventData);
                Debug.Log("[ElandrulaSmoke] "
                    + "promptSelfOk=" + promptSelfOk
                    + " touchPedOk=" + touchPedOk);
            }
            catch
            {
                promptSelfOk = false;
                touchPedOk = false;
            }
            // v0.6.109: sway spring tail snaps
            // to zero (was asymptotic, beam
            // transform rewritten every frame
            // standing still), and the render
            // pipeline asset is fetched only
            // when a scale step is due
            bool swaySettleOk = false;
            bool renderStepOk = false;
            try
            {
                var gtW = typeof(Elandrula.ElandrulaGame);
                var rbfW = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mSettle = gtW.GetMethod(
                    "SwaySettled", rbfW);
                var mStep = gtW.GetMethod(
                    "RenderScaleStep", rbfW);
                bool SS(Vector2 s, Vector2 v) =>
                    mSettle != null && (bool)mSettle
                        .Invoke(null,
                            new object[] { s, v });
                int RS(float lo, float hi,
                        float sc) =>
                    mStep != null ? (int)mStep.Invoke(
                        null, new object[]
                            { lo, hi, sc }) : 99;
                swaySettleOk = mSettle != null
                    && SS(Vector2.zero, Vector2.zero)
                    && SS(new Vector2(0.0005f, 0f),
                        new Vector2(0f, 0.005f))
                    // crossing zero fast / held at
                    // a turning point never snaps
                    && !SS(Vector2.zero,
                        new Vector2(1f, 0f))
                    && !SS(new Vector2(0.5f, 0f),
                        Vector2.zero)
                    && !SS(new Vector2(0.002f, 0f),
                        Vector2.zero);
                renderStepOk = mStep != null
                    && RS(1.21f, 0f, 1f) == -1
                    && RS(1.2f, 0f, 1f) == 0
                    && RS(9f, 0f, 0.70f) == 0
                    && RS(0f, 4.01f, 0.85f) == 1
                    && RS(0f, 4f, 0.85f) == 0
                    && RS(0f, 9f, 1f) == 0
                    && RS(0f, 0f, 0.85f) == 0;
                Debug.Log("[ElandrulaSmoke] "
                    + "swaySettleOk=" + swaySettleOk
                    + " renderStepOk="
                    + renderStepOk);
            }
            catch
            {
                swaySettleOk = false;
                renderStepOk = false;
            }
            // v0.6.111: a button/slider owner
            // lifted while backgrounded (missed
            // PointerUp) is dropped on focus
            // regain; a still-held owner, no
            // owner and a held mouse all keep
            // ownership. All three components
            // carry the focus callback.
            bool pointerOwnerOk = false;
            try
            {
                var gtP = typeof(Elandrula.ElandrulaGame);
                var mGone = gtP.GetMethod(
                    "PointerOwnerGone",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool G(int owner, int[] held,
                        bool mouse) =>
                    mGone != null && (bool)mGone.Invoke(
                        null, new object[]
                            { owner, held,
                              held.Length, mouse });
                // v0.6.163: stale ids past
                // heldCount never match
                bool Gc(int owner, int[] held,
                        int count) =>
                    mGone != null && (bool)mGone.Invoke(
                        null, new object[]
                            { owner, held, count,
                              false });
                var asm = gtP.Assembly;
                bool HasFocusCb(string typeName)
                {
                    var t = asm.GetType(
                        "Elandrula." + typeName);
                    if (t == null) return false;
                    var m = t.GetMethod(
                        "OnApplicationFocus",
                        System.Reflection.BindingFlags
                            .NonPublic
                        | System.Reflection.BindingFlags
                            .Instance
                        | System.Reflection.BindingFlags
                            .DeclaredOnly);
                    return m != null;
                }
                pointerOwnerOk = mGone != null
                    // second finger lifted in the
                    // background: owner 1, nobody held
                    && G(1, new int[0], false)
                    // owner still held (screenshot)
                    && !G(1, new[] { 0, 1 }, false)
                    && !G(0, new[] { 0 }, false)
                    // other finger held, owner gone
                    && G(1, new[] { 0 }, false)
                    // no owner is never gone
                    && !G(int.MinValue,
                        new int[0], false)
                    // mouse owner lives while held
                    && !G(-1, new int[0], true)
                    && G(-1, new int[0], false)
                    && Gc(1, new[] { 0, 1 }, 1)
                    && !Gc(1, new[] { 0, 1 }, 2)
                    && Gc(1, new[] { 0, 1 }, 0)
                    && HasFocusCb("GuardedButton")
                    && HasFocusCb(
                        "ScrollFriendlySlider")
                    && HasFocusCb("WordPressVisual");
                Debug.Log("[ElandrulaSmoke] "
                    + "pointerOwnerOk="
                    + pointerOwnerOk);
            }
            catch
            {
                pointerOwnerOk = false;
            }
            // v0.6.112: only a door whose pick
            // score can still win earns the full
            // occlusion scan; ties and losers are
            // skipped, the first admitted door
            // (against MaxValue) always scans.
            bool promptScanOk = false;
            try
            {
                var gtS = typeof(Elandrula.ElandrulaGame);
                var mWin = gtS.GetMethod(
                    "ScoreCanWin",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool W(float sc, float best) =>
                    mWin != null && (bool)mWin.Invoke(
                        null, new object[]
                            { sc, best });
                promptScanOk = mWin != null
                    && W(1.5f, float.MaxValue)
                    && W(1.5f, 2.0f)
                    && !W(2.0f, 2.0f)
                    && !W(2.5f, 2.0f)
                    && W(0f, 0.15f);
                Debug.Log("[ElandrulaSmoke] "
                    + "promptScanOk="
                    + promptScanOk);
            }
            catch
            {
                promptScanOk = false;
            }
            // v0.6.113: the decaying away-speed
            // peak survives a stopped swipe but
            // not a reversal toward her; current
            // away rate passes through, and a net
            // turn toward her reads only the
            // current away component.
            bool awaySpeedOk = false;
            try
            {
                var gtA = typeof(Elandrula.ElandrulaGame);
                var mNext = gtA.GetMethod(
                    "AwaySpeedNext",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                float N(float prev, float away,
                    float toward, float dt) =>
                    mNext == null ? -1f
                    : (float)mNext.Invoke(null,
                        new object[]
                            { prev, away, toward, dt });
                awaySpeedOk = mNext != null
                    // stopped swipe: tail kept
                    && N(300f, 0f, 0f, 0.016f) > 170f
                    && N(300f, 0f, 0f, 0.016f) < 300f
                    // reversal: peak dropped
                    && N(300f, -200f, 200f, 0.016f)
                        == 0f
                    // current swipe passes through
                    && N(100f, 250f, 0f, 0.016f)
                        == 250f
                    // net toward: current only
                    && N(300f, 50f, 80f, 0.016f)
                        == 50f
                    // long tail decays under line
                    && N(300f, 0f, 0f, 0.1f) < 170f;
                Debug.Log("[ElandrulaSmoke] "
                    + "awaySpeedOk="
                    + awaySpeedOk);
            }
            catch
            {
                awaySpeedOk = false;
            }
            // v0.6.114: intro music resume
            // verdict -- boot-paused or
            // was-playing resumes, neither does
            // not (the no-layers fallback path
            // used to skip the resume entirely)
            bool introMusicOk = false;
            try
            {
                var gtM = typeof(Elandrula.ElandrulaGame);
                var mRes = gtM.GetMethod(
                    "IntroMusicShouldResume",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool R(bool boot, bool was) =>
                    mRes != null && (bool)mRes.Invoke(
                        null, new object[] { boot, was });
                introMusicOk = mRes != null
                    && R(true, false)
                    && R(false, true)
                    && R(true, true)
                    && !R(false, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "introMusicOk=" + introMusicOk);
            }
            catch
            {
                introMusicOk = false;
            }
            // v0.6.115: settled-door verdict --
            // snapped on target with no
            // velocity and no knob turn skips
            // integration; off-target, moving
            // or knob-turning doors still run
            bool doorSettledOk = false;
            try
            {
                var gtD = typeof(Elandrula.ElandrulaGame);
                var mSet = gtD.GetMethod(
                    "DoorIntegrationSettled",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool S(float a, float t, float v,
                    float k) =>
                    mSet != null && (bool)mSet.Invoke(
                        null, new object[]
                            { a, t, v, k });
                doorSettledOk = mSet != null
                    && S(0f, 0f, 0f, 0f)
                    && S(1.78f, 1.78f, 0f, -0.1f)
                    && !S(0f, 1.78f, 0f, 0f)
                    && !S(1.78f, 1.78f, 0.2f, 0f)
                    && !S(0f, 0f, 0f, 0.2f);
                Debug.Log("[ElandrulaSmoke] "
                    + "doorSettledOk=" + doorSettledOk);
            }
            catch
            {
                doorSettledOk = false;
            }
            // v0.6.116: footstep verdict --
            // clips and source both required;
            // a failed BuildAudio stage must
            // not throw in MovePlayer
            bool stepAudioOk = false;
            try
            {
                var gtS = typeof(Elandrula.ElandrulaGame);
                var mStep = gtS.GetMethod(
                    "StepAudioReady",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool SA(int n, bool src) =>
                    mStep != null && (bool)mStep.Invoke(
                        null, new object[] { n, src });
                stepAudioOk = mStep != null
                    && SA(3, true)
                    && !SA(0, true)
                    && !SA(3, false)
                    && !SA(0, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "stepAudioOk=" + stepAudioOk);
            }
            catch
            {
                stepAudioOk = false;
            }
            // v0.6.117: scroll ownership
            // verdict -- begin accepts with no
            // owner or the owner itself, drag/
            // end accept only the owner, so a
            // second finger cannot jump or end
            // the first finger's scroll drag
            bool scrollGuardOk = false;
            try
            {
                var gtG = typeof(Elandrula.ElandrulaGame);
                var mBegin = gtG.GetMethod(
                    "ScrollBeginAccepted",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                var mDrag = gtG.GetMethod(
                    "ScrollDragAccepted",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool B(int a, int id) =>
                    mBegin != null && (bool)mBegin.Invoke(
                        null, new object[] { a, id });
                bool D(int a, int id) =>
                    mDrag != null && (bool)mDrag.Invoke(
                        null, new object[] { a, id });
                int none = int.MinValue;
                scrollGuardOk = mBegin != null
                    && mDrag != null
                    && B(none, 0) && B(0, 0)
                    && !B(0, 1) && !B(1, 0)
                    && D(0, 0) && D(1, 1)
                    && !D(0, 1) && !D(none, 0)
                    && !D(none, 1);
                Debug.Log("[ElandrulaSmoke] "
                    + "scrollGuardOk=" + scrollGuardOk);
            }
            catch
            {
                scrollGuardOk = false;
            }
            // v0.6.118: dormant-layer verdict --
            // musicDepth / stillK inputs are
            // only computed when the dormant
            // layers are live; depth/stillness
            // targets keep their exact values
            bool dormantOk = false;
            try
            {
                var gtN = typeof(Elandrula.ElandrulaGame);
                var bfN = System.Reflection.BindingFlags
                    .NonPublic
                    | System.Reflection.BindingFlags.Static;
                var mLive = gtN.GetMethod(
                    "DormantLayersLive", bfN);
                var mDepth = gtN.GetMethod(
                    "MusicDepthTarget", bfN);
                var mStill = gtN.GetMethod(
                    "StillnessTargetK", bfN);
                bool L(bool o) => mLive != null
                    && (bool)mLive.Invoke(null,
                        new object[] { o });
                float Dp(float d, bool n) =>
                    mDepth == null ? -1f
                    : (float)mDepth.Invoke(null,
                        new object[] { d, n });
                float St(float f) => mStill == null
                    ? -1f : (float)mStill.Invoke(
                        null, new object[] { f });
                dormantOk = mLive != null
                    && mDepth != null && mStill != null
                    && !L(true) && L(false)
                    && Dp(10f, false) == 0f
                    && Dp(65f, false) == 1f
                    && System.Math.Abs(
                        Dp(37.5f, false) - 0.5f) < 0.001f
                    && System.Math.Abs(
                        Dp(37.5f, true) - 0.75f) < 0.001f
                    && Dp(65f, true) == 1f
                    && St(4f) == 0f && St(4.1f) == 1f
                    && St(0f) == 0f;
                Debug.Log("[ElandrulaSmoke] "
                    + "dormantOk=" + dormantOk);
            }
            catch
            {
                dormantOk = false;
            }
            // v0.6.119: player-stage outputs are
            // checked before use; a run that
            // cannot start returns to the menu
            // instead of black-locking on PLAY
            bool stageGuardOk = false;
            try
            {
                var gtS = typeof(Elandrula.ElandrulaGame);
                var bfS = System.Reflection.BindingFlags
                    .NonPublic
                    | System.Reflection.BindingFlags.Static;
                var mReady = gtS.GetMethod(
                    "PlayerStageReady", bfS);
                var mRun = gtS.GetMethod(
                    "RunStartReady", bfS);
                bool R(bool a, bool b, bool c) =>
                    mReady != null
                    && (bool)mReady.Invoke(null,
                        new object[] { a, b, c });
                bool U(bool a, bool b, bool c,
                        bool d) =>
                    mRun != null
                    && (bool)mRun.Invoke(null,
                        new object[] { a, b, c, d });
                stageGuardOk = mReady != null
                    && mRun != null
                    && R(true, true, true)
                    && !R(false, true, true)
                    && !R(true, false, true)
                    && !R(true, true, false)
                    && U(true, true, true, true)
                    && !U(false, true, true, true)
                    && !U(true, false, true, true)
                    && !U(true, true, false, true)
                    && !U(true, true, true, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "stageGuardOk=" + stageGuardOk);
            }
            catch
            {
                stageGuardOk = false;
            }
            // v0.6.120: invisible-state dead
            // simulation gates (menu/intro and
            // pause door loop, camera-off cull
            // sweep, inactive menu scene sway)
            bool deadSimOk = false;
            try
            {
                var gtD = typeof(Elandrula.ElandrulaGame);
                var bfD = System.Reflection.BindingFlags
                    .NonPublic
                    | System.Reflection.BindingFlags.Static;
                var mDoor = gtD.GetMethod(
                    "DoorSimLive", bfD);
                var mCull = gtD.GetMethod(
                    "CullSweepLive", bfD);
                bool B(System.Reflection.MethodInfo m,
                        bool a, bool b) =>
                    m != null && (bool)m.Invoke(null,
                        new object[] { a, b });
                // v0.6.140: DoorSimLive takes the
                // end-covered flag too (death/win
                // fade runs, settlement sheet
                // stops the 29-door loop)
                bool D(bool a, bool b, bool c) =>
                    mDoor != null
                    && (bool)mDoor.Invoke(null,
                        new object[] { a, b, c });
                // v0.6.129: menu-scene gate gone
                // with the dead 3D menu scene
                // (menuDeadOk below)
                deadSimOk = mDoor != null
                    && mCull != null
                    && D(false, false, false)
                    && !D(true, false, false)
                    && !D(false, true, false)
                    && !D(true, true, false)
                    && !D(false, false, true)
                    && !D(true, true, true)
                    && B(mCull, true, true)
                    && !B(mCull, true, false)
                    && !B(mCull, false, true)
                    && !B(mCull, false, false);
                Debug.Log("[ElandrulaSmoke] "
                    + "deadSimOk=" + deadSimOk);
            }
            catch
            {
                deadSimOk = false;
            }
            // v0.6.121: flashlight dead chain
            // removed; live eff/intensity values
            // pinned (cooling tail, 75 tier,
            // encounter sputter dimming)
            bool flashDeadOk = false;
            try
            {
                var gtF = typeof(Elandrula.ElandrulaGame);
                var bfF = System.Reflection.BindingFlags
                    .NonPublic
                    | System.Reflection.BindingFlags.Static;
                var mEff = gtF.GetMethod("FlashEff", bfF);
                var mInt = gtF.GetMethod(
                    "FlashIntensity", bfF);
                float E(float a, bool b, bool c,
                        float d) =>
                    mEff == null ? -99f
                    : (float)mEff.Invoke(null,
                        new object[] { a, b, c, d });
                float I(float a, float b) =>
                    mInt == null ? -99f
                    : (float)mInt.Invoke(null,
                        new object[] { a, b });
                // v0.6.164: flashOn must stay static
                // so the Restart scene reload keeps
                // the lamp switch like the menu route
                var fFlashOn = gtF.GetField("flashOn",
                    bfF);
                flashDeadOk = mEff != null
                    && mInt != null
                    && fFlashOn != null
                    && fFlashOn.IsStatic
                    && fFlashOn.GetValue(null) is bool
                    && E(1f, true, true, 0f) == 1f
                    && E(0f, false, true, 1f) == 0.16f
                    && E(0f, false, true, 0.5f) == 0.04f
                    && E(0f, false, false, 1f) == 0f
                    && E(0.5f, false, true, 1f) == 0.5f
                    && I(1f, 1f) == 75f
                    && I(1f, 0.4f) == 30f
                    && I(0f, 1f) == 0f;
                Debug.Log("[ElandrulaSmoke] "
                    + "flashDeadOk=" + flashDeadOk);
            }
            catch
            {
                flashDeadOk = false;
            }
            // v0.6.122: menu word buttons
            // (PLAY/HELP/SETTINGS/Quit + two
            // Back) must carry the same
            // GuardedButton click rules as
            // every other button -- drag out
            // past 50px and back must not
            // fire (Quit quit the app), and a
            // second finger must not click
            // twice. All six, none plain.
            bool wordGuardOk = false;
            try
            {
                int wordTotal = 0, wordGuarded = 0;
                foreach (var go in Object
                    .FindObjectsByType<GameObject>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                {
                    if (go.name != "WordButton")
                        continue;
                    var btn = go.GetComponent<
                        UnityEngine.UI.Button>();
                    if (btn == null) continue;
                    wordTotal++;
                    if (btn.GetType().Name
                        == "GuardedButton")
                        wordGuarded++;
                }
                wordGuardOk = wordTotal >= 6
                    && wordGuarded == wordTotal;
                Debug.Log("[ElandrulaSmoke] "
                    + "wordGuardOk=" + wordGuardOk
                    + " guarded=" + wordGuarded
                    + "/" + wordTotal);
            }
            catch
            {
                wordGuardOk = false;
            }
            // v0.6.123: retired merged pieces
            // (renderer off, collider kept)
            // must not still point at their
            // Box UV clone -- hundreds of dead
            // TiledClone meshes stayed resident
            // next to the merged copy. Dead
            // boot loads / dead phase fields
            // (signatureClip, pickupClip,
            // keyAngle) must stay gone.
            bool retiredCloneOk = false;
            try
            {
                int retiredClones = 0;
                foreach (var rend in Object
                    .FindObjectsByType<MeshRenderer>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                {
                    if (rend.enabled) continue;
                    var mf2 = rend.GetComponent<
                        MeshFilter>();
                    if (mf2 != null
                        && mf2.sharedMesh != null
                        && mf2.sharedMesh.name
                            == "TiledClone")
                        retiredClones++;
                }
                var gtR = typeof(
                    Elandrula.ElandrulaGame);
                var bfR = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                retiredCloneOk = retiredClones == 0
                    && gtR.GetField("signatureClip",
                        bfR) == null
                    && gtR.GetField("pickupClip",
                        bfR) == null
                    && gtR.GetField("keyAngle",
                        bfR) == null;
                Debug.Log("[ElandrulaSmoke] "
                    + "retiredCloneOk="
                    + retiredCloneOk
                    + " retiredClones="
                    + retiredClones);
            }
            catch
            {
                retiredCloneOk = false;
            }
            // v0.6.124: retired dead code must
            // stay gone -- four zero-caller
            // methods (pipe piece builder,
            // flashlight cookie generator
            // since cookie=null in v0.6.5,
            // vignette sprite generator since
            // postFX, canvas coordinate
            // helper) and four dead fields
            // (write-only carry flag,
            // assign-only pause group, two
            // never-touched menu-head fields).
            bool deadCodeOk = false;
            try
            {
                var gtD = typeof(
                    Elandrula.ElandrulaGame);
                var bfD = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance
                    | System.Reflection.BindingFlags
                        .Static;
                deadCodeOk =
                    gtD.GetMethod("PipePiece",
                        bfD) == null
                    && gtD.GetMethod("FlashCookie",
                        bfD) == null
                    && gtD.GetMethod(
                        "VignetteSprite", bfD) == null
                    && gtD.GetMethod(
                        "ScreenToCanvas", bfD) == null
                    && gtD.GetField("carrying",
                        bfD) == null
                    && gtD.GetField("pauseGroup",
                        bfD) == null
                    && gtD.GetField("menuHeadBaseY",
                        bfD) == null
                    && gtD.GetField("nextMenuTiltAt",
                        bfD) == null;
                Debug.Log("[ElandrulaSmoke] "
                    + "deadCodeOk=" + deadCodeOk);
            }
            catch
            {
                deadCodeOk = false;
            }
            // v0.6.125: dormant one-shots
            // (per-step cloth, splash, spawn
            // omen) must not fire while the
            // gate disables their sources --
            // PlayOneShot on a disabled source
            // logs a warning every step. The
            // verdict table plus the live
            // disabled state of both sources.
            bool dormantCallOk = false;
            try
            {
                var gtC = typeof(
                    Elandrula.ElandrulaGame);
                var mCall = gtC.GetMethod(
                    "DormantOneShotAllowed",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool C(bool o) => mCall != null
                    && (bool)mCall.Invoke(null,
                        new object[] { o });
                var gameC = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var bfC = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var fBody = gtC.GetField(
                    "bodySrc", bfC);
                var fOmen = gtC.GetField(
                    "omenSrc", bfC);
                var body = gameC != null
                    && fBody != null
                    ? fBody.GetValue(gameC)
                        as AudioSource : null;
                var omen = gameC != null
                    && fOmen != null
                    ? fOmen.GetValue(gameC)
                        as AudioSource : null;
                dormantCallOk = mCall != null
                    && !C(true) && C(false)
                    && body != null && !body.enabled
                    && omen != null && !omen.enabled;
                Debug.Log("[ElandrulaSmoke] "
                    + "dormantCallOk="
                    + dormantCallOk);
            }
            catch
            {
                dormantCallOk = false;
            }
            // v0.6.126: dormant clips (drip /
            // ambience loops, pipe flow, drip
            // one-shot, rumble, wood creak)
            // must not be loaded while the
            // gate keeps every consumer off;
            // live clips stay loaded.
            bool dormantClipOk = false;
            try
            {
                var gtL = typeof(
                    Elandrula.ElandrulaGame);
                var mLoad = gtL.GetMethod(
                    "DormantClipShouldLoad",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool L(bool o) => mLoad != null
                    && (bool)mLoad.Invoke(null,
                        new object[] { o });
                var gameL = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var bfL = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                object F(string n)
                {
                    var f = gtL.GetField(n, bfL);
                    return gameL != null && f != null
                        ? f.GetValue(gameL) : null;
                }
                var dripLoop = F("dripLoopSrc")
                    as AudioSource;
                var ambLoop = F("ambLoopSrc")
                    as AudioSource;
                dormantClipOk = mLoad != null
                    && !L(true) && L(false)
                    && F("dripOneClip") == null
                    && F("rumbleClip") == null
                    && F("creakWoodClip") == null
                    && dripLoop != null
                    && dripLoop.clip == null
                    && ambLoop != null
                    && ambLoop.clip == null
                    && F("doorClip") != null
                    && F("flashClip") != null
                    && F("creakClip") != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "dormantClipOk="
                    + dormantClipOk);
            }
            catch
            {
                dormantClipOk = false;
            }
            // v0.6.127: retired ripple chain
            // (puddles removed v0.6.3) and the
            // menuTilt/lbTilt dead fields must
            // stay gone from the production type.
            bool rippleDeadOk = false;
            try
            {
                var gtR = typeof(
                    Elandrula.ElandrulaGame);
                var bfR = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance
                    | System.Reflection.BindingFlags
                        .Static;
                rippleDeadOk =
                    gtR.GetMethod("EnsureRipples",
                        bfR) == null
                    && gtR.GetMethod("SpawnRipple",
                        bfR) == null
                    && gtR.GetMethod("UpdateRipples",
                        bfR) == null
                    && gtR.GetField("rippleGo",
                        bfR) == null
                    && gtR.GetField("rippleMats",
                        bfR) == null
                    && gtR.GetField("rippleAge",
                        bfR) == null
                    && gtR.GetField("rippleDur",
                        bfR) == null
                    && gtR.GetField("rippleMax",
                        bfR) == null
                    && gtR.GetField("rippleIdx",
                        bfR) == null
                    && gtR.GetField("rippleMesh",
                        bfR) == null
                    && gtR.GetField("menuTilt",
                        bfR) == null
                    && gtR.GetField("menuTiltTarget",
                        bfR) == null
                    && gtR.GetField(
                        "menuTiltHoldUntil", bfR) == null
                    && gtR.GetField("lbTilt",
                        bfR) == null;
                Debug.Log("[ElandrulaSmoke] "
                    + "rippleDeadOk=" + rippleDeadOk);
            }
            catch
            {
                rippleDeadOk = false;
            }
            // v0.6.128: WASD/arrows are the
            // movement keys; uGUI navigation
            // events on the same axes (plus
            // Space/Enter Submit) must stay
            // off, or walking navigates the
            // HUD buttons and Space fires one.
            bool navEventsOk = false;
            try
            {
                var esNav = Object
                    .FindFirstObjectByType<
                        UnityEngine.EventSystems
                            .EventSystem>();
                navEventsOk = esNav != null
                    && !esNav.sendNavigationEvents;
                Debug.Log("[ElandrulaSmoke] "
                    + "navEventsOk=" + navEventsOk);
            }
            catch
            {
                navEventsOk = false;
            }
            // v0.6.129: dead 3D menu scene
            // chain (builder returned after a
            // never-activated root since
            // v0.6.41) must stay gone; the
            // picture menu roots stay live.
            bool menuDeadOk = false;
            try
            {
                var gtM = typeof(
                    Elandrula.ElandrulaGame);
                var bfM = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance
                    | System.Reflection.BindingFlags
                        .Static;
                menuDeadOk =
                    gtM.GetMethod("BuildMenuScene",
                        bfM) == null
                    && gtM.GetMethod(
                        "BuildMenuDarkVeil", bfM)
                        == null
                    && gtM.GetMethod(
                        "BuildMenuDustFog", bfM)
                        == null
                    && gtM.GetMethod("MenuSprite",
                        bfM) == null
                    && gtM.GetMethod("MenuSceneLive",
                        bfM) == null
                    && gtM.GetField("menuSceneRoot",
                        bfM) == null
                    && gtM.GetField("menuHeadCard",
                        bfM) == null
                    && gtM.GetField("menuHeadCardBase",
                        bfM) == null
                    && gtM.GetField("menuDust",
                        bfM) == null
                    && gtM.GetField("menuFogRends",
                        bfM) == null
                    && gtM.GetField("menuFogMats",
                        bfM) == null
                    && gtM.GetField("menuFogBaseX",
                        bfM) == null
                    && gtM.GetField("menuFogPhase",
                        bfM) == null
                    && gtM.GetField("menuFogAlpha",
                        bfM) == null
                    && gtM.GetField("menuFillLight",
                        bfM) == null
                    && gtM.GetField("menuTopLight",
                        bfM) == null
                    && gtM.GetField("menuFaceLight",
                        bfM) == null
                    && gtM.GetField("menuTwPhase",
                        bfM) == null
                    && gtM.GetField("menuRoot",
                        bfM) != null
                    && gtM.GetField("menuBgRt",
                        bfM) != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "menuDeadOk=" + menuDeadOk);
            }
            catch
            {
                menuDeadOk = false;
            }
            // v0.6.130: flashlight model quota
            // recovered; bytes ship in Resources,
            // held root carries Model/Fallback
            // holders, dead ScreamStarts/drainPts
            // stay gone. (Async clone may land
            // after this check; holders + bytes
            // are the deterministic part.)
            bool flashModelOk = false;
            try
            {
                var gtF = typeof(
                    Elandrula.ElandrulaGame);
                var bfF = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance
                    | System.Reflection.BindingFlags
                        .Static;
                var heldF = GameObject.Find(
                    "HeldFlashlight");
                if (heldF == null)
                    foreach (var goF in Object
                        .FindObjectsByType<GameObject>(
                            FindObjectsInactive.Include,
                            FindObjectsSortMode.None))
                        if (goF.name
                            == "HeldFlashlight")
                        { heldF = goF; break; }
                flashModelOk =
                    Resources.Load<TextAsset>(
                        "Flashlight") != null
                    && gtF.GetField("ScreamStarts",
                        bfF) == null
                    && gtF.GetField("drainPts",
                        bfF) == null
                    && gtF.GetField(
                        "flashModelLoaded",
                        bfF) == null
                    && heldF != null
                    && heldF.transform.Find("Model")
                        != null
                    // v0.6.157: Fallback is
                    // destroyed once the model
                    // lands; presence is no
                    // longer required
                    && heldF.transform
                        .Find("HeldLens") != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "flashModelOk="
                    + flashModelOk);
            }
            catch
            {
                flashModelOk = false;
            }
            // v0.6.131: held lens diameter decision.
            // Cylinder x/z scale is the diameter;
            // model landing must give 0.048 (design
            // value), geometry fallback 0.038. The
            // live lens scale is one of the two
            // depending on whether the async clone
            // has landed by this check.
            bool lensDiaOk = false;
            try
            {
                var gtL = typeof(
                    Elandrula.ElandrulaGame);
                var bfL = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var mL = gtL.GetMethod(
                    "HeldLensDiameter", bfL);
                float dModel = (float)mL.Invoke(
                    null, new object[] { true });
                float dFall = (float)mL.Invoke(
                    null, new object[] { false });
                Transform lensT = null;
                foreach (var goL in Object
                    .FindObjectsByType<GameObject>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None))
                    if (goL.name == "HeldLens")
                    { lensT = goL.transform; break; }
                float liveD = lensT != null
                    ? lensT.localScale.x : -1f;
                lensDiaOk = mL != null
                    && Mathf.Abs(dModel - 0.048f)
                        < 0.0001f
                    && Mathf.Abs(dFall - 0.038f)
                        < 0.0001f
                    && lensT != null
                    && (Mathf.Abs(liveD - 0.048f)
                            < 0.0001f
                        || Mathf.Abs(liveD - 0.038f)
                            < 0.0001f)
                    && Mathf.Abs(
                        lensT.localScale.y - 0.004f)
                        < 0.0001f
                    && Mathf.Abs(liveD
                        - lensT.localScale.z)
                        < 0.0001f;
                Debug.Log("[ElandrulaSmoke] "
                    + "lensDiaOk=" + lensDiaOk
                    + " dModel=" + dModel
                    + " dFall=" + dFall
                    + " liveD=" + liveD);
            }
            catch
            {
                lensDiaOk = false;
            }
            // v0.6.132: silent live loops (door
            // creak / breath / heartbeat) must
            // not hold a decoding voice while
            // target and volume are both 0. In
            // the menu all three targets are 0,
            // so all three sources are stopped
            // at volume 0; the music bed keeps
            // playing. Decision table + live
            // state.
            bool silentLoopOk = false;
            try
            {
                var gtG = typeof(
                    Elandrula.ElandrulaGame);
                var mG = gtG.GetMethod(
                    "SilentLoopShouldPlay",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool G(float tg, float v) =>
                    mG != null && (bool)mG.Invoke(
                        null, new object[] { tg, v });
                var gameG = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var bfG = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                AudioSource Src(string n)
                {
                    var f = gtG.GetField(n, bfG);
                    return gameG != null && f != null
                        ? f.GetValue(gameG)
                            as AudioSource : null;
                }
                var creakG = Src("doorCreakSrc");
                var breathG = Src("breathSrc");
                var heartG = Src("heartSrc");
                var musicG = Src("musicSrc");
                silentLoopOk = mG != null
                    && !G(0f, 0f) && G(0.1f, 0f)
                    && G(0f, 0.1f) && G(0.1f, 0.1f)
                    && creakG != null
                    && !creakG.isPlaying
                    && creakG.volume == 0f
                    && breathG != null
                    && !breathG.isPlaying
                    && breathG.volume == 0f
                    && heartG != null
                    && !heartG.isPlaying
                    && heartG.volume == 0f
                    && musicG != null
                    && musicG.isPlaying;
                Debug.Log("[ElandrulaSmoke] "
                    + "silentLoopOk=" + silentLoopOk
                    + " creakPlay="
                    + (creakG != null
                        && creakG.isPlaying)
                    + " breathPlay="
                    + (breathG != null
                        && breathG.isPlaying)
                    + " heartPlay="
                    + (heartG != null
                        && heartG.isPlaying)
                    + " musicPlay="
                    + (musicG != null
                        && musicG.isPlaying));
            }
            catch
            {
                silentLoopOk = false;
            }
            // v0.6.133: dead fields stay gone
            // (pauseTransition only ever false,
            // flashModelLoaded write-only);
            // restartTransition is live and
            // must remain.
            bool deadFieldOk = false;
            try
            {
                var gtD = typeof(
                    Elandrula.ElandrulaGame);
                var bfD = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                deadFieldOk =
                    gtD.GetField("pauseTransition",
                        bfD) == null
                    && gtD.GetField(
                        "flashModelLoaded",
                        bfD) == null
                    && gtD.GetField(
                        "restartTransition",
                        bfD) != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "deadFieldOk=" + deadFieldOk);
            }
            catch
            {
                deadFieldOk = false;
            }
            // v0.6.134: music bed silent gate.
            // Decision table: intro-held never
            // plays; otherwise target/volume
            // either >0 plays, both 0 stops.
            // Live: menu bed is playing above 0.
            bool musicGateOk = false;
            try
            {
                var gtM = typeof(
                    Elandrula.ElandrulaGame);
                var mM = gtM.GetMethod(
                    "MusicLoopShouldPlay",
                    System.Reflection.BindingFlags
                        .NonPublic
                    | System.Reflection.BindingFlags
                        .Static);
                bool M(float tg, float v,
                    bool held) =>
                    mM != null && (bool)mM.Invoke(
                        null, new object[]
                            { tg, v, held });
                var gameM = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var bfM = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var fM = gtM.GetField(
                    "musicSrc", bfM);
                var musicM = gameM != null
                    && fM != null
                    ? fM.GetValue(gameM)
                        as AudioSource : null;
                musicGateOk = mM != null
                    && !M(0f, 0f, false)
                    && M(0.1f, 0f, false)
                    && M(0f, 0.1f, false)
                    && M(0.1f, 0.1f, false)
                    && !M(0f, 0f, true)
                    && !M(0.1f, 0f, true)
                    && !M(0f, 0.1f, true)
                    && !M(0.1f, 0.1f, true)
                    && musicM != null
                    && musicM.isPlaying
                    && musicM.volume > 0f;
                Debug.Log("[ElandrulaSmoke] "
                    + "musicGateOk=" + musicGateOk
                    + " musicPlay="
                    + (musicM != null
                        && musicM.isPlaying)
                    + " musicVol="
                    + (musicM != null
                        ? musicM.volume : -1f));
            }
            catch
            {
                musicGateOk = false;
            }
            // v0.6.135: live one-shot silent
            // gate. Decision table: slider 0 (or
            // below, unreachable via CleanVol)
            // never starts, any positive value
            // starts exactly as before.
            bool silentOneShotOk = false;
            try
            {
                var mO = typeof(
                    Elandrula.ElandrulaGame)
                    .GetMethod(
                        "SilentOneShotAllowed",
                        System.Reflection.BindingFlags
                            .NonPublic
                        | System.Reflection.BindingFlags
                            .Static);
                bool O(float v) =>
                    mO != null && (bool)mO.Invoke(
                        null, new object[] { v });
                silentOneShotOk = mO != null
                    && !O(0f) && !O(-0.5f)
                    && O(0.001f) && O(0.5f) && O(1f);
                Debug.Log("[ElandrulaSmoke] "
                    + "silentOneShotOk="
                    + silentOneShotOk);
            }
            catch
            {
                silentOneShotOk = false;
            }
            // v0.6.136: retired puddle chain
            // fields must stay gone from the
            // production type.
            bool puddleDeadOk = false;
            try
            {
                var gtP = typeof(
                    Elandrula.ElandrulaGame);
                var bfP = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance
                    | System.Reflection.BindingFlags
                        .Static;
                puddleDeadOk =
                    gtP.GetField("puddles", bfP)
                        == null
                    && gtP.GetField("puddleRadii",
                        bfP) == null
                    && gtP.GetField("pipeDripPts",
                        bfP) == null;
                Debug.Log("[ElandrulaSmoke] "
                    + "puddleDeadOk="
                    + puddleDeadOk);
            }
            catch
            {
                puddleDeadOk = false;
            }
            // v0.6.137: StopRetainedAudio must
            // stop a playing stinger (pause ->
            // menu unfreezes it first; it used
            // to play out over the menu).
            bool retainedStingerOk = false;
            try
            {
                var gtR = typeof(
                    Elandrula.ElandrulaGame);
                var bfR = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var gameR = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var fR = gtR.GetField(
                    "stingerSrc", bfR);
                var stingR = gameR != null
                    && fR != null
                    ? fR.GetValue(gameR)
                        as AudioSource : null;
                bool wasPlaying = false;
                if (stingR != null
                    && stingR.clip != null)
                {
                    stingR.Play();
                    wasPlaying = stingR.isPlaying;
                    gtR.GetMethod(
                        "StopRetainedAudio", bfR)
                        .Invoke(gameR, null);
                }
                retainedStingerOk =
                    stingR != null && wasPlaying
                    && !stingR.isPlaying;
                Debug.Log("[ElandrulaSmoke] "
                    + "retainedStingerOk="
                    + retainedStingerOk
                    + " wasPlaying=" + wasPlaying);
            }
            catch
            {
                retainedStingerOk = false;
            }
            // v0.6.138: breath mist must not
            // be playing in the menu (it was
            // Play()ed at build and never
            // stopped; 0-particle simulation
            // all session).
            bool mistGateOk = false;
            try
            {
                var gtM = typeof(
                    Elandrula.ElandrulaGame);
                var bfM = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                var bfS = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Static;
                var gameM = Object
                    .FindFirstObjectByType<
                        Elandrula.ElandrulaGame>();
                var mM = gtM.GetMethod(
                    "BreathMistShouldPlay", bfS);
                bool table = mM != null
                    && (bool)mM.Invoke(null,
                        new object[] { true })
                    && !(bool)mM.Invoke(null,
                        new object[] { false });
                var fM = gtM.GetField(
                    "breathMist", bfM);
                var mistM = gameM != null
                    && fM != null
                    ? fM.GetValue(gameM)
                        as ParticleSystem : null;
                mistGateOk = table
                    && mistM != null
                    && !mistM.isPlaying
                    && mistM.isStopped
                    && mistM.particleCount == 0;
                Debug.Log("[ElandrulaSmoke] "
                    + "mistGateOk=" + mistGateOk
                    + " table=" + table
                    + " playing="
                    + (mistM != null
                        && mistM.isPlaying));
            }
            catch
            {
                mistGateOk = false;
            }
            // v0.6.139: nearBook/nearKey dead
            // fields must be gone, live prompt
            // fields nearDoor/nearExit stay.
            bool nearDeadOk = false;
            try
            {
                var gtN = typeof(
                    Elandrula.ElandrulaGame);
                var bfN = System.Reflection
                    .BindingFlags.NonPublic
                    | System.Reflection.BindingFlags
                        .Instance;
                nearDeadOk =
                    gtN.GetField("nearBook", bfN)
                        == null
                    && gtN.GetField("nearKey", bfN)
                        == null
                    && gtN.GetField("nearDoor", bfN)
                        != null
                    && gtN.GetField("nearExit", bfN)
                        != null;
                Debug.Log("[ElandrulaSmoke] "
                    + "nearDeadOk=" + nearDeadOk);
            }
            catch
            {
                nearDeadOk = false;
            }
            bool player = GameObject.Find("Player") != null;
            // v0.6.95: she is inactive in the menu
            // by design (picture menu); Find
            // excludes inactive, include them
            bool ghost = false;
            foreach (var go in Object.FindObjectsByType<GameObject>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None))
                if (go.name == "Ghost") { ghost = true; break; }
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
                    // v0.6.95: DampStain originals are
                    // merged into AtmoMerged and
                    // destroyed (build log stains=222);
                    // name count is 0 by construction,
                    // merged>20 is the live check
                    && merged > 20
                    && musicPlaying && wordBtns >= 4
                    // v0.6.95: font asset name is
                    // lowercase "scrawling"; the
                    // capital-S Contains always failed
                    && titleFont.IndexOf("scrawling",
                        System.StringComparison
                            .OrdinalIgnoreCase) >= 0
                    && screamOk && sighOk && symOk && headOk
                    && bloodEdgeOk // v0.6.74: computed but never asserted
                    && spawnSpheresOk && west1RoomOk
                    && wallsMergedOk && exitLockOk
                    && cullRadOk && knobLatchOk
                    && guardedClickOk && losRayOk && tileUvOk
                    && twitchRampOk && modelPlaceOk
                    && endAudioOk && terminalWriteOk
                    && overlayCamOk && joyVisualOk
                    && joyRestOk && guardedDragOk
                    && veinFadeOk && wordVisualOk
                    && adoptOk && latchStepOk
                    && menuHelpOk && interactPickOk
                    && pickupSweepOk
                    && ghostClearOk && knobAxisOk
                    && steadyWriteOk
                    && seenAdmitOk
                    && doorSwayOk && doorShakeOk
                    && sliderHandleOk && bootLabelOk
                    && winLineOk
                    && glideOk && veinPulseOk
                    && knobVecOk && creakVolOk
                    && doorOcclusionOk && doorOffsetOk
                    && preloadOk && loopVolOk
                    && joyVecOk && loopLevelOk
                    && awaySwipeOk
                    && occlusionReuseOk
                    && reverbResetOk
                    && doorDecayOk
                    && introWriteOk
                    && spaceCacheOk
                    && veinWriteOk
                    && titleDeadOk
                    && encounterWriteOk
                    && hideClickOk
                    && staleClickOk
                    && sliderScrollOk
                    && templateOk
                    && doorTierDeadOk
                    && counterDeadOk
                    && wordStaleOk
                    && sliderGlideOk
                    && pipeDeadOk
                    && bootLoopOk
                    && sliderPageMovedOk
                    && fallbackDeadOk
                    && menuTapOk
                    && pauseLeaveOk
                    && rawTableDeadOk
                    && hudFadeOk
                    && coverClickOk
                    && fpsWindowOk
                    && screamSegOk
                    && stepAntiRepeatOk
                    && musicResumeOk
                    && sliderMapOk
                    && sliderUpdateOk
                    && spawnSweepOk
                    && wordOwnerOk
                    && volSteadyOk
                    && occCacheOk
                    && quitGuardOk
                    && postDeadOk
                    && slowPhaseOk
                    && steadyTransformOk
                    && lockGuardOk
                    && promptSelfOk
                    && touchPedOk
                    && swaySettleOk
                    && renderStepOk
                    && pointerOwnerOk
                    && promptScanOk
                    && awaySpeedOk
                    && introMusicOk
                    && doorSettledOk
                    && stepAudioOk
                    && scrollGuardOk
                    && dormantOk
                    && stageGuardOk
                    && deadSimOk
                    && flashDeadOk
                    && wordGuardOk
                    && retiredCloneOk
                    && deadCodeOk
                    && dormantCallOk
                    && dormantClipOk
                    && rippleDeadOk
                    && navEventsOk
                    && menuDeadOk
                    && flashModelOk
                    && lensDiaOk
                    && silentLoopOk
                    && deadFieldOk
                    && musicGateOk
                    && silentOneShotOk
                    && puddleDeadOk
                    && retainedStingerOk
                    && mistGateOk
                    && nearDeadOk
                    && shelfCount == 0
                    ? 0 : 2);
        }
    }
}
