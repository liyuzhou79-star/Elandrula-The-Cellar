using System;
using System.Collections;
using System.Collections.Generic;
using GLTFast;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Elandrula
{
    // v0.6.50 audit: buttons inside a ScrollRect
    // (her toggle, HELP repo link) fired on drag
    // release -- the content follows the finger, so
    // the button stays under it and Unity never
    // cancels the click; scrolling the page toggled
    // her / opened the browser. Suppress the click
    // when the release lands far from the press.
    // No drag handler here, so the ScrollRect still
    // owns the drag itself.
    class GuardedButton : Button
    {
        Vector2 pressPos;
        // v0.6.53 audit: a second finger on the
        // same button overwrote pressPos, so the
        // first finger's release distance was
        // measured from the second finger's press
        // and the one real click could be wrongly
        // suppressed. Only the first pointer owns
        // the button until it lifts.
        int activePointer = int.MinValue;
        // v0.6.79 audit: the far-release suppression
        // toggled interactable inside OnPointerUp,
        // but Button fires from OnPointerClick,
        // which the EventSystem sends AFTER
        // OnPointerUp -- interactable was already
        // restored, so the click always went
        // through (scroll drags were only saved by
        // the EventSystem cancelling click
        // eligibility itself). A second finger was
        // the same hole: its Down/Up were ignored
        // since v0.6.53, its OnPointerClick was
        // not, so two fingers on the gear toggled
        // pause twice, on the flash/her toggles
        // netted zero, on interact opened and
        // shut the door. Remember suppressed
        // pointer ids and swallow their click.
        readonly System.Collections.Generic.HashSet<int>
            suppressedClicks =
                new System.Collections.Generic
                    .HashSet<int>();
        // v0.6.87 audit: suppression only measured
        // release distance from the press point, so
        // pressing her toggle in SETTINGS, dragging
        // to scroll the page and dragging back to
        // the same spot before release still fired
        // the click (scrolling toggled her; same
        // for pause -> menu). Track the excursion:
        // poll the owning pointer while pressed
        // (no drag handler here, the ScrollRect
        // still owns the drag itself) and suppress
        // if it ever strayed past the threshold.
        bool pressFar;
        // v0.6.111 audit: ownership was only
        // cleared OnDisable, but backgrounding
        // disables nothing -- a second finger
        // (fingerId 1) holding the flash/gear/
        // interact button, lifted while the app
        // was backgrounded, never got its
        // PointerUp, so activePointer stayed 1
        // and every later single-finger tap
        // (fingerId 0) was swallowed as a
        // non-owner click for the rest of the
        // run (pause does not hide the HUD).
        // On focus regain, give Input a beat to
        // settle, then drop an owner that is no
        // longer held; a finger still down
        // (screenshot/shade) keeps ownership.
        float staleCheckAt = -1f;
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void OnApplicationPause(bool pausedApp)
        {
            if (!pausedApp
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void Update()
        {
            if (staleCheckAt >= 0f
                && Time.realtimeSinceStartup
                    >= staleCheckAt)
            {
                staleCheckAt = -1f;
                if (ElandrulaGame
                        .PointerOwnerGoneNow(
                            activePointer))
                {
                    // v0.6.149 audit: this was
                    // the one ownership-loss
                    // path that did not
                    // suppress the late click.
                    // Far-release (v0.6.79/87)
                    // and hide (v0.6.147) both
                    // add the id to
                    // suppressedClicks, but
                    // stale cleanup only
                    // cleared the owner and
                    // pressFar. uGUI keeps
                    // pointerPress /
                    // eligibleForClick in the
                    // input module and sends
                    // PointerClick after
                    // PointerUp; a release
                    // queued while
                    // backgrounded, processed
                    // in the same frame as (or
                    // after) this cleanup,
                    // had its Up ignored as a
                    // non-owner while its
                    // Click fired -- even a
                    // far-drag click pressFar
                    // existed to swallow.
                    // Suppress like the other
                    // paths; OnPointerDown
                    // removes its own id
                    // first, so the next real
                    // press is unaffected.
                    if (ElandrulaGame
                            .OwnerLossSuppressesClick(
                                activePointer))
                        suppressedClicks.Add(
                            activePointer);
                    if (EventSystem.current != null)
                        base.OnPointerExit(
                            new PointerEventData(
                                EventSystem.current)
                            { pointerId =
                                activePointer });
                    activePointer = int.MinValue;
                    pressFar = false;
                }
            }
            if (activePointer == int.MinValue
                || pressFar) return;
            Vector2 pos;
            if (activePointer < 0)
                pos = Input.mousePosition;
            else
            {
                pos = pressPos;
                for (int i = 0;
                    i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (t.fingerId == activePointer)
                    { pos = t.position; break; }
                }
            }
            if (Vector2.Distance(pressPos, pos) > 50f)
                pressFar = true;
        }
        protected override void OnDisable()
        {
            // a missed pointer-up (backgrounding,
            // panel hidden mid-press) must not
            // leave the button owned forever
            // v0.6.147 audit: clearing the
            // suppression set here also freed
            // clicks pressed before the hide.
            // uGUI keeps pointerPress /
            // eligibleForClick in the input
            // module across a hide/show cycle;
            // the click is only undeliverable
            // while inactive, so holding
            // "back to menu" in pause, tapping
            // Continue with a second finger,
            // reopening pause via the gear and
            // releasing the first finger fired
            // back-to-menu on a page it never
            // pressed. A suppressed second
            // finger (v0.6.79) was freed the
            // same way. Keep the set, and add
            // a still-held owner to it; the
            // normal click path clears the
            // owner in OnPointerUp before the
            // click hides the panel, so it
            // adds nothing. Stale ids cannot
            // eat a later press: OnPointerDown
            // removes its own id first
            // (v0.6.79), and ids are bounded.
            if (ElandrulaGame
                    .OwnerLossSuppressesClick(
                        activePointer))
                suppressedClicks.Add(activePointer);
            activePointer = int.MinValue;
            pressFar = false; // v0.6.87
            staleCheckAt = -1f; // v0.6.111
            base.OnDisable();
        }
        public override void OnPointerClick(
            PointerEventData eventData)
        {
            if (suppressedClicks.Remove(
                    eventData.pointerId))
                return;
            base.OnPointerClick(eventData);
        }
        public override void OnPointerEnter(
            PointerEventData eventData)
        {
            if (activePointer != int.MinValue
                && eventData.pointerId != activePointer)
                return;
            base.OnPointerEnter(eventData);
        }
        public override void OnPointerExit(
            PointerEventData eventData)
        {
            if (activePointer != int.MinValue
                && eventData.pointerId != activePointer)
                return;
            // v0.6.162 audit: the owner leaving
            // the button while still held --
            // an overlay covering it (pause
            // panel over the HUD gear/flash,
            // HELP/SETTINGS over the menu
            // words), the page scrolling it
            // out from under the finger, or
            // sliding off -- must cancel the
            // click, like the hide path
            // (v0.6.147). uGUI only checks the
            // release lands back on the same
            // object, so holding the gear,
            // back-key pausing and resuming,
            // then lifting re-paused at once;
            // holding Quit while SETTINGS
            // opened and closed quit on lift.
            // A plain hover exit has no owner
            // and suppresses nothing; the
            // next press clears its own id.
            if (ElandrulaGame
                    .OwnerExitSuppressesClick(
                        activePointer,
                        eventData.pointerId))
                suppressedClicks.Add(
                    eventData.pointerId);
            base.OnPointerExit(eventData);
        }
        public override void OnPointerDown(
            PointerEventData eventData)
        {
            if (activePointer != int.MinValue
                && eventData.pointerId != activePointer)
            {
                // v0.6.79: not the owner -- its
                // click must not fire either
                suppressedClicks.Add(
                    eventData.pointerId);
                return;
            }
            activePointer = eventData.pointerId;
            // v0.6.79: pointer ids are reused; a
            // stale suppression from an earlier
            // press that never clicked (released
            // off-button) must not eat this one
            suppressedClicks.Remove(
                eventData.pointerId);
            pressPos = eventData.position;
            pressFar = false; // v0.6.87
            base.OnPointerDown(eventData);
        }
        public override void OnPointerUp(
            PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer)
                return;
            activePointer = int.MinValue;
            if (pressFar
                || Vector2.Distance(pressPos,
                    eventData.position) > 50f)
                // v0.6.79: suppress the click that
                // follows this pointer-up (see
                // suppressedClicks above); toggling
                // interactable here never could
                suppressedClicks.Add(
                    eventData.pointerId);
            base.OnPointerUp(eventData);
        }
    }

    // v0.6.88 audit: menu word buttons restored
    // their press colour/scale only on PointerUp/
    // Exit, but hiding the page mid-press (second
    // finger taps PLAY while HELP is held, back
    // gesture while Back is held) means uGUI never
    // delivers either -- GetEventList returns empty
    // for inactive objects -- so the word kept its
    // press glow and 0.97 scale back in the menu
    // until the next press cycle. GuardedButton /
    // slider / ScrollRect all clean up OnDisable;
    // the word visual does now too.
    class WordPressVisual : MonoBehaviour
    {
        public Text label;
        public Color baseCol;
        public Color hotCol;
        // v0.6.174 audit: the press visual
        // had no pointer ownership. The
        // click gained an owner in
        // v0.6.122 (GuardedButton), but
        // the EventTrigger enter/down/
        // up/exit callbacks on the same
        // object answered every pointer:
        // hold PLAY with one finger
        // (word lit, 0.97 scale), tap
        // the same word with a second
        // and lift, and its PointerUp/
        // Exit reset the visual while
        // the first finger was still
        // holding it. Same owner rule
        // as GuardedButton: the first
        // press owns the visual until
        // it lifts; a second finger's
        // enter/down/up/exit are all
        // ignored. Exit resets the
        // visual but keeps the owner
        // (slid off still held), so
        // sliding back re-lights it
        // exactly as the single-finger
        // path always did.
        int activePointer = int.MinValue;
        void SetVisual(Color col, float scale)
        {
            if (label != null) label.color = col;
            var rt = (RectTransform)transform;
            if (rt != null)
                rt.localScale =
                    new Vector3(scale, scale, 1f);
        }
        internal void OnWordEnter(int pointerId)
        {
            if (!ElandrulaGame
                    .WordVisualEventAccepted(
                        activePointer, pointerId))
                return;
            SetVisual(hotCol, 1.05f);
        }
        internal void OnWordDown(int pointerId)
        {
            if (!ElandrulaGame
                    .WordVisualEventAccepted(
                        activePointer, pointerId))
                return;
            activePointer = pointerId;
            SetVisual(hotCol, 0.97f);
        }
        internal void OnWordUp(int pointerId)
        {
            if (!ElandrulaGame
                    .WordVisualEventAccepted(
                        activePointer, pointerId))
                return;
            activePointer = int.MinValue;
            ResetVisual();
        }
        internal void OnWordExit(int pointerId)
        {
            if (!ElandrulaGame
                    .WordVisualEventAccepted(
                        activePointer, pointerId))
                return;
            ResetVisual();
        }
        // v0.6.111 audit: same missed-PointerUp
        // family as GuardedButton -- pressing a
        // menu word, backgrounding and lifting
        // the finger there left the word glowing
        // at 0.97 scale on return (no disable,
        // no PointerUp/Exit). On focus regain,
        // reset unless a pointer is still down
        // or the mouse is hovering the word.
        float staleCheckAt = -1f;
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void OnApplicationPause(bool pausedApp)
        {
            if (!pausedApp)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void Update()
        {
            if (staleCheckAt < 0f
                || Time.realtimeSinceStartup
                    < staleCheckAt)
                return;
            var rt = (RectTransform)transform;
            bool hover = rt != null
                && RectTransformUtility
                    .RectangleContainsScreenPoint(
                        rt, Input.mousePosition);
            int verdict = ElandrulaGame
                .WordStaleVerdict(
                    Input.touchCount,
                    Input.GetMouseButton(0),
                    Input.mousePresent, hover);
            if (verdict == 1)
            {
                // v0.6.152 audit: a pointer is
                // still down somewhere; defer
                // and re-check instead of
                // consuming the one-shot check
                // (see WordStaleVerdict).
                staleCheckAt =
                    Time.realtimeSinceStartup
                    + 0.2f;
                return;
            }
            staleCheckAt = -1f;
            if (verdict == 2) return;
            activePointer = int.MinValue;
            ResetVisual();
        }
        void ResetVisual()
        {
            if (label != null) label.color = baseCol;
            var rt = (RectTransform)transform;
            if (rt != null) rt.localScale = Vector3.one;
        }
        void OnDisable()
        {
            staleCheckAt = -1f; // v0.6.111
            activePointer = int.MinValue;
            ResetVisual();
        }
    }

    // v0.6.31 audit: pause/settings sliders live inside a
    // ScrollRect, but Slider is the drag handler, so a
    // vertical swipe starting on a slider never scrolled
    // the page and Slider.OnPointerDown jumped the value
    // to the touch x first -- trying to scroll changed
    // the volume. Press no longer sets the value; the
    // drag direction decides: mostly vertical forwards
    // to the parent ScrollRect (value untouched), mostly
    // horizontal adjusts; a plain tap still sets the
    // value at the touch point on release.
    class ScrollFriendlySlider : Slider,
        IBeginDragHandler, IEndDragHandler
    {
        ScrollRect parentScroll;
        int dragMode; // 0 undecided, 1 value, 2 scroll
        Vector2 pressPos;
        // v0.6.156 audit: page position at
        // press (see PageMovedSincePress)
        Vector2 pressContentPos;
        bool pressContentValid;
        // v0.6.53 audit: a second finger on the
        // same slider overwrote pressPos/dragMode
        // and its drags set the value from its own
        // x, so the value jumped between fingers.
        // Only the first pointer owns the slider.
        int activePointer = int.MinValue;
        // v0.6.111 audit: same missed-PointerUp
        // family as GuardedButton -- a second
        // finger holding a pause/settings slider,
        // lifted while backgrounded, left
        // activePointer stale and every later
        // single-finger drag was ignored until
        // the page closed. Drop a no-longer-held
        // owner shortly after focus regain.
        float staleCheckAt = -1f;
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void OnApplicationPause(bool pausedApp)
        {
            if (!pausedApp
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        // v0.6.169 audit: this Update hid
        // Slider.Update (CS0114), so the
        // base delayed-visuals flush never
        // ran -- Unity dispatches the most
        // derived Update only. Override and
        // run the base first; the stale-owner
        // check below is unchanged, and in
        // the player the delayed flag is
        // never set (OnValidate is editor
        // only), so shipped values are
        // identical.
        protected override void Update()
        {
            base.Update();
            if (staleCheckAt < 0f
                || Time.realtimeSinceStartup
                    < staleCheckAt)
                return;
            staleCheckAt = -1f;
            if (!ElandrulaGame.PointerOwnerGoneNow(
                    activePointer))
                return;
            if (EventSystem.current != null)
                base.OnPointerExit(
                    new PointerEventData(
                        EventSystem.current)
                    { pointerId = activePointer });
            ReleaseScrollClaim(); // v0.6.150
            activePointer = int.MinValue;
            dragMode = 3;
            pressContentValid = false; // v0.6.156
        }

        // v0.6.150 audit: slider and page
        // ownership never met. A horizontal
        // slider drag claimed nothing on the
        // parent GuardedScrollRect, so a
        // second finger could scroll the
        // pause/settings page under the
        // slider finger; the slider rides
        // the content, SetFromPointer reads
        // local x, and the volume jumped
        // with the slider finger held still.
        // The mirror image (page scrolling
        // under a second finger's slider
        // drag or tap-set) jumped the same
        // way. Horizontal drags now claim
        // the scroll owner for their span,
        // and a slider drag/tap-set is dead
        // while another finger owns the page.
        GuardedScrollRect GuardedParent()
        {
            return parentScroll as GuardedScrollRect;
        }
        bool ScrollOwnedByOther(int pointerId)
        {
            var g = GuardedParent();
            return g != null
                && !ElandrulaGame.ScrollBeginAccepted(
                    g.ActivePointer, pointerId);
        }
        void ReleaseScrollClaim()
        {
            if (dragMode != 1) return;
            var g = GuardedParent();
            if (g != null)
                g.ReleasePointer(activePointer);
        }
        // v0.6.156 audit: ownership (v0.6.150)
        // and glide velocity (v0.6.153) were
        // guarded, but not displacement. One
        // finger held on a SETTINGS slider
        // (undecided, no claim yet) while a
        // second finger scrolled the page and
        // lifted: once the glide decayed or
        // clamped at the page end, owner and
        // velocity were both clean, yet the
        // slider had ridden the content up to
        // the full 160-unit scroll range away
        // from the held finger. Lifting then
        // tap-set from the displaced slider
        // (value off by up to ~0.2), and a
        // horizontal drag beginning after the
        // scroll jumped the same way at
        // SetFromPointer. A press whose page
        // has since moved is dead until
        // re-press; a normal press zeroes the
        // velocity and the content never
        // moves, so it is value-identical.
        bool PageMovedSincePress()
        {
            if (!pressContentValid
                || parentScroll == null
                || parentScroll.content == null)
                return false;
            return ElandrulaGame
                .SliderPageMovedBlocks(
                    Vector2.Distance(
                        parentScroll.content
                            .anchoredPosition,
                        pressContentPos));
        }

        protected override void OnDisable()
        {
            ReleaseScrollClaim(); // v0.6.150
            activePointer = int.MinValue;
            dragMode = 3;
            pressContentValid = false; // v0.6.156
            staleCheckAt = -1f; // v0.6.111
            base.OnDisable();
        }

        protected override void Awake()
        {
            base.Awake();
            parentScroll = GetComponentInParent<ScrollRect>();
        }

        public override void OnPointerDown(
            PointerEventData eventData)
        {
            if (!interactable
                || eventData.button
                    != PointerEventData.InputButton.Left)
                return;
            if (activePointer != int.MinValue
                && eventData.pointerId != activePointer)
                return;
            activePointer = eventData.pointerId;
            pressPos = eventData.position;
            dragMode = 0;
            // v0.6.32 audit: Awake ran before
            // MakeSettingSlider parented us, so the
            // Awake-time parent lookup always found
            // nothing and vertical drags never
            // forwarded to the ScrollRect. Resolve
            // the parent now that we are attached.
            if (parentScroll == null)
                parentScroll =
                    GetComponentInParent<ScrollRect>();
            Select();
            if (parentScroll != null)
                parentScroll.OnInitializePotentialDrag(
                    eventData);
            // v0.6.156: measure displacement
            // from where the page rests now
            // (the initialize above just
            // zeroed any glide it could)
            pressContentValid = parentScroll != null
                && parentScroll.content != null;
            if (pressContentValid)
                pressContentPos = parentScroll
                    .content.anchoredPosition;
        }

        public void OnBeginDrag(
            PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer)
                return;
            // v0.6.150: page already scrolling
            // under another finger -- this
            // drag is dead, value untouched
            if (ScrollOwnedByOther(
                    eventData.pointerId))
            {
                dragMode = 3;
                return;
            }
            // v0.6.156: page scrolled under
            // the held finger since press --
            // this drag is dead, value
            // untouched (see PageMovedSincePress)
            if (PageMovedSincePress())
            {
                dragMode = 3;
                return;
            }
            Vector2 d = eventData.position - pressPos;
            if (parentScroll != null
                && Mathf.Abs(d.y) > Mathf.Abs(d.x))
            {
                dragMode = 2;
                parentScroll.OnBeginDrag(eventData);
            }
            else
            {
                dragMode = 1;
                // v0.6.150: hold the page still
                // for the span of the value drag
                var g = GuardedParent();
                if (g != null)
                    g.ClaimPointer(
                        eventData.pointerId);
                SetFromPointer(eventData);
            }
        }

        public override void OnDrag(
            PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer)
                return;
            if (dragMode == 2)
                parentScroll.OnDrag(eventData);
            else if (dragMode == 1)
                SetFromPointer(eventData);
        }

        public void OnEndDrag(
            PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer)
                return;
            if (dragMode == 2)
                parentScroll.OnEndDrag(eventData);
            else
                ReleaseScrollClaim(); // v0.6.150
            // v0.6.32 audit: mark drag finished (3),
            // not undecided (0), so a pointer-up
            // arriving after end-drag cannot tap-set
            // the value after a scroll drag; the next
            // press resets it in OnPointerDown
            dragMode = 3;
        }

        public override void OnPointerUp(
            PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer)
                return;
            activePointer = int.MinValue;
            if (interactable && dragMode == 0
                && eventData.button
                    == PointerEventData.InputButton.Left
                // v0.6.150: no tap-set on a page
                // another finger is scrolling
                && !ScrollOwnedByOther(
                    eventData.pointerId)
                // v0.6.153 audit: nor on a page
                // still gliding from a second
                // finger's fling (owner already
                // freed, velocity alive); the
                // value would land wherever the
                // moving slider happened to be
                // at lift-off. A normal tap
                // zeroed velocity at press, so
                // it is value-identical.
                && !ElandrulaGame
                    .SliderGlideBlocks(
                        parentScroll != null
                        ? parentScroll.velocity
                            .magnitude
                        : 0f)
                // v0.6.156: nor after the page
                // scrolled under the held
                // finger and came to rest
                // displaced (owner freed,
                // velocity decayed, slider no
                // longer under the finger)
                && !PageMovedSincePress())
                SetFromPointer(eventData);
            base.OnPointerUp(eventData);
        }

        void SetFromPointer(PointerEventData eventData)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility
                    .ScreenPointToLocalPointInRectangle(
                        rt, eventData.position,
                        eventData.pressEventCamera,
                        out local))
                return;
            float w = rt.rect.width;
            // v0.6.168 audit: map by the real
            // handle-centre travel (see
            // SliderValueFromLocalX); the
            // v0.6.32 inset of 48 double-counted
            // the handle half-width, so a tap
            // on the handle centre at 25%
            // rewrote the value to ~23% and a
            // drag ran the handle ~1.07x the
            // finger, off the fingertip
            // everywhere but 0/50/100%.
            float v = ElandrulaGame
                .SliderValueFromLocalX(
                    local.x, rt.rect.xMin, w);
            if (v >= 0f) value = v;
        }
    }

    // v0.6.117 audit: ScrollRect itself has
    // no pointer ownership (uGUI source: no
    // pointerId anywhere in OnBeginDrag /
    // OnDrag / OnEndDrag), unlike the guarded
    // buttons and sliders inside it. A second
    // finger dragging HELP / SETTINGS /
    // PAUSED overwrote the drag start, so the
    // content jumped to the second finger's
    // frame, and lifting that finger ended
    // the drag while the first was still
    // down. Its press also zeroed the glide
    // velocity mid-drag. First pointer owns
    // the scroll until it lifts, exactly
    // like GuardedButton / the slider; the
    // slider's forwarded vertical drags carry
    // the owning pointer id, so they pass.
    // Backgrounding mid-drag lifted in the
    // background never delivers OnEndDrag
    // (same family as v0.6.111): on focus
    // regain, end a drag whose owner is gone.
    class GuardedScrollRect : ScrollRect
    {
        int activePointer = int.MinValue;
        // v0.6.150: a horizontal slider drag
        // inside this page claims the scroll
        // owner without scrolling (see
        // ScrollFriendlySlider), so no second
        // finger can move the page under it;
        // release only ever clears its own id.
        internal int ActivePointer =>
            activePointer;
        internal void ClaimPointer(int pointerId)
        {
            if (ElandrulaGame.ScrollBeginAccepted(
                    activePointer, pointerId))
            {
                activePointer = pointerId;
                // v0.6.153 audit: claiming the
                // owner did not kill inertia.
                // One finger held on a slider
                // while a second flung the
                // SETTINGS page and lifted:
                // the owner freed, the page
                // kept gliding, and the held
                // finger's horizontal drag
                // claimed a moving page -- the
                // slider rode the content and
                // SetFromPointer read local x,
                // so the volume drifted with
                // the finger held still. A
                // single-finger press already
                // zeroes velocity via
                // OnInitializePotentialDrag;
                // the claim now does too.
                velocity = Vector2.zero;
            }
        }
        internal void ReleasePointer(int pointerId)
        {
            if (activePointer == pointerId)
                activePointer = int.MinValue;
        }
        float staleCheckAt = -1f;
        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void OnApplicationPause(bool pausedApp)
        {
            if (!pausedApp
                && activePointer != int.MinValue)
                staleCheckAt =
                    Time.realtimeSinceStartup + 0.2f;
        }
        void Update()
        {
            if (staleCheckAt < 0f
                || Time.realtimeSinceStartup
                    < staleCheckAt)
                return;
            staleCheckAt = -1f;
            if (!ElandrulaGame.PointerOwnerGoneNow(
                    activePointer))
                return;
            if (EventSystem.current != null)
                base.OnEndDrag(
                    new PointerEventData(
                        EventSystem.current)
                    { pointerId = activePointer });
            activePointer = int.MinValue;
        }
        protected override void OnDisable()
        {
            activePointer = int.MinValue;
            staleCheckAt = -1f;
            base.OnDisable();
        }
        public override void OnInitializePotentialDrag(
            PointerEventData eventData)
        {
            if (!ElandrulaGame.ScrollBeginAccepted(
                    activePointer,
                    eventData.pointerId))
                return;
            base.OnInitializePotentialDrag(eventData);
        }
        public override void OnBeginDrag(
            PointerEventData eventData)
        {
            if (!ElandrulaGame.ScrollBeginAccepted(
                    activePointer,
                    eventData.pointerId))
                return;
            activePointer = eventData.pointerId;
            base.OnBeginDrag(eventData);
        }
        public override void OnDrag(
            PointerEventData eventData)
        {
            if (!ElandrulaGame.ScrollDragAccepted(
                    activePointer,
                    eventData.pointerId))
                return;
            base.OnDrag(eventData);
        }
        public override void OnEndDrag(
            PointerEventData eventData)
        {
            if (!ElandrulaGame.ScrollDragAccepted(
                    activePointer,
                    eventData.pointerId))
                return;
            activePointer = int.MinValue;
            base.OnEndDrag(eventData);
        }
    }

    // v0.1.0: look-back mode as a standalone pure horror game.
    // She does not patrol. She only appears behind you.
    // House, UI and encounter are built in code; textures, audio,
    // intro layers, blood-vein art, book and the placeholder ghost
    // model are the already-checked gen-1 (Inside, Still) assets.
    public class ElandrulaGame : MonoBehaviour
    {
        enum State { Intro, Menu, Playing, Dead, Won }
        State state = State.Intro;
        static bool introPlayed;
        // v0.3.5 phased boot: intro first, scene builds
        // in slices under it; Update idles until done
        bool bootDone, bootMusicPaused;
        // v0.6.2 black-screen fix: intro end must
        // wait for bootDone (device build is slower
        // than the 10s intro); stage label feeds
        // the faint loading line while waiting
        string bootStage = "";

        Transform playerT, camT, ghostT, ghostModel;
        // v0.6.92 audit: frame-start player position,
        // so pickup can sweep the movement segment
        Vector3 prevPlayerPos;
        CharacterController cc;
        Camera cam;
        Light flash;
        float yaw, pitch, velY;
        // v0.6.124 audit: the old carry
        // flag was write-only (reset at
        // run start, never read); removed.
        bool ghostEnabled = true; // v0.1.3 settings toggle
        Text ghostToggleLabel;
        // v0.3.3 pause/settings: choices are promises.
        // Music slider scales only the music layers,
        // sfx slider only effects/ambience, flashlight
        // tier standard = gen-1 values (55 / 0.55).
        float musicVol = 1f, sfxVol = 1f;
        // v0.6.6 flashlight fixed at brighter tier
        // (75, user: locked, no tier choice)
        // v0.6.25 audit: Clamp01(NaN) is NaN, so a
        // damaged stored volume slipped through as
        // NaN slider/label/audio; fall back to 1
        static float CleanVol(float v)
        {
            return float.IsNaN(v) || float.IsInfinity(v)
                ? 1f : Mathf.Clamp01(v);
        }
        // v0.6.175 audit: a slider drag fires
        // the volume setters continuously
        // (100+ calls a second at 144Hz) and
        // both pages' percent labels were
        // re-concatenated and rewritten on
        // every call, even when the integer
        // percent had not moved. Write the
        // label only when the shown percent
        // changes; text and values identical.
        static bool VolLabelNeedsWrite(
            int shownPct, int pct)
        {
            return shownPct != pct;
        }
        // v0.6.85 audit: threshold material writes
        // (held lens emission, breath-mist alpha,
        // door gap shadow) skipped the terminal
        // zero when it landed within 0.01 of the
        // last written value -- at 144Hz the
        // switch-off fade left lensK stuck at
        // 0.00972, a faint lens glow with the
        // lamp off until the next switch-on.
        // Zero is a promise: always write it.
        static bool TerminalWrite(float target,
            float current)
        {
            return Mathf.Abs(target - current) > 0.01f
                || (target == 0f && current != 0f);
        }
        // v0.6.90 audit: the door latch re-armed
        // only past 0.3 rad, so a door opened a
        // crack (0.06-0.3) after a previous
        // close shut again with no latch, thud
        // or echo. Re-arm at the same line the
        // latch fires on; a resting closed door
        // still cannot fire (prevAngle is also
        // below the line).
        static bool LatchRearmed(float angle)
        {
            return angle >= 0.06f;
        }
        // v0.6.136 audit: PuddleStepFlags
        // removed with the retired puddle
        // chain (puddles gone since v0.6.3;
        // the scan only ever walked an
        // empty list).
        // v0.6.91 audit: menu word hotspots ride
        // the FitInParent menu picture (v0.6.45)
        // but kept a fixed canvas-unit size, so
        // below 16:9 (tablet / foldable / split
        // screen) the printed words shrank with
        // the picture while the hotspots did
        // not -- at 4:3 HELP and SETTINGS
        // overlapped by 43 units and the overlap
        // band always hit SETTINGS (built
        // later). Size hotspots as a fraction
        // of the picture (1920x1080 design
        // units) so they scale with it; at 16:9
        // and wider the picture is full height
        // and the size is value-identical.
        static Vector2 MenuWordSpan(Vector2 size)
        {
            return new Vector2(size.x / 1920f,
                size.y / 1080f);
        }
        // v0.6.91 audit: HELP body gained the
        // flashlight and key-pickup lines (12
        // lines, was 10); the repo-link hotspot
        // centre follows the line count (top
        // -16, 50-unit lines) instead of a
        // hand-moved constant drifting from
        // the text again.
        static float HelpRepoCentreY(int lines)
        {
            return -16f - (lines - 0.5f) * 50f;
        }
        // v0.6.85 audit: page-open reset put the
        // scroll position back at the top but
        // left ScrollRect.velocity alive; fling
        // HELP/SETTINGS, close it mid-glide and
        // reopen, and the content slid away from
        // the top on its own (velocity does not
        // decay while the page is hidden).
        static void ResetScroll(ScrollRect sr)
        {
            if (sr == null) return;
            sr.velocity = Vector2.zero;
            sr.verticalNormalizedPosition = 1f;
        }
        // v0.6.111 audit: is a button/slider
        // pointer owner gone (lifted while the
        // app was backgrounded, PointerUp never
        // delivered)? No owner is never gone; a
        // mouse owner (negative id) lives while
        // the button is held; a touch owner
        // lives while its fingerId is still in
        // the held set. Internal so the three
        // UI components above share the exact
        // decision Smoke asserts.
        // v0.6.163 audit: this verdict was
        // dead in the player build -- Smoke
        // asserted it by reflection while
        // PointerOwnerGoneNow below
        // re-implemented the same table
        // inline, so the asserted copy and
        // the shipped copy could drift.
        // Now routes through here with a
        // reused held-id buffer (heldCount
        // bounds the live slice; stale ids
        // past it never match), so the
        // table Smoke checks is the table
        // that ships, allocation-free.
        internal static bool PointerOwnerGone(
            int activePointer, int[] heldFingerIds,
            int heldCount, bool mouseHeld)
        {
            if (activePointer == int.MinValue)
                return false;
            if (activePointer < 0)
                return !mouseHeld;
            if (heldFingerIds != null)
                for (int i = 0;
                    i < heldCount
                    && i < heldFingerIds.Length; i++)
                    if (heldFingerIds[i]
                        == activePointer)
                        return false;
            return true;
        }
        // v0.6.147 audit: hiding a button
        // while a pointer still holds it must
        // suppress that pointer's click (see
        // GuardedButton.OnDisable); no owner
        // (the normal click-then-hide path)
        // suppresses nothing. Internal so
        // GuardedButton shares the exact
        // decision Smoke asserts.
        // v0.6.149: shared by the hide path
        // (v0.6.147) and the stale-owner
        // cleanup (v0.6.111); losing the
        // owner without a PointerUp means
        // any click still queued for that
        // id must be swallowed.
        internal static bool
            OwnerLossSuppressesClick(
                int activePointer)
        {
            return activePointer != int.MinValue;
        }
        // v0.6.162 audit: the owning pointer
        // leaving the button while still
        // held (covered by an overlay,
        // scrolled out from under the
        // finger, slid off) cancels its
        // click -- see
        // GuardedButton.OnPointerExit. No
        // owner (plain hover) and another
        // pointer's exit suppress nothing.
        // Internal so GuardedButton shares
        // the exact decision Smoke asserts.
        internal static bool
            OwnerExitSuppressesClick(
                int activePointer, int pointerId)
        {
            return activePointer != int.MinValue
                && activePointer == pointerId;
        }
        // v0.6.152 audit: the word visual's
        // stale check (v0.6.111) was one-shot:
        // if ANY finger was still down 0.2s
        // after focus regain -- even one
        // resting elsewhere -- the check
        // returned and never re-ran, so a word
        // pressed, backgrounded and released
        // there kept its press glow and 0.97
        // scale (hotspot shrunk with it) until
        // the next press or hide. The button /
        // slider / scroll stale checks judge
        // their own owner, whose PointerUp is
        // still coming; the word judged any
        // pointer, so it alone could spend
        // its check. Verdict: 0 reset now,
        // 1 a pointer is down, defer and
        // re-check, 2 a real mouse hovers the
        // word, keep the glow. Hover only
        // counts with a mouse present: on a
        // touch-only phone mousePosition can
        // sit at the last touch point, which
        // is not a hover.
        internal static int WordStaleVerdict(
            int touchCount, bool mouseHeld,
            bool mousePresent, bool hover)
        {
            if (touchCount > 0 || mouseHeld)
                return 1;
            if (mousePresent && hover)
                return 2;
            return 0;
        }
        // v0.6.174 audit: may this pointer
        // drive a word button's press
        // visual (see WordPressVisual)?
        // Nobody holding it: any pointer
        // (mouse hover included). Held:
        // only the owner. Internal so
        // WordPressVisual shares the
        // exact decision Smoke asserts.
        internal static bool
            WordVisualEventAccepted(
                int activePointer, int pointerId)
        {
            return activePointer == int.MinValue
                || activePointer == pointerId;
        }
        // v0.6.153 audit: is the page still
        // gliding fast enough that a slider
        // tap-set would land on a moving
        // target (see ClaimPointer)? At or
        // under 10 units/s the content is
        // effectively still; NaN/infinity
        // velocity blocks too. Internal so
        // the slider shares the exact
        // decision Smoke asserts.
        internal static bool SliderGlideBlocks(
            float velocityMagnitude)
        {
            return !(velocityMagnitude <= 10f);
        }
        // v0.6.156 audit: has the page moved
        // far enough since the slider press
        // that the slider is no longer where
        // the finger pressed it (see
        // PageMovedSincePress)? At or under
        // 10 units the value shift is under
        // ~0.015; NaN/infinity blocks too.
        // Internal so the slider shares the
        // exact decision Smoke asserts.
        internal static bool SliderPageMovedBlocks(
            float displacement)
        {
            return !(displacement <= 10f);
        }
        // v0.6.168 audit: slider position ->
        // value by the real handle-centre
        // travel. ugui Slider.UpdateVisuals
        // anchors the handle at x = value
        // inside the HandleArea, which
        // MakeSettingSlider insets 24 each
        // side, so the centre sits at
        // 24 + value * (width - 48) from the
        // slider's left edge -- the inset is
        // 24, not the 48 (inset + handle
        // half-width) v0.6.32 mapped by.
        // That map agreed only at 0/50/100%:
        // a tap on the handle centre at 25%
        // on the 760-wide settings slider
        // rewrote 25% to ~23.2%, and a drag
        // ran the handle ~1.07x the finger.
        // Returns -1 for a damaged width /
        // position (caller keeps the value);
        // past either end clamps like the
        // old map. Internal so the slider
        // shares the exact decision Smoke
        // asserts.
        internal static float SliderValueFromLocalX(
            float localX, float xMin, float width)
        {
            float travel = width - 48f;
            if (!(travel > 0f)
                || float.IsNaN(localX)
                || float.IsNaN(xMin))
                return -1f;
            return Mathf.Clamp01(
                (localX - xMin - 24f) / travel);
        }
        // v0.6.163: reused held-id slice for
        // PointerOwnerGone (see there); grows
        // only if a device ever reports more
        // simultaneous touches than it holds.
        static int[] heldFingerBuf = new int[16];
        internal static bool PointerOwnerGoneNow(
            int activePointer)
        {
            int n = Input.touchCount;
            if (n > heldFingerBuf.Length)
                heldFingerBuf = new int[n];
            for (int i = 0; i < n; i++)
                heldFingerBuf[i] =
                    Input.GetTouch(i).fingerId;
            return PointerOwnerGone(activePointer,
                heldFingerBuf, n,
                Input.GetMouseButton(0));
        }
        // v0.6.117 audit: scroll ownership
        // verdicts (see GuardedScrollRect).
        // Begin/initialize accept when nobody
        // owns the scroll or the owner itself
        // re-enters; drag/end accept only the
        // owner, so a rejected second finger
        // cannot move or end the first
        // finger's drag, and its leftover drag
        // events after the owner lifts do not
        // resurrect a drag nobody began.
        internal static bool ScrollBeginAccepted(
            int activePointer, int pointerId)
        {
            return activePointer == int.MinValue
                || activePointer == pointerId;
        }
        internal static bool ScrollDragAccepted(
            int activePointer, int pointerId)
        {
            return activePointer != int.MinValue
                && activePointer == pointerId;
        }
        // v0.6.88 audit: seen veins pulse at
        // alpha 0.92 x (0.82..1.0), but escape
        // reset veinFadeK to 1, so escaping at
        // the pulse trough made the blood jump
        // brighter (0.754 -> ~0.92) before the
        // 0.3s withdrawal fade. Start the fade
        // from the current alpha instead.
        static float VeinFadeStart(float alpha)
        {
            return Mathf.Clamp01(alpha / 0.92f);
        }
        // v0.6.93 audit: spawn clearance checks
        // waist / skirt / head spheres (skirt
        // added v0.6.71), but the seen glide
        // candidate only rechecked waist + head,
        // so her skirt could glide into a wall
        // corner the spawn check would have
        // rejected. One shared table + check for
        // both paths; heights/radii unchanged.
        // v0.6.98 audit: the head sphere sat at
        // y=1.75 r=0.38, top 2.13, but every
        // door lintel's underside is 2.05 (door
        // opening, panel and her own height are
        // all 2.05) with its collider kept, so
        // a candidate centred in a doorway
        // always intersected the lintel box
        // (centre-to-box 0.30 < 0.38) and she
        // could never stand in a doorway -- the
        // exact spot a look-back after leaving
        // a room should find her; the glide
        // through a doorway was blocked the
        // same way. Centre 1.66 puts the top at
        // 2.04, 1cm under the lintel; radius
        // (horizontal clearance) unchanged.
        static readonly float[][] GhostClearSpheres =
        {
            new float[] { 1.1f, 0.45f },
            new float[] { 0.46f, 0.42f },
            new float[] { 1.66f, 0.38f },
        };
        static bool GhostPosClear(Vector3 pos)
        {
            foreach (var s in GhostClearSpheres)
                if (Physics.CheckSphere(
                        pos + Vector3.up * s[0], s[1],
                        ~0, QueryTriggerInteraction.Ignore))
                    return false;
            return true;
        }
        // v0.6.93 audit: knob turn was hard-coded
        // Euler(0,0,turn), which is the panel
        // normal only for horizontal doors. A
        // vertical door's panel runs along Z and
        // its normal is X, so the knob texture
        // tumbled around Z instead of turning on
        // its stem. Pick the axis by orientation;
        // angle and mirror sign unchanged.
        static Vector3 KnobTurnEuler(bool horiz,
            float turn)
        {
            return horiz
                ? new Vector3(0f, 0f, turn)
                : new Vector3(turn, 0f, 0f);
        }
        // v0.6.94 audit: steady-state writes ran
        // every frame -- RefreshInteract rewrote
        // the same prompt label (uGUI text dirty
        // + relayout at 144Hz standing at a
        // door), the intro loading line rewrote
        // its text, and vignette/chroma/FOV were
        // assigned their already-reached target
        // every frame (v0.6.58 change-only rule,
        // these spots missed it). Write on
        // change only; values/timing unchanged.
        static bool TextNeedsWrite(string cur,
            string next)
        {
            return cur != next;
        }
        static bool ValueNeedsWrite(float cur,
            float next)
        {
            return cur != next;
        }
        // v0.6.106 audit: the slow sines (menu
        // sway/breath/face light/fog, pipe-flow
        // swell, stare FOV breathing, her breath
        // scale) still read Sin(Time.time * k)
        // unwrapped; v0.6.55 wrapped the fast
        // phases for exactly this, but a menu
        // left overnight (Time.time ~86400, float
        // ULP ~0.0078, same order as a 144Hz
        // frame step) quantizes these into
        // visible steps. Every such k is a
        // multiple of 0.01, so one accumulated
        // phase wrapped at 200pi keeps every
        // sine continuous across the wrap
        // (k * 200pi is a multiple of 2pi).
        // Seeded from Time.time on the first
        // frame, then scaled dt (pause freezes
        // it exactly like Time.time did).
        static float SlowPhaseNext(float cur,
            float dt)
        {
            return Mathf.Repeat(cur
                + Mathf.Max(0f, dt),
                Mathf.PI * 200f);
        }
        // v0.6.106 audit: player yaw, camera
        // pitch, bob height and the held torch
        // transform were rewritten every frame
        // even standing perfectly still (doors
        // and knobs got change-only writes in
        // v0.6.61, these missed it) -- dirty
        // propagation + matrix recompute at
        // 144Hz in the commonest pose. Compare
        // against the live transform (no cached
        // copy, so menu sway / run-start resets
        // can never be mistaken for written).
        static bool VecNeedsWrite(Vector3 cur,
            Vector3 next)
        {
            return cur != next;
        }
        static bool QuatNeedsWrite(Quaternion cur,
            Quaternion next)
        {
            return cur != next;
        }
        // v0.6.142 audit: the intro loop wrote
        // SetActive / anchoredPosition /
        // localScale / localRotation and every
        // layer colour unconditionally each
        // frame of its 10s run, including the
        // settled tail where every value is
        // constant (xun group fixed after
        // t>=4.85 + cu full, tu group after
        // t>=5.3 + cu full, fadeOp 0 after
        // t>=6.7, finalOp 0 after t>=9.7,
        // bg alpha 1 until the fade) -- canvas
        // dirty + matrix recompute at 144Hz
        // for a still picture, the exact
        // v0.6.58/106 change-only family.
        // Same exact-!= rule as the writers
        // above; timeline/easing values are
        // untouched.
        static bool ColorNeedsWrite(Color cur,
            Color next)
        {
            return cur != next;
        }
        // v0.6.144 audit: the post-escape vein
        // fade rewrote all 8 vein image colours
        // every frame unconditionally. While
        // fading the alpha changes per frame
        // and the write is needed, but pausing
        // right after an escape froze dt at 0
        // and veinFadeK with it, so the same
        // colour was rewritten at 144Hz for
        // the whole pause behind the opaque
        // panel (camera off) -- the one pause
        // surface that missed the v0.6.94/142
        // change-only rule. Colour factored
        // out value-identical; the writer now
        // compares against the live colour.
        static Color VeinFadeColor(float k)
        {
            return new Color(0.72f, 0.03f, 0.03f,
                0.92f * Mathf.Max(0f, k));
        }
        // v0.6.146 audit: encounter steady-state
        // writes. The escape scream fade wrote
        // pitch/volume unconditionally in the
        // main Update -- pausing right after an
        // escape froze dt at 0 and fk2 with it,
        // so the same pitch/volume were
        // rewritten at 144Hz for the whole
        // pause (source paused, inaudible), the
        // twin of the v0.6.144 vein colour.
        // Her facing, the scream source spot
        // and the vein image sizes were likewise
        // written every encounter frame even
        // when the player stood still, the
        // glide had ended and the stare (hence
        // creep/size) was frozen through the
        // forced lock and side-timer stretch.
        // Values factored out identical; every
        // writer now compares against the live
        // value, so a moving/fading/staring
        // frame writes exactly as before.
        static float ScreamFadePitch(float fk)
        {
            return Mathf.Lerp(1f, 0.55f, fk);
        }
        static float ScreamFadeVolume(
            float sfxVol, float fk)
        {
            return sfxVol * (1f - fk);
        }
        static Vector2 VeinSize(int i, float creep)
        {
            float w0 = i < 4 ? 820f : 900f;
            float h0 = i < 4 ? 600f : 520f;
            float g = 1f + creep * 0.4f;
            return new Vector2(w0 * g, h0 * g);
        }
        static bool ActiveNeedsWrite(bool cur,
            bool next)
        {
            return cur != next;
        }
        // v0.6.109 audit: the flashlight sway
        // spring (42/9.5) only approaches zero
        // asymptotically, so after a head turn
        // flashSway kept changing by ~0.001deg
        // forever and flashT.localRotation was
        // rewritten (dirty + matrix recompute)
        // every frame standing still -- the
        // v0.6.106 steady-transform pass missed
        // the beam transform itself, and the
        // held torch rode the same tail. Snap
        // sway+velocity to zero inside an
        // invisible epsilon (future amplitude
        // ~0.0015deg); spring/impulse/clamp/bob
        // values unchanged.
        static bool SwaySettled(Vector2 sway,
            Vector2 vel)
        {
            return sway.sqrMagnitude
                    < 0.001f * 0.001f
                && vel.sqrMagnitude
                    < 0.01f * 0.01f;
        }
        // v0.6.109 audit: the Playing branch
        // fetched GraphicsSettings
        // .currentRenderPipeline (native call
        // + cast) every frame just to wait for
        // a render-scale step that fires at
        // most once per 1.2s/4s of sustained
        // fps. Decide first, fetch only on a
        // due step; thresholds/floor/ceiling
        // unchanged, and a null asset still
        // leaves the timers unreset.
        static int RenderScaleStep(float lowFor,
            float highFor, float scale)
        {
            if (lowFor > 1.2f && scale > 0.70f)
                return -1;
            if (highFor > 4f && scale < 1f)
                return 1;
            return 0;
        }
        // v0.6.95 audit: seen admission checked
        // face-on-screen + line of sight but
        // not distance, and the dist>11 escape
        // test sits after the seen block.
        // Running unseen past 11m and turning
        // back fired veins / thud / stinger /
        // lock-on / sputter, then the escape
        // test ended the encounter and hid her
        // the same frame -- full jumpscare,
        // ghost never rendered. Admission now
        // shares the 11m escape line; inside
        // it every seen value is unchanged.
        static bool SeenAdmitted(bool onScreen,
            bool los, float dist)
        {
            return onScreen && los && dist <= 11f;
        }
        // v0.6.98 audit: the win line was tested
        // after UpdateLookBack, so backing out
        // of the exit facing her with the full
        // deposit, the frame that crossed
        // z=-37.0 could still Die first (stare
        // reaching 2.2s, or proximity) and the
        // run settled as death with the player
        // already through the doorway -- v0.6.76
        // stepping through settles at once.
        // The test now runs before the encounter
        // update; values unchanged.
        static bool WinReached(int deposited,
            float z, float x)
        {
            return deposited >= BooksTotal
                && z < -37.0f
                && Mathf.Abs(x) < 1.3f;
        }
        // v0.6.99 audit: the seen glide target
        // adv came from elapsed time and only
        // the endpoint was clearance-checked.
        // Blocked by a wall corner she stood
        // still while adv kept growing, then
        // jumped the whole banked distance
        // (up to 0.3m) in one frame through
        // the corner that had blocked her.
        // Cap each frame's advance at the
        // glide rate; total / direction /
        // 0.95m floor unchanged.
        static float GlideAdvance(float current,
            float target, float dt)
        {
            return Mathf.Min(target,
                current + 0.3f * Mathf.Max(0f, dt));
        }
        // v0.6.99 audit: vein pulse phase was
        // Sin(Time.time * beatHz) with beatHz
        // rising 0.9 -> 1.8 as the stare
        // deepens, so the phase rate carried
        // a Time.time * d(beatHz)/dt term --
        // minutes into a session the pulse
        // flickered frame to frame instead
        // of beating. Phase now accumulates
        // dt * beatHz; waveform unchanged.
        static float VeinPulse(float phase)
        {
            return 0.82f + 0.18f * Mathf.Pow(
                0.5f + 0.5f * Mathf.Sin(phase), 2f);
        }
        // v0.6.100 audit: the joystick knob
        // visual lerps exponentially (16/s)
        // toward joyVec, so after release it
        // only approached zero and never
        // landed, and HandleInput rewrote
        // anchoredPosition every frame --
        // HUD layout dirtied 144x/s standing
        // still. Snap inside 0.0005 (knob
        // offset under 0.03 units, invisible)
        // and write the position on change
        // only; follow rate/travel unchanged.
        static Vector2 KnobVecNext(Vector2 cur,
            Vector2 target, float dt)
        {
            float kk = 1f - Mathf.Exp(
                -16f * Mathf.Max(0f, dt));
            Vector2 next = Vector2.Lerp(
                cur, target, kk);
            return (next - target).sqrMagnitude
                    < 0.0005f * 0.0005f
                ? target : next;
        }
        // v0.6.100 audit: the door creak loop
        // volume lerped exponentially toward
        // want and never landed, and volume +
        // pitch were written every frame even
        // with every door still (the reverb
        // decayTime writes had the same
        // steady-state hole, now change-only
        // via ValueNeedsWrite). Snap inside
        // 0.001 (inaudible) and write on
        // change only; curve/pitch unchanged.
        static float CreakVolumeNext(float cur,
            float want, float dt)
        {
            float next = Mathf.Lerp(cur, want,
                1f - Mathf.Exp(
                    -10f * Mathf.Max(0f, dt)));
            return Mathf.Abs(next - want) < 0.001f
                ? want : next;
        }
        // v0.6.103 audit: v0.6.100 snapped the
        // knob visual, but joyVec itself -- the
        // vector that actually moves the player
        // -- was the same asymptotic exponential
        // lerp (8.5/s starting, 11/s stopping),
        // only zeroed below 0.004 against a zero
        // target. Holding a steady deflection it
        // never landed on the held vector, so
        // the wish velocity and cc.Move step
        // micro-adjusted every frame forever.
        // Snap inside 0.0005 (speed error under
        // 0.0014 m/s, invisible); rates, dead
        // zone and response curve unchanged, and
        // the old zero-target <0.004 cutoff is
        // kept exactly.
        static Vector2 JoyVecNext(Vector2 cur,
            Vector2 target, float dt)
        {
            float sharp = target.magnitude
                    > cur.magnitude ? 8.5f : 11f;
            float k = 1f - Mathf.Exp(
                -sharp * Mathf.Max(0f, dt));
            Vector2 next = Vector2.Lerp(
                cur, target, k);
            if (target == Vector2.zero
                && next.magnitude < 0.004f)
                return Vector2.zero;
            return (next - target).sqrMagnitude
                    < 0.0005f * 0.0005f
                ? target : next;
        }
        // v0.6.103 audit: v0.6.100 made the
        // creak loop and reverb writes
        // change-only, but the other seven
        // loop layers (breath, heart, music,
        // music-low, ambience, drip, pipe
        // flow) still wrote volume every
        // frame -- MoveTowards lands exactly,
        // then the reached value was rewritten
        // 144x/s standing still; breath/heart
        // pitch and the breath low-pass cutoff
        // rode along. One landing helper for
        // every loop level, written on change
        // only (ValueNeedsWrite); targets,
        // rates and pitch curves unchanged.
        static float LoopLevelNext(float cur,
            float target, float step)
        {
            return Mathf.MoveTowards(cur, target,
                Mathf.Max(0f, step));
        }
        // v0.6.132 audit: a live loop only needs
        // its voice while it is audible now
        // (volume > 0, incl. the decay tail) or
        // about to be (target > 0, volume climbs
        // from 0 on the unchanged curve). Both
        // exactly 0 = stop the voice instead of
        // decoding silence all session.
        static bool SilentLoopShouldPlay(
            float target, float volume)
        {
            return target > 0f || volume > 0f;
        }
        // v0.6.132 audit: apply the gate after the
        // volume writer. Never Play/Stop while
        // paused: SetEventSourcesPaused froze
        // the source, Play would sound through
        // the pause panel and Stop would lose
        // the resume state; on resume the decay
        // reaches 0 and the gate stops it then.
        void GateSilentLoop(AudioSource src,
            float target)
        {
            if (src == null || paused) return;
            bool want = SilentLoopShouldPlay(
                target, src.volume);
            if (want && !src.isPlaying
                && src.clip != null)
                src.Play();
            else if (!want && src.isPlaying)
                src.Stop();
        }
        // v0.6.134 audit: music bed silent gate
        // (see design card). introHeld is the
        // bootMusicPaused hold: the intro owns
        // the resume, the gate never plays over
        // it and never stops the held source
        // either (Stop would clear the pause
        // ResumeIntroMusic expects to lift --
        // with the slider at 0 the first
        // post-intro gate stops it instead).
        static bool MusicLoopShouldPlay(
            float target, float volume,
            bool introHeld)
        {
            return !introHeld
                && SilentLoopShouldPlay(
                    target, volume);
        }
        // v0.6.167 audit: the one music bed
        // never breaks or restarts between
        // menu and game (v0.6.34, one shared
        // source), but the death/win Restart
        // route reloads the scene, so the
        // bed died with the old scene and
        // the new source started the track
        // from sample 0 after the boot
        // cover -- the pause-to-menu route
        // kept it playing through, the
        // Restart route broke and rewound
        // it. Restart now captures the
        // playback position (static, like
        // introPlayed/flashOn/screamSegIdx)
        // and the gate seeks the new source
        // to where the track would have
        // reached had it kept playing under
        // the cover. A stopped bed (slider
        // 0) captures nothing and starts
        // from 0 on both routes, exactly as
        // before; cold start has no capture.
        static int MusicResumeSamples(
            int captured, float elapsedSec,
            int frequency, int totalSamples)
        {
            if (captured < 0 || frequency <= 0
                || totalSamples <= 0)
                return -1;
            long advance = elapsedSec > 0f
                ? (long)(elapsedSec * frequency)
                : 0L;
            return (int)((captured + advance)
                % totalSamples);
        }
        void GateMusicLoop(float target)
        {
            if (musicSrc == null
                || bootMusicPaused) return;
            bool want = MusicLoopShouldPlay(
                target, musicSrc.volume,
                bootMusicPaused);
            if (want && !musicSrc.isPlaying
                && musicSrc.clip != null)
            {
                musicSrc.Play();
                if (musicResumeSamples >= 0)
                {
                    int seek = MusicResumeSamples(
                        musicResumeSamples,
                        Time.realtimeSinceStartup
                            - musicResumeAt,
                        musicSrc.clip.frequency,
                        musicSrc.clip.samples);
                    musicResumeSamples = -1;
                    if (seek > 0)
                        musicSrc.timeSamples = seek;
                }
            }
            else if (!want && musicSrc.isPlaying)
                musicSrc.Stop();
        }
        // v0.6.135 audit: live one-shot silent
        // gate (see design card). Every live
        // one-shot source carries sfxVol in its
        // volume, so at slider 0 the start is
        // pure silent decode; skip it. Unlike
        // loops there is no later restart: an
        // event that fell in the muted window
        // does not replay its tail when the
        // slider comes back up.
        static bool SilentOneShotAllowed(
            float sfxVolume)
        {
            return sfxVolume > 0f;
        }
        // v0.6.138 audit: the breath-mist
        // particle system was Play()ed at
        // build and never stopped anywhere.
        // It only emits while mistLive
        // (playing, unpaused, no encounter);
        // in menu / pause / death / win /
        // encounter Update cleared the
        // particles but the system itself
        // kept simulating at 0 particles all
        // session. Same gate the beam dust
        // took in v0.6.81: play only while
        // live, stop+clear otherwise (the
        // clear is the same frame the old
        // Clear() ran, timer hold below is
        // untouched, so the first puff after
        // resume lands exactly as before).
        static bool BreathMistShouldPlay(
            bool mistLive)
        {
            return mistLive;
        }
        // v0.6.102 audit: the sfx slider only
        // Min-capped the breath/heart/creak
        // loop levels, so raising it in pause
        // left them at the old level after
        // resume (breath climbs back at
        // 0.25/s, over a second while she is
        // seen) and lowering it still tailed
        // through the Update writer. Rescale
        // the current level by the slider
        // ratio, cap kept; from a near-zero
        // old value there is no ratio, so cap
        // only and let the writer climb.
        // Targets/rates/caps unchanged.
        static float LoopVolumeRescaled(float cur,
            float oldVol, float newVol, float capK)
        {
            float cap = capK * newVol;
            if (oldVol <= 0.001f)
                return Mathf.Min(cur, cap);
            return Mathf.Min(cur * newVol / oldVol,
                cap);
        }
        // v0.6.96 audit: half-open air sway
        // (v0.2.6) required |angle-target|<0.01
        // with angle in 0.26..1.22, but target
        // only ever takes 0 / 1.75, so settled
        // was unreachable and the sway never
        // fired. A door actually rests half-open
        // only when the anti-clip hold stops it
        // mid-swing (vel zeroed, angle parked);
        // judge rest by angle + stillness.
        // Amplitude / period / interval below
        // are unchanged.
        static bool DoorSwaySettled(float angle,
            float vel, bool playing, bool paused)
        {
            return playing && !paused
                && angle > 0.26f && angle < 1.22f
                && Mathf.Abs(vel) <= 0.02f;
        }
        // v0.6.96 audit: locked-door rattle read
        // Sin(global shakePhase), whose phase is
        // unrelated to the press, so the panel
        // snapped up to 0.05 rad (~2.9deg) on
        // the first frame before decaying.
        // Anchor the phase at the press; rate,
        // amplitude and decay unchanged.
        static float DoorShakeOffset(float left,
            float phaseDelta)
        {
            return Mathf.Sin(phaseDelta) * 0.05f
                * Mathf.Max(0f, left / 0.55f);
        }
        // v0.6.101 audit: shake/sway offsets
        // were added to the pivot rotation
        // after the anti-clip swing check, so
        // a locked panel rattled straight
        // into a player standing against it
        // (tip travel ~5.5cm, capsule surface
        // already touching). Cap the visual
        // offset by the clearance left:
        // panelDist is centre-to-panel-
        // centreline, contact is 0.36 (capsule
        // 0.32 + panel half-thickness 0.04).
        // At normal interact distance
        // (panelDist >= 0.44) the cap exceeds
        // the full 0.05 shake, so rate /
        // amplitude / sway are unchanged;
        // only a panel already against the
        // player stops turning into them.
        // v0.6.104 audit: the contact distance
        // missed the CharacterController
        // skinWidth (0.08, never set explicitly):
        // pressed against a panel the centre
        // sits 0.44m from the panel centreline
        // (0.32 radius + 0.08 skin + 0.04 half-
        // thickness, the same 0.44 the swing
        // anti-clip check uses), so the cap
        // allowed the full 0.05 shake straight
        // into the capsule and the next cc.Move
        // had to depenetrate. Contact is 0.44;
        // full shake returns at 0.495m (ordinary
        // leaf) / 0.4675m (exit leaf).
        static float DoorOffsetCapped(float offset,
            float panelDist, bool exit)
        {
            float leafLen = exit ? 0.55f : 1.1f;
            float cap = Mathf.Max(0f,
                (panelDist - 0.44f) / leafLen);
            return Mathf.Clamp(offset, -cap, cap);
        }
        // v0.6.104 audit: fast-swipe escape read
        // the unsigned swipe speed, so whipping
        // back TOWARD her from the 55-85deg
        // side band escaped on the first frame
        // (ang still >55, speed >170) -- she
        // vanished while the player turned to
        // face her; the side timer accumulated
        // the same way on a slow turn back, and
        // the adsorption weakening fired on a
        // toward-whip too. Signed away rate:
        // turning toward her face counts
        // negative, turning away positive, and
        // on an already-centred axis either
        // direction moves away (absolute value).
        // Thresholds (55/75/85deg, 170deg/s,
        // 1.2s side, 25% pull) unchanged.
        // v0.6.110 audit: the per-axis rates
        // were combined with Max, so in the
        // side band (yaw offset ~70deg, pitch
        // offset ~0) a vertical flick read
        // the centred pitch axis at absolute
        // value and counted as >170deg/s
        // away -- ang still >55, the escape
        // fired and she vanished while the
        // view never turned away from her.
        // A diagonal flick was the mirror
        // error (130+130 combined ~184 read
        // as 130, no escape, no pull
        // weakening). Weight each axis by
        // its share of the offset vector:
        // the net rate at which the offset
        // angle itself grows. Pure-axis
        // flicks aligned with the offset are
        // value-identical; dead-centre
        // (offset under 0.5deg) any direction
        // moves away, as before.
        static float AwayRate(float yawRate,
            float pitchRate, float yawToTarget,
            float pitchToTarget)
        {
            float awayYaw = Mathf.Abs(yawToTarget)
                    < 0.5f
                ? Mathf.Abs(yawRate)
                : -Mathf.Sign(yawToTarget) * yawRate;
            float awayPitch = Mathf.Abs(pitchToTarget)
                    < 0.5f
                ? Mathf.Abs(pitchRate)
                : -Mathf.Sign(pitchToTarget)
                    * pitchRate;
            float mag = Mathf.Sqrt(
                yawToTarget * yawToTarget
                + pitchToTarget * pitchToTarget);
            if (mag < 0.5f)
                return Mathf.Max(
                    Mathf.Abs(yawRate),
                    Mathf.Abs(pitchRate));
            return (Mathf.Abs(yawToTarget)
                    * awayYaw
                + Mathf.Abs(pitchToTarget)
                    * awayPitch) / mag;
        }
        // v0.6.104: mirror of AwayRate for the
        // side timer -- how fast the player is
        // turning back toward her face on
        // either offset axis (a centred axis
        // contributes nothing). The timer
        // holds while this beats the away rate.
        // v0.6.110: same offset weighting as
        // AwayRate, so the hold verdict reads
        // the net turn, not the faster axis.
        static float TowardRate(float yawRate,
            float pitchRate, float yawToTarget,
            float pitchToTarget)
        {
            float towardYaw = Mathf.Abs(yawToTarget)
                    < 0.5f
                ? 0f
                : Mathf.Sign(yawToTarget) * yawRate;
            float towardPitch =
                Mathf.Abs(pitchToTarget) < 0.5f
                ? 0f
                : Mathf.Sign(pitchToTarget)
                    * pitchRate;
            float mag = Mathf.Sqrt(
                yawToTarget * yawToTarget
                + pitchToTarget * pitchToTarget);
            if (mag < 0.5f) return 0f;
            return (Mathf.Abs(yawToTarget)
                    * towardYaw
                + Mathf.Abs(pitchToTarget)
                    * towardPitch) / mag;
        }
        // v0.6.113 audit: lbAwaySpeed kept the
        // decaying peak of a fast swipe even
        // after the player reversed and was
        // actively turning back toward her --
        // the side timer already held on that
        // reversal (toward beats away), but
        // the escape branch still fired on the
        // stale peak for ~0.1s, so she vanished
        // while being looked back at, and the
        // adsorption pull stayed cut to 25%.
        // A net turn toward her drops the peak
        // to the current away rate; a stopped
        // swipe (both rates zero) keeps the
        // decaying tail exactly as before.
        static float AwaySpeedNext(float prev,
            float awayNow, float towardNow,
            float dt)
        {
            if (towardNow > 0f
                && towardNow > awayNow)
                return Mathf.Max(0f, awayNow);
            return Mathf.Max(awayNow,
                prev * Mathf.Exp(-6f * dt));
        }
        // v0.6.101 audit: occlusion treated
        // any wall crossing within 0.648m of
        // a door centre as open once the door
        // passed 0.35 rad, but the gap half-
        // width is 0.575m and at 0.36 rad the
        // leaf still covers most of it (tip
        // along-wall ~+0.48m) -- prompts,
        // pickups and sound passed through a
        // barely-open panel and through wall
        // beside an open doorway, and a leaf
        // swung into a corridor never counted
        // at all. Judge the real leaf segment
        // (hinge 0.55m from centre, ordinary
        // leaf 1.1m, exit leaves 0.55m each)
        // against the tested line. Endpoint
        // grazes (t outside 0.02..0.98) do
        // not count, so a door's own centre
        // never blocks itself.
        static bool SegmentCrossesXZ(Vector2 a,
            Vector2 b, Vector2 c, Vector2 e)
        {
            Vector2 d = b - a;
            Vector2 f = e - c;
            float den = d.x * f.y - d.y * f.x;
            Vector2 ca = c - a;
            if (Mathf.Abs(den) < 0.000001f)
            {
                // parallel: only a collinear
                // overlap of the interiors counts
                if (Mathf.Abs(ca.x * d.y
                        - ca.y * d.x) > 0.0001f)
                    return false;
                float lenSq = d.sqrMagnitude;
                if (lenSq < 0.000001f) return false;
                float t0 = Vector2.Dot(ca, d) / lenSq;
                float t1 = Vector2.Dot(e - a, d)
                    / lenSq;
                float lo = Mathf.Min(t0, t1);
                float hi = Mathf.Max(t0, t1);
                return hi > 0.02f && lo < 0.98f
                    && hi - lo > 0.0001f;
            }
            float t = (ca.x * f.y - ca.y * f.x) / den;
            float u = (ca.x * d.y - ca.y * d.x) / den;
            return t > 0.02f && t < 0.98f
                && u >= 0f && u <= 1f;
        }
        static bool DoorLineBlocked(Vector2 a,
            Vector2 b, Vector2 pos, bool horiz,
            float angle, bool exit)
        {
            // leaf direction in XZ, matching
            // LeafDist: yaw +angle about Y
            float cs = Mathf.Cos(angle);
            float sn = Mathf.Sin(angle);
            Vector2 hinge1 = horiz
                ? pos + new Vector2(-0.55f, 0f)
                : pos + new Vector2(0f, -0.55f);
            Vector2 dir1 = horiz
                ? new Vector2(cs, -sn)
                : new Vector2(sn, cs);
            float len1 = exit ? 0.55f : 1.1f;
            if (SegmentCrossesXZ(a, b, hinge1,
                    hinge1 + dir1 * len1))
                return true;
            if (!exit) return false;
            Vector2 hinge2 = horiz
                ? pos + new Vector2(0.55f, 0f)
                : pos + new Vector2(0f, 0.55f);
            Vector2 dir2 = horiz
                ? new Vector2(-cs, -sn)
                : new Vector2(sn, -cs);
            return SegmentCrossesXZ(a, b, hinge2,
                hinge2 + dir2 * 0.55f);
        }
        // v0.6.97 audit: the slider handle was
        // sized 48x48 via sizeDelta, but Unity
        // Slider rewrites the handle anchors to
        // a horizontal point with full vertical
        // span of the 48-tall HandleArea, so
        // the handle actually rendered 48 wide
        // x 96 tall -- not the round-ish 48x48
        // in the design note, and poking 16
        // units past the 64-tall slider row on
        // both sides. sizeDelta.y must be 0;
        // the full-height anchor supplies 48.
        // Travel / fill / value mapping are
        // unchanged.
        static Vector2 SliderHandleSizeDelta()
        {
            return new Vector2(48f, 0f);
        }
        // v0.6.97 audit: the intro loading line
        // shows the boot stage, but the restart
        // cover line (bootLoadText, shown when
        // a death/win restart skips the intro)
        // was the static text written at
        // BuildUI and never followed bootStage,
        // so the whole rebuild read as one
        // stageless line that looked hung. One
        // label for both covers; an empty
        // stage leaves no trailing space.
        static string BootLoadLabel(string stage)
        {
            return string.IsNullOrEmpty(stage)
                ? "正在打开地窖…"
                : "正在打开地窖… " + stage;
        }
        // v0.6.86 audit: v0.6.58 stopped the
        // camera rendering behind the opaque
        // menu picture / intro / boot cover,
        // but pause and the end screen were
        // missed -- the pause panel is solid
        // black and the end sheet is opaque
        // once its fade lands, yet the camera
        // kept rendering the whole cellar +
        // post at full refresh behind both,
        // not one pixel of it visible. The
        // camera only earns its frame while
        // playing with no opaque overlay up;
        // the AudioListener is a separate
        // component and menu already proved
        // overlay UI displays with no camera.
        static bool OverlayCamEnabled(
            bool opaqueOverlay, bool playing)
        {
            return playing && !opaqueOverlay;
        }
        // v0.6.89 audit: adoption (a finger
        // held through the PLAY fade / focus
        // loss, v0.6.3) skipped the two
        // guards the Began path has. Same-side
        // role already owned: v0.6.53 made a
        // Began finger dead until lift, but an
        // unadopted second finger stayed
        // unregistered and was adopted the
        // frame the owner lifted, joyRaw
        // jumping to wherever it rested (full
        // deflection from a corner), or it
        // slid across and stole look. Over a
        // button: v0.6.8 made a Began-on-button
        // finger dead, but adoption only
        // deferred while overUI, so a finger
        // held on the flash/interact/gear spot
        // through the fade (HUD inactive at
        // StartGameNow cleanup, never
        // registered) became look/joy the
        // moment it slid off the button.
        // Verdict: 0 adopt as joystick,
        // 1 adopt as look, 2 dead until lift.
        static int AdoptVerdict(bool leftSide,
            bool joyFree, bool lookFree,
            bool overButton)
        {
            if (overButton) return 2;
            if (leftSide) return joyFree ? 0 : 2;
            return lookFree ? 1 : 2;
        }
        // v0.6.158 audit: Quit got a transition
        // guard in v0.6.56 (the menu layer stays
        // up through the PLAY fade-out and the
        // back-to-menu fade-in, and the black
        // sheet has raycastTarget=false, so it
        // never blocks taps), but HELP /
        // SETTINGS / the menu ghost toggle on
        // the same layer did not. A blind tap
        // on the ghost corner during either
        // fade toggled her and persisted it;
        // HELP/SETTINGS tapped during the
        // back-to-menu fade-in opened and
        // stayed open over the menu (only the
        // PLAY fade-out half was ever hidden
        // by StartGameNow). All four menu
        // callbacks share the one verdict;
        // the settings ghost toggle is a
        // visible operation and stays
        // unguarded (pause: v0.6.159).
        static bool MenuTapAllowed(bool starting,
            bool restarting)
        {
            return !starting && !restarting;
        }
        // v0.6.177 audit: the HELP/SETTINGS
        // Back word and the menu Quit word
        // share the same corner (Back anchor
        // 0.09/0.09 size 320x110, Quit anchor
        // ~0.081/0.120 size 340x170 -- near
        // total overlap at 16:9), and Back
        // closes its page instantly with no
        // fade or transition guard. A double
        // tap on Back (habit or touch bounce)
        // closed the page with the first tap
        // and landed the second on Quit,
        // exiting the app the player only
        // meant to leave the page; the back
        // key closing the page then a quick
        // Quit tap did the same. Every other
        // instant toggle double-taps onto
        // itself (ghost/flash net zero,
        // continue lands on the joystick
        // area, HELP/SETTINGS land on their
        // own panel) -- Back -> Quit was the
        // one destructive hand-off. Closing
        // HELP/SETTINGS arms a short guard
        // only Quit checks; PLAY/HELP/
        // SETTINGS/ghost and the back-key
        // menu exit are unchanged.
        internal static bool QuitTapAllowed(
            float now, float guardUntil)
        {
            return !(now < guardUntil);
        }
        // v0.6.159 audit: the pause layer had
        // the same hole v0.6.158 closed on the
        // menu layer. Tapping back-to-menu in
        // pause sets restartTransition at once
        // and fades the black sheet in over
        // 0.35s (raycastTarget=false, so it
        // never blocks taps), but the pause
        // page only hides at the end of the
        // fade. Continue / back-to-menu were
        // guarded; the ghost toggle and the
        // music/sfx sliders were not, so a
        // blind tap during the fade toggled
        // her and persisted it, and a slider
        // drag held by one finger while a
        // second tapped back-to-menu kept
        // changing the volume blind under the
        // sheet. Leaving-page controls are
        // dead; normal pause/settings use
        // (no transition) is value-identical.
        static bool PauseControlAllowed(
            bool restarting)
        {
            return !restarting;
        }
        // v0.6.161 audit: the HUD layer had
        // the same hole v0.6.158/159 closed
        // on the menu and pause layers.
        // StartGameNow activates the HUD at
        // the end of the PLAY fade-out and
        // the black sheet then fades in over
        // 0.6s (raycastTarget=false, so it
        // never blocks taps); startingGame
        // holds for the whole fade and the
        // back key is explicitly ignored in
        // it, but the flashlight / interact
        // buttons (and the E/F keys sharing
        // their callbacks) were unguarded.
        // A blind tap on the flashlight spot
        // in the first, still-black half of
        // the fade flipped the lamp with its
        // label and beam unseen, so the run
        // started lit/dark opposite to what
        // the player believed; a blind
        // interact after adopted-joystick
        // movement toggled or rattled a door
        // with its prompt unseen. The gear
        // was left out on the claim that the
        // pause page appears instantly solid
        // with visible feedback, but
        // v0.6.171 audit: the black fade was
        // lifted above pause/settings/help
        // in v0.6.56, so a gear tap in the
        // still-black half opened the pause
        // page UNDER the sheet -- PAUSED,
        // her toggle, the sliders and the
        // continue/menu buttons all blind
        // until the fade cleared, and a
        // second tap meant to re-try the
        // gear could toggle her and persist
        // it unseen. The gear joins the
        // same guard; the back key already
        // ignores the fade-in, and pause
        // after the fade is value-identical.
        static bool HudControlAllowed(
            bool starting)
        {
            return !starting;
        }
        // v0.6.163 audit: the FPS readout
        // lives in the HUD, but its window
        // accumulated and published in every
        // state -- in menu / intro / end the
        // HUD root is inactive, yet every
        // 0.5s the window still built the
        // "NNN FPS" string and rewrote the
        // hidden text (dirtying it) for a
        // value StartGameNow then resets
        // (accumulator, lastFpsShown and
        // the text) before the first
        // gameplay window. Accumulate and
        // publish only while Playing; the
        // in-game window, its 0.5s cadence
        // and the paused freeze (dt=0,
        // Time.time held) are unchanged.
        static bool FpsWindowLive(bool playing)
        {
            return playing;
        }
        // v0.6.86 audit: a joystick finger
        // that began during the PLAY fade /
        // focus loss and was adopted in game
        // (v0.6.3) never got the pressed
        // visual a Began finger gets -- the
        // base/knob stayed at the released
        // dim (0.92/0.97) while the thumb
        // was actively moving the player,
        // until lift and re-press. Both
        // registration paths share this.
        static void ShowJoyVisual(Image baseImg,
            Image knobImg)
        {
            if (baseImg != null)
            {
                baseImg.gameObject.SetActive(true);
                baseImg.color = Color.white;
            }
            if (knobImg != null)
            {
                knobImg.gameObject.SetActive(true);
                knobImg.color = Color.white;
            }
        }
        // v0.6.25 audit: version shown in menu /
        // pause / settings was hardcoded in three
        // places and could drift from the package;
        // read the package version, const fallback
        // v0.6.87 audit: ClearTouchState centred
        // the knob and cleared the vectors but
        // left the pressed all-white colours
        // behind -- pausing / returning to menu /
        // starting a run with the thumb still
        // down left the joystick lit like it was
        // still held until the next press/release
        // cycle. Resting visual shared by Ended
        // and touch clear.
        static void RestJoyVisual(Image baseImg,
            Image knobImg)
        {
            if (baseImg != null)
            {
                baseImg.gameObject.SetActive(true);
                baseImg.color = new Color(
                    1f, 1f, 1f, 0.92f);
            }
            if (knobImg != null)
            {
                knobImg.gameObject.SetActive(true);
                knobImg.color = new Color(
                    1f, 1f, 1f, 0.97f);
            }
        }
        const string AppVersionFallback = "0.6.177";
        static string AppVersion()
        {
            string v = Application.version;
            return string.IsNullOrEmpty(v)
                ? AppVersionFallback : v;
        }
        readonly System.Collections.Generic.List<Text>
            musicVolLabels =
                new System.Collections.Generic.List<Text>();
        readonly System.Collections.Generic.List<Text>
            sfxVolLabels =
                new System.Collections.Generic.List<Text>();
        int musicPctShown = -1, sfxPctShown = -1;
        readonly System.Collections.Generic.List<Slider>
            musicSliders =
                new System.Collections.Generic.List<Slider>();
        readonly System.Collections.Generic.List<Slider>
            sfxSliders =
                new System.Collections.Generic.List<Slider>();
        Text settingsGhostLabel;
        Text menuGhostLabel;
        Font cnFont; // v0.6.6 Long Cang subset (OFL)
        Font enFont; // v0.6.34 Scrawling Darkly (OFL)
        float introElapsed = -1f; // v0.6.14 audit: played time, not wall clock
        bool introAnimDone; // v0.6.33: boot waits for this
        Texture2D[] introTexCache;
        // v0.6.124 audit: the pause
        // CanvasGroup field was assign-
        // only (pause is instant solid
        // black, no fade); field removed,
        // the component itself stays.
        // v0.6.133 audit: pauseTransition
        // removed (pause instant since
        // v0.6.33, field only ever false,
        // back-key guard always false)
        bool restartTransition;
        int deposited;
        const int BooksTotal = 8; // user 00:57: 8 books

        class Door
        {
            public Transform pivot;
            public Vector3 pos;
            public float angle, target;
            public bool exit;
            public bool locked;
            public bool wasLocked; // v0.6.20
            public float shake;
            public float shakePhase0; // v0.6.96
            // v0.1.6 door feel: eased swing, knob turns
            // first, each door has its own creak pitch
            public Transform knob;
            // v0.2.1 exit double door second leaf
            public Transform pivot2, knob2;
            public float vel, pitch = 1f, knobTurn;
            // v0.1.9 gap shadow + latch
            // v0.6.148 audit: Door.tier was
            // written at construction and
            // never read (leaf material and
            // knob size use MakeDoor's local
            // tier); dead field removed.
            public bool horiz, latchPlayed;
            // v0.2.6 half-open air sway + knob return
            public float swayNext, swayT = -1f, swayDir = 1f;
            public bool knobReturned;
            // v0.6.78 audit: latch return pulse,
            // separate from knobTurn so it neither
            // snaps nor slows the panel (below)
            public float knobLatch;
            public Material gapShadowMat;
            public float gapAlpha = -1f; // v0.4.0
            // v0.6.61 perf: last written rotations,
            // still doors skip transform writes
            public float lastPivotDeg = float.NaN;
            public float lastKnobDeg = float.NaN;
            // v0.6.141 audit: cached space-reverb
            // decay of the two sides (NaN = not
            // computed yet; see DoorSpaceDecay)
            public float decayA = float.NaN;
            public float decayB = float.NaN;
        }
        readonly List<Door> doors = new List<Door>();
        // v0.6.105 audit: OcclusionCountFrom
        // allocated a fresh HashSet<Door> on
        // every call, and it runs per frame
        // (RefreshInteract at a door, creak
        // occlusion while a door swings) --
        // 100+ set+bucket allocations a second
        // at full refresh, right at interact
        // time. Reuse one list, cleared per
        // call; callers never nest into it.
        readonly List<Door> occlusionCounted =
            new List<Door>();
        // v0.6.176 audit: standing still at a
        // door (RefreshInteract) or against a
        // locked-room wall with a book/key in
        // pickup radius (UpdatePickups) reran
        // the full wall-segment occlusion scan
        // every frame for a verdict that
        // cannot change while src/from/exclude
        // and every door angle hold still.
        // 4-entry ring so the door prompt and
        // the book/key checks in the same
        // frame do not evict each other; any
        // real door-angle change bumps
        // doorAngleVersion and stale verdicts
        // miss. See OcclusionCacheHit.
        struct OccCacheEntry
        {
            public Vector3 src, from;
            public Door exclude;
            public int version, count;
            public bool valid;
        }
        readonly OccCacheEntry[] occCache =
            new OccCacheEntry[4];
        int occCacheNext;
        int doorAngleVersion;
        readonly List<GameObject> books = new List<GameObject>();
        readonly List<GameObject> keys = new List<GameObject>();
        int keysHeld;
        Door exitDoor;

        // look-back encounter (values carried over from gen-1 v3.41)
        bool lbActive, lbSeen, lbStung;
        float lbNextAt = -1f, lbStare, lbAge, lbSide, lbTiltDir = 1f; // v0.6.127 audit: lbTilt write-only, removed; lbTiltDir kept (Random draw)
        float lbSeenAt = -1f, lbScreamAt = -1f, veinFadeK;
        // v0.6.51 audit: gap start / spawn-fail retry
        // gate / twitch phase / frozen glide vector /
        // model-ready flag (see UpdateLookBack)
        float lbGapStart, lbRetryUntil, lbTwPhase;
        float lbGlideMax, lbGlideAdv;
        float lbBeatPhase; // v0.6.99 vein pulse phase
        float lbAwaySpeed; // v0.6.104 away-only swipe
        // v0.6.60 user feedback: forced lock-on
        // phase on seen (crosshair whipped onto
        // her face before normal adsorption),
        // sustained-los-loss timer, and unseen
        // reposition count (room-exit follow)
        bool lbLocking;
        float lbLockT, lbLosLostT, lbUnseenLosT;
        // v0.6.64 audit: face angle at the seen
        // frame, so the stinger second hit can
        // tell "pulled onto her" from "already
        // centred" (see lock completion below)
        float lbLockStartAng;
        int lbRepos;
        float lbReposRetryAt; // v0.6.70
        Vector3 lbSpawnPos, lbGlideDir;
        bool ghostReady;
        Vector3 ghostBaseScale = Vector3.one;
        float lbFade = -1f, playStart, prevYaw, prevPitch; // v0.6.64 prevPitch
        // v0.6.57 audit: scream gain coefficient
        // (1 at start, 1-k while fading out) so
        // ApplySfxVolume can rewrite the exact
        // level when the slider moves either way
        float screamGainK = 1f;
        AudioSource screamSrc, musicSrc, stepSrc, sfxSrc;
        // v0.6.167: music bed position captured
        // at Restart, consumed by the gate on
        // the new scene's first Play (see
        // MusicResumeSamples); -1 = no capture
        static int musicResumeSamples = -1;
        static float musicResumeAt;
        // v0.6.3 user: only door + flashlight sounds
        // stay; everything else dormant (code kept
        // for one-by-one re-adding by taste)
        const bool OnlyDoorFlashAudio = true;
        AudioSource doorCreakSrc; // v0.2.6 speed creak
        // v0.2.8 music layering + encounter sound:
        // low octave drone layer fades in with depth,
        // faint omen rustle where she spawns behind,
        // scream gets space reverb, escape gaps music
        AudioSource musicLowSrc, omenSrc;
        AudioReverbFilter screamReverb;
        float musicDepth, musicGapUntil;
        // v0.6.123 audit: signatureClip /
        // pickupClip were loaded every boot
        // and read nowhere (scream moved to
        // the Breviceps segments, pickup to
        // sfx-book/sfx-key); loads removed,
        // files stay in Resources.
        AudioClip thudClip, doorClip, creakClip,
            flashClip, heartClip;
        // v0.6.34 user-picked sounds, one by one:
        // Breviceps scream (CC0) in three start
        // segments rotated per run; child ghost
        // sigh (CC0) on a random 70-95s timer
        AudioClip sighClip;
        AudioSource sighSrc;
        // v0.6.61 user pick: Clatterkit "Jump scare
        // hit" (screeching strings + heavy hit,
        // non-vocal, CC0 1.0
        // https://clatterkit.com/sound/jump-scare-hit),
        // first 0.65s only, peak-normalised with a
        // 0.1s tail fade; replaces the v0.6.60 2.8s
        // string/piano stinger. Own source, separate
        // from her scream (overlap allowed)
        AudioClip stingerClip;
        AudioSource stingerSrc;
        AudioSource heartSrc;
        AudioClip bookClip, keyClip, unlockClip, lockedClip, exitClip;
        // v0.6.37: three pre-cut independent files
        // (0.275/1.420/1.110s to end); rotation
        // never seeks inside one shared clip
        AudioClip[] screamClips;
        // v0.6.130 audit: ScreamStarts removed;
        // the three screams are pre-cut files
        // since v0.6.37 and nothing ever read
        // the shared-clip seek offsets.
        static readonly float[] SighChoices =
            { 70f, 80f, 85f, 90f, 95f };
        // v0.6.165 audit: the scream rotation
        // continues across runs and never
        // repeats back to back (v0.6.37), but
        // as an instance field the death/win
        // Restart route (scene reload) reset
        // it to -1 and re-rolled a random
        // start, so the same segment could
        // play twice in a row across the
        // restart while the pause-to-menu
        // route kept the rotation. Static
        // like introPlayed/flashOn: survives
        // the reload, cold start still picks
        // a random first segment, never
        // persisted.
        static int screamSegIdx = -1;
        float sighTimer = -1f, sighWait;
        AudioClip[] stepClips;
        float stepAcc, flashSputterUntil, musicDuckUntil;
        // v0.6.164 audit: flashOn is kept across
        // runs (v0.6.30), but as an instance field
        // the death/win Restart route (scene
        // reload) reset it to on while the
        // pause-to-menu route kept it off -- the
        // next run's lamp and button label flipped
        // by restart route alone. Static like
        // introPlayed: survives the reload, cold
        // start still defaults on, never persisted
        static bool flashOn = true;
        // v0.1.7 flashlight feel: fade level, rare micro
        // flicker, near spill light; post FX handles
        Light flashSpill;
        float flashLevel = 1f; // v0.6.121: micro-flicker dead chain removed
        // v0.4.8 lens feel: filament afterglow on
        // switch-off (exp decay, colour sinks to deep
        // orange) + warm-up on switch-on; one shared
        // phase drives both brightness tiers, spill
        // and beam cone in sync
        float flashAfterglow; // v0.6.121: warmup fed only unread heatK
        ChromaticAberration postChroma;
        Vignette postVig; // v0.6.3 menu strong vignette
        float postChromaBase = 0.03f; // v0.6.3 less fringe (purple cast)
        // v0.4.1 dark adaptation: flash off in game,
        // near-black first, faint outlines surface
        // over ~6s (ambient 0.02->0.045, exposure
        // +0.10, still cannot see the way); light on
        // / menu / encounter presses it back in
        // ~0.35s, exposure residue = brief dazzle
        ColorAdjustments postColor;
        float darkAdapt;
        // v0.4.5 regional post tone: WhiteBalance
        // temperature/tint targets per region (same
        // split as v0.2.3 soundscape / v0.2.4 wall
        // tints), single digits of +-100 so it only
        // whispers; saturation sinks another notch
        // with depth (musicDepth). Menu stays neutral,
        // encounter freezes the blend (veins/chroma
        // keep priority), pause holds still.
        WhiteBalance postWhite;
        float regionTemp, regionTint, regionSat; // v0.6.13 audit: was -12 residue, gen-1 saturation 0
        // v0.6.129 audit: the 3D menu scene
        // (corridor/lights/head card/dust/fog)
        // retired whole; the menu is the
        // full-screen picture since v0.6.41
        // and those fields were only assigned
        // in unreachable code after an early
        // return. Picture + breathing scale
        // below are untouched.
        // v0.6.145 audit: the menu title and
        // subtitle texts were built, hidden
        // at once (words are in the picture
        // since v0.6.41) and never shown
        // again, yet stayed resident with
        // Shadow/Outline components for the
        // whole session, and the title
        // micro-flicker chain (field, timer
        // writes on far door sounds, per-frame
        // activeSelf guard in Update) ran
        // against a permanently inactive
        // object. Whole chain removed; the
        // picture and its breathing scale
        // are untouched.
        RectTransform menuBgRt;
        Text bootLoadText; // v0.6.45 restart build cover
        Transform flashT;
        // v0.6.3 held flashlight body (user: could
        // not see it being held): small iron torch
        // lower-right, lens syncs with switch
        Transform heldFlashT;
        Material heldLensMat;
        // v0.6.130: generated flashlight model
        // (quota recovered) lands in the Model
        // holder; geometry tube/head/rings move
        // under Fallback and hide only when the
        // model really lands. Lens disc stays.
        Transform heldLensT;
        // v0.6.133 audit: flashModelLoaded
        // removed (write-only since
        // v0.6.130, read nowhere)
        Vector2 flashSway, flashSwayVel;
        // v0.2.9 fake volumetric beam cone + door
        // spill: single additive cone, raycast-truncated
        // at walls; spill light boosts near open doors
        float beamLen = 9f; // v0.6.121: doorSpillK never read
        // v0.5.5 dynamic shadow bias state
        float shadowBiasCur = 0.02f,
            shadowNormalCur = 0.25f,
            shadowStrengthCur = 0.85f;
        float swayPrevYaw, swayPrevPitch, movePlanar;
        bool moveSprint;
        float bobPhase, bobAmp; // v0.6.16 audit

        Canvas canvas;
        GameObject menuRoot, hudRoot, pauseRoot, endRoot, veinRoot,
            helpRoot, settingsRoot;
        Image[] veinImgs;
        ScrollRect helpScrollRect, pauseScrollRect,
            settingsScrollRect; // v0.6.7 scroll reset
        Image blackFade, whiteFade, joyBase, joyKnob;
        Text countText, keyText, fpsText, interactLabel, endTitle;
        Button interactBtn;
        // v0.6.30 audit: flash button never showed
        // on/off state; keep refs to sync it
        Text flashBtnLabel; Image flashBtnImg;
        Vector2 joyVec, joyRaw, joyKnobVec; // raw thumb ->
        // damped output (joyVec) -> lagging knob visual
        int joyTouchId = -1, lookTouchId = -1;
        // v0.6.8 fingers that began on UI (or were
        // already down at a state swap) are never
        // adopted as joystick/look until they lift
        readonly System.Collections.Generic.HashSet<int>
            uiTouchIds = new System.Collections.Generic
                .HashSet<int>();
        Vector2 joyOrigin, lookSmooth, mouseLast;
        bool mouseLook;
        float ghostYawOffset = 180f; // gen-1 placeholder front is -Z
        float fpsAcc; int fpsFrames; float fpsShowAt;

        Material wallMat, floorMat, ceilMat, doorMat, darkMat;
        Material doorDarkMat, ironMat, knobMat; // v0.3.6 shared knob
        Material doorFrameMat; // v0.6.52 shared, see MakeDoor
        // v0.2.4 regional wall tints (same PBR, cloned):
        // west damp green, north cold blue, east warm
        // brown, south hub = wallMat baseline
        Material wallMatW, wallMatN, wallMatE;
        // v0.3.1 architectural trim: same wall PBR
        // (Stone Brick Wall 001 CC0) darkened, regional
        Material trimMat, trimMatW, trimMatN, trimMatE;

        // v0.2.4 region ids match v0.2.3 soundscape:
        // 0 south hub, 1 west, 2 north/centre, 3 east
        static int RegionAt(float x, float z)
        {
            if (x < -11.7f) return 1; // v0.6.3 map 1.3x
            if (x > 11.7f) return 3;
            return z > -6.5f ? 2 : 0;
        }

        Material WallMatAt(float x, float z)
        {
            int r = RegionAt(x, z);
            if (r == 1 && wallMatW != null) return wallMatW;
            if (r == 2 && wallMatN != null) return wallMatN;
            if (r == 3 && wallMatE != null) return wallMatE;
            return wallMat;
        }

        Material TrimMatAt(float x, float z)
        {
            int r = RegionAt(x, z);
            if (r == 1 && trimMatW != null) return trimMatW;
            if (r == 2 && trimMatN != null) return trimMatN;
            if (r == 3 && trimMatE != null) return trimMatE;
            return trimMat != null ? trimMat : wallMat;
        }
        // v0.1.6 atmosphere layer
        readonly List<float[]> wallSegs = new List<float[]>();
        // v0.6.136 audit: puddles/puddleRadii/
        // pipeDripPts removed with the retired
        // puddle chain (never filled since
        // v0.6.3).
        // v0.6.127 audit: ripple pool fields
        // removed with the retired chain.
        ParticleSystem dust;
        bool dustOn; // v0.6.81 beam dust emission state
        // v0.5.8 cold breath mist: faint exhale fog
        // in the flashlight beam, synced to the
        // breath loop pitch/exertion; invisible
        // with the lamp off, cleared on pause/menu/
        // encounter so it never veils her face
        ParticleSystem breathMist;
        Material breathMistMat;
        float breathMistTimer = 2.2f;
        float breathMistAlphaCur = -1f; // v0.6.0
        float heldLensKCur = -1f; // v0.6.49
        // v0.1.7 frame-rate guard: atmosphere renderers
        // culled beyond flashlight range + fog
        readonly List<Renderer> atmoRends =
            new List<Renderer>();
        float nextCullAt;
        // v0.2.5 culling audit: cached positions + last
        // state, so the 0.5s sweep writes enabled only
        // on change (was ~1000 native writes per sweep)
        Vector3[] atmoPos;
        bool[] atmoOn;
        // v0.6.66 audit: renderers hidden for good
        // (exit geometry under the model door) that
        // still sit in the cull list; the sweep must
        // never write them back on. Removing them
        // from atmoRends would misalign the frozen
        // atmoPos/atmoOn/atmoCullR parallel arrays.
        readonly HashSet<Renderer> noCullRends =
            new HashSet<Renderer>();
        // v0.4.0 audit merge: per-renderer cull
        // radius (merged cells carry cell radius)
        float[] atmoCullR;
        readonly List<float> atmoRad =
            new List<float>();
        readonly List<Vector3> atmoPosList =
            new List<Vector3>();
        int lastFpsShown = -1;
        int hardwareCount; // v0.4.4 door hardware
        AudioSource eventSrc;
        float nextEventAt = 12f;
        // v0.6.166 audit: the footstep pick
        // never repeats the previous clip
        // (idx == lastStep bumps to the next),
        // but as an instance field the
        // death/win Restart route (scene
        // reload) reset it to -1, so the
        // first step of the next run could
        // repeat the last step clip of the
        // run before (same foot pitch too)
        // while the pause-to-menu route kept
        // the guard. Static like
        // screamSegIdx/flashOn: survives the
        // reload, cold start still starts
        // unguarded, never persisted.
        static int lastStep = -1;
        // v0.1.8 audio depth: space reverb, 3D drips,
        // breath, distant rumble/wood events
        AudioClip dripOneClip, rumbleClip, creakWoodClip;
        AudioSource breathSrc;
        AudioLowPassFilter breathLP; // v0.6.60
        readonly List<AudioSource> dripPool =
            new List<AudioSource>();
        int dripPoolIdx;
        float nextDripAt = 4f, exertion, reverbDecay = 1.4f;
        // v0.6.143 audit: SpaceDecay target cache
        // (see SpaceDecayCacheHit)
        bool spaceDecayCacheValid;
        float spaceDecayCacheX, spaceDecayCacheZ;
        float spaceDecayCacheVal;
        // v0.2.0 dynamic-resolution performance guard:
        // native renderScale 1.0; only sustained low fps
        // (>3s under ~45) steps down to min 0.85, recovers
        // above ~55. No player resolution setting exists
        // to override; guard auto-recovers (DESIGN v0.2.0).
        float renderScale = 1f, lowFpsFor, highFpsFor;
        float renderScaleRecoverT; // v0.6.58
        AudioReverbFilter stepReverb, sfxReverb, eventReverb;
        // v0.2.1 menu audio levels + PLAY fade guard
        AudioSource ambLoopSrc, dripLoopSrc;
        bool startingGame;
        float quitGuardUntil; // v0.6.177
        // v0.6.55 audit: fade coroutines (PLAY /
        // back-to-menu / restart / end) all write
        // blackFade + playFadeK, but nothing
        // invalidated the older one when a newer
        // transition started (pause -> menu during
        // the PLAY fade-in ran both at once), and
        // ShowMenu cleared restartTransition
        // mid-FadeToMenu, so back during the menu
        // fade-in quit the app and PLAY fought
        // the still-running routine. Generation
        // token: a new transition supersedes the
        // old routine, which then exits without
        // touching flags it no longer owns.
        int fadeGen;
        // v0.6.55 audit: long-session float phase
        // precision (see Update): accumulated and
        // wrapped instead of Sin(Time.time * big)
        // v0.6.123 audit: keyAngle phase had
        // no reader since keys stopped
        // spinning (v0.6.62 wall-hung); the
        // per-frame accumulate is gone.
        float shakePhase; // v0.6.129 dead menu phase removed
        float slowPhase = -1f; // v0.6.106
        // v0.6.1 PLAY fade: menu sound bed ducks
        // with the black fade, restores on fade-in
        float playFadeK = 1f;
        // v0.2.3 sound occlusion + regional soundscape:
        // low-pass muffling through walls/closed doors,
        // west/north/east drip+rumble character, surface
        // footsteps (drain grate / wooden threshold)
        AudioLowPassFilter eventLP, stepLP;
        readonly List<AudioLowPassFilter> dripLPs =
            new List<AudioLowPassFilter>();
        // v0.6.130 audit: drainPts removed; it
        // was never populated, so the footstep
        // grate verdict below was always false.
        // v0.3.2 player body sounds + per-run soundscape
        // seed: cloth rustle on steps / fast head turns,
        // panting after a sprint stop, stillness makes
        // the ambience clearer, drip/event timing and
        // placement run on a fresh seed each game
        AudioSource bodySrc;
        // v0.4.2 echo localisation: one faint delayed
        // echo of steps / door latch down a long
        // corridor, none in small rooms, split two
        // ways at a junction of long corridors
        readonly List<AudioSource> echoPool =
            new List<AudioSource>();
        // v0.6.154 audit: pipe knock + water
        // flow chain removed whole. Its point
        // list was never filled after the pipe
        // geometry build retired (v0.6.4 /
        // v0.6.33), so the knock gate was
        // always false and the flow distance
        // always 99 (target volume always 0)
        // even with the dormant layers live;
        // two resident sources + reverb + low
        // passes rode every session for
        // sounds that could never play.
        // v0.5.3 door sound space: door creak/latch/
        // knob play on a 3D source at the door with
        // reverb of the space beyond it (small room
        // short tail, long corridor long tail); the
        // latch thud transmits to the far side
        // low-passed; opening breathes faint air
        // v0.6.0 audit: door one-shots used to share
        // ONE source, so the pitch/position/reverb
        // of the last clip in a same-frame burst
        // (knob+panel+creak tick) overwrote the
        // earlier ones; round-robin pools instead,
        // same recipe as the drip/echo pools
        readonly List<AudioSource> doorPool =
            new List<AudioSource>();
        readonly List<AudioReverbFilter> doorReverbs =
            new List<AudioReverbFilter>();
        readonly List<AudioLowPassFilter> doorLPs =
            new List<AudioLowPassFilter>();
        readonly List<AudioSource> doorAirPool =
            new List<AudioSource>();
        readonly List<AudioReverbFilter> doorAirReverbs =
            new List<AudioReverbFilter>();
        int doorPoolIdx, doorAirPoolIdx;
        AudioReverbFilter doorCreakReverb;
        AudioLowPassFilter doorCreakLP;
        AudioClip whooshClip;
        class DoorThudPend
        {
            public float at, vol, pitch;
            public Vector3 pos;
        }
        readonly List<DoorThudPend> doorThudPend =
            new List<DoorThudPend>();
        int echoPoolIdx;
        class EchoPend
        {
            public float at, vol, pitch;
            public AudioClip clip;
            public Vector3 pos;
        }
        readonly List<EchoPend> echoPend =
            new List<EchoPend>();
        System.Random runRng = new System.Random(1);
        float collarCoolUntil, pantK, stillFor, stillK;
        bool wasSprinting;
        float RRange(float a, float b)
        {
            return a + (float)runRng.NextDouble()
                * (b - a);
        }
        float RVal()
        {
            return (float)runRng.NextDouble();
        }

        // v0.6.5 gen-1 v3.51/v3.55: targetFrameRate
        // alone never switches the Android panel out
        // of 60Hz; ask for the display mode explicitly
        static int MaxRefreshRate()
        {
            double best = 60.0;
            try
            {
                best = System.Math.Max(best,
                    Screen.currentResolution
                        .refreshRateRatio.value);
                foreach (var r in Screen.resolutions)
                    best = System.Math.Max(best,
                        r.refreshRateRatio.value);
            }
            catch { }
            return Mathf.Clamp(
                Mathf.CeilToInt((float)best), 60, 240);
        }
        // v0.6.47 audit: sentinel was 0, but a
        // Display.Mode id can itself be 0, so
        // bestId 0 read as "already requested"
        // and preferredDisplayModeId was never
        // written; panel could stay at 60Hz
        static int lastRequestedRefresh = -1;
        static void RequestDisplayRefresh(int wantFps)
        {
            try
            {
                var cur = Screen.currentResolution;
                Screen.SetResolution(cur.width,
                    cur.height,
                    FullScreenMode.FullScreenWindow,
                    new RefreshRate
                    {
                        numerator = (uint)wantFps,
                        denominator = 1
                    });
            }
            catch { }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer =
                    new AndroidJavaClass(
                        "com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer
                    .GetStatic<AndroidJavaObject>(
                        "currentActivity"))
                using (var wm = activity
                    .Call<AndroidJavaObject>(
                        "getWindowManager"))
                using (var display = wm
                    .Call<AndroidJavaObject>(
                        "getDefaultDisplay"))
                {
                    var modes = display
                        .Call<AndroidJavaObject[]>(
                            "getSupportedModes");
                    int bestId = -1; float bestRate = 0f;
                    int cw = Screen.width;
                    int ch = Screen.height;
                    foreach (var m in modes)
                    {
                        float rate = m.Call<float>(
                            "getRefreshRate");
                        int mw = m.Call<int>(
                            "getPhysicalWidth");
                        int mh = m.Call<int>(
                            "getPhysicalHeight");
                        bool sameRes =
                            (mw == cw && mh == ch)
                            || (mw == ch && mh == cw);
                        if (sameRes
                            && rate <= wantFps + 1f
                            && rate > bestRate)
                        {
                            bestRate = rate;
                            bestId = m.Call<int>(
                                "getModeId");
                        }
                        m.Dispose();
                    }
                    if (bestId >= 0
                        && bestId != lastRequestedRefresh)
                    {
                        lastRequestedRefresh = bestId;
                        using (var window = activity
                            .Call<AndroidJavaObject>(
                                "getWindow"))
                        using (var attrs = window
                            .Call<AndroidJavaObject>(
                                "getAttributes"))
                        {
                            attrs.Set<int>(
                                "preferredDisplayModeId",
                                bestId);
                            attrs.Set<float>(
                                "preferredRefreshRate",
                                bestRate);
                            window.Call("setAttributes",
                                attrs);
                        }
                        Debug.Log("[Elandrula] v0.6.5 "
                            + "display mode id=" + bestId
                            + " rate=" + bestRate);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Elandrula] v0.6.5 refresh "
                    + "request: " + e.Message);
            }
#endif
        }

        // v0.6.11 audit: display-mode request only
        // ran in Start and the static guard blocked
        // any re-request; after backgrounding / a
        // display-mode change the window attribute
        // can be gone and the panel stays at 60Hz.
        // v0.6.33 user order: no auto-pause at all.
        // Screenshots (brief focus loss) and returning
        // from background both resume play directly;
        // the v0.6.21 auto-pause is removed whole.
        // Touch cleanup stays: a joystick finger
        // released while away may never deliver Ended,
        // leaving joyRaw walking on its own /
        // lookTouchId blocking new fingers.
        // v0.6.53 audit: clearing touch on focus
        // loss registered still-held fingers as UI
        // fingers, so after a screenshot / shade /
        // background return the thumb still on the
        // joystick or look area stayed dead until
        // lifted and re-pressed, against the
        // no-auto-pause resume. Remember the clear
        // came from focus loss; on return, held
        // fingers not on a button become adoptable
        // again (HandleInput re-adopts by side).
        // Button fingers stay registered, and the
        // pause/menu/end paths re-clear on their
        // own transitions, so nothing leaks there.
        bool touchClearedByFocusLoss;
        void ResumeHeldTouches()
        {
            if (!touchClearedByFocusLoss) return;
            touchClearedByFocusLoss = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var ht = Input.GetTouch(i);
                if (!TouchOverButton(ht))
                    uiTouchIds.Remove(ht.fingerId);
            }
        }

        void OnApplicationPause(bool pausedApp)
        {
            if (pausedApp)
            {
                ClearTouchState();
                touchClearedByFocusLoss = true;
                FlushPrefsSave(); // v0.6.47
            }
            else ResumeHeldTouches();
        }

        // v0.6.47 audit: volume setters ran
        // PlayerPrefs.Save() on every slider
        // value change, i.e. a synchronous disk
        // write per drag event, janking the
        // slider itself. SetFloat is immediate;
        // the disk flush is debounced to 0.5s
        // after the last change (Update), and
        // forced on backgrounding above.
        bool prefsSavePending;
        float prefsSaveAt;
        void MarkPrefsDirty()
        {
            prefsSavePending = true;
            prefsSaveAt = Time.realtimeSinceStartup
                + 0.5f;
        }
        void FlushPrefsSave()
        {
            if (!prefsSavePending) return;
            prefsSavePending = false;
            PlayerPrefs.Save();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                ClearTouchState();
                touchClearedByFocusLoss = true;
                // v0.6.74 audit: focus loss (shade /
                // screenshot) never flushed the
                // debounced volume save; swiping
                // the app away from recents right
                // after a slider drag lost it.
                // No-op when nothing is pending.
                FlushPrefsSave();
                return;
            }
            ResumeHeldTouches(); // v0.6.53
            // v0.6.14 audit: no bootDone guard; a focus
            // return during boot swallowed the re-request
            int wantFps = MaxRefreshRate();
            Application.targetFrameRate = wantFps;
            QualitySettings.vSyncCount = 0;
            lastRequestedRefresh = -1; // v0.6.47
            RequestDisplayRefresh(wantFps);
        }

        void Start()
        {
            int wantFps = MaxRefreshRate();
            Application.targetFrameRate = wantFps;
            QualitySettings.vSyncCount = 0;
            RequestDisplayRefresh(wantFps);
            Debug.Log("[Elandrula] v0.6.5 targetFps="
                + wantFps + " vSync=0");
            // v0.1.5 quality max (user 03:18, gen-1 route)
            QualitySettings.SetQualityLevel(
                QualitySettings.names.Length - 1, true);
            QualitySettings.anisotropicFiltering =
                AnisotropicFiltering.ForceEnable;
            QualitySettings.globalTextureMipmapLimit = 0;
            // v0.5.5 shadow quality floor: match the
            // URP asset (additional-light 2048 map,
            // soft quality high, 18m distance); a
            // quality-level switch must not silently
            // drop flashlight shadows
            QualitySettings.shadows =
                UnityEngine.ShadowQuality.All;
            QualitySettings.shadowResolution =
                UnityEngine.ShadowResolution.VeryHigh;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // v0.3.0 audit: dynamic resolution mutates
            // the URP asset; after a scene reload the
            // field resets to 1 but the asset stayed
            // lowered and could never step back up
            var urp0 = GraphicsSettings.currentRenderPipeline
                as UniversalRenderPipelineAsset;
            if (urp0 != null) urp0.renderScale = 1f;
            renderScale = 1f;
            // v0.6.25 audit (settings migration):
            // only an explicit 0 means she is off;
            // any other stored value keeps the
            // default-on promise
            ghostEnabled = PlayerPrefs.GetInt("ghost_on", 1) != 0;
            musicVol = CleanVol(
                PlayerPrefs.GetFloat("music_vol", 1f));
            sfxVol = CleanVol(
                PlayerPrefs.GetFloat("sfx_vol", 1f));
            // v0.6.25 audit: flash_bright was the
            // pre-v0.6.6 brightness-tier key; the
            // tier is locked brighter (75) for
            // good, so drop the residual key once
            // instead of letting an old choice lie
            // in the save forever
            if (PlayerPrefs.HasKey("flash_bright"))
            {
                PlayerPrefs.DeleteKey("flash_bright");
                PlayerPrefs.Save();
            }
            // v0.3.5 boot: UI canvas first (intro needs
            // it), intro starts at once instead of
            // waiting behind a black screen while the
            // whole cellar builds synchronously; the
            // rest builds in slices under the intro /
            // black cover (BootRoutine), menu is ready
            // and clickable the moment the intro fades
            BuildUI();
            if (menuRoot != null) menuRoot.SetActive(false);
            if (hudRoot != null) hudRoot.SetActive(false);
            if (endRoot != null) endRoot.SetActive(false);
            if (pauseRoot != null) pauseRoot.SetActive(false);
            if (settingsRoot != null)
                settingsRoot.SetActive(false);
            if (blackFade != null)
                blackFade.color = Color.black;
            if (!introPlayed)
            {
                introPlayed = true;
                state = State.Intro;
                // v0.6.6 preload intro layers before
                // the animation clock starts: first-
                // frame synchronous loads stuttered
                // the opening second on device
                introTexCache = new Texture2D[7];
                for (int i = 0; i < 6; i++)
                    introTexCache[i] =
                        Resources.Load<Texture2D>(
                            "Intro/layer" + i);
                introTexCache[6] =
                    Resources.Load<Texture2D>(
                        "Intro/unity-icon");
                // v0.6.24 audit: whoosh is a retained
                // sound (v0.6.6) but never joined the
                // preload list; 10s stereo
                // DecompressOnLoad with preload off
                // decoded synchronously on first Play
                // inside IntroRoutine, after the
                // animation clock had started. Decode
                // here with the layers, before it.
                whooshClip = Resources.Load<AudioClip>(
                    "Audio/intro-whoosh");
                if (whooshClip != null)
                    whooshClip.LoadAudioData();
                // v0.6.33: force the first canvas
                // layout/render warm-up before the
                // animation clock starts
                Canvas.ForceUpdateCanvases();
                // v0.6.34 whoosh fix: v0.6.33 moved
                // all building after the animation,
                // including BuildPlayer's AudioListener,
                // so the intro played with no listener
                // in the scene and the whoosh was
                // silent on device. Put a listener up
                // before the clock starts; BuildPlayer
                // reuses it instead of adding a second.
                if (FindFirstObjectByType<AudioListener>()
                    == null)
                {
                    var ear = new GameObject("Ear");
                    ear.transform.SetParent(transform, false);
                    ear.AddComponent<AudioListener>();
                }
                introElapsed = 0f;
                StartCoroutine(IntroRoutine());
            }
            else
            {
                state = State.Menu;
                // v0.6.45 restart path: no intro
                // cover, show the loading line
                // while BootRoutine builds
                if (bootLoadText != null)
                    bootLoadText.gameObject
                        .SetActive(true);
            }
            StartCoroutine(BootRoutine());
#if UNITY_EDITOR
            if (Array.IndexOf(Environment.GetCommandLineArgs(),
                    "-menushot") >= 0)
                StartCoroutine(MenuShotRoutine());
#endif
        }

        // v0.3.5 phased scene build: one heavy stage
        // per frame under the intro/black cover, then
        // audio preload + GC while still covered, so
        // the menu is instantly clickable and the
        // first gameplay frames carry no build hitch
        // v0.6.2: one stage throwing must not kill
        // the coroutine and leave the black cover
        // up forever (device black screen); log
        // stage + cost so a slow stage is visible
        // v0.6.97: keep the restart cover line
        // on the current stage (see BootLoadLabel)
        void SetBootStage(string label)
        {
            bootStage = label;
            if (bootLoadText != null
                && bootLoadText.gameObject.activeSelf
                && TextNeedsWrite(bootLoadText.text,
                    BootLoadLabel(label)))
                bootLoadText.text = BootLoadLabel(label);
        }

        void BootStage(string label, Action build)
        {
            SetBootStage(label);
            float t0 = Time.realtimeSinceStartup;
            try { build(); }
            catch (Exception e)
            {
                Debug.LogError("[Elandrula] boot stage "
                    + label + " failed: " + e);
            }
            Debug.Log("[Elandrula] boot stage " + label
                + " " + ((Time.realtimeSinceStartup - t0)
                    * 1000f).ToString("0") + "ms");
        }

        // v0.6.14 audit: sliced stages were yielded
        // directly, so one throw inside killed
        // BootRoutine and bootDone never set (intro
        // waits forever). Step manually: yield
        // cannot sit in try/catch, MoveNext can.
        IEnumerator BootSlice(string label,
            System.Collections.IEnumerator inner)
        {
            while (true)
            {
                object cur;
                try
                {
                    if (!inner.MoveNext()) yield break;
                    cur = inner.Current;
                }
                catch (Exception e)
                {
                    Debug.LogError("[Elandrula] boot stage "
                        + label + " failed: " + e);
                    yield break;
                }
                yield return cur;
            }
        }

        IEnumerator BootRoutine()
        {
            // v0.6.33 user order, root-cause fix for
            // intro stutter: building used to run in
            // slices UNDER the playing intro (after a
            // 1.15s grace), and every synchronous stage
            // (house/player/menu scene/audio, merge)
            // froze the animation for that frame --
            // slicing only made the freezes smaller,
            // never zero. Now nothing builds, decodes
            // or loads while the animation clock runs:
            // the whole boot waits until the intro
            // animation has finished, then builds
            // behind the black cover + loading line.
            while (state == State.Intro && !introAnimDone)
                yield return null;
            SetBootStage("材质");
            float bootT0 = Time.realtimeSinceStartup;
            yield return BootSlice("材质", LoadMaterialsRoutine());
            Debug.Log("[Elandrula] boot stage 材质 "
                + ((Time.realtimeSinceStartup - bootT0)
                    * 1000f).ToString("0") + "ms sliced");
            BootStage("地窖", BuildHouse);
            yield return null;
            BootStage("玩家", () =>
            {
                BuildPlayer();
                BuildPostFX();
            });
            yield return null;
            SetBootStage("氛围");
            bootT0 = Time.realtimeSinceStartup;
            yield return BootSlice("氛围", BuildAtmosphereRoutine());
            Debug.Log("[Elandrula] boot stage 氛围 "
                + ((Time.realtimeSinceStartup - bootT0)
                    * 1000f).ToString("0") + "ms sliced");
            // v0.6.129: no 3D menu scene stage;
            // she builds alone (picture menu)
            BootStage("她", BuildGhost);
            yield return null;
            BootStage("声音", BuildAudio);
            // preload one-shots: first door/step/scream
            // must not pay decode cost mid-game
            // v0.6.102 audit: the list still held
            // only door/creak/flash/sigh from
            // v0.6.5, but footsteps came back in
            // v0.6.44 and book/key/unlock/locked/
            // exit/thud are retained one-shots
            // too -- all DecompressOnLoad with
            // preloadAudioData off, so the first
            // step/pickup/locked-door/exit/seen
            // sting decoded synchronously in
            // game. Preload every retained
            // one-shot under the boot cover;
            // dormant clips stay unloaded.
            // v0.6.170 audit: the retained loops
            // were still missing. Since v0.6.155
            // stopped Play()ing them at build,
            // the music bed (43.7s stereo),
            // breathing (8.3s stereo) and
            // heartbeat (1.8s stereo) clips --
            // all DecompressOnLoad with
            // preloadAudioData off -- paid that
            // same synchronous decode on their
            // first gate Play: music at the
            // menu reveal / intro resume,
            // breathing on the first Playing
            // frame, heartbeat on the first
            // seen frame. Decode them here
            // under the boot cover too; the
            // gate, volumes, pitches and start
            // timing are unchanged, and the
            // creak loop clip was already in
            // the list. Dormant loops stay
            // unloaded.
            // v0.6.173 audit: the door-air
            // whoosh (10s stereo, retained:
            // intro once, then every door
            // opening) was the one retained
            // clip whose decode lived only
            // in Start's cold-start intro
            // branch (v0.6.24). The death/win
            // Restart route reloads the
            // scene with introPlayed static,
            // so Start skips that branch and
            // nothing in the new scene ever
            // decoded it -- the first door
            // opened after a restart paid
            // the synchronous decode on the
            // opening frame. It joins this
            // list (BuildAudio above already
            // assigned it); the intro-branch
            // preload stays, the intro plays
            // before this routine runs.
            // Volume, pitch and trigger
            // timing are unchanged.
            var preload = new System.Collections
                .Generic.List<AudioClip>
            {
                doorClip, creakClip, flashClip,
                sighClip, bookClip, keyClip,
                unlockClip, lockedClip, exitClip,
                thudClip, heartClip, whooshClip,
                musicSrc != null ? musicSrc.clip : null,
                breathSrc != null ? breathSrc.clip : null,
            };
            if (stepClips != null)
                preload.AddRange(stepClips);
            for (int i = 0; i < preload.Count; i++)
                if (preload[i] != null)
                    preload[i].LoadAudioData();
            // music stays silent through the intro,
            // exactly as before (intro end unpauses)
            // v0.6.155 audit: the source is no
            // longer Play()ed at build (see
            // BuildAudio), so isPlaying is false
            // here; the hold must still be set or
            // GateMusicLoop would start the bed
            // over the intro tail. ResumeIntroMusic
            // UnPause on a stopped source is a
            // no-op, then the gate starts it.
            if (state == State.Intro && musicSrc != null)
            {
                if (musicSrc.isPlaying)
                    musicSrc.Pause();
                bootMusicPaused = true;
            }
            yield return null;
            // build-time garbage collected under cover,
            // not on the first menu/gameplay frames
            // v0.6.5 no synchronous GC hitch under
            // the intro; unload async across frames
            yield return Resources.UnloadUnusedAssets();
            bool introRunning = state == State.Intro;
            // v0.6.2: unconditional finish — menu
            // shown, black cover cleared, bootDone
            // set even if a stage above failed
            try { ShowMenu(); }
            catch (Exception e)
            {
                Debug.LogError("[Elandrula] ShowMenu "
                    + "failed: " + e);
                if (menuRoot != null)
                    menuRoot.SetActive(true);
                if (blackFade != null)
                    blackFade.color =
                        new Color(0f, 0f, 0f, 0f);
            }
            if (introRunning) state = State.Intro;
            SetBootStage("");
            bootDone = true;
            Debug.Log("[Elandrula] boot done menuActive="
                + (menuRoot != null && menuRoot.activeSelf)
                + " blackAlpha=" + (blackFade != null
                    ? blackFade.color.a.ToString("0.00")
                    : "none")
                + " state=" + state);
        }

#if UNITY_EDITOR
        // Editor-only: render the real menu frame to
        // menu-v014.png for pre-package visual check.
        // Stripped from player builds.
        IEnumerator MenuShotRoutine()
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 7f
                || ghostT == null
                || !ghostT.gameObject.activeSelf)
            {
                var intro = GameObject.Find("Intro");
                if (intro != null) Destroy(intro);
                if (Time.realtimeSinceStartup - t0 > 40f)
                {
                    Debug.LogError("[MenuShot] timeout");
                    UnityEditor.EditorApplication.Exit(3);
                }
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.6f;
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            cam.aspect = (float)W / H;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24,
                false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            string outPath = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(Application.dataPath,
                    "../../menu-v014.png"));
            System.IO.File.WriteAllBytes(outPath,
                tex.EncodeToPNG());
            Debug.Log("[MenuShot] saved " + outPath);
            UnityEditor.EditorApplication.Exit(0);
        }
#endif

        Material ResMat(string name, float tiling)
        {
            var m = Resources.Load<Material>("Mats/" + name);
            if (m == null)
            {
                m = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"));
                m.color = new Color(0.25f, 0.24f, 0.23f);
                return m;
            }
            m = new Material(m);
            if (tiling > 0f)
                m.SetTextureScale("_BaseMap",
                    new Vector2(tiling, tiling));
            return m;
        }

        // v0.2.0: 2048 PBR set (diffuse + normal +
        // roughness packed as smoothness alpha), Poly
        // Haven CC0 same sources as v0.1.5, see
        // hidden/textures-v020/SOURCES.md
        Material PbrMat(string name, Color tint,
            float normalScale, float smoothMul = 0.3f)
        {
            var tex = Resources.Load<Texture2D>(
                "TexturesV020/" + name);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8; // v0.6.3 perf
            var m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            // v0.6.71 audit: wall/floor/ceil base
            // materials never got a name (unlike
            // DoorPbrMat and the regional/trim
            // clones), so all three shared one
            // default name -- and TiledMat keyed
            // its cache by name (see there)
            m.name = name + "Pbr";
            m.SetTexture("_BaseMap", tex);
            m.color = tint;
            var nor = Resources.Load<Texture2D>(
                "TexturesV020/" + name + "-nor");
            if (nor != null)
            {
                nor.wrapMode = TextureWrapMode.Repeat;
                nor.anisoLevel = 8; // v0.6.3 perf
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            var ms = Resources.Load<Texture2D>(
                "TexturesV020/" + name + "-ms");
            if (ms != null)
            {
                ms.wrapMode = TextureWrapMode.Repeat;
                ms.anisoLevel = 8; // v0.6.3 perf
                m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            // v0.6.3 matte stone: full smoothness
            // made walls mirror the flashlight
            // white like tiles (user screenshot);
            // v0.6.13 audit: set even if ms map
            // missing, else URP default 0.5 mirrors
            m.SetFloat("_Smoothness", smoothMul);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        // v0.3.6 door PBR: same-source Poly Haven CC0
        // normal + roughness (packed smoothness alpha,
        // iron metallic from inverted roughness), see
        // hidden/textures-v036/SOURCES.md
        Material DoorPbrMat(string name, Color tint,
            float normalScale, float metallic)
        {
            var tex = Resources.Load<Texture2D>(
                "TexturesV036/" + name);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8; // v0.6.3 perf
            var m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            m.name = name + "Pbr";
            m.SetTexture("_BaseMap", tex);
            m.color = tint;
            var nor = Resources.Load<Texture2D>(
                "TexturesV036/" + name + "-nor");
            if (nor != null)
            {
                nor.wrapMode = TextureWrapMode.Repeat;
                nor.anisoLevel = 8; // v0.6.3 perf
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            var ms = Resources.Load<Texture2D>(
                "TexturesV036/" + name + "-ms");
            if (ms != null)
            {
                ms.wrapMode = TextureWrapMode.Repeat;
                ms.anisoLevel = 8; // v0.6.3 perf
                m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            // v0.6.13 audit: unconditional, see PbrMat
            m.SetFloat("_Smoothness", 0.08f); // v0.6.5 gen-1 material
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        // v0.6.3 magenta fix: Particles/Unlit was
        // only reached via Shader.Find with no asset
        // referencing it, so the build stripped it
        // and every particle/cone/fog material showed
        // magenta squares on device (menu dust, beam
        // cone = the purple spawn light). The shader
        // is now in Always Included Shaders; this
        // guard also falls back to Lit transparent
        // instead of ever rendering magenta.
        static Material ParticleMat()
        {
            var sh = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit");
            if (sh == null)
                sh = Shader.Find(
                    "Universal Render Pipeline/Lit");
            return new Material(sh);
        }

        IEnumerator LoadMaterialsRoutine()
        {
            // v0.6.5 sliced: texture loads spread
            // across frames under the intro
            // v0.2.0 2048 PBR (normal+roughness)
            wallMat = PbrMat("wall",
                    new Color(0.62f, 0.63f, 0.60f), 0.75f, 0.05f) // v0.6.71 effects: normal 0.85->0.75 // v0.6.5 gen-1 matte
                ?? ResMat("Wall", 2f);
            yield return null; // v0.6.6 slice
            floorMat = PbrMat("floor",
                    new Color(0.46f, 0.48f, 0.46f), 0.62f, 0.05f) // v0.6.71 effects: normal 0.7->0.62 // v0.6.5
                ?? ResMat("Floor", 10f);
            yield return null; // v0.6.6 slice
            ceilMat = PbrMat("ceiling",
                    new Color(0.26f, 0.27f, 0.26f), 0.6f, 0.03f) // v0.6.5
                ?? ResMat("Ceiling", 6f);
            yield return null; // v0.6.6 slice
            // v0.2.4 regional wall colour temperature,
            // restrained +-8% so it reads as damp/age,
            // not coloured zones (DESIGN v0.2.4)
            wallMatW = new Material(wallMat);
            wallMatW.name = "wallW";
            wallMatW.color = new Color(0.56f, 0.63f, 0.57f);
            wallMatN = new Material(wallMat);
            wallMatN.name = "wallN";
            wallMatN.color = new Color(0.57f, 0.59f, 0.64f);
            wallMatE = new Material(wallMat);
            wallMatE.name = "wallE";
            wallMatE.color = new Color(0.66f, 0.59f, 0.51f);
            // v0.3.1 trim stone: wall PBR darkened so
            // skirting/frame/corner pieces read as cut
            // stone edging, regional tint preserved
            trimMat = new Material(wallMat);
            trimMat.name = "trim";
            trimMat.color = new Color(0.52f, 0.54f, 0.50f);
            trimMatW = new Material(wallMatW);
            trimMatW.name = "trimW";
            trimMatW.color = new Color(0.46f, 0.52f, 0.47f);
            trimMatN = new Material(wallMatN);
            trimMatN.name = "trimN";
            trimMatN.color = new Color(0.47f, 0.49f, 0.54f);
            trimMatE = new Material(wallMatE);
            trimMatE.name = "trimE";
            trimMatE.color = new Color(0.55f, 0.50f, 0.43f);
            yield return null; // v0.6.5 slice
            // v0.3.6 three door tiers as PBR: ordinary
            // Rough Pine Door, dark old + iron-banded
            // Weathered Brown Planks, iron Rusty Metal 02
            // (all Poly Haven CC0, links in DESIGN v0.3.6)
            doorMat = DoorPbrMat("door",
                    new Color(0.72f, 0.64f, 0.56f), 0.9f, 0f)
                ?? ResMat("Door", 1f);
            yield return null; // v0.6.6 slice
            doorDarkMat = DoorPbrMat("door-dark",
                    new Color(0.78f, 0.72f, 0.66f), 0.85f, 0f)
                ?? doorMat;
            yield return null; // v0.6.6 slice
            ironMat = DoorPbrMat("iron",
                    new Color(0.55f, 0.52f, 0.49f), 0.7f, 1f);
            if (ironMat == null)
            {
                ironMat = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"));
                ironMat.color = new Color(0.42f, 0.40f, 0.38f);
                ironMat.SetFloat("_Metallic", 0.72f);
                ironMat.SetFloat("_Smoothness", 0.52f);
            }
            // v0.3.6 shared worn knob: iron PBR at fine
            // scale, polished spots catch the flashlight
            knobMat = new Material(ironMat);
            knobMat.name = "knobWorn";
            knobMat.color = new Color(0.62f, 0.54f, 0.42f);
            knobMat.SetTextureScale("_BaseMap",
                new Vector2(3f, 3f));
            knobMat.SetTextureScale("_BumpMap",
                new Vector2(3f, 3f));
            knobMat.SetTextureScale("_MetallicGlossMap",
                new Vector2(3f, 3f));
            yield return null; // v0.6.5 slice
            darkMat = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            darkMat.color = new Color(0.05f, 0.05f, 0.06f);
            darkMat.SetFloat("_Smoothness", 0f);
        }

        // v0.6.81 effects: exact world-scale UV.
        // TiledMat rounded repeat counts to 0.5
        // steps, so the 3m wall height at a 2.4m
        // tile (1.25 repeats) became 1.0 and the
        // stone stretched 25% vertically; wall
        // segments of different lengths jumped
        // period at corners. Box now clones the
        // cube mesh and scales its UVs by the
        // real size, sharing the one material --
        // atmosphere merge groups by material,
        // so grouping gets coarser, not finer.
        static Vector2 TileUv(float tile, bool flat,
            Vector3 scale)
        {
            float u = flat ? scale.x / tile
                : Mathf.Max(scale.x, scale.z) / tile;
            float v = flat ? scale.z / tile
                : scale.y / tile;
            return new Vector2(
                Mathf.Max(0.01f, u),
                Mathf.Max(0.01f, v));
        }

        bool TiledUvFor(Material mat, Vector3 scale,
            out Vector2 uv)
        {
            uv = Vector2.one;
            if (mat == wallMat || mat == wallMatW
                || mat == wallMatN || mat == wallMatE
                || mat == trimMat || mat == trimMatW
                || mat == trimMatN || mat == trimMatE)
            { uv = TileUv(2.4f, false, scale); return true; }
            if (mat == floorMat || mat == ceilMat)
            { uv = TileUv(3f, true, scale); return true; }
            return false;
        }

        GameObject Box(string name, Vector3 pos, Vector3 scale,
            Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null)
            {
                go.GetComponent<Renderer>().sharedMaterial =
                    mat;
                Vector2 uv;
                if (TiledUvFor(mat, scale, out uv))
                {
                    var mf = go.GetComponent<MeshFilter>();
                    var mesh = Instantiate(mf.sharedMesh);
                    // v0.6.123 audit: mark the clone
                    // so MergeAtmosphere can free it
                    // when the piece retires into a
                    // merged group (shared primitive
                    // meshes carry no such mark)
                    mesh.name = "TiledClone";
                    var uvs = mesh.uv;
                    for (int i = 0; i < uvs.Length; i++)
                        uvs[i] = new Vector2(
                            uvs[i].x * uv.x,
                            uvs[i].y * uv.y);
                    mesh.uv = uvs;
                    mf.sharedMesh = mesh;
                }
            }
            return go;
        }

        // Axis-aligned wall with door gaps (gap centres along axis).
        void Wall(float x1, float z1, float x2, float z2,
            float exitAt, HashSet<float> lockedAt,
            params float[] gaps)
        {
            const float H = 3.0f, T = 0.25f, GapW = 1.15f; // v0.6.3 wall 3.0m, door gap human size
            bool horiz = Mathf.Abs(z2 - z1) < 0.01f;
            wallSegs.Add(new[] { x1, z1, x2, z2 });
            float a1 = horiz ? Mathf.Min(x1, x2) : Mathf.Min(z1, z2);
            float a2 = horiz ? Mathf.Max(x1, x2) : Mathf.Max(z1, z2);
            var cuts = new List<float[]> { new[] { a1, a2 } };
            foreach (float g in gaps)
            {
                var next = new List<float[]>();
                foreach (var c in cuts)
                {
                    if (g - GapW / 2f > c[0])
                        next.Add(new[] { c[0], g - GapW / 2f });
                    if (g + GapW / 2f < c[1])
                        next.Add(new[] { g + GapW / 2f, c[1] });
                }
                cuts = next;
            }
            foreach (var c in cuts)
            {
                float len = c[1] - c[0];
                if (len < 0.05f) continue;
                float mid = (c[0] + c[1]) / 2f;
                Vector3 pos = horiz
                    ? new Vector3(mid, H / 2f, z1)
                    : new Vector3(x1, H / 2f, mid);
                Vector3 scale = horiz
                    ? new Vector3(len, H, T)
                    : new Vector3(T, H, len);
                // v0.6.61 perf: walls join the merge
                // + distance-cull list (collider is
                // kept, see MergeAtmosphere)
                atmoRends.Add(Box("Wall", pos, scale,
                    WallMatAt(pos.x, pos.z), transform)
                    .GetComponent<Renderer>());
            }
            foreach (float g in gaps)
            {
                Vector3 pos = horiz
                    ? new Vector3(g, 0f, z1)
                    : new Vector3(x1, 0f, g);
                MakeDoor(pos, horiz, g == exitAt,
                    lockedAt != null && lockedAt.Contains(g));
            }
            // lintel above each gap
            foreach (float g in gaps)
            {
                // v0.6.12 audit: lintel top was 2.95,
                // a 5cm see-through slit over every
                // door; span 2.05..3.0 flush
                Vector3 pos = horiz
                    ? new Vector3(g, 2.525f, z1)
                    : new Vector3(x1, 2.525f, g);
                Vector3 scale = horiz
                    ? new Vector3(GapW, 0.95f, T)
                    : new Vector3(T, 0.95f, GapW);
                atmoRends.Add(Box("Lintel", pos, scale,
                    WallMatAt(pos.x, pos.z), transform)
                    .GetComponent<Renderer>());
            }
        }

        void MakeDoor(Vector3 pos, bool horiz, bool exit,
            bool locked = false)
        {
            var pivot = new GameObject(exit ? "ExitDoor" : "Door");
            pivot.transform.SetParent(transform, false);
            float hinge = 0.55f;
            pivot.transform.position = horiz
                ? pos + new Vector3(-hinge, 0f, 0f)
                : pos + new Vector3(0f, 0f, -hinge);
            // v0.1.9 three door tiers, deterministic by
            // position; locked + exit always iron-banded
            float tierSeed = Mathf.Sin(pos.x * 12.9898f
                + pos.z * 78.233f) * 43758.5453f;
            float tierHash = tierSeed
                - Mathf.Floor(tierSeed);
            int tier = (locked || exit) ? 2
                : tierHash < 0.45f ? 0
                : tierHash < 0.85f ? 1 : 2;
            // v0.2.1 exit is a heavy double door: two
            // half leaves meeting at the centre
            float leafW = exit ? 0.54f : 1.1f;
            float leafOff = exit ? 0.28f : hinge;
            var panel = Box("Panel",
                pivot.transform.position + (horiz
                    ? new Vector3(leafOff, 1.025f, 0f)
                    : new Vector3(0f, 1.025f, leafOff)),
                horiz ? new Vector3(leafW, 2.05f, 0.08f)
                      : new Vector3(0.08f, 2.05f, leafW),
                tier == 0 ? doorMat : doorDarkMat,
                pivot.transform);
            panel.transform.localPosition = horiz
                ? new Vector3(leafOff, 1.025f, 0f)
                : new Vector3(0f, 1.025f, leafOff);
            Transform pivot2 = null;
            if (exit)
            {
                var p2 = new GameObject("ExitDoorLeaf2");
                p2.transform.SetParent(transform, false);
                p2.transform.position = horiz
                    ? pos + new Vector3(hinge, 0f, 0f)
                    : pos + new Vector3(0f, 0f, hinge);
                var panel2 = Box("Panel2",
                    p2.transform.position,
                    horiz
                        ? new Vector3(leafW, 2.05f, 0.08f)
                        : new Vector3(0.08f, 2.05f, leafW),
                    doorDarkMat, p2.transform);
                panel2.transform.localPosition = horiz
                    ? new Vector3(-leafOff, 1.025f, 0f)
                    : new Vector3(0f, 1.025f, -leafOff);
                pivot2 = p2.transform;
            }
            // frame posts + knob (door is the only
            // furniture). v0.3.1: ordinary doors keep
            // the wooden frame; locked-room doors get
            // a stone wrap (posts + header) so the
            // locked identity reads in the architecture
            // too (exit already has its big stone frame)
            // v0.6.52 audit: every one of the 29
            // doors cloned its own identical Plank
            // frame material (same texture/tiling);
            // 29 resident materials that also split
            // the static merge groups. One shared.
            if (doorFrameMat == null)
                doorFrameMat = ResMat("Plank", 1f);
            var frameMat = doorFrameMat;
            bool stoneFrame = locked && !exit;
            foreach (float side in new[] { -0.62f, 0.62f })
            {
                Vector3 fp = horiz
                    ? pos + new Vector3(side, 1.075f, 0f)
                    : pos + new Vector3(0f, 1.075f, side);
                var post = Box(
                    stoneFrame ? "LockedStoneFrame"
                               : "DoorFrame", fp,
                    horiz ? new Vector3(
                                stoneFrame ? 0.22f : 0.14f,
                                2.15f,
                                stoneFrame ? 0.44f : 0.34f)
                          : new Vector3(
                                stoneFrame ? 0.44f : 0.34f,
                                2.15f,
                                stoneFrame ? 0.22f : 0.14f),
                    stoneFrame
                        ? TrimMatAt(pos.x, pos.z)
                        : frameMat, transform);
                atmoRends.Add(post
                    .GetComponent<Renderer>()); // v0.6.61
                // v0.6.54 audit: stone posts had
                // their collider destroyed while
                // protruding 9.5cm past the wall
                // face, so the player could walk
                // into the stone; wooden posts
                // always kept theirs. Keep both.
            }
            if (stoneFrame)
            {
                var header = Box("LockedStoneHeader",
                    pos + new Vector3(0f, 2.24f, 0f), // v0.6.4 door +5cm
                    horiz
                        ? new Vector3(1.5f, 0.2f, 0.46f)
                        : new Vector3(0.46f, 0.2f, 1.5f),
                    TrimMatAt(pos.x, pos.z), transform);
                Destroy(header.GetComponent<Collider>());
                atmoRends.Add(header
                    .GetComponent<Renderer>()); // v0.6.61
            }
            // v0.1.9 iron bands + studs on reinforced
            // doors (through-panel so both faces read)
            if (tier == 2)
            {
                // v0.2.1 exit bands split per leaf
                var leafPivots = pivot2 != null
                    ? new[] { pivot.transform, pivot2 }
                    : new[] { pivot.transform };
                foreach (var lp in leafPivots)
                {
                    float sgn = lp == pivot.transform
                        ? 1f : -1f;
                    float bandC = exit ? 0.28f : 0.55f;
                    float bandW = exit ? 0.5f : 1.04f;
                    foreach (float by in
                        new[] { 0.35f, 1.0f, 1.65f })
                    {
                        var band = Box("DoorHWBand",
                            lp.position,
                            horiz
                                ? new Vector3(bandW, 0.12f,
                                    0.13f)
                                : new Vector3(0.13f, 0.12f,
                                    bandW),
                            ironMat, lp);
                        band.transform.localPosition = horiz
                            ? new Vector3(sgn * bandC, by, 0f)
                            : new Vector3(0f, by,
                                sgn * bandC);
                        Destroy(band
                            .GetComponent<Collider>());
                        // v0.6.61 perf: moving leaf
                        // hardware, distance-cull only
                        atmoRends.Add(band
                            .GetComponent<Renderer>());
                        foreach (float bx0 in exit
                            ? new[] { 0.1f, 0.46f }
                            : new[] { 0.14f, 0.55f, 0.96f })
                        {
                            float bx = sgn * bx0;
                            var stud = GameObject
                                .CreatePrimitive(
                                    PrimitiveType.Sphere);
                            stud.name = "DoorHWStud";
                            stud.transform.SetParent(
                                lp, false);
                            stud.transform.localPosition =
                                horiz
                                ? new Vector3(bx, by, 0f)
                                : new Vector3(0f, by, bx);
                            stud.transform.localScale =
                                horiz
                                ? new Vector3(0.055f, 0.055f,
                                    0.17f)
                                : new Vector3(0.17f, 0.055f,
                                    0.055f);
                            stud.GetComponent<Renderer>()
                                .sharedMaterial = ironMat;
                            Destroy(stud
                                .GetComponent<Collider>());
                            atmoRends.Add(stud
                                .GetComponent<Renderer>());
                        }
                    }
                }
            }
            // v0.2.1 exit stone frame: posts, lintel beam,
            // step, carved groove marks on the posts
            if (exit)
            {
                foreach (float side in new[] { -0.82f, 0.82f })
                {
                    Vector3 fp = horiz
                        ? pos + new Vector3(side, 1.15f, 0f)
                        : pos + new Vector3(0f, 1.15f, side);
                    var post = Box("ExitStonePost", fp,
                        horiz
                            ? new Vector3(0.32f, 2.3f, 0.52f)
                            : new Vector3(0.52f, 2.3f, 0.32f),
                        wallMat, transform);
                    // v0.6.54 audit: exit stone
                    // posts protrude 13.5cm past
                    // the wall face; collider was
                    // destroyed, player clipped in
                    atmoRends.Add(post
                        .GetComponent<Renderer>()); // v0.6.61
                    for (int gi = 0; gi < 4; gi++)
                    {
                        float gy = 0.55f + gi * 0.42f;
                        Vector3 gp = horiz
                            ? pos + new Vector3(side, gy,
                                0.27f)
                            : pos + new Vector3(0.27f, gy,
                                side);
                        var groove = Box("ExitCarve", gp,
                            horiz
                                ? new Vector3(0.16f, 0.035f,
                                    0.02f)
                                : new Vector3(0.02f, 0.035f,
                                    0.16f),
                            darkMat, transform);
                        Destroy(groove
                            .GetComponent<Collider>());
                        atmoRends.Add(groove
                            .GetComponent<Renderer>());
                        Vector3 gp2 = horiz
                            ? pos + new Vector3(side, gy,
                                -0.27f)
                            : pos + new Vector3(-0.27f, gy,
                                side);
                        var groove2 = Box("ExitCarve", gp2,
                            horiz
                                ? new Vector3(0.16f, 0.035f,
                                    0.02f)
                                : new Vector3(0.02f, 0.035f,
                                    0.16f),
                            darkMat, transform);
                        Destroy(groove2
                            .GetComponent<Collider>());
                        atmoRends.Add(groove2
                            .GetComponent<Renderer>());
                    }
                }
                var beamTop = Box("ExitStoneBeam",
                    pos + new Vector3(0f, 2.42f, 0f),
                    horiz
                        ? new Vector3(2.0f, 0.36f, 0.56f)
                        : new Vector3(0.56f, 0.36f, 2.0f),
                    wallMat, transform);
                Destroy(beamTop.GetComponent<Collider>());
                atmoRends.Add(beamTop
                    .GetComponent<Renderer>()); // v0.6.61
                var step = Box("ExitStoneStep",
                    pos + new Vector3(0f, 0.035f, 0f),
                    horiz
                        ? new Vector3(1.9f, 0.07f, 0.85f)
                        : new Vector3(0.85f, 0.07f, 1.9f),
                    floorMat, transform);
                Destroy(step.GetComponent<Collider>());
                atmoRends.Add(step
                    .GetComponent<Renderer>()); // v0.6.61
            }
            // v0.1.9 door-gap shadow: dark threshold strip
            // + under-door shadow band that fades as the
            // door opens (no fake light leak: cellar dark)
            atmoRends.Add(Box("DoorThreshold",
                pos + new Vector3(0f, 0.012f, 0f),
                horiz ? new Vector3(1.16f, 0.024f, 0.30f)
                      : new Vector3(0.30f, 0.024f, 1.16f),
                darkMat, transform)
                .GetComponent<Renderer>()); // v0.6.61
            var gapMat = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            gapMat.color = new Color(0f, 0f, 0f, 0.55f);
            gapMat.SetFloat("_Surface", 1f);
            gapMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            gapMat.SetInt("_DstBlend",
                (int)BlendMode.OneMinusSrcAlpha);
            gapMat.SetInt("_ZWrite", 0);
            gapMat.renderQueue = 2990;
            var gapBand = Box("DoorGapShadow",
                pos + new Vector3(0f, 0.03f, 0f),
                horiz ? new Vector3(1.12f, 0.01f, 0.52f)
                      : new Vector3(0.52f, 0.01f, 1.12f),
                gapMat, transform);
            gapBand.GetComponent<Renderer>()
                .shadowCastingMode = ShadowCastingMode.Off;
            Destroy(gapBand.GetComponent<Collider>());
            // v0.6.61 perf: cull-only (unique
            // animated material, never merged)
            atmoRends.Add(gapBand
                .GetComponent<Renderer>());
            var knob = GameObject.CreatePrimitive(
                PrimitiveType.Sphere);
            knob.name = "DoorKnob";
            knob.transform.SetParent(pivot.transform, false);
            float knobAt = exit ? 0.46f : 0.95f;
            knob.transform.localPosition = horiz
                ? new Vector3(knobAt, 1.0f, 0.09f)
                : new Vector3(0.09f, 1.0f, knobAt);
            float knobS = tier == 2 ? 0.13f : 0.09f;
            knob.transform.localScale =
                new Vector3(knobS, knobS, knobS);
            var knobRend = knob.GetComponent<Renderer>();
            knobRend.sharedMaterial = knobMat;
            knobRend.shadowCastingMode =
                ShadowCastingMode.Off; // v0.2.5 shadow audit
            Destroy(knob.GetComponent<Collider>());
            Transform knob2 = null;
            if (pivot2 != null)
            {
                var k2 = GameObject.CreatePrimitive(
                    PrimitiveType.Sphere);
                k2.name = "DoorKnob2";
                k2.transform.SetParent(pivot2, false);
                k2.transform.localPosition = horiz
                    ? new Vector3(-knobAt, 1.0f, 0.09f)
                    : new Vector3(0.09f, 1.0f, -knobAt);
                k2.transform.localScale =
                    new Vector3(0.13f, 0.13f, 0.13f);
                var k2Rend = k2.GetComponent<Renderer>();
                k2Rend.sharedMaterial = knobMat;
                k2Rend.shadowCastingMode =
                    ShadowCastingMode.Off;
                Destroy(k2.GetComponent<Collider>());
                knob2 = k2.transform;
            }
            // v0.4.4 door hardware: three hinges per
            // leaf (plate + barrel on the pivot axis),
            // latch tongue, knob rosette disc, locked
            // keyhole plate. Moving pieces hang on the
            // leaf pivot and join the 26m cull list by
            // door position but are excluded from the
            // static merge (name prefix DoorHW) so the
            // swing never freezes. Iron PBR reused
            // (Rusty Metal 02 CC0, DESIGN v0.4.4).
            {
                var hwLeaves = pivot2 != null
                    ? new[] { pivot.transform, pivot2 }
                    : new[] { pivot.transform };
                foreach (var lp in hwLeaves)
                {
                    float sgn = lp == pivot.transform
                        ? 1f : -1f;
                    foreach (float hy in
                        new[] { 0.35f, 1.0f, 1.65f })
                    {
                        var plate = Box("DoorHWHingePlate",
                            lp.position,
                            horiz
                                ? new Vector3(0.26f, 0.09f,
                                    0.13f)
                                : new Vector3(0.13f, 0.09f,
                                    0.26f),
                            ironMat, lp);
                        plate.transform.localPosition =
                            horiz
                            ? new Vector3(sgn * 0.13f, hy,
                                0f)
                            : new Vector3(0f, hy,
                                sgn * 0.13f);
                        RegisterHardware(plate, pos);
                        var barrel = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Cylinder);
                        barrel.name = "DoorHWHingeBarrel";
                        barrel.transform.SetParent(lp,
                            false);
                        barrel.transform.localPosition =
                            new Vector3(0f, hy, 0f);
                        barrel.transform.localScale =
                            new Vector3(0.07f, 0.11f,
                                0.07f);
                        var br = barrel
                            .GetComponent<Renderer>();
                        br.sharedMaterial = ironMat;
                        br.shadowCastingMode =
                            ShadowCastingMode.Off;
                        Destroy(barrel
                            .GetComponent<Collider>());
                        atmoRends.Add(br);
                        hardwareCount++;
                    }
                    float edgeAt = exit ? 0.52f : 1.08f;
                    var tongue = Box("DoorHWLatchTongue",
                        lp.position,
                        horiz
                            ? new Vector3(0.10f, 0.05f,
                                0.04f)
                            : new Vector3(0.04f, 0.05f,
                                0.10f),
                        ironMat, lp);
                    tongue.transform.localPosition = horiz
                        ? new Vector3(sgn * edgeAt, 1.0f,
                            0f)
                        : new Vector3(0f, 1.0f,
                            sgn * edgeAt);
                    RegisterHardware(tongue, pos);
                    var rosette = GameObject
                        .CreatePrimitive(
                            PrimitiveType.Cylinder);
                    rosette.name = "DoorHWKnobRosette";
                    rosette.transform.SetParent(lp,
                        false);
                    rosette.transform.localPosition =
                        horiz
                        ? new Vector3(sgn * knobAt, 1.0f,
                            0f)
                        : new Vector3(0f, 1.0f,
                            sgn * knobAt);
                    rosette.transform.localRotation =
                        horiz
                        ? Quaternion.Euler(90f, 0f, 0f)
                        : Quaternion.Euler(0f, 0f, 90f);
                    rosette.transform.localScale =
                        new Vector3(0.20f, 0.08f, 0.20f);
                    var rr = rosette
                        .GetComponent<Renderer>();
                    rr.sharedMaterial = ironMat;
                    rr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    Destroy(rosette
                        .GetComponent<Collider>());
                    atmoRends.Add(rr);
                    hardwareCount++;
                    if (locked && !exit)
                    {
                        var kplate = Box(
                            "DoorHWKeyholePlate",
                            lp.position,
                            horiz
                                ? new Vector3(0.09f,
                                    0.22f, 0.13f)
                                : new Vector3(0.13f,
                                    0.22f, 0.09f),
                            ironMat, lp);
                        kplate.transform.localPosition =
                            horiz
                            ? new Vector3(knobAt, 0.76f,
                                0f)
                            : new Vector3(0f, 0.76f,
                                knobAt);
                        RegisterHardware(kplate, pos);
                        var khole = Box(
                            "DoorHWKeyhole",
                            lp.position,
                            horiz
                                ? new Vector3(0.03f,
                                    0.08f, 0.14f)
                                : new Vector3(0.14f,
                                    0.08f, 0.03f),
                            darkMat, lp);
                        khole.transform.localPosition =
                            horiz
                            ? new Vector3(knobAt, 0.79f,
                                0f)
                            : new Vector3(0f, 0.79f,
                                knobAt);
                        RegisterHardware(khole, pos);
                    }
                }
                if (!exit)
                {
                    // static strike plate on the latch-side
                    // frame post; merges with atmosphere
                    Vector3 sp = horiz
                        ? pos + new Vector3(0.57f, 1.0f,
                            0f)
                        : pos + new Vector3(0f, 1.0f,
                            0.57f);
                    var strike = Box("DoorStrikePlate", sp,
                        horiz
                            ? new Vector3(0.05f, 0.16f,
                                0.14f)
                            : new Vector3(0.14f, 0.16f,
                                0.05f),
                        ironMat, transform);
                    var sr = strike
                        .GetComponent<Renderer>();
                    sr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    Destroy(strike
                        .GetComponent<Collider>());
                    atmoRends.Add(sr);
                    hardwareCount++;
                }
            }
            var d = new Door
            {
                pivot = pivot.transform,
                pos = pos,
                exit = exit,
                locked = locked,
                wasLocked = locked,
                horiz = horiz,
                gapShadowMat = gapMat,
                knob = knob.transform,
                pivot2 = pivot2,
                knob2 = knob2,
                // deterministic per-door creak pitch
                pitch = 0.82f + 0.36f * Mathf.Abs(
                    Mathf.Sin(pos.x * 12.9898f
                        + pos.z * 78.233f)),
            };
            doors.Add(d);
            if (exit) exitDoor = d;
        }

        // v0.4.4: moving door hardware joins the
        // distance-cull list (position approximated
        // by the door centre at freeze time via
        // transform.position of the piece itself,
        // within 1.1m of the door) and never casts
        // shadows or collides
        void RegisterHardware(GameObject go, Vector3 doorPos)
        {
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>());
            atmoRends.Add(r);
            hardwareCount++;
        }

        // Map v10 (user approved 03:12): 104x76, 28 rooms,
        // spawn bottom-centre, exit directly below,
        // W/N/E mains two fork layers + connector punches.
        // Rects: corridor rects then room rects (world coords).
        static float[][] RoomsRaw =
        {
            new float[] { -4, -28, 4, -22 },
            new float[] { -4, -36, 4, -30 },
            // v0.6.59 audit: this spawn->exit
            // connector only abutted both rooms
            // ({-1,-30,1,-28}); the wall cut only
            // opens segments another rect crosses,
            // so both interfaces built as solid
            // walls and the exit room was sealed --
            // the game could never be won. Overlap
            // 0.5 into each room like every other
            // connector, the cut then opens the
            // 2.6m passage at both ends.
            new float[] { -1, -30.5f, 1, -27.5f },
            new float[] { -15, -26, -3, -24 },
            new float[] { -15, -26, -13, -13 },
            new float[] { -25, -15, -13, -13 },
            new float[] { -25, -15, -23, -1 },
            new float[] { -37, -3, -23, -1 },
            new float[] { -37, -3, -35, 11 },
            new float[] { -25, -3, -23, 13 },
            new float[] { -33, 11, -23, 13 },
            new float[] { -33, 11, -31, 25 },
            new float[] { -15, -15, -13, 5 },
            new float[] { -21, 3, -13, 5 },
            new float[] { -21, 3, -19, 19 },
            new float[] { -29, 17, -19, 19 },
            new float[] { -15, 3, -13, 25 },
            new float[] { -23, 23, -13, 25 },
            new float[] { -23, 23, -21, 33 },
            new float[] { -11, -34, -9, -24 },
            new float[] { -1, -23, 1, -5 },
            new float[] { -9, -7, 1, -5 },
            new float[] { -9, -7, -7, 11 },
            new float[] { -9, 9, -7, 27 },
            new float[] { -13, 25, -7, 27 },
            new float[] { -9, 9, -1, 11 },
            new float[] { -3, 9, -1, 23 },
            new float[] { -1, -7, 9, -5 },
            new float[] { 7, -7, 9, 11 },
            new float[] { 1, 9, 9, 11 },
            new float[] { 1, 9, 3, 25 },
            new float[] { 7, 9, 9, 27 },
            new float[] { 7, 25, 15, 27 },
            new float[] { -1, -15, 7, -13 },
            new float[] { 3, -26, 15, -24 },
            new float[] { 13, -26, 15, -13 },
            new float[] { 13, -15, 25, -13 },
            new float[] { 23, -15, 25, -1 },
            new float[] { 23, -3, 37, -1 },
            new float[] { 35, -3, 37, 11 },
            new float[] { 23, -3, 25, 13 },
            new float[] { 23, 11, 33, 13 },
            new float[] { 31, 11, 33, 25 },
            new float[] { 13, -15, 15, 5 },
            new float[] { 19, 3, 21, 19 },
            new float[] { 19, 17, 29, 19 },
            new float[] { 13, 3, 15, 25 },
            new float[] { 13, 23, 23, 25 },
            new float[] { 21, 23, 23, 33 },
            new float[] { 9, -34, 11, -24 },
            new float[] { -15, 5, -7, 7 },
            new float[] { 7, 14, 15, 16 },
            new float[] { 27, 17, 33, 19 },
            // v0.6.19 audit: these 3 connector rects
            // were listed twice; walls deduped by edge
            // merge but per-rect atmosphere pieces
            // doubled in these corridors
            new float[] { -27, 11, -25, 19 },
            new float[] { -3, 19, 3, 21 },
            new float[] { 31, 17, 34, 19 },
            new float[] { -32, -1, -27, 3 },
            new float[] { -41, 1, -37, 5 },
            new float[] { -37, 15, -33, 19 },
            new float[] { -19, 7, -15, 11 },
            new float[] { -13, 12, -9, 16 },
            new float[] { -7, 18, -3, 22 },
            new float[] { 3, 13, 7, 17 },
            new float[] { 9, 18, 13, 22 },
            new float[] { 26, -1, 31, 3 },
            new float[] { 37, 1, 41, 5 },
            new float[] { 33, 15, 37, 19 },
            new float[] { 15, 7, 19, 11 },
            new float[] { -22, -13, -17, -9 },
            new float[] { -29, -11, -25, -7 },
            new float[] { -19, -6, -15, -2 },
            new float[] { -7, -3, -3, 1 },
            new float[] { 9, -3, 13, 1 },
            new float[] { 3, 2, 7, 6 },
            new float[] { 16, -13, 21, -9 },
            new float[] { 25, -11, 29, -7 },
            new float[] { 15, -6, 19, -2 },
            new float[] { -25, 33, -19, 37 },
            new float[] { 19, 33, 25, 37 },
            new float[] { -13, 27, -8, 32 },
            new float[] { 11, 27, 16, 32 },
            new float[] { -13, -37, -7, -34 },
            new float[] { 7, -37, 13, -34 },
            new float[] { 7, -17, 12, -11 },
        };
        // room rects only (last 28 of Rooms) for props/books
        const int RoomStart = 56; // v0.6.19 dup rects removed
        // x, z, horizontal-wall?, kind 0=open 1=locked 2=exit
        static object[][] MapDoorsRaw =
        {
            new object[] { -29f, -1f, true, 0 }, // 西1
            new object[] { -37f, 3f, false, 0 }, // 西2
            new object[] { -33f, 17f, false, 0 }, // 西3
            new object[] { -19f, 9f, false, 0 }, // 西4
            new object[] { -13f, 14f, false, 0 }, // 西5
            new object[] { -7f, 20f, false, 0 }, // 北1
            new object[] { 3f, 15f, false, 0 }, // 北2
            new object[] { 9f, 20f, false, 0 }, // 北3
            new object[] { 29f, -1f, true, 0 }, // 东1
            new object[] { 37f, 3f, false, 0 }, // 东2
            new object[] { 33f, 18f, false, 0 }, // 东3
            new object[] { 19f, 9f, false, 1 }, // 东4
            new object[] { -19f, -13f, true, 0 }, // 西6
            new object[] { -25f, -9f, false, 0 }, // 西7
            new object[] { -15f, -4f, false, 0 }, // 西8
            new object[] { -7f, -1f, false, 0 }, // 北4
            new object[] { 9f, -1f, false, 0 }, // 北5
            new object[] { 7f, 4f, false, 0 }, // 北6
            new object[] { 19f, -13f, true, 0 }, // 东5
            new object[] { 25f, -9f, false, 0 }, // 东6
            new object[] { 15f, -4f, false, 0 }, // 东7
            new object[] { -22f, 33f, true, 1 }, // 西9
            new object[] { 22f, 33f, true, 1 }, // 东8
            new object[] { -11f, 27f, true, 0 }, // 北7
            new object[] { 13f, 27f, true, 1 }, // 北8
            new object[] { -10f, -34f, true, 0 }, // 西10
            new object[] { 10f, -34f, true, 0 }, // 东9
            new object[] { 7f, -14f, false, 0 }, // 北9
            // v0.6.68 user device feedback: the exit
            // door sat at the far end of the south
            // corridor (world z=-46.8), so turning
            // round at spawn showed only the broken
            // 2.6m connector mouth in the south wall
            // (bare posts, no door) and escaping meant
            // walking that whole corridor again. The
            // big door now fills the spawn room's
            // south wall itself (raw z=-28, world
            // -36.4, 3.9m behind spawn): the wall
            // segment there is cut away by the
            // connector, so this door takes the
            // unmatched-door rebuild below -- a 2.6m
            // wall piece with the door gap and lintel
            // exactly filling the mouth, no side
            // holes. West/north/east corridor mouths
            // unchanged.
            new object[] { 0f, -28f, true, 2 }, // exit, spawn south wall
        };
        // v0.6.43 spawn presets: 6 sets rotate in
        // order, then cycle. Preset 1 fixed as
        // annotated. Locked rooms west9/north8/
        // east4/east8 ALWAYS hold a book (never a
        // key, never empty). Every preset: 14
        // books (4 locked + 10 open, 8 needed so
        // never soft-locked), 4 keys all outside
        // locks (may share an open room with a
        // book). Open-book rooms overlap <=4
        // between any two presets. Maps:
        // preset1..6-map.png.
        static float[][][] BookPresetsRaw =
        {
            new float[][] { // preset 1
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { -35.0f, 17.0f }, // 西3
                new float[] { -10.5f, 29.5f }, // 北7
                new float[] { 35.0f, 17.0f }, // 东3
                new float[] { -39.0f, 3.0f }, // 西2
                new float[] { -17.0f, 9.0f }, // 西4
                new float[] { 5.0f, 15.0f }, // 北2
                new float[] { 27.0f, -9.0f }, // 东6
                new float[] { -27.0f, -9.0f }, // 西7
                new float[] { -11.0f, 14.0f }, // 西5
                new float[] { 11.0f, 20.0f }, // 北3
            },
            new float[][] { // preset 2
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { 38.2f, 3.6f }, // 东2
                new float[] { 16.2f, -3.4f }, // 东7
                new float[] { 9.2f, -34.9f }, // 东9
                new float[] { -5.8f, -0.4f }, // 北4
                new float[] { 10.2f, -0.4f }, // 北5
                new float[] { 4.2f, 4.6f }, // 北6
                new float[] { -30.3f, 1.6f }, // 西1
                new float[] { -10.8f, -34.9f }, // 西10
                new float[] { -20.3f, -10.4f }, // 西6
                new float[] { -17.8f, -3.4f }, // 西8
            },
            new float[][] { // preset 3
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { 29.3f, 0.4f }, // 东1
                new float[] { 19.3f, -11.6f }, // 东5
                new float[] { 10.8f, -36.1f }, // 东9
                new float[] { -4.2f, 19.4f }, // 北1
                new float[] { 11.8f, 19.4f }, // 北3
                new float[] { 11.8f, -1.6f }, // 北5
                new float[] { 10.3f, -14.6f }, // 北9
                new float[] { -9.2f, -36.1f }, // 西10
                new float[] { -38.2f, 2.4f }, // 西2
                new float[] { -10.2f, 13.4f }, // 西5
            },
            new float[][] { // preset 4
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { 38.2f, 2.4f }, // 东2
                new float[] { 34.2f, 16.4f }, // 东3
                new float[] { 17.7f, -11.6f }, // 东5
                new float[] { 26.2f, -9.6f }, // 东6
                new float[] { -5.8f, 19.4f }, // 北1
                new float[] { 4.2f, 14.4f }, // 北2
                new float[] { -5.8f, -1.6f }, // 北4
                new float[] { -30.3f, 0.4f }, // 西1
                new float[] { -17.8f, 8.4f }, // 西4
                new float[] { -20.3f, -11.6f }, // 西6
            },
            new float[][] { // preset 5
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { 29.3f, 1.6f }, // 东1
                new float[] { 17.8f, -3.4f }, // 东7
                new float[] { -4.2f, 20.6f }, // 北1
                new float[] { -4.2f, -0.4f }, // 北4
                new float[] { 5.8f, 4.6f }, // 北6
                new float[] { -9.7f, 30.1f }, // 北7
                new float[] { 10.3f, -13.4f }, // 北9
                new float[] { -10.2f, 14.6f }, // 西5
                new float[] { -26.2f, -8.4f }, // 西7
                new float[] { -16.2f, -3.4f }, // 西8
            },
            new float[][] { // preset 6
                new float[] { -22.0f, 35.0f }, // 西9
                new float[] { 13.5f, 29.5f }, // 北8
                new float[] { 17.0f, 9.0f }, // 东4
                new float[] { 22.0f, 35.0f }, // 东8
                new float[] { 28.5f, 1.8f }, // 东1
                new float[] { 18.5f, -10.2f }, // 东5
                new float[] { 27.0f, -8.2f }, // 东6
                new float[] { 11.0f, -0.2f }, // 北5
                new float[] { -10.5f, 30.3f }, // 北7
                new float[] { 9.5f, -13.2f }, // 北9
                new float[] { -29.5f, 1.8f }, // 西1
                new float[] { -35.0f, 17.8f }, // 西3
                new float[] { -19.5f, -10.2f }, // 西6
                new float[] { -27.0f, -8.2f }, // 西7
            },
        };
        static float[][][] KeyPresetsRaw =
        {
            new float[][] { // preset 1
                new float[] { -10.0f, -35.5f }, // 西10
                new float[] { 9.5f, -14.0f }, // 北9
                new float[] { 10.0f, -35.5f }, // 东9
                new float[] { -19.5f, -11.0f }, // 西6
            },
            new float[][] { // preset 2
                new float[] { -34.2f, 16.4f }, // 西3
                new float[] { -9.7f, 28.9f }, // 北7
                new float[] { 35.8f, 16.4f }, // 东3
                new float[] { -16.2f, 8.4f }, // 西4
            },
            new float[][] { // preset 3
                new float[] { -27.8f, -8.4f }, // 西7
                new float[] { 26.2f, -8.4f }, // 东6
                new float[] { 4.2f, 15.6f }, // 北2
                new float[] { -17.8f, -3.4f }, // 西8
            },
            new float[][] { // preset 4
                new float[] { -38.2f, 3.6f }, // 西2
                new float[] { 11.8f, 20.6f }, // 北3
                new float[] { 39.8f, 3.6f }, // 东2
                new float[] { -9.2f, -34.9f }, // 西10
            },
            new float[][] { // preset 5
                new float[] { -35.8f, 16.4f }, // 西3
                new float[] { 34.2f, 16.4f }, // 东3
                new float[] { 4.2f, 14.4f }, // 北2
                new float[] { 9.2f, -36.1f }, // 东9
            },
            new float[][] { // preset 6
                new float[] { -39.0f, 2.2f }, // 西2
                new float[] { -17.0f, 8.2f }, // 西4
                new float[] { 11.0f, 19.2f }, // 北3
                new float[] { 39.0f, 2.2f }, // 东2
            },
        };

        // v0.6.3 map enlarged 1.3x (user: corridors
        // too narrow): v10 topology unchanged, layout
        // coords scaled, doors keep human size (gap
        // width / leaf / hardware unscaled in Wall()).
        const float MapScale = 1.3f;
        static float[][] ScaleRects(float[][] src)
        {
            var dst = new float[src.Length][];
            for (int i = 0; i < src.Length; i++)
            {
                dst[i] = new float[src[i].Length];
                for (int j = 0; j < src[i].Length; j++)
                    dst[i][j] = src[i][j] * MapScale;
            }
            return dst;
        }
        static readonly float[][] Rooms =
            ScaleRects(RoomsRaw);
        static float[][][] ScalePresets(float[][][] src)
        {
            var dst = new float[src.Length][][];
            for (int i = 0; i < src.Length; i++)
                dst[i] = ScaleRects(src[i]);
            return dst;
        }
        static readonly float[][][] BookPresets =
            ScalePresets(BookPresetsRaw);
        static readonly float[][][] KeyPresets =
            ScalePresets(KeyPresetsRaw);
        int spawnPreset;
        static readonly object[][] MapDoors =
            ScaleDoors(MapDoorsRaw);
        static object[][] ScaleDoors(object[][] src)
        {
            var dst = new object[src.Length][];
            for (int i = 0; i < src.Length; i++)
                dst[i] = new object[] {
                    (float)src[i][0] * MapScale,
                    (float)src[i][1] * MapScale,
                    src[i][2], src[i][3] };
            return dst;
        }

        // v0.6.160 audit: the four Raw tables
        // above only feed the scaled copies
        // (Rooms/MapDoors/BookPresets/
        // KeyPresets) during static init and
        // are never read again, but as static
        // readonly they duplicated the scaled
        // tables resident all session (~250
        // sub-arrays plus the door table's
        // boxed values). Drop them once every
        // field initializer has run; the
        // scaled tables are value-identical.
        static ElandrulaGame()
        {
            RoomsRaw = null;
            MapDoorsRaw = null;
            BookPresetsRaw = null;
            KeyPresetsRaw = null;
        }

        void BuildHouse()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // v0.2.9 fog layers: a touch denser and
            // warm-black, so the lit far end of a
            // corridor melts into warm dark, never grey;
            // camera bg stays pure black, flash off is
            // still near-black (v0.2.2 audit holds)
            RenderSettings.fogDensity = 0.028f; // v0.6.5 gen-1
            RenderSettings.fogColor =
                Color.black; // v0.6.5 gen-1 black fog
            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight =
                new Color(0.10f, 0.10f, 0.11f); // v0.6.5 gen-1 ambient

            Box("Floor", new Vector3(0f, -0.1f, 0f),
                new Vector3(138f, 0.2f, 102f), floorMat, transform);
            Box("Ceiling", new Vector3(0f, 3.1f, 0f),
                new Vector3(138f, 0.2f, 102f), ceilMat, transform);
            atmoRends.Add(Box("ExitFloor",
                new Vector3(0f, -0.1f, -36.95f),
                new Vector3(5.2f, 0.2f, 1.5f), darkMat,
                transform).GetComponent<Renderer>());
            // v0.6.76 user: no empty room behind
            // the exit door. The black outside
            // backdrop sat at z=-53.3, past a whole
            // empty chamber the player could walk
            // into (and, short of 8 books, never
            // win from). Seal the view 1.15m past
            // the door face: opening shows black
            // outside, stepping through wins.
            atmoRends.Add(Box("Outside",
                new Vector3(0f, 1.5f, -37.7f),
                new Vector3(5.2f, 3f, 0.3f), darkMat,
                transform).GetComponent<Renderer>());
            // v0.6.12 audit: exit passage had no side
            // walls or ceiling past the exit door, the
            // player could sidestep the win line into
            // the void outside the map; seal the strip
            foreach (float sx in new[] { -2.6f, 2.6f })
                atmoRends.Add(Box("ExitSideWall",
                    new Vector3(sx, 1.5f, -36.95f),
                    new Vector3(0.25f, 3f, 1.5f),
                    wallMat, transform)
                    .GetComponent<Renderer>());
            atmoRends.Add(Box("ExitCeiling",
                new Vector3(0f, 3.1f, -36.95f),
                new Vector3(5.2f, 0.2f, 1.5f), ceilMat,
                transform).GetComponent<Renderer>());

            // collect room edges, merge collinear overlaps so
            // shared walls are built once with their door gaps
            var segs = new List<float[]>();
            foreach (var r in Rooms)
            {
                segs.Add(new[] { r[0], r[1], r[2], r[1] });
                segs.Add(new[] { r[0], r[3], r[2], r[3] });
                segs.Add(new[] { r[0], r[1], r[0], r[3] });
                segs.Add(new[] { r[2], r[1], r[2], r[3] });
            }
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < segs.Count && !merged; i++)
                for (int j = i + 1; j < segs.Count; j++)
                {
                    var a = segs[i]; var b = segs[j];
                    bool aH = Mathf.Abs(a[3] - a[1]) < 0.01f;
                    bool bH = Mathf.Abs(b[3] - b[1]) < 0.01f;
                    if (aH != bH) continue;
                    if (aH && Mathf.Abs(a[1] - b[1]) > 0.01f) continue;
                    if (!aH && Mathf.Abs(a[0] - b[0]) > 0.01f) continue;
                    float a1 = aH ? Mathf.Min(a[0], a[2])
                                  : Mathf.Min(a[1], a[3]);
                    float a2 = aH ? Mathf.Max(a[0], a[2])
                                  : Mathf.Max(a[1], a[3]);
                    float b1 = aH ? Mathf.Min(b[0], b[2])
                                  : Mathf.Min(b[1], b[3]);
                    float b2 = aH ? Mathf.Max(b[0], b[2])
                                  : Mathf.Max(b[1], b[3]);
                    if (b1 > a2 + 0.01f || a1 > b2 + 0.01f) continue;
                    float lo = Mathf.Min(a1, b1);
                    float hi = Mathf.Max(a2, b2);
                    segs[i] = aH
                        ? new[] { lo, a[1], hi, a[1] }
                        : new[] { a[0], lo, a[0], hi };
                    segs.RemoveAt(j);
                    merged = true;
                    break;
                }
            }
            var cutSegs = new List<float[]>();
            foreach (var sg in segs)
            {
                bool h0 = Mathf.Abs(sg[3] - sg[1]) < 0.01f;
                float lo0 = h0 ? Mathf.Min(sg[0], sg[2])
                               : Mathf.Min(sg[1], sg[3]);
                float hi0 = h0 ? Mathf.Max(sg[0], sg[2])
                               : Mathf.Max(sg[1], sg[3]);
                var cuts0 = new List<float[]> { new[] { lo0, hi0 } };
                foreach (var r in Rooms)
                {
                    float c1, c2;
                    if (h0)
                    {
                        if (!(sg[1] > r[1] + 0.01f
                              && sg[1] < r[3] - 0.01f)) continue;
                        c1 = r[0]; c2 = r[2];
                    }
                    else
                    {
                        if (!(sg[0] > r[0] + 0.01f
                              && sg[0] < r[2] - 0.01f)) continue;
                        c1 = r[1]; c2 = r[3];
                    }
                    var nxt = new List<float[]>();
                    foreach (var c in cuts0)
                    {
                        if (c1 > c[0]) nxt.Add(new[] { c[0],
                            Mathf.Min(c[1], c1) });
                        if (c2 < c[1]) nxt.Add(new[] {
                            Mathf.Max(c[0], c2), c[1] });
                    }
                    cuts0 = nxt;
                }
                foreach (var c in cuts0)
                {
                    if (c[1] - c[0] < 0.05f) continue;
                    cutSegs.Add(h0
                        ? new[] { c[0], sg[1], c[1], sg[1] }
                        : new[] { sg[0], c[0], sg[0], c[1] });
                }
            }
            segs = cutSegs;
            var matchedDoors = new HashSet<int>();
            foreach (var s in segs)
            {
                bool horiz = Mathf.Abs(s[3] - s[1]) < 0.01f;
                var gaps = new List<float>();
                var lockedAt = new HashSet<float>();
                float exitAt = float.NaN;
                for (int di = 0; di < MapDoors.Length; di++)
                {
                    var d = MapDoors[di];
                    float dx = (float)d[0], dz = (float)d[1];
                    bool dh = (bool)d[2];
                    int kind = (int)d[3];
                    if (dh != horiz) continue;
                    float at = float.NaN;
                    if (horiz && Mathf.Abs(dz - s[1]) < 0.01f
                        && dx > Mathf.Min(s[0], s[2])
                        && dx < Mathf.Max(s[0], s[2]))
                        at = dx;
                    if (!horiz && Mathf.Abs(dx - s[0]) < 0.01f
                        && dz > Mathf.Min(s[1], s[3])
                        && dz < Mathf.Max(s[1], s[3]))
                        at = dz;
                    if (float.IsNaN(at)) continue;
                    matchedDoors.Add(di);
                    gaps.Add(at);
                    if (kind == 1) lockedAt.Add(at);
                    if (kind == 2) exitAt = at;
                }
                // v0.3.0 audit: lockedAt was computed but
                // null was passed, so locked-room doors
                // lost their identity (iron tier, music
                // depth step, rattle branch all dead)
                Wall(s[0], s[1], s[2], s[3], exitAt, lockedAt,
                    gaps.ToArray());
            }
            // v0.6.12 audit: a connector rect crossing a
            // room wall cuts the door's wall segment out
            // entirely (east-3 room), so that door never
            // matched a segment and was never built --
            // 28 of 29 doors, one room mouth a bare
            // 2.6m hole. Rebuild a 2.6m wall piece with
            // the door gap for any unmatched door.
            for (int di = 0; di < MapDoors.Length; di++)
            {
                if (matchedDoors.Contains(di)) continue;
                var d = MapDoors[di];
                float dx = (float)d[0], dz = (float)d[1];
                bool dh = (bool)d[2];
                int kind = (int)d[3];
                var lockedAt = new HashSet<float>();
                if (kind == 1) lockedAt.Add(dh ? dx : dz);
                Debug.Log("[Elandrula] unmatched door rebuilt at "
                    + dx + "," + dz);
                if (dh)
                    Wall(dx - 1.3f, dz, dx + 1.3f, dz,
                        kind == 2 ? dx : float.NaN,
                        lockedAt, dx);
                else
                    Wall(dx, dz - 1.3f, dx, dz + 1.3f,
                        kind == 2 ? dz : float.NaN,
                        lockedAt, dz);
            }
            // v0.6.42 user: books and keys placed.
            // 14 books per preset (>=10 open-room),
            // 4 keys all outside the locked rooms.
            PlaceBooks();
            PlaceKeys();
            // v0.6.76 user: shelf units scrapped
            // -- no placement, books stay on
            // the floor in room corners
        }

        // v0.1.6 atmosphere: damp stain decals on real wall
        // segments, ceiling beams, dust in
        // the flashlight beam. Scene only, no furniture.
        // Stains: ambientCG Leaking001/003/006/008 CC0
        // (https://ambientcg.com/a/Leaking006 etc).
        // Cobweb: no CC0 transparent cobweb found on Poly
        // Haven/ambientCG/OpenGameArt; skipped, not drawn.
        IEnumerator BuildAtmosphereRoutine()
        {
            // v0.6.5 sliced by section: was one
            // ~1s editor frame, intro stutter
            var rng = new System.Random(20251226);
            // v0.6.54 audit: wall decals only
            // checked centre distance to doors,
            // so wide pieces crossed the door
            // gap / frame or ran past segment
            // ends into corners and openings,
            // floating in air. A decal fits
            // only if its whole width stays on
            // the segment and clear of any door
            // frame on the same wall line.
            bool DecalFits(float[] sg, bool horiz,
                float a1, float a2, float at,
                float halfW)
            {
                if (at - halfW < a1 + 0.02f
                    || at + halfW > a2 - 0.02f)
                    return false;
                foreach (var d in doors)
                {
                    if (d.horiz != horiz) continue;
                    float line = horiz ? d.pos.z
                        : d.pos.x;
                    float sgLine = horiz ? sg[1]
                        : sg[0];
                    if (Mathf.Abs(line - sgLine)
                        > 0.01f) continue;
                    float dAt = horiz ? d.pos.x
                        : d.pos.z;
                    if (dAt < a1 || dAt > a2)
                        continue;
                    if (Mathf.Abs(at - dAt)
                        < halfW + 0.72f)
                        return false;
                }
                return true;
            }
            // --- damp stains on wall faces ---
            var stainMats = new List<Material>();
            for (int i = 1; i <= 4; i++)
            {
                var tex = Resources.Load<Texture2D>(
                    "TexturesV016/stain" + i);
                if (tex == null) continue;
                var m = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"));
                m.SetTexture("_BaseMap", tex);
                m.color = new Color(0.55f, 0.58f, 0.50f, 0.9f);
                m.SetFloat("_Smoothness", 0.05f); // v0.6.5 matte
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine
                    .Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine
                    .Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                stainMats.Add(m);
            }
            // v0.2.4 stain tint per region: west greener
            // and heavier, east warmer and fainter
            var stainRegionMats = new List<Material>[4];
            // v0.6.71 effects: stain alpha
            // 0.72-0.95 read as stickers under
            // the spot; 0.58-0.78 keeps the
            // regional damp order (west wettest)
            var stainTints = new[]
            {
                new Color(0.55f, 0.58f, 0.50f, 0.70f),
                new Color(0.42f, 0.58f, 0.44f, 0.78f),
                new Color(0.46f, 0.52f, 0.60f, 0.70f),
                new Color(0.62f, 0.54f, 0.44f, 0.58f),
            };
            for (int ri = 0; ri < 4; ri++)
            {
                stainRegionMats[ri] = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = stainTints[ri];
                    stainRegionMats[ri].Add(cm);
                }
            }
            int stainCount = 0;
            if (stainMats.Count > 0)
            foreach (var sg in wallSegs)
            {
                bool horiz = Mathf.Abs(sg[3] - sg[1]) < 0.01f;
                float a1 = horiz ? Mathf.Min(sg[0], sg[2])
                                 : Mathf.Min(sg[1], sg[3]);
                float a2 = horiz ? Mathf.Max(sg[0], sg[2])
                                 : Mathf.Max(sg[1], sg[3]);
                float len = a2 - a1;
                if (len < 2.2f) continue;
                int n = len > 7f ? 2 : 1;
                for (int k = 0; k < n; k++)
                {
                    float at = a1 + len * (0.22f
                        + 0.56f * (float)rng.NextDouble());
                    Vector3 centre = horiz
                        ? new Vector3(at, 0f, sg[1])
                        : new Vector3(sg[0], 0f, at);
                    // v0.2.4 damp density: west wettest,
                    // east driest (skip probability)
                    int sreg = RegionAt(centre.x, centre.z);
                    float skip = sreg == 1 ? 0.42f
                        : sreg == 2 ? 0.56f
                        : sreg == 3 ? 0.74f : 0.62f;
                    if (rng.NextDouble() < skip) continue;
                    bool nearDoor = false;
                    foreach (var d in doors)
                        if (Vector3.Distance(centre, d.pos)
                            < 1.5f) { nearDoor = true; break; }
                    if (nearDoor) continue;
                    float w = 1.1f + (float)rng.NextDouble()
                        * 1.3f;
                    float h = w * (0.55f
                        + (float)rng.NextDouble() * 0.5f);
                    float y = h * 0.42f
                        + (float)rng.NextDouble() * 0.35f;
                    if (!DecalFits(sg, horiz, a1, a2,
                            at, w * 0.5f)) continue;
                    var mat = stainRegionMats[sreg][rng.Next(
                        stainRegionMats[sreg].Count)];
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var quad = GameObject.CreatePrimitive(
                            PrimitiveType.Quad);
                        quad.name = "DampStain";
                        quad.transform.SetParent(transform,
                            false);
                        Vector3 pos = horiz
                            ? new Vector3(at, y,
                                sg[1] + side * 0.132f)
                            : new Vector3(sg[0]
                                + side * 0.132f, y, at);
                        quad.transform.position = pos;
                        float flip = rng.NextDouble() < 0.5
                            ? -1f : 1f;
                        quad.transform.localScale =
                            new Vector3(w * flip, h, 1f);
                        quad.transform.rotation = horiz
                            ? Quaternion.Euler(0f,
                                side > 0f ? 0f : 180f, 0f)
                            : Quaternion.Euler(0f,
                                side > 0f ? 90f : -90f, 0f);
                        var qr = quad.GetComponent<Renderer>();
                        qr.sharedMaterial = mat;
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad.GetComponent<Collider>());
                        stainCount++;
                    }
                }
            }
            // v0.6.136 audit: the if(false)
            // puddle build block (dead since
            // v0.6.3) removed; its rng draws
            // were never consumed.
            yield return null; // v0.6.5 slice
            // --- ceiling beams over corridors and rooms ---
            var beamMat = ResMat("Plank", 3f);
            int beamCount = 0;
            // v0.2.2 beam-bay shadow bands: near-black
            // stain-texture quads on the ceiling beside
            // each beam (ambientCG Leaking CC0 reuse), so
            // bays between beams read darker under the
            // flashlight; culled with atmosphere
            int beamShadowCount = 0;
            Material beamShadowMat = null;
            {
                var stex = Resources.Load<Texture2D>(
                    "TexturesV016/stain1");
                if (stex != null)
                {
                    beamShadowMat = new Material(Shader.Find(
                        "Universal Render Pipeline/Lit"));
                    beamShadowMat.SetTexture("_BaseMap", stex);
                    beamShadowMat.color =
                        new Color(0.02f, 0.02f, 0.02f, 0.65f); // v0.6.71 effects: beam shadow 0.82->0.65
                    beamShadowMat.SetFloat("_Smoothness", 0f);
                    beamShadowMat.SetFloat("_Surface", 1f);
                    beamShadowMat.SetInt("_SrcBlend",
                        (int)UnityEngine.Rendering
                            .BlendMode.SrcAlpha);
                    beamShadowMat.SetInt("_DstBlend",
                        (int)UnityEngine.Rendering.BlendMode
                            .OneMinusSrcAlpha);
                    beamShadowMat.SetInt("_ZWrite", 0);
                    beamShadowMat.renderQueue = 2995;
                }
            }
            for (int i = 0; i < Rooms.Length; i++)
            {
                var r = Rooms[i];
                float w = r[2] - r[0], dpt = r[3] - r[1];
                bool alongX = w >= dpt;
                float span = alongX ? dpt : w;
                float run = alongX ? w : dpt;
                // v0.2.4 beam density follows room size:
                // large rooms ~4.5m, medium/corridors 6m,
                // small rooms one centred beam
                bool isRoom = i >= RoomStart;
                float area = w * dpt;
                if (run < (isRoom ? 3.5f : 4.5f)
                    || span > 9f) continue;
                float spacing = !isRoom ? 6f
                    : area >= 20f ? 3.2f
                    : area >= 12f ? 4.2f : 6f;
                float t0 = !isRoom ? 3f
                    : area < 12f ? run / 2f : 1.6f;
                for (float t = t0; t < run - 1f
                    && beamCount < 200; t += spacing) // v0.6.54 cap was 150, map needs 180: east/south/locked rooms got no beams
                {
                    Vector3 pos = alongX
                        ? new Vector3(r[0] + t, 2.74f,
                            (r[1] + r[3]) / 2f)
                        : new Vector3((r[0] + r[2]) / 2f,
                            2.74f, r[1] + t);
                    // v0.6.54 audit: span+0.3 ends
                    // floated over junction
                    // openings (61 beam ends in
                    // open space); flush with the
                    // wall inner faces instead
                    Vector3 scale = alongX
                        ? new Vector3(0.24f, 0.26f, span - 0.25f)
                        : new Vector3(span - 0.25f, 0.26f, 0.24f);
                    var beam = Box("Beam", pos, scale,
                        beamMat, transform);
                    atmoRends.Add(beam
                        .GetComponent<Renderer>());
                    Destroy(beam.GetComponent<Collider>());
                    beamCount++;
                    if (beamShadowMat != null)
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        var band = GameObject
                            .CreatePrimitive(PrimitiveType.Quad);
                        band.name = "BeamShadow";
                        band.transform.SetParent(transform,
                            false);
                        // v0.6.54 audit: band long
                        // axis ran across the beam
                        // (through side walls in
                        // rooms) and floated 10.5cm
                        // below the ceiling; yaw
                        // swapped so it runs along
                        // the beam, y贴天花底3.0
                        band.transform.position = alongX
                            ? new Vector3(r[0] + t
                                + sd * 0.85f, 2.988f,
                                (r[1] + r[3]) / 2f)
                            : new Vector3((r[0] + r[2]) / 2f,
                                2.988f,
                                r[1] + t + sd * 0.85f);
                        band.transform.rotation =
                            Quaternion.Euler(90f,
                                alongX ? 90f : 0f, 0f);
                        band.transform.localScale =
                            new Vector3(span - 0.2f, 1.5f, 1f);
                        var br = band.GetComponent<Renderer>();
                        br.sharedMaterial = beamShadowMat;
                        br.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(br);
                        Destroy(band.GetComponent<Collider>());
                        beamShadowCount++;
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.1.8 rusty pipes along corridor
            // ceilings (environment, not furniture):
            // Poly Haven Rusty Metal 02 CC0
            // https://polyhaven.com/a/rusty_metal_02 ---
            // v0.6.33: pipes/valves/flanges/clamps removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.1.8 wall crack decals: Poly Haven
            // Cracked Concrete Wall CC0
            // https://polyhaven.com/a/cracked_concrete_wall
            // (alpha from the photo's dark crack lines;
            // ambientCG has no wall-crack decal) ---
            int crackCount = 0;
            var crackMats = new List<Material>();
            for (int i = 1; i <= 3; i++)
            {
                var tex = Resources.Load<Texture2D>(
                    "TexturesV018/crack" + i);
                if (tex == null) continue;
                var m = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"));
                m.SetTexture("_BaseMap", tex);
                m.color = new Color(0.8f, 0.8f, 0.78f, 0.95f);
                m.SetFloat("_Smoothness", 0.05f); // v0.6.5
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine
                    .Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine
                    .Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3000;
                crackMats.Add(m);
            }
            if (crackMats.Count > 0)
            foreach (var sg in wallSegs)
            {
                bool horiz = Mathf.Abs(sg[3] - sg[1]) < 0.01f;
                float a1 = horiz ? Mathf.Min(sg[0], sg[2])
                                 : Mathf.Min(sg[1], sg[3]);
                float a2 = horiz ? Mathf.Max(sg[0], sg[2])
                                 : Mathf.Max(sg[1], sg[3]);
                float len = a2 - a1;
                if (len < 3f) continue;
                if (rng.NextDouble() < 0.72) continue;
                float at = a1 + len * (0.25f
                    + 0.5f * (float)rng.NextDouble());
                Vector3 centre = horiz
                    ? new Vector3(at, 0f, sg[1])
                    : new Vector3(sg[0], 0f, at);
                bool nearDoor = false;
                foreach (var d in doors)
                    if (Vector3.Distance(centre, d.pos)
                        < 1.6f) { nearDoor = true; break; }
                if (nearDoor) continue;
                float w = 1.3f + (float)rng.NextDouble()
                    * 0.9f;
                if (!DecalFits(sg, horiz, a1, a2,
                        at, w * 0.5f)) continue;
                float y = 1.5f + (float)rng.NextDouble()
                    * 0.7f;
                var mat = crackMats[rng.Next(
                    crackMats.Count)];
                foreach (float side in new[] { -1f, 1f })
                {
                    var quad = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    quad.name = "WallCrack";
                    quad.transform.SetParent(transform,
                        false);
                    quad.transform.position = horiz
                        ? new Vector3(at, y,
                            sg[1] + side * 0.134f)
                        : new Vector3(sg[0] + side * 0.134f,
                            y, at);
                    float flip = rng.NextDouble() < 0.5
                        ? -1f : 1f;
                    quad.transform.localScale =
                        new Vector3(w * flip, w, 1f);
                    quad.transform.rotation = horiz
                        ? Quaternion.Euler(0f,
                            side > 0f ? 0f : 180f, 0f)
                        : Quaternion.Euler(0f,
                            side > 0f ? 90f : -90f, 0f);
                    var qr = quad.GetComponent<Renderer>();
                    qr.sharedMaterial = mat;
                    qr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(qr);
                    Destroy(quad.GetComponent<Collider>());
                    crackCount++;
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.1.9 wall hooks + nail marks (iron
            // geometry, existing rust material) ---
            foreach (var sg in wallSegs)
            {
                bool horiz = Mathf.Abs(sg[3] - sg[1]) < 0.01f;
                float a1 = horiz ? Mathf.Min(sg[0], sg[2])
                                 : Mathf.Min(sg[1], sg[3]);
                float a2 = horiz ? Mathf.Max(sg[0], sg[2])
                                 : Mathf.Max(sg[1], sg[3]);
                float len = a2 - a1;
                if (len < 4f) continue;
                if (rng.NextDouble() < 0.82) continue;
                float at = a1 + len * (0.3f
                    + 0.4f * (float)rng.NextDouble());
                Vector3 centre = horiz
                    ? new Vector3(at, 0f, sg[1])
                    : new Vector3(sg[0], 0f, at);
                bool nearDoorH = false;
                foreach (var d in doors)
                    if (Vector3.Distance(centre, d.pos)
                        < 1.6f) { nearDoorH = true; break; }
                if (nearDoorH) continue;
                float side = rng.NextDouble() < 0.5
                    ? -1f : 1f;
                float hy = 1.55f
                    + (float)rng.NextDouble() * 0.45f;
                // v0.6.33: wall hook removed, nail marks stay (user: beams only)
                // nail marks: three small dark dots in a
                // loose row beside the hook, same face
                for (int ni = 0; ni < 3; ni++)
                {
                    float na = at + 0.35f + ni * 0.28f;
                    if (na > a2 - 0.3f) break;
                    var nail = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    nail.name = "NailMark";
                    nail.transform.SetParent(transform,
                        false);
                    nail.transform.position = horiz
                        ? new Vector3(na, hy + 0.22f
                            - ni * 0.05f,
                            sg[1] + side * 0.132f)
                        : new Vector3(
                            sg[0] + side * 0.132f,
                            hy + 0.22f - ni * 0.05f, na);
                    nail.transform.localScale =
                        new Vector3(0.05f, 0.05f, 1f);
                    nail.transform.rotation = horiz
                        ? Quaternion.Euler(0f,
                            side > 0f ? 0f : 180f, 0f)
                        : Quaternion.Euler(0f,
                            side > 0f ? 90f : -90f, 0f);
                    var nar = nail.GetComponent<Renderer>();
                    nar.sharedMaterial = darkMat;
                    nar.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(nar);
                    Destroy(nail.GetComponent<Collider>());
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.1.9 corner wear: low stain decals
            // near wall-segment ends (corridor corners),
            // reusing ambientCG Leaking CC0 stains ---
            int cornerCount = 0;
            if (stainMats.Count > 0)
            foreach (var sg in wallSegs)
            {
                bool horiz = Mathf.Abs(sg[3] - sg[1]) < 0.01f;
                float a1 = horiz ? Mathf.Min(sg[0], sg[2])
                                 : Mathf.Min(sg[1], sg[3]);
                float a2 = horiz ? Mathf.Max(sg[0], sg[2])
                                 : Mathf.Max(sg[1], sg[3]);
                if (a2 - a1 < 5f) continue;
                foreach (float endAt in new[]
                    { a1 + 0.55f, a2 - 0.55f })
                {
                    if (rng.NextDouble() < 0.85) continue;
                    Vector3 centre = horiz
                        ? new Vector3(endAt, 0f, sg[1])
                        : new Vector3(sg[0], 0f, endAt);
                    bool nearDoorC = false;
                    foreach (var d in doors)
                        if (Vector3.Distance(centre, d.pos)
                            < 1.5f)
                        { nearDoorC = true; break; }
                    if (nearDoorC) continue;
                    var mat = stainMats[rng.Next(
                        stainMats.Count)];
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var quad = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Quad);
                        quad.name = "CornerWear";
                        quad.transform.SetParent(transform,
                            false);
                        quad.transform.position = horiz
                            ? new Vector3(endAt, 0.42f,
                                sg[1] + side * 0.132f)
                            : new Vector3(
                                sg[0] + side * 0.132f,
                                0.42f, endAt);
                        quad.transform.localScale =
                            new Vector3(0.85f, 0.85f, 1f);
                        quad.transform.rotation = horiz
                            ? Quaternion.Euler(0f,
                                side > 0f ? 0f : 180f, 0f)
                            : Quaternion.Euler(0f,
                                side > 0f ? 90f : -90f, 0f);
                        var qr = quad
                            .GetComponent<Renderer>();
                        qr.sharedMaterial = mat;
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad
                            .GetComponent<Collider>());
                        cornerCount++;
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.2.1 spawn-room scratch marks:
            // ambientCG Scratches005 CC0
            // https://ambientcg.com/a/Scratches005
            // (license https://docs.ambientcg.com/license/)
            // tally-like clusters, no text, no narration ---
            int scratchCount = 0;
            var scratchMats = new List<Material>();
            for (int i = 1; i <= 2; i++)
            {
                var tex = Resources.Load<Texture2D>(
                    "TexturesV021/scratch" + i);
                if (tex == null) continue;
                var m = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"));
                m.SetTexture("_BaseMap", tex);
                m.color = new Color(0.9f, 0.88f, 0.84f,
                    0.95f);
                m.SetFloat("_Smoothness", 0.05f); // v0.6.5
                m.SetFloat("_Surface", 1f);
                m.SetInt("_SrcBlend", (int)UnityEngine
                    .Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine
                    .Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3005;
                scratchMats.Add(m);
            }
            if (scratchMats.Count > 0)
            {
                // spawn room {-4,-28,4,-22}: north wall
                // clusters face the player start; side
                // walls one each; exit room one cluster
                // v0.6.3 coords scaled 1.3x with map
                var spots = new[]
                {
                    // x,y,z, rotY, size
                    new float[] { -3.0f, 1.35f, -28.74f,
                        180f, 1.15f },
                    // v0.6.54 audit: was x0.52,
                    // floating in the north-wall
                    // corridor opening (no wall
                    // x-1.3..1.3); east wall piece
                    new float[] { 1.95f, 1.5f, -28.74f,
                        180f, 0.95f },
                    new float[] { 3.38f, 1.25f, -28.74f,
                        180f, 1.05f },
                    new float[] { -5.06f, 1.4f, -33.15f,
                        90f, 1.0f },
                    new float[] { 5.06f, 1.3f, -31.46f,
                        -90f, 0.9f },
                    new float[] { -3.38f, 1.45f, -39.14f,
                        180f, 0.9f },
                    new float[] { 5.06f, 1.35f, -42.9f,
                        -90f, 0.85f },
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    var sp = spots[i];
                    var quad = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    quad.name = "ScratchMarks";
                    quad.transform.SetParent(transform,
                        false);
                    quad.transform.position = new Vector3(
                        sp[0], sp[1], sp[2]);
                    quad.transform.rotation =
                        Quaternion.Euler(0f, sp[3], 0f);
                    float flip = i % 2 == 0 ? 1f : -1f;
                    quad.transform.localScale = new Vector3(
                        sp[4] * flip, sp[4], 1f);
                    var qr = quad.GetComponent<Renderer>();
                    qr.sharedMaterial = scratchMats[
                        i % scratchMats.Count];
                    qr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(qr);
                    Destroy(quad.GetComponent<Collider>());
                    scratchCount++;
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.2.1 dead-end end walls + junction
            // floor wear (existing CC0 decals reused) ---
            int deadCount = 0, junctionCount = 0;
            {
                bool InsideAny(float px, float pz)
                {
                    foreach (var r in Rooms)
                        if (px > r[0] + 0.05f
                            && px < r[2] - 0.05f
                            && pz > r[1] + 0.05f
                            && pz < r[3] - 0.05f)
                            return true;
                    return false;
                }
                for (int i = 0; i < RoomStart; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0], dpt = r[3] - r[1];
                    bool alongX = w >= dpt;
                    float run = alongX ? w : dpt;
                    if (run < 5f) continue;
                    float zm = (r[1] + r[3]) / 2f;
                    float xm = (r[0] + r[2]) / 2f;
                    // each end: beyond-point outside every
                    // rect and no door there = dead end
                    var ends = alongX
                        ? new[]
                        {
                            new float[] { r[0], zm, -1f, 0f },
                            new float[] { r[2], zm, 1f, 0f },
                        }
                        : new[]
                        {
                            new float[] { xm, r[1], 0f, -1f },
                            new float[] { xm, r[3], 0f, 1f },
                        };
                    foreach (var e in ends)
                    {
                        if (deadCount >= 26) break;
                        float bx = e[0] + e[2] * 0.7f;
                        float bz = e[1] + e[3] * 0.7f;
                        if (InsideAny(bx, bz)) continue;
                        bool doorThere = false;
                        foreach (var d in doors)
                            if (Vector3.Distance(
                                    new Vector3(e[0], 0f,
                                        e[1]), d.pos) < 1.6f)
                            { doorThere = true; break; }
                        if (doorThere) continue;
                        if (rng.NextDouble() < 0.25) continue;
                        float rotY = e[2] < 0f ? 90f
                            : e[2] > 0f ? -90f
                            : e[3] < 0f ? 0f : 180f;
                        float ix = e[0] - e[2] * 0.145f;
                        float iz = e[1] - e[3] * 0.145f;
                        if (crackMats.Count > 0)
                        {
                            var quad = GameObject
                                .CreatePrimitive(
                                    PrimitiveType.Quad);
                            quad.name = "DeadEndCrack";
                            quad.transform.SetParent(
                                transform, false);
                            quad.transform.position =
                                new Vector3(ix, 1.7f, iz);
                            quad.transform.rotation =
                                Quaternion.Euler(0f, rotY,
                                    0f);
                            float cw = 1.4f + (float)rng
                                .NextDouble() * 0.6f;
                            quad.transform.localScale =
                                new Vector3(cw, cw, 1f);
                            var qr = quad.GetComponent<
                                Renderer>();
                            qr.sharedMaterial = crackMats[
                                rng.Next(crackMats.Count)];
                            qr.shadowCastingMode =
                                ShadowCastingMode.Off;
                            atmoRends.Add(qr);
                            Destroy(quad.GetComponent<
                                Collider>());
                        }
                        if (stainMats.Count > 0)
                        {
                            var quad = GameObject
                                .CreatePrimitive(
                                    PrimitiveType.Quad);
                            quad.name = "DeadEndStain";
                            quad.transform.SetParent(
                                transform, false);
                            quad.transform.position =
                                new Vector3(ix, 0.45f, iz);
                            quad.transform.rotation =
                                Quaternion.Euler(0f, rotY,
                                    0f);
                            quad.transform.localScale =
                                new Vector3(1.5f, 0.95f, 1f);
                            var qr = quad.GetComponent<
                                Renderer>();
                            qr.sharedMaterial = stainMats[
                                rng.Next(stainMats.Count)];
                            qr.shadowCastingMode =
                                ShadowCastingMode.Off;
                            atmoRends.Add(qr);
                            Destroy(quad.GetComponent<
                                Collider>());
                        }
                        // v0.6.33: dead-end pipe stub removed (user: beams only)
                        deadCount++;
                    }
                }
                // junction floor wear where corridor
                // rects overlap
                if (stainMats.Count > 0)
                {
                    var placed = new List<Vector2>();
                    for (int i = 0; i < RoomStart
                        && junctionCount < 30; i++)
                    for (int j = i + 1; j < RoomStart
                        && junctionCount < 30; j++)
                    {
                        var a = Rooms[i]; var b = Rooms[j];
                        float ox1 = Mathf.Max(a[0], b[0]);
                        float ox2 = Mathf.Min(a[2], b[2]);
                        float oz1 = Mathf.Max(a[1], b[1]);
                        float oz2 = Mathf.Min(a[3], b[3]);
                        if (ox2 - ox1 < 1.6f
                            || oz2 - oz1 < 1.6f) continue;
                        float cx = (ox1 + ox2) / 2f;
                        float cz = (oz1 + oz2) / 2f;
                        bool near = false;
                        foreach (var q in placed)
                            if (Vector2.Distance(q,
                                    new Vector2(cx, cz))
                                < 3.2f)
                            { near = true; break; }
                        if (near) continue;
                        if (rng.NextDouble() < 0.3) continue;
                        placed.Add(new Vector2(cx, cz));
                        var quad = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Quad);
                        quad.name = "JunctionWear";
                        quad.transform.SetParent(transform,
                            false);
                        quad.transform.position =
                            new Vector3(cx, 0.02f, cz);
                        quad.transform.rotation =
                            Quaternion.Euler(-90f, 0f,
                                (float)rng.NextDouble()
                                    * 180f);
                        float ws = 1.5f + (float)rng
                            .NextDouble() * 0.9f;
                        // v0.6.54: rotated quad
                        // bled through walls past
                        // the overlap; bound it
                        ws = Mathf.Min(ws,
                            Mathf.Min(ox2 - ox1,
                                oz2 - oz1) - 0.3f);
                        quad.transform.localScale =
                            new Vector3(ws, ws, 1f);
                        var qr = quad.GetComponent<
                            Renderer>();
                        qr.sharedMaterial = stainMats[
                            rng.Next(stainMats.Count)];
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad.GetComponent<
                            Collider>());
                        junctionCount++;
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.2.4 regional floor wear + locked
            // door frame hints (existing CC0 decals) ---
            int floorWearCount = 0, lockedHintCount = 0;
            if (stainMats.Count > 0)
            {
                var wearTints = new[]
                {
                    new Color(0.30f, 0.32f, 0.28f, 0.75f),
                    new Color(0.22f, 0.34f, 0.25f, 0.85f),
                    new Color(0.25f, 0.29f, 0.36f, 0.8f),
                    new Color(0.38f, 0.31f, 0.23f, 0.6f),
                };
                var wearMats = new List<Material>[4];
                for (int ri = 0; ri < 4; ri++)
                {
                    wearMats[ri] = new List<Material>();
                    foreach (var sm in stainMats)
                    {
                        var cm = new Material(sm);
                        cm.color = wearTints[ri];
                        cm.SetFloat("_Smoothness", 0.05f); // v0.6.5
                        wearMats[ri].Add(cm);
                    }
                }
                for (int i = 0; i < Rooms.Length
                    && floorWearCount < 64; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0];
                    float dpt = r[3] - r[1];
                    float cx = (r[0] + r[2]) / 2f;
                    float cz = (r[1] + r[3]) / 2f;
                    int reg = RegionAt(cx, cz);
                    // west wettest, east driest
                    float per = reg == 1 ? 18f
                        : reg == 2 ? 26f
                        : reg == 3 ? 44f : 32f;
                    int n = Mathf.Clamp(
                        Mathf.RoundToInt(w * dpt / per),
                        0, 2);
                    for (int k = 0; k < n; k++)
                    {
                        float px = r[0] + w * (0.25f
                            + 0.5f * (float)rng.NextDouble());
                        float pz = r[1] + dpt * (0.25f
                            + 0.5f * (float)rng.NextDouble());
                        var quad = GameObject.CreatePrimitive(
                            PrimitiveType.Quad);
                        quad.name = "RegionFloorWear";
                        quad.transform.SetParent(transform,
                            false);
                        quad.transform.position =
                            new Vector3(px, 0.015f, pz);
                        quad.transform.rotation =
                            Quaternion.Euler(-90f, 0f,
                                (float)rng.NextDouble()
                                    * 180f);
                        float ws = 1.4f + (float)rng
                            .NextDouble() * 1.1f;
                        // v0.6.54: rotated quad
                        // (diag half 0.64ws) bled
                        // through walls into the
                        // next space; shrink to fit
                        float fitW = Mathf.Min(
                            Mathf.Min(px - r[0],
                                r[2] - px),
                            Mathf.Min(pz - r[1],
                                r[3] - pz)) - 0.15f;
                        ws = Mathf.Min(ws,
                            fitW / 0.64f);
                        if (ws < 0.4f)
                        { Destroy(quad); continue; }
                        quad.transform.localScale =
                            new Vector3(ws, ws * 0.8f, 1f);
                        var qr = quad.GetComponent<Renderer>();
                        qr.sharedMaterial = wearMats[reg][
                            rng.Next(wearMats[reg].Count)];
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad.GetComponent<Collider>());
                        floorWearCount++;
                    }
                }
                // locked rooms (kind 1, still openable in
                // this scene version): scratches + heavy
                // low stain beside the frame, worn floor
                // before the threshold, both sides
                foreach (var d in MapDoors)
                {
                    if ((int)d[3] != 1) continue;
                    float dx = (float)d[0];
                    float dz = (float)d[1];
                    bool dh = (bool)d[2];
                    foreach (float side in new[] { -1f, 1f })
                    foreach (float off in new[] { -1.25f, 1.25f }) // v0.6.54 was 0.9: decals crossed gap + buried in stone frame
                    {
                        if (scratchMats.Count > 0)
                        {
                            var sq = GameObject
                                .CreatePrimitive(
                                    PrimitiveType.Quad);
                            sq.name = "LockedScratch";
                            sq.transform.SetParent(transform,
                                false);
                            sq.transform.position = dh
                                ? new Vector3(dx + off, 1.3f,
                                    dz + side * 0.132f)
                                : new Vector3(
                                    dx + side * 0.132f, 1.3f,
                                    dz + off);
                            sq.transform.rotation = dh
                                ? Quaternion.Euler(0f,
                                    side > 0f ? 0f : 180f, 0f)
                                : Quaternion.Euler(0f,
                                    side > 0f ? 90f : -90f, 0f);
                            sq.transform.localScale =
                                new Vector3(0.8f, 0.8f, 1f);
                            var sr = sq.GetComponent<Renderer>();
                            sr.sharedMaterial = scratchMats[
                                rng.Next(scratchMats.Count)];
                            sr.shadowCastingMode =
                                ShadowCastingMode.Off;
                            atmoRends.Add(sr);
                            Destroy(sq.GetComponent<Collider>());
                            lockedHintCount++;
                        }
                        var wq = GameObject.CreatePrimitive(
                            PrimitiveType.Quad);
                        wq.name = "LockedWear";
                        wq.transform.SetParent(transform,
                            false);
                        wq.transform.position = dh
                            ? new Vector3(dx + off, 0.45f,
                                dz + side * 0.134f)
                            : new Vector3(dx + side * 0.134f,
                                0.45f, dz + off);
                        wq.transform.rotation = dh
                            ? Quaternion.Euler(0f,
                                side > 0f ? 0f : 180f, 0f)
                            : Quaternion.Euler(0f,
                                side > 0f ? 90f : -90f, 0f);
                        wq.transform.localScale =
                            new Vector3(1.0f, 0.85f, 1f);
                        var wr = wq.GetComponent<Renderer>();
                        int wreg = RegionAt(dx, dz);
                        wr.sharedMaterial = wearMats[wreg][
                            rng.Next(wearMats[wreg].Count)];
                        wr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(wr);
                        Destroy(wq.GetComponent<Collider>());
                        lockedHintCount++;
                    }
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var fq = GameObject.CreatePrimitive(
                            PrimitiveType.Quad);
                        fq.name = "LockedThresholdWear";
                        fq.transform.SetParent(transform,
                            false);
                        fq.transform.position = dh
                            ? new Vector3(dx, 0.018f,
                                dz + side * 0.8f)
                            : new Vector3(dx + side * 0.8f,
                                0.018f, dz);
                        fq.transform.rotation =
                            Quaternion.Euler(-90f, 0f,
                                (float)rng.NextDouble()
                                    * 180f);
                        fq.transform.localScale =
                            new Vector3(1.7f, 1.2f, 1f);
                        var fr = fq.GetComponent<Renderer>();
                        int freg = RegionAt(dx, dz);
                        fr.sharedMaterial = wearMats[freg][
                            rng.Next(wearMats[freg].Count)];
                        fr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(fr);
                        Destroy(fq.GetComponent<Collider>());
                        lockedHintCount++;
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.2.7 ceiling water rings, wall-base
            // rubble, corner dust bands (existing CC0
            // decals/materials reused). Cobweb re-searched
            // 2026-12-25: OpenGameArt/ambientCG/Poly Haven
            // still no realistic transparent CC0 cobweb;
            // Openclipart/OpenIconLibrary only cartoon
            // silhouette webs, rejected as off-style.
            // Skipped, not drawn. ---
            int ceilRingCount = 0,
                dustBandCount = 0;
            if (stainMats.Count > 0)
            {
                var ringMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.34f, 0.27f,
                        0.18f, 0.85f);
                    cm.SetFloat("_Smoothness", 0.05f); // v0.6.5
                    ringMats.Add(cm);
                }
                for (int i = 0; i < Rooms.Length
                    && ceilRingCount < 64; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0];
                    float dpt = r[3] - r[1];
                    if (w < 2.4f || dpt < 2.4f) continue;
                    int n = w * dpt >= 36f ? 2 : 1;
                    for (int k = 0; k < n
                        && ceilRingCount < 64; k++)
                    {
                        if (rng.NextDouble() < 0.12)
                            continue;
                        float px = r[0] + w * (0.25f
                            + 0.5f
                            * (float)rng.NextDouble());
                        float pz = r[1] + dpt * (0.25f
                            + 0.5f
                            * (float)rng.NextDouble());
                        // v0.6.136 audit: this draw
                        // used to gate a foreach over
                        // the (always empty) puddle
                        // list; keep the draw itself
                        // so the rng sequence and
                        // every later placement stay
                        // value-identical.
                        rng.NextDouble();
                        var quad = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Quad);
                        quad.name = "CeilWaterRing";
                        quad.transform.SetParent(transform,
                            false);
                        quad.transform.position =
                            new Vector3(px, 2.985f, pz); // v0.6.54 was 2.888, floating 11cm under ceiling
                        quad.transform.rotation =
                            Quaternion.Euler(90f, 0f,
                                (float)rng.NextDouble()
                                    * 180f);
                        float ws = 1.2f
                            + (float)rng.NextDouble()
                                * 1.1f;
                        // v0.6.54: keep the ring
                        // inside this rect's
                        // ceiling (diag half
                        // 0.66ws), no bleed over
                        // the wall into next room
                        float fitC = Mathf.Min(
                            Mathf.Min(px - r[0],
                                r[2] - px),
                            Mathf.Min(pz - r[1],
                                r[3] - pz)) - 0.15f;
                        ws = Mathf.Min(ws,
                            fitC / 0.66f);
                        if (ws < 0.4f)
                        { Destroy(quad); continue; }
                        quad.transform.localScale =
                            new Vector3(ws, ws * 0.85f,
                                1f);
                        var qr = quad.GetComponent<
                            Renderer>();
                        qr.sharedMaterial = ringMats[
                            rng.Next(ringMats.Count)];
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad.GetComponent<
                            Collider>());
                        ceilRingCount++;
                    }
                }
                // corner dust bands along wall bases
                var dustBandMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    // v0.6.71 effects: dust band
                    // alpha 0.55->0.30 (was a black
                    // sticker strip along the wall)
                    cm.color = new Color(0.10f, 0.09f,
                        0.07f, 0.30f);
                    cm.SetFloat("_Smoothness", 0f);
                    cm.renderQueue = 2998;
                    dustBandMats.Add(cm);
                }
                foreach (var sg in wallSegs)
                {
                    if (dustBandCount >= 64) break;
                    bool horiz = Mathf.Abs(sg[3] - sg[1])
                        < 0.01f;
                    float a1 = horiz
                        ? Mathf.Min(sg[0], sg[2])
                        : Mathf.Min(sg[1], sg[3]);
                    float a2 = horiz
                        ? Mathf.Max(sg[0], sg[2])
                        : Mathf.Max(sg[1], sg[3]);
                    float len = a2 - a1;
                    if (len < 4f) continue;
                    if (rng.NextDouble() < 0.45) continue;
                    float bl = Mathf.Min(len * 0.55f, 3.5f); // v0.6.71 effects: band width cap 5->3.5m
                    float at = (a1 + a2) / 2f
                        + ((float)rng.NextDouble() - 0.5f)
                            * (len - bl) * 0.6f;
                    // v0.6.54 audit: dust bands
                    // never checked doors; a 5m
                    // band crossed the doorway
                    // floating in front of the
                    // closed panel bottom
                    if (!DecalFits(sg, horiz, a1,
                            a2, at, bl * 0.5f))
                        continue;
                    foreach (float side in
                        new[] { -1f, 1f })
                    {
                        var quad = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Quad);
                        quad.name = "CornerDustBand";
                        quad.transform.SetParent(transform,
                            false);
                        // v0.6.71 effects: band
                        // height 0.38->0.24, 6.5mm
                        // off the wall face
                        quad.transform.position = horiz
                            ? new Vector3(at, 0.12f,
                                sg[1] + side * 0.1315f)
                            : new Vector3(
                                sg[0] + side * 0.1315f,
                                0.12f, at);
                        quad.transform.localScale =
                            new Vector3(bl, 0.24f, 1f);
                        quad.transform.rotation = horiz
                            ? Quaternion.Euler(0f,
                                side > 0f ? 0f : 180f, 0f)
                            : Quaternion.Euler(0f,
                                side > 0f ? 90f : -90f,
                                0f);
                        var qr = quad.GetComponent<
                            Renderer>();
                        qr.sharedMaterial = dustBandMats[
                            rng.Next(dustBandMats.Count)];
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad.GetComponent<
                            Collider>());
                        dustBandCount++;
                    }
                }
            }
            // v0.6.33: wall-base rubble removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.3.1 architectural trim: stone
            // skirting at wall feet, dark line at the
            // wall/ceiling joint, corner guards at true
            // corners. Reuses the wall PBR darkened
            // (Stone Brick Wall 001 CC0
            // https://polyhaven.com/a/stone_brick_wall_001
            // license https://polyhaven.com/license).
            // No colliders, no shadow casting, culled
            // with the atmosphere layer. ---
            // v0.6.33: skirting/ceiling trim/corner guards removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.3.7 damp sheen: west wettest,
            // north weaker, east/south dry (same
            // regions as v0.2.3 soundscape / v0.2.4
            // tints). Existing ambientCG Leaking CC0
            // stain decals reused, darkened, smoothness
            // raised so the flashlight rakes a wet
            // stone sheen off low walls and floor
            // streaks; dry stone stays matte. ---
            int wetWallCount = 0, wetFloorCount = 0;
            if (stainMats.Count > 0)
            {
                var wetWallMatsW = new List<Material>();
                var wetWallMatsN = new List<Material>();
                var wetFloorMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var wm = new Material(sm);
                    wm.color = new Color(0.30f, 0.38f,
                        0.32f, 0.85f);
                    wm.SetFloat("_Smoothness", 0.05f); // v0.6.5 wet matte
                    wm.renderQueue = 3001;
                    wetWallMatsW.Add(wm);
                    var nm = new Material(sm);
                    nm.color = new Color(0.32f, 0.36f,
                        0.42f, 0.7f);
                    nm.SetFloat("_Smoothness", 0.05f); // v0.6.5
                    nm.renderQueue = 3001;
                    wetWallMatsN.Add(nm);
                    var fm = new Material(sm);
                    fm.color = new Color(0.16f, 0.20f,
                        0.18f, 0.8f);
                    fm.SetFloat("_Smoothness", 0.05f); // v0.6.5
                    fm.renderQueue = 3001;
                    wetFloorMats.Add(fm);
                }
                // low wet band on west/north wall faces
                foreach (var sg in wallSegs)
                {
                    if (wetWallCount >= 160) break;
                    bool horiz = Mathf.Abs(sg[3] - sg[1])
                        < 0.01f;
                    float a1 = horiz
                        ? Mathf.Min(sg[0], sg[2])
                        : Mathf.Min(sg[1], sg[3]);
                    float a2 = horiz
                        ? Mathf.Max(sg[0], sg[2])
                        : Mathf.Max(sg[1], sg[3]);
                    float len = a2 - a1;
                    if (len < 3f) continue;
                    float mid = (a1 + a2) / 2f;
                    int wreg = horiz
                        ? RegionAt(mid, sg[1])
                        : RegionAt(sg[0], mid);
                    if (wreg != 1 && wreg != 2) continue;
                    if (rng.NextDouble()
                        < (wreg == 1 ? 0.3 : 0.62))
                        continue;
                    int n = len > 8f ? 2 : 1;
                    for (int k = 0; k < n
                        && wetWallCount < 160; k++)
                    {
                        float at = a1 + len * (0.25f
                            + 0.5f
                            * (float)rng.NextDouble());
                        Vector3 centre = horiz
                            ? new Vector3(at, 0f, sg[1])
                            : new Vector3(sg[0], 0f, at);
                        bool nearDoorW = false;
                        foreach (var d in doors)
                            if (Vector3.Distance(centre,
                                    d.pos) < 1.6f)
                            { nearDoorW = true; break; }
                        if (nearDoorW) continue;
                        float w = 1.6f
                            + (float)rng.NextDouble()
                                * 1.2f;
                        float h = 0.9f
                            + (float)rng.NextDouble()
                                * 0.4f;
                        if (!DecalFits(sg, horiz,
                                a1, a2, at,
                                w * 0.5f)) continue;
                        var mats = wreg == 1
                            ? wetWallMatsW : wetWallMatsN;
                        var mat = mats[rng.Next(
                            mats.Count)];
                        foreach (float side in
                            new[] { -1f, 1f })
                        {
                            var quad = GameObject
                                .CreatePrimitive(
                                    PrimitiveType.Quad);
                            quad.name = "WetWallBand";
                            quad.transform.SetParent(
                                transform, false);
                            quad.transform.position = horiz
                                ? new Vector3(at, h * 0.5f,
                                    sg[1] + side * 0.135f)
                                : new Vector3(
                                    sg[0] + side * 0.135f,
                                    h * 0.5f, at);
                            float flip =
                                rng.NextDouble() < 0.5
                                    ? -1f : 1f;
                            quad.transform.localScale =
                                new Vector3(w * flip, h,
                                    1f);
                            quad.transform.rotation = horiz
                                ? Quaternion.Euler(0f,
                                    side > 0f ? 0f : 180f,
                                    0f)
                                : Quaternion.Euler(0f,
                                    side > 0f ? 90f : -90f,
                                    0f);
                            var qr = quad
                                .GetComponent<Renderer>();
                            qr.sharedMaterial = mat;
                            qr.shadowCastingMode =
                                ShadowCastingMode.Off;
                            atmoRends.Add(qr);
                            Destroy(quad
                                .GetComponent<Collider>());
                            wetWallCount++;
                        }
                    }
                }
                // floor wet streaks, west/north only,
                // stretched along the room/corridor run
                for (int i = 0; i < Rooms.Length
                    && wetFloorCount < 72; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0];
                    float dpt = r[3] - r[1];
                    int freg = RegionAt(
                        (r[0] + r[2]) / 2f,
                        (r[1] + r[3]) / 2f);
                    if (freg != 1 && freg != 2) continue;
                    if (rng.NextDouble()
                        < (freg == 1 ? 0.25 : 0.55))
                        continue;
                    bool alongX = w >= dpt;
                    float run = alongX ? w : dpt;
                    float span = alongX ? dpt : w;
                    if (run < 3f) continue;
                    float sl = Mathf.Min(
                        run * (0.45f
                            + (float)rng.NextDouble()
                                * 0.3f), 6f);
                    float sw = 0.7f
                        + (float)rng.NextDouble() * 0.5f;
                    float off = (span / 2f - sw / 2f
                        - 0.15f)
                        * (rng.NextDouble() < 0.5
                            ? -1f : 1f)
                        * (float)rng.NextDouble();
                    var quad = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    quad.name = "WetFloorStreak";
                    quad.transform.SetParent(transform,
                        false);
                    quad.transform.position = alongX
                        ? new Vector3(
                            (r[0] + r[2]) / 2f, 0.021f,
                            (r[1] + r[3]) / 2f + off)
                        : new Vector3(
                            (r[0] + r[2]) / 2f + off,
                            0.021f, (r[1] + r[3]) / 2f);
                    quad.transform.rotation =
                        Quaternion.Euler(-90f, 0f,
                            alongX ? 0f : 90f);
                    quad.transform.localScale =
                        new Vector3(sl, sw, 1f);
                    var qr = quad.GetComponent<Renderer>();
                    qr.sharedMaterial = wetFloorMats[
                        rng.Next(wetFloorMats.Count)];
                    qr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(qr);
                    Destroy(quad.GetComponent<Collider>());
                    wetFloorCount++;
                }
            }
            // v0.6.33: condensation beads removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.3.9 vault supports: junction stone
            // corbels + ceiling boss, long-corridor wall
            // pilasters, transom grilles above doors.
            // Existing stone/iron PBR only (Stone Brick
            // Wall 001 / Rusty Metal 02 CC0, links in
            // DESIGN v0.3.9); capped, distance-culled,
            // no colliders, nothing blocks the way. ---
            // v0.6.33: corbels/pilasters removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.5.2 ceiling layers: room coffer
            // frames, corridor longitudinal dark slot,
            // sparse chain hooks under beams. Stone /
            // iron PBR reuse (links in DESIGN v0.5.2);
            // capped, merged, distance-culled, no
            // colliders, no prompt, no fake light. ---
            // v0.6.33: coffer/slot/chain ceiling pieces removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.4.3 floor damage layers: floor
            // crack decals, slab-lip shadow seams,
            // corridor centre wear sheen, door tread
            // marks. Existing CC0 decals only (Poly
            // Haven Cracked Concrete Wall / ambientCG
            // Leaking, links in DESIGN v0.4.3); caps +
            // 26m culling, opaque lips join the v0.4.0
            // merge, no colliders. ---
            int floorCrackCount = 0,
                centreWearCount = 0, doorTreadCount = 0;
            {
                GameObject FloorQuad(string nm, Vector3 pos,
                    float rotZ, Vector2 size, Material mat)
                {
                    var quad = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    quad.name = nm;
                    quad.transform.SetParent(transform,
                        false);
                    quad.transform.position = pos;
                    quad.transform.rotation =
                        Quaternion.Euler(-90f, 0f, rotZ);
                    quad.transform.localScale =
                        new Vector3(size.x, size.y, 1f);
                    var qr = quad.GetComponent<Renderer>();
                    qr.sharedMaterial = mat;
                    qr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(qr);
                    Destroy(quad.GetComponent<Collider>());
                    return quad;
                }
                // floor cracks, darker than wall cracks
                var floorCrackMats = new List<Material>();
                foreach (var cm in crackMats)
                {
                    var fm = new Material(cm);
                    fm.color = new Color(0.42f, 0.42f,
                        0.40f, 0.82f);
                    fm.SetFloat("_Smoothness", 0.05f); // v0.6.5
                    fm.renderQueue = 3002;
                    floorCrackMats.Add(fm);
                }
                if (floorCrackMats.Count > 0)
                for (int i = 0; i < Rooms.Length
                    && floorCrackCount < 90; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0];
                    float dpt = r[3] - r[1];
                    int n = Mathf.Clamp(
                        Mathf.RoundToInt(w * dpt / 22f),
                        0, 2);
                    for (int k = 0; k < n
                        && floorCrackCount < 90; k++)
                    {
                        if (rng.NextDouble() < 0.3)
                            continue;
                        float px = r[0] + w * (0.2f
                            + 0.6f
                            * (float)rng.NextDouble());
                        float pz = r[1] + dpt * (0.2f
                            + 0.6f
                            * (float)rng.NextDouble());
                        bool nearDoor = false;
                        foreach (var d in doors)
                            if (Vector3.Distance(
                                    new Vector3(px, 0f, pz),
                                    d.pos) < 1.2f)
                            { nearDoor = true; break; }
                        if (nearDoor) continue;
                        float cs = 0.9f
                            + (float)rng.NextDouble()
                                * 0.9f;
                        float flip = rng.NextDouble() < 0.5
                            ? -1f : 1f;
                        // v0.6.54: bound rotated
                        // crack inside the rect
                        float fitF = Mathf.Min(
                            Mathf.Min(px - r[0],
                                r[2] - px),
                            Mathf.Min(pz - r[1],
                                r[3] - pz)) - 0.15f;
                        cs = Mathf.Min(cs,
                            fitF / 0.66f);
                        if (cs < 0.35f) continue;
                        FloorQuad("FloorCrack",
                            new Vector3(px, 0.024f, pz),
                            (float)rng.NextDouble() * 180f,
                            new Vector2(cs * flip,
                                cs * 0.85f),
                            floorCrackMats[rng.Next(
                                floorCrackMats.Count)]);
                        floorCrackCount++;
                    }
                }
                // v0.6.33: slab-lip raised seams removed (user: beams only)
                // corridor centre wear sheen: the walked
                // path, segmented so it stops at turns
                var centreWearMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.46f, 0.42f,
                        0.36f, 0.5f);
                    cm.SetFloat("_Smoothness", 0.05f); // v0.6.5 wear matte
                    cm.renderQueue = 3001;
                    centreWearMats.Add(cm);
                }
                if (centreWearMats.Count > 0)
                for (int i = 0; i < RoomStart
                    && centreWearCount < 80; i++)
                {
                    var r = Rooms[i];
                    float w = r[2] - r[0];
                    float dpt = r[3] - r[1];
                    bool alongX = w >= dpt;
                    float run = alongX ? w : dpt;
                    float span = alongX ? dpt : w;
                    if (run < 5f || span > 3.2f) continue;
                    for (float t = 0.6f; t < run - 0.6f
                        && centreWearCount < 80; t += 6f)
                    {
                        float seg = Mathf.Min(6f,
                            run - 0.6f - t);
                        if (seg < 1.6f) break;
                        float mid = t + seg / 2f;
                        Vector3 pos = alongX
                            ? new Vector3(r[0] + mid,
                                0.018f,
                                (r[1] + r[3]) / 2f)
                            : new Vector3(
                                (r[0] + r[2]) / 2f, 0.018f,
                                r[1] + mid);
                        FloorQuad("CentreWear", pos,
                            alongX ? 0f : 90f,
                            new Vector2(seg,
                                span * 0.45f),
                            centreWearMats[rng.Next(
                                centreWearMats.Count)]);
                        centreWearCount++;
                    }
                }
                // door tread marks both sides of every
                // threshold, exit door wider
                var treadMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.34f, 0.31f,
                        0.27f, 0.65f);
                    cm.SetFloat("_Smoothness", 0.05f); // v0.6.5 tread matte
                    cm.renderQueue = 3003;
                    treadMats.Add(cm);
                }
                if (treadMats.Count > 0)
                foreach (var d in doors)
                {
                    float tw = d.exit ? 1.4f : 0.85f;
                    foreach (float side in
                        new[] { -1f, 1f })
                    {
                        Vector3 pos = d.horiz
                            ? new Vector3(d.pos.x, 0.026f,
                                d.pos.z + side * 0.68f)
                            : new Vector3(
                                d.pos.x + side * 0.68f,
                                0.026f, d.pos.z);
                        FloorQuad("DoorTread", pos,
                            d.horiz ? 90f : 0f,
                            new Vector2(1.15f, tw),
                            treadMats[rng.Next(
                                treadMats.Count)]);
                        doorTreadCount++;
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.5.4 threshold stone + frame wear:
            // low stone sill with bevel strips and a
            // centre polish sheen per door, kick
            // scratches low on both frame posts (both
            // faces), and the swing-arc floor scuff
            // the door bottom corner has scraped over
            // years, following the real hinge and
            // opening side. Existing CC0 only (Stone
            // Brick Wall 001 trim / ambientCG Leaking
            // + Scratches005, links in DESIGN v0.5.4);
            // opaque sill pieces join the v0.4.0
            // merge, decals join 26m culling, no
            // colliders, door swing values untouched.
            int sillCount = 0, kickCount = 0,
                swingArcCount = 0;
            {
                void QuadPiece(string nm, Vector3 pos,
                    Quaternion rot, Vector2 size,
                    Material mat)
                {
                    var quad = GameObject.CreatePrimitive(
                        PrimitiveType.Quad);
                    quad.name = nm;
                    quad.transform.SetParent(transform,
                        false);
                    quad.transform.position = pos;
                    quad.transform.rotation = rot;
                    quad.transform.localScale =
                        new Vector3(size.x, size.y, 1f);
                    var qr = quad.GetComponent<Renderer>();
                    qr.sharedMaterial = mat;
                    qr.shadowCastingMode =
                        ShadowCastingMode.Off;
                    atmoRends.Add(qr);
                    Destroy(quad.GetComponent<Collider>());
                }
                // centre polish sheen on the sill top
                var polishMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.50f, 0.46f,
                        0.40f, 0.42f);
                    cm.SetFloat("_Smoothness", 0.05f); // v0.6.5 polish matte
                    cm.renderQueue = 3004;
                    polishMats.Add(cm);
                }
                // kick scratches, darkened Scratches005
                var kickMats = new List<Material>();
                foreach (var sm in scratchMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.55f, 0.52f,
                        0.48f, 0.85f);
                    cm.renderQueue = 3006;
                    kickMats.Add(cm);
                }
                // swing-arc scuff, dark worn stain
                var arcMats = new List<Material>();
                foreach (var sm in stainMats)
                {
                    var cm = new Material(sm);
                    cm.color = new Color(0.30f, 0.28f,
                        0.25f, 0.50f);
                    cm.SetFloat("_Smoothness", 0.05f); // v0.6.5 arc matte
                    cm.renderQueue = 3002;
                    arcMats.Add(cm);
                }
                foreach (var d in doors)
                {
                    bool stoneFrame = d.locked && !d.exit;
                    // v0.6.33: door sill stone+bevels removed (user: beams only)
                    // centre polish where feet land;
                    // v0.6.33 exit step only (door sill
                    // stone removed, quad would float)
                    if (d.exit && polishMats.Count > 0)
                    {
                        float py = d.exit
                            ? 0.072f : 0.034f;
                        float pw = d.exit ? 0.95f : 0.72f;
                        QuadPiece("SillPolish",
                            d.pos + new Vector3(
                                0f, py, 0f),
                            Quaternion.Euler(-90f, 0f,
                                d.horiz ? 0f : 90f),
                            new Vector2(pw, 0.30f),
                            polishMats[rng.Next(
                                polishMats.Count)]);
                        sillCount++;
                    }
                    // kick scratches low on frame posts,
                    // both faces; face offset matches
                    // wood / stone / exit post depth
                    if (kickMats.Count > 0)
                    {
                        float postAt = d.exit
                            ? 0.82f : 0.62f;
                        float faceAt = d.exit ? 0.266f
                            : stoneFrame ? 0.226f
                            : 0.176f;
                        float kw = d.exit ? 0.26f : 0.13f;
                        float kh = d.exit ? 0.60f : 0.55f;
                        float ky = d.exit ? 0.34f : 0.30f;
                        foreach (float post in
                            new[] { -1f, 1f })
                        foreach (float side in
                            new[] { -1f, 1f })
                        {
                            Vector3 kp = d.horiz
                                ? d.pos + new Vector3(
                                    post * postAt, ky,
                                    side * faceAt)
                                : d.pos + new Vector3(
                                    side * faceAt, ky,
                                    post * postAt);
                            Quaternion kr = d.horiz
                                ? Quaternion.Euler(0f,
                                    side > 0f
                                        ? 0f : 180f, 0f)
                                : Quaternion.Euler(0f,
                                    side > 0f
                                        ? 90f : -90f, 0f);
                            QuadPiece("FrameKick", kp, kr,
                                new Vector2(
                                    kw * (rng.NextDouble()
                                        < 0.5 ? -1f : 1f),
                                    kh),
                                kickMats[rng.Next(
                                    kickMats.Count)]);
                            kickCount++;
                        }
                    }
                    // swing-arc scuff: hinge + radius of
                    // the door bottom corner, opening
                    // side only (horiz leaves sweep to
                    // -Z, vert leaves sweep to +X, per
                    // the +angle Y rotation in Update)
                    if (arcMats.Count > 0)
                    {
                        float r = d.exit ? 0.48f : 0.98f;
                        int leaves = d.exit ? 2 : 1;
                        for (int leaf = 0; leaf < leaves;
                            leaf++)
                        {
                            float hs = leaf == 0
                                ? -0.55f : 0.55f;
                            Vector3 hinge = d.horiz
                                ? d.pos + new Vector3(
                                    hs, 0f, 0f)
                                : d.pos + new Vector3(
                                    0f, 0f, hs);
                            for (int k = 0; k < 6; k++)
                            {
                                float th = 0.18f
                                    + k * 0.29f;
                                float c = Mathf.Cos(th);
                                float s = Mathf.Sin(th);
                                Vector2 dir, tan;
                                if (d.horiz)
                                {
                                    dir = leaf == 0
                                        ? new Vector2(c, -s)
                                        : new Vector2(-c, -s);
                                    tan = leaf == 0
                                        ? new Vector2(-s, -c)
                                        : new Vector2(s, -c);
                                }
                                else
                                {
                                    dir = leaf == 0
                                        ? new Vector2(s, c)
                                        : new Vector2(s, -c);
                                    tan = leaf == 0
                                        ? new Vector2(c, -s)
                                        : new Vector2(c, s);
                                }
                                Vector3 ap = hinge
                                    + new Vector3(
                                        dir.x * r, 0.021f,
                                        dir.y * r);
                                float phi = Mathf.Atan2(
                                        -tan.y, tan.x)
                                    * Mathf.Rad2Deg;
                                QuadPiece("SwingArcScuff",
                                    ap,
                                    Quaternion.Euler(
                                        -90f, 0f, phi),
                                    d.exit
                                        ? new Vector2(
                                            0.20f, 0.09f)
                                        : new Vector2(
                                            0.30f, 0.10f),
                                    arcMats[rng.Next(
                                        arcMats.Count)]);
                                swingArcCount++;
                            }
                        }
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- v0.5.6 stone coursing: horizontal
            // mortar course lines on both wall faces,
            // scattered single replacement patch
            // stones in three tints, and alternating
            // corner quoins above the corner guards.
            // Existing stone PBR only (Stone Brick
            // Wall 001 CC0, link in DESIGN v0.5.6);
            // shared materials join the v0.4.0 merge,
            // quoins cast + stay unmerged (v0.5.5
            // lesson), no colliders, wall structure
            // untouched. ---
            // v0.6.33: coursing/patch/quoin stones removed (user: beams only)
            yield return null; // v0.6.5 slice
            // --- v0.5.9 exit identity: an outer stone
            // architrave (side strips + cap beam +
            // corbels) so the exit reads as a gatehouse
            // silhouette from the south hub through the
            // connector, diagonal chisel marks on the
            // exit posts, a row of short notches on the
            // exit beam, polished inner jamb strips,
            // and a segmented floor polish path worn
            // from the connector mouth to the exit step
            // (narrower + brighter toward the door,
            // dark scuff edges converging). Wear only:
            // no text, no symbols, no added light.
            // Existing CC0 only (Stone Brick Wall 001
            // trim / ambientCG Leaking, links in DESIGN
            // v0.5.9); opaque pieces join the merge
            // (architrave casts, v0.5.7 caster groups),
            // decals keep sorting + 26m culling, no
            // colliders, door values untouched. ---
            int exitMarkCount = 0;
            {
                // exit door centre (0,-36), north face
                // toward the player approach
                // v0.6.33: exit architrave/chisel/notch/jamb protrusions removed (user: beams only)
                // worn floor path to the exit step,
                // centre polish narrowing +
                // brightening, dark scuff edges
                // converging. v0.6.69 audit: the
                // path still ran z=-38.1..-45.7,
                // the old approach through the
                // south corridor to the old door
                // position; since v0.6.68 the door
                // is in the spawn south wall
                // (z=-36.4), so the worn path led
                // through the dead-end chamber to
                // a blank wall and the real
                // approach from spawn had none.
                // It now runs spawn (z=-32.5) to
                // the exit step on the spawn side.
                if (stainMats.Count > 0)
                {
                    void ExitQuad(string nm, Vector3 pos,
                        float rotZ, Vector2 size,
                        Material mat)
                    {
                        var quad = GameObject
                            .CreatePrimitive(
                                PrimitiveType.Quad);
                        quad.name = nm;
                        quad.transform.SetParent(
                            transform, false);
                        quad.transform.position = pos;
                        quad.transform.rotation =
                            Quaternion.Euler(-90f, 0f,
                                rotZ);
                        quad.transform.localScale =
                            new Vector3(size.x, size.y,
                                1f);
                        var qr = quad
                            .GetComponent<Renderer>();
                        qr.sharedMaterial = mat;
                        qr.shadowCastingMode =
                            ShadowCastingMode.Off;
                        atmoRends.Add(qr);
                        Destroy(quad
                            .GetComponent<Collider>());
                        exitMarkCount++;
                    }
                    var scuffMat = new Material(
                        stainMats[0]);
                    scuffMat.color = new Color(0.26f,
                        0.24f, 0.21f, 0.50f);
                    scuffMat.SetFloat("_Smoothness",
                        0.05f); // v0.6.5
                    scuffMat.renderQueue = 3002;
                    for (int i = 0; i < 7; i++)
                    {
                        float t = i / 6f;
                        float cz = -33.1f - i * 0.46f; // v0.6.69 spawn-side approach
                        var pm = new Material(
                            stainMats[i
                                % stainMats.Count]);
                        pm.color = new Color(0.52f,
                            0.48f, 0.41f,
                            Mathf.Lerp(0.34f, 0.62f,
                                t));
                        pm.SetFloat("_Smoothness",
                            0.05f); // v0.6.5 exit matte
                        pm.renderQueue = 3005;
                        ExitQuad("ExitFloorPolish",
                            new Vector3(0f, 0.028f, cz),
                            90f,
                            new Vector2(1.02f,
                                Mathf.Lerp(1.5f, 1.0f,
                                    t)),
                            pm);
                        foreach (float side in
                            new[] { -1f, 1f })
                            ExitQuad("ExitFloorScuff",
                                new Vector3(
                                    side * Mathf.Lerp(
                                        0.92f, 0.66f, t),
                                    0.026f, cz),
                                90f - side * 2.5f,
                                new Vector2(1.02f,
                                    0.14f),
                                scuffMat);
                    }
                }
            }
            yield return null; // v0.6.5 slice
            // --- dust motes in the flashlight beam ---
            var dustGo = new GameObject("BeamDust");
            dustGo.transform.SetParent(camT, false);
            dustGo.transform.localPosition =
                new Vector3(0.12f, -0.08f, 0.25f);
            dust = dustGo.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.maxParticles = 32; // v0.6.81 effects: faint beam dust, capped low
            main.startLifetime =
                new ParticleSystem.MinMaxCurve(2.2f, 4f);
            main.startSpeed =
                new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            // v0.2.9: motes read brighter inside the
            // volumetric cone (rate unchanged)
            main.startSize =
                new ParticleSystem.MinMaxCurve(0.004f, 0.010f);
            main.startColor = new Color(1f, 0.95f, 0.85f,
                0.10f);
            main.simulationSpace =
                ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var emission = dust.emission;
            emission.rateOverTime = 1.5f;
            // v0.6.81 effects: dust was built in
            // v0.6.22 but emission stayed off;
            // Update enables it only in game with
            // the flashlight on (see dustOn)
            emission.enabled = false;
            dust.Stop(true,
                ParticleSystemStopBehavior.StopEmittingAndClear);
            var shape = dust.shape;
            shape.shapeType =
                ParticleSystemShapeType.Cone;
            shape.angle = 24f;
            shape.radius = 0.12f;
            shape.length = 6f;
            var vel = dust.velocityOverLifetime;
            vel.enabled = true;
            // v0.5.1: x/z as two-constant zero too -
            // mixed curve modes spammed "Particle
            // Velocity curves must all be in the
            // same mode" every frame in the editor
            vel.x = new ParticleSystem.MinMaxCurve(
                0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(
                -0.03f, 0.01f);
            vel.z = new ParticleSystem.MinMaxCurve(
                0f, 0f);
            var rend = dust.GetComponent<
                ParticleSystemRenderer>();
            var dustMat = ParticleMat();
            var dot = new Texture2D(32, 32);
            for (int yy = 0; yy < 32; yy++)
                for (int xx = 0; xx < 32; xx++)
                {
                    float dx = (xx - 15.5f) / 15.5f;
                    float dy = (yy - 15.5f) / 15.5f;
                    float a = Mathf.Clamp01(
                        1f - Mathf.Sqrt(dx * dx + dy * dy));
                    dot.SetPixel(xx, yy,
                        new Color(1f, 1f, 1f, a * a));
                }
            dot.Apply();
            dustMat.SetTexture("_BaseMap", dot);
            dustMat.SetFloat("_Surface", 1f);
            dustMat.SetInt("_SrcBlend", (int)UnityEngine
                .Rendering.BlendMode.SrcAlpha);
            dustMat.SetInt("_DstBlend", (int)UnityEngine
                .Rendering.BlendMode.One);
            dustMat.SetInt("_ZWrite", 0);
            dustMat.renderQueue = 3100;
            rend.material = dustMat;
            rend.shadowCastingMode = UnityEngine.Rendering
                .ShadowCastingMode.Off;
            BuildBreathMist();
            // v0.4.0: merge opaque atmosphere pieces
            // per 13m cell + material (see DESIGN)
            yield return null; // v0.6.5 slice before merge
            MergeAtmosphere();
            // v0.2.5: freeze culling cache (positions
            // never move after build)
            atmoPos = new Vector3[atmoRends.Count];
            atmoOn = new bool[atmoRends.Count];
            atmoCullR = new float[atmoRends.Count];
            for (int i = 0; i < atmoRends.Count; i++)
            {
                atmoPos[i] =
                    i < atmoPosList.Count
                    ? atmoPosList[i]
                    : atmoRends[i] != null
                    ? atmoRends[i].transform.position
                    : Vector3.zero;
                atmoCullR[i] = i < atmoRad.Count
                    ? atmoRad[i] : 32f;
                atmoOn[i] = true;
            }
            // v0.6.157 audit: atmoPosList /
            // atmoRad were build scaffolding
            // for MergeAtmosphere and the
            // freeze above; the cull sweep
            // reads only the parallel arrays,
            // so both lists (~725 entries)
            // duplicated them resident all
            // session. Release the backing
            // arrays now the copy is frozen.
            atmoPosList.Clear();
            atmoPosList.TrimExcess();
            atmoRad.Clear();
            atmoRad.TrimExcess();
            // v0.6.151 audit: 23 counters of
            // atmosphere layers retired in
            // v0.6.4/v0.6.33 (pipes/valves/
            // flanges/clamps/drains/hooks/
            // rubble/skirting/trim/guards/
            // beads/corbels/pilasters/grilles/
            // niches/vents/coffers/slots/
            // chains/slab-lips/coursing/patch/
            // quoins) were never incremented
            // again; declaration + this log
            // line were their only readers, so
            // every boot printed 23 constant
            // zeroes that read like live
            // layers. Dead counters and their
            // log segments removed; the
            // retired sections' yield slices
            // and comments stay, so boot
            // slicing, RNG draws and the built
            // scene are unchanged.
            Debug.Log("[Elandrula] atmosphere stains="
                + stainCount
                + " beams=" + beamCount
                + " cracks=" + crackCount
                + " corners=" + cornerCount
                + " scratches=" + scratchCount
                + " deadends=" + deadCount
                + " junctions=" + junctionCount
                + " beamshadows=" + beamShadowCount
                + " floorwear=" + floorWearCount
                + " lockedhints=" + lockedHintCount
                + " ceilrings=" + ceilRingCount
                + " dustbands=" + dustBandCount
                + " wetwalls=" + wetWallCount
                + " wetfloors=" + wetFloorCount
                + " floorcracks=" + floorCrackCount
                + " centrewear=" + centreWearCount
                + " doortreads=" + doorTreadCount
                + " hardware=" + hardwareCount
                + " sills=" + sillCount
                + " kicks=" + kickCount
                + " swingarcs=" + swingArcCount
                + " exitmarks=" + exitMarkCount);
        }

        // v0.4.0 second audit: thousands of static
        // atmosphere renderers (beams/skirting/trim/
        // guards/grilles/pipes...) each frustum-culled
        // and drawn separately. Opaque pieces merge
        // per 13m cell + shared material into one
        // renderer; transparent decals stay separate
        // for sorting, negative-scale pieces stay
        // separate for winding. Visuals unchanged:
        // same meshes, materials, world transforms.
        // Merged cells cull by cell centre with the
        // cell half-diagonal added, so nothing pops
        // out earlier than the old 26m rule.
        // v0.5.8 cold breath mist (DESIGN v0.5.8):
        // manual-Emit particle pool parented to the
        // camera, world-space simulation so puffs
        // hang and drift where they were breathed.
        // Alpha blend, not additive: fog, not glow.
        void BuildBreathMist()
        {
            var go = new GameObject("BreathMist");
            go.transform.SetParent(camT, false);
            go.transform.localPosition =
                new Vector3(0f, -0.16f, 0.38f);
            breathMist = go.AddComponent<ParticleSystem>();
            var main = breathMist.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 90;
            main.startLifetime =
                new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = 0f; // Emit sets velocity
            main.startSize =
                new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
            main.startRotation =
                new ParticleSystem.MinMaxCurve(0f, 6.283f);
            main.startColor = new Color(0.82f, 0.86f,
                0.88f, 0.06f);
            main.simulationSpace =
                ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var emission = breathMist.emission;
            emission.rateOverTime = 0f; // manual puffs
            var shape = breathMist.shape;
            shape.enabled = false;
            // warm breath settles then lifts a touch;
            // x/z two-constant zero (v0.5.1 curve-mode
            // lesson: mixed modes spam warnings)
            var vel = breathMist.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(
                -0.015f, 0.03f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            // puff swells to ~3x as it disperses
            var size = breathMist.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(
                1f, new AnimationCurve(
                    new Keyframe(0f, 0.55f),
                    new Keyframe(0.45f, 1.15f),
                    new Keyframe(1f, 1.9f)));
            // fade in fast, out slow; per-particle
            // alpha (set at Emit) multiplies this
            var col = breathMist.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(0.55f, 0.6f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = new ParticleSystem
                .MinMaxGradient(grad);
            var rend = breathMist.GetComponent<
                ParticleSystemRenderer>();
            breathMistMat = ParticleMat();
            var dot = new Texture2D(64, 64);
            for (int yy = 0; yy < 64; yy++)
                for (int xx = 0; xx < 64; xx++)
                {
                    float dx = (xx - 31.5f) / 31.5f;
                    float dy = (yy - 31.5f) / 31.5f;
                    float a = Mathf.Clamp01(
                        1f - Mathf.Sqrt(dx * dx + dy * dy));
                    dot.SetPixel(xx, yy,
                        new Color(1f, 1f, 1f, a * a * a));
                }
            dot.Apply();
            breathMistMat.SetTexture("_BaseMap", dot);
            breathMistMat.SetFloat("_Surface", 1f);
            breathMistMat.SetInt("_SrcBlend", (int)UnityEngine
                .Rendering.BlendMode.SrcAlpha);
            breathMistMat.SetInt("_DstBlend", (int)UnityEngine
                .Rendering.BlendMode.OneMinusSrcAlpha);
            breathMistMat.SetInt("_ZWrite", 0);
            breathMistMat.renderQueue = 3150;
            rend.material = breathMistMat;
            rend.shadowCastingMode = UnityEngine.Rendering
                .ShadowCastingMode.Off;
            rend.receiveShadows = false;
            // v0.6.138: built stopped, like the
            // beam dust; Update plays it only
            // while mistLive (see
            // BreathMistShouldPlay)
            breathMist.Stop(true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear);
            Debug.Log("[Elandrula] breath mist ready");
        }

        void MergeAtmosphere()
        {
            int before = atmoRends.Count;
            var groups = new Dictionary<string,
                List<Renderer>>();
            var centres = new Dictionary<string,
                Vector3>();
            var kept = new List<Renderer>();
            foreach (var r in atmoRends)
            {
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mat = r.sharedMaterial;
                Vector3 ls = r.transform.lossyScale;
                // v0.6.61 perf (36 FPS audit): the
                // merge only took opaque pieces, but
                // after the v0.6.33 protrusion
                // removal almost everything left is
                // a transparent decal (beam shadows
                // 360, stains 222, swing arcs 180,
                // wet walls 142... ~1780 pieces),
                // each kept as its own draw call:
                // atmo 2355 -> 2165, only 248
                // pieces merged. Transparent pieces
                // now merge per cell + material like
                // opaque ones: same material/queue/
                // geometry/transforms, ZWrite was
                // already off so no depth artefacts;
                // same-queue overlap order follows
                // the cell centre, invisible for
                // dark alpha stains. Moving door
                // hardware (v0.4.4) and the per-door
                // animated gap shadow never merge.
                bool mergeable = mat != null
                    && !r.gameObject.name.StartsWith(
                        "DoorHW")
                    && r.gameObject.name
                        != "DoorGapShadow";
                // v0.5.7 shadow casters (beams,
                // pilasters, corbels, corner quoins)
                // merge again: the group key carries
                // casting mode + receiveShadows, so
                // a merged caster group keeps
                // shadowCastingMode On instead of
                // the old blanket Off that forced
                // v0.5.5/v0.5.6 to exclude them
                bool trans = mat != null
                    && mat.renderQueue >= 2900;
                if (mf == null || mf.sharedMesh == null
                    || mf.sharedMesh.subMeshCount > 1
                    || !mergeable
                    // negative-scale (mirrored) opaque
                    // pieces would flip winding in
                    // CombineMeshes; transparent ones
                    // merge manually below with the
                    // winding corrected per piece
                    || (!trans
                        && ls.x * ls.y * ls.z <= 0f))
                { kept.Add(r); continue; }
                Vector3 pp = r.transform.position;
                int cx = Mathf.FloorToInt(
                    (pp.x + 52f) / 13f);
                int cz = Mathf.FloorToInt(
                    (pp.z + 38f) / 13f);
                // v0.6.61 smoke-measured correction:
                // per-cell transparent groups only
                // merged 601 of ~1780 decals (many
                // materials, 1-2 pieces per cell per
                // material). Transparent pieces now
                // merge per material across the whole
                // map (a few dozen draws, no distance
                // cull: quad vertex cost is trivial
                // and depth test rejects wall-hidden
                // fragments; CPU submission was the
                // bottleneck). Opaque keeps cells.
                string key = (trans
                        ? "T"
                        : cx + "," + cz)
                    + "," + mat.GetInstanceID() + ","
                    + (int)r.shadowCastingMode + ","
                    + (r.receiveShadows ? 1 : 0);
                List<Renderer> list;
                if (!groups.TryGetValue(key, out list))
                {
                    list = new List<Renderer>();
                    groups[key] = list;
                    centres[key] = trans
                        ? new Vector3(0f, 1.45f, -6f)
                        : new Vector3(
                            cx * 13f - 52f + 6.5f, 1.45f,
                            cz * 13f - 38f + 6.5f);
                }
                list.Add(r);
            }
            var result = new List<Renderer>();
            atmoRad.Clear();
            atmoPosList.Clear();
            foreach (var r in kept)
            {
                result.Add(r);
                // v0.6.61: 32m far-view radius plus
                // the piece's own bounds radius, so
                // a long wall segment culls by its
                // whole span, not its centre.
                // v0.6.77 audit: door hardware is
                // kept unmerged but its cull point
                // freezes at the closed-door spot;
                // opened, the latch tongue/knob
                // rosette swing up to ~1.65m from
                // that spot, so the radius needs
                // the swing allowance or hardware
                // pops out ahead of its own panel
                // (never culled) at the 32m line.
                atmoRad.Add(32f
                    + r.bounds.extents.magnitude
                    + (r.gameObject.name.StartsWith(
                        "DoorHW") ? 1.7f : 0f));
                atmoPosList.Add(r.transform.position);
            }
            int mergedGroups = 0, mergedPieces = 0;
            int castGroups = 0, castPieces = 0;
            int transGroups = 0, transPieces = 0;
            foreach (var kv in groups)
            {
                var list = kv.Value;
                bool transGroup = list[0].sharedMaterial
                    .renderQueue >= 2900;
                if (list.Count < (transGroup ? 2 : 3))
                {
                    foreach (var r in list)
                    {
                        result.Add(r);
                        atmoRad.Add(32f
                            + r.bounds.extents.magnitude);
                        atmoPosList.Add(
                            r.transform.position);
                    }
                    continue;
                }
                var mesh = new Mesh();
                mesh.indexFormat = UnityEngine.Rendering
                    .IndexFormat.UInt32;
                if (transGroup)
                {
                    // manual merge: mirrored pieces
                    // (negative determinant) get their
                    // triangle winding flipped back and
                    // tangent handedness corrected, so
                    // the merged decal faces exactly
                    // as the original piece did
                    var verts = new List<Vector3>();
                    var norms = new List<Vector3>();
                    var tangs = new List<Vector4>();
                    var uvs = new List<Vector2>();
                    var idx = new List<int>();
                    foreach (var r in list)
                    {
                        var sm = r.GetComponent<MeshFilter>()
                            .sharedMesh;
                        Matrix4x4 m =
                            transform.worldToLocalMatrix
                            * r.transform.localToWorldMatrix;
                        Matrix4x4 nm = m.inverse.transpose;
                        float detSign =
                            m.determinant < 0f ? -1f : 1f;
                        int baseIdx = verts.Count;
                        var sv = sm.vertices;
                        var sn = sm.normals;
                        var st = sm.tangents;
                        var su = sm.uv;
                        for (int i = 0; i < sv.Length; i++)
                        {
                            verts.Add(m.MultiplyPoint3x4(
                                sv[i]));
                            norms.Add(i < sn.Length
                                ? nm.MultiplyVector(sn[i])
                                    .normalized
                                : Vector3.up);
                            if (i < st.Length)
                            {
                                Vector3 tt = m.MultiplyVector(
                                    new Vector3(st[i].x,
                                        st[i].y, st[i].z))
                                    .normalized;
                                tangs.Add(new Vector4(tt.x,
                                    tt.y, tt.z,
                                    st[i].w * detSign));
                            }
                            else tangs.Add(
                                new Vector4(1f, 0f, 0f, 1f));
                            uvs.Add(i < su.Length
                                ? su[i] : Vector2.zero);
                        }
                        var si = sm.triangles;
                        for (int i = 0; i + 2 < si.Length;
                            i += 3)
                        {
                            idx.Add(baseIdx + si[i]);
                            idx.Add(baseIdx + si[detSign < 0f
                                ? i + 2 : i + 1]);
                            idx.Add(baseIdx + si[detSign < 0f
                                ? i + 1 : i + 2]);
                        }
                    }
                    mesh.SetVertices(verts);
                    mesh.SetNormals(norms);
                    mesh.SetTangents(tangs);
                    mesh.SetUVs(0, uvs);
                    mesh.SetTriangles(idx, 0);
                    mesh.RecalculateBounds();
                }
                else
                {
                    var combines =
                        new CombineInstance[list.Count];
                    for (int i = 0; i < list.Count; i++)
                    {
                        combines[i].mesh = list[i]
                            .GetComponent<MeshFilter>()
                            .sharedMesh;
                        combines[i].transform =
                            transform.worldToLocalMatrix
                            * list[i].transform
                                .localToWorldMatrix;
                    }
                    // v0.6.76 user device: this was
                    // CombineMeshes(combines, true,
                    // false) -- useMatrices=false
                    // ignores every CombineInstance
                    // transform, so merged walls/
                    // lintels/frames collapsed into
                    // unit cubes at the world origin
                    // while their renderers were
                    // retired and colliders kept:
                    // rooms/corridors looked emptied
                    // of walls yet solid to touch
                    // (spawn: two bare walls left,
                    // invisible lintel overhead).
                    // Groups under 3 pieces kept
                    // their own renderer, hence only
                    // "many" walls vanished. True:
                    // merged mesh carries the real
                    // position/scale of each piece.
                    mesh.CombineMeshes(combines, true,
                        true);
                }
                var go = new GameObject("AtmoMerged");
                go.transform.SetParent(transform, false);
                var nmf = go.AddComponent<MeshFilter>();
                nmf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial =
                    list[0].sharedMaterial;
                // v0.5.7 homogeneous by group key:
                // caster groups stay On, plain
                // groups stay Off, receive matches
                mr.shadowCastingMode =
                    list[0].shadowCastingMode;
                mr.receiveShadows =
                    list[0].receiveShadows;
                if (mr.shadowCastingMode
                    != ShadowCastingMode.Off)
                {
                    castGroups++;
                    castPieces += list.Count;
                }
                result.Add(mr);
                // transparent whole-map groups are
                // never distance-culled (see above).
                // v0.6.77 audit: the opaque radius
                // was a flat 32+9.2 (cell half
                // diagonal), but pieces join a cell
                // by centre and long pieces reach
                // past it -- simulated structural
                // groups reach 11.1m from the cell
                // centre (exit backdrop group),
                // wall groups 10.3m, beam groups
                // 10.7m, so a group only switched
                // on with its farthest wall/beam
                // ~30.1m from the player, popping
                // in ~1.9m inside the 32m design
                // line down long corridors. Size
                // the radius from the merged
                // bounds: 32 plus the farthest
                // horizontal corner distance from
                // the cell centre (9.2 floor).
                float cullRad = 999f;
                if (!transGroup)
                {
                    Vector3 cc = centres[kv.Key];
                    Bounds mb = mr.bounds;
                    float far = 9.2f;
                    foreach (float bx in new[]
                        { mb.min.x, mb.max.x })
                    foreach (float bz in new[]
                        { mb.min.z, mb.max.z })
                    {
                        float dx = bx - cc.x;
                        float dz = bz - cc.z;
                        float d = Mathf.Sqrt(
                            dx * dx + dz * dz);
                        if (d > far) far = d;
                    }
                    cullRad = 32f + far;
                }
                atmoRad.Add(cullRad);
                atmoPosList.Add(centres[kv.Key]);
                mergedGroups++;
                mergedPieces += list.Count;
                if (transGroup)
                {
                    transGroups++;
                    transPieces += list.Count;
                }
                foreach (var r in list)
                {
                    // v0.6.61: walls/frame posts keep
                    // their collider (movement, door
                    // blocking, ghost line-of-sight);
                    // only the renderer is retired
                    // into the merged mesh
                    if (r.GetComponent<Collider>()
                        != null)
                    {
                        r.enabled = false;
                        // v0.6.123 audit: the retired
                        // piece's MeshFilter still
                        // pointed at its Box UV clone,
                        // so hundreds of dead clones
                        // stayed resident all session
                        // next to the merged copy.
                        // Free marked clones only;
                        // shared primitives and the
                        // collider itself stay.
                        var rmf = r.GetComponent<
                            MeshFilter>();
                        if (rmf != null
                            && rmf.sharedMesh != null
                            && rmf.sharedMesh.name
                                == "TiledClone")
                        {
                            var dead = rmf.sharedMesh;
                            rmf.sharedMesh = null;
                            Destroy(dead);
                        }
                    }
                    else Destroy(r.gameObject);
                }
            }
            atmoRends.Clear();
            atmoRends.AddRange(result);
            Debug.Log("[Elandrula] atmo merge renderers "
                + before + " -> " + result.Count
                + " groups=" + mergedGroups
                + " pieces=" + mergedPieces
                + " castgroups=" + castGroups
                + " castpieces=" + castPieces
                + " transgroups=" + transGroups
                + " transpieces=" + transPieces);
        }

        // v0.6.62 user order: books big on the
        // floor in a room corner (never floating),
        // keys hanging on a wall (room or
        // corridor), 3D models from the user's
        // three-view sheets (eye/cross books,
        // octagon/trefoil keys, alternating).
        // Geometry below is only a load-failure
        // fallback.
        void PlaceBooks()
        {
            var cover = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            cover.color = new Color(0.32f, 0.06f, 0.05f);
            cover.SetFloat("_Smoothness", 0.25f);
            cover.EnableKeyword("_EMISSION");
            cover.SetColor("_EmissionColor",
                new Color(0.10f, 0.015f, 0.012f));
            var pages = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            pages.color = new Color(0.78f, 0.70f, 0.55f);
            pages.SetFloat("_Smoothness", 0.1f);
            pages.EnableKeyword("_EMISSION");
            pages.SetColor("_EmissionColor",
                new Color(0.07f, 0.06f, 0.04f));
            for (int i = 0; i < BookPresets[0].Length; i++)
            {
                var go = new GameObject("Book");
                go.transform.SetParent(transform, false);
                var fb = new GameObject("Fallback");
                fb.transform.SetParent(go.transform, false);
                // v0.6.63 audit: fallback cover bottom
                // floated 0.02 over the floor (go y
                // 0.07, cover half-height 0.05)
                fb.transform.localPosition =
                    new Vector3(0f, -0.02f, 0f);
                var cov = Box("BookCover", Vector3.zero,
                    new Vector3(0.44f, 0.10f, 0.62f),
                    cover, fb.transform);
                cov.transform.localPosition = Vector3.zero;
                Destroy(cov.GetComponent<Collider>());
                var pg = Box("BookPages", Vector3.zero,
                    new Vector3(0.40f, 0.07f, 0.58f),
                    pages, fb.transform);
                // v0.6.63 audit: pages box was fully
                // inside the cover box (invisible);
                // shift so the page edge protrudes
                pg.transform.localPosition =
                    new Vector3(0.035f, 0.012f, 0f);
                Destroy(pg.GetComponent<Collider>());
                var model = new GameObject("Model");
                model.transform.SetParent(go.transform, false);
                // model long axis is +Y, cover faces
                // +Z: lay flat, cover up
                model.transform.localRotation =
                    Quaternion.Euler(-90f, 0f, 0f);
                books.Add(go);
                PlaceBookAt(i, 0);
            }
        }

        void PlaceKeys()
        {
            var gold = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            gold.color = new Color(0.55f, 0.38f, 0.22f);
            gold.SetFloat("_Metallic", 0.6f);
            gold.SetFloat("_Smoothness", 0.5f);
            gold.EnableKeyword("_EMISSION");
            gold.SetColor("_EmissionColor",
                new Color(0.10f, 0.07f, 0.03f));
            for (int i = 0; i < KeyPresets[0].Length; i++)
            {
                var go = new GameObject("Key");
                go.transform.SetParent(transform, false);
                var fb = new GameObject("Fallback");
                fb.transform.SetParent(go.transform, false);
                var ring = GameObject.CreatePrimitive(
                    PrimitiveType.Cylinder);
                ring.transform.SetParent(fb.transform, false);
                ring.transform.localPosition =
                    new Vector3(0f, 0.13f, 0f);
                ring.transform.localRotation =
                    Quaternion.Euler(90f, 0f, 0f);
                ring.transform.localScale =
                    new Vector3(0.15f, 0.02f, 0.15f);
                ring.GetComponent<Renderer>().sharedMaterial = gold;
                Destroy(ring.GetComponent<Collider>());
                var stem = Box("KeyStem", Vector3.zero,
                    new Vector3(0.045f, 0.30f, 0.045f), gold,
                    fb.transform);
                stem.transform.localPosition =
                    new Vector3(0f, -0.08f, 0f);
                Destroy(stem.GetComponent<Collider>());
                var model = new GameObject("Model");
                model.transform.SetParent(go.transform, false);
                keys.Add(go);
                // v0.6.65 wall hook holder at the
                // same wall spot (model loads async)
                var hook = new GameObject("Hook");
                hook.transform.SetParent(transform, false);
                var hookModel = new GameObject("Model");
                hookModel.transform.SetParent(
                    hook.transform, false);
                hooks.Add(hook);
                PlaceKeyAt(i, 0);
            }
            LoadBookKeyModels();
        }

        // room rect containing a preset point
        float[] RoomOf(float x, float z)
        {
            // v0.6.75 audit: the 28 rooms start at
            // Rooms[55] (west1, 5x4 like east1, one
            // door like every room; 28 rooms + exit
            // = 29 doors), but RoomStart is 56, so
            // west1 counted as corridor here and
            // its preset 2/4/6 books fell back to
            // the raw preset point mid-room instead
            // of a corner like the other 81. Start
            // one rect earlier; no other preset
            // point falls in that rect. RoomStart
            // itself stays: atmosphere generation
            // splits corridor/room by it on one rng
            // sequence, moving the boundary would
            // reshuffle decal layout map-wide.
            for (int i = RoomStart - 1;
                i < Rooms.Length; i++)
            {
                var r = Rooms[i];
                if (x >= r[0] && x <= r[2]
                    && z >= r[1] && z <= r[3])
                    return r;
            }
            return null;
        }

        void PlaceBookAt(int i, int preset)
        {
            var bp = BookPresets[preset][i];
            var room = RoomOf(bp[0], bp[1]);
            Vector3 pos;
            float yaw;
            if (room == null)
            {
                pos = new Vector3(bp[0], 0.07f, bp[1]);
                yaw = (i * 47f) % 360f;
            }
            else
            {
                float cx = (room[0] + room[2]) * 0.5f;
                float cz = (room[1] + room[3]) * 0.5f;
                // nearest corner first, skip corners
                // a door opens into (<1.7m to a door)
                var corners = new[]
                {
                    new Vector2(room[0], room[1]),
                    new Vector2(room[0], room[3]),
                    new Vector2(room[2], room[1]),
                    new Vector2(room[2], room[3]),
                };
                // v0.6.63 audit: centre preset points
                // are equidistant from all four
                // corners, so Array.Sort (unstable)
                // plus float noise picked the corner
                // -- placement differed from the
                // annotated maps and was not
                // reproducible from the preset data.
                // Rank by distance with a tolerance,
                // ties keep the fixed corner order.
                var order = new[] { 0, 1, 2, 3 };
                for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    float da = (corners[order[a]]
                        - new Vector2(bp[0], bp[1]))
                        .sqrMagnitude;
                    float db = (corners[order[b]]
                        - new Vector2(bp[0], bp[1]))
                        .sqrMagnitude;
                    if (db < da - 0.001f)
                    {
                        int tmp = order[a];
                        order[a] = order[b];
                        order[b] = tmp;
                    }
                }
                Vector2 corner = corners[order[0]];
                foreach (int oi in order)
                {
                    var c = corners[oi];
                    bool nearDoor = false;
                    foreach (var d in MapDoors)
                    {
                        float dx = c.x - (float)d[0];
                        float dz = c.y - (float)d[1];
                        if (dx * dx + dz * dz < 2.89f)
                        { nearDoor = true; break; }
                    }
                    if (!nearDoor) { corner = c; break; }
                }
                float ix = corner.x
                    + Mathf.Sign(cx - corner.x) * 0.55f;
                float iz = corner.y
                    + Mathf.Sign(cz - corner.y) * 0.55f;
                pos = new Vector3(ix, 0.07f, iz);
                yaw = Mathf.Atan2(cx - ix, cz - iz)
                    * Mathf.Rad2Deg
                    + ((i * 37) % 25) - 12f;
            }
            books[i].transform.position = pos;
            books[i].transform.rotation =
                Quaternion.Euler(0f, yaw, 0f);
        }

        // corridor wall anchors (raw coords) for
        // the first two keys of each preset,
        // rotated by preset so corridor keys move
        static readonly float[][] CorridorKeyAnchors =
        {
            new float[] { -10f, -25f },
            new float[] { 10f, -25f },
            new float[] { -14f, -10f },
            new float[] { 14f, -10f },
            new float[] { -5f, 10f },
            new float[] { -8f, 18f },
            new float[] { 8f, 18f },
            new float[] { -24f, 12f },
            new float[] { 24f, 12f },
            new float[] { 0f, -14f },
            new float[] { -20f, 4f },
            new float[] { 20f, 4f },
        };

        void PlaceKeyAt(int i, int preset)
        {
            Vector2 target;
            if (i < 2)
            {
                var a = CorridorKeyAnchors[
                    (preset * 2 + i)
                    % CorridorKeyAnchors.Length];
                target = new Vector2(
                    a[0] * MapScale, a[1] * MapScale);
            }
            else
            {
                var kp = KeyPresets[preset][i];
                target = new Vector2(kp[0], kp[1]);
            }
            // snap to the nearest built wall segment
            // v0.6.63 audit: corridor anchors sit
            // centred between two walls, equidistant
            // snaps were decided by float noise;
            // tolerance keeps the first segment so
            // placement is reproducible and matches
            // the annotated maps
            float bestD = float.MaxValue;
            Vector2 bestP = target, bestDir = Vector2.right;
            Vector2 segA = target, segB = target;
            foreach (var sg in wallSegs)
            {
                var a = new Vector2(sg[0], sg[1]);
                var b = new Vector2(sg[2], sg[3]);
                var ab = b - a;
                float len2 = ab.sqrMagnitude;
                if (len2 < 0.0001f) continue;
                float t = Mathf.Clamp01(
                    Vector2.Dot(target - a, ab) / len2);
                var p = a + ab * t;
                float d = (target - p).sqrMagnitude;
                if (d < bestD - 0.0001f)
                {
                    bestD = d; bestP = p;
                    bestDir = ab / Mathf.Sqrt(len2);
                    segA = a; segB = b;
                }
            }
            // slide away from a door opening
            foreach (var d in MapDoors)
            {
                var dc = new Vector2(
                    (float)d[0], (float)d[1]);
                float dist = Vector2.Distance(bestP, dc);
                if (dist < 1.1f)
                {
                    float side = Vector2.Dot(
                        bestP - dc, bestDir) >= 0f ? 1f : -1f;
                    bestP += bestDir * side * (1.1f - dist);
                }
            }
            // v0.6.63 audit: the door slide could
            // push the key past the segment end,
            // floating around the corner; clamp
            // along the wall inside the segment
            {
                float segLen = Vector2.Distance(segA, segB);
                float along = Vector2.Dot(
                    bestP - segA, bestDir);
                float clamped = Mathf.Clamp(along,
                    0.15f, Mathf.Max(0.15f, segLen - 0.15f));
                bestP += bestDir * (clamped - along);
            }
            // v0.6.63 audit: the normal pointed at
            // the target, so door-slid keys hung
            // crooked (up to 29 degrees) with one
            // edge deeper in the wall. Use the wall
            // perpendicular on the target side so
            // the key lies flat against the wall.
            var normal2 = new Vector2(-bestDir.y, bestDir.x);
            if (Vector2.Dot(normal2, target - bestP) < 0f)
                normal2 = -normal2;
            // v0.6.63 audit: wall boxes are 0.25
            // thick centred on the segment, face
            // 0.125 out; centre offset 0.09 buried
            // the whole key (half-thickness ~0.027,
            // front face 0.117 < 0.125) inside the
            // wall, invisible. 0.17 = face +
            // half-thickness + ~0.018 gap.
            // v0.6.65: with the hook model in, the
            // key hangs in front of the hook tip
            // (plate back flush on the wall face,
            // tip ~0.29 out from the centreline)
            float keyOff = hookLoaded ? 0.255f : 0.17f;
            var pos = new Vector3(
                bestP.x + normal2.x * keyOff, 1.35f,
                bestP.y + normal2.y * keyOff);
            keys[i].transform.position = pos;
            keys[i].transform.rotation = Quaternion.LookRotation(
                new Vector3(normal2.x, 0f, normal2.y));
            lastKeyPreset = preset;
            if (i < hooks.Count)
            {
                hooks[i].transform.position = new Vector3(
                    bestP.x + normal2.x * 0.206f, 1.48f,
                    bestP.y + normal2.y * 0.206f);
                hooks[i].transform.rotation =
                    Quaternion.LookRotation(
                        new Vector3(normal2.x, 0f,
                            normal2.y));
            }
            Debug.Log("[Elandrula] key " + i + " preset "
                + preset + " at " + pos.x.ToString("F1")
                + "," + pos.z.ToString("F1"));
        }

        // v0.6.65: hook / shelf / exit-door models
        // (Hunyuan3D-2 shape + user three-view
        // projection texture, same route as the
        // books/keys). Load failure keeps every
        // geometry fallback exactly as before.
        readonly List<GameObject> hooks =
            new List<GameObject>();
        bool hookLoaded;
        int lastKeyPreset;


        // v0.6.71 effects: GLB materials mapped
        // by glTF semantics. All nine prop models
        // carry one BaseColor texture, metallic
        // 0, roughness 0.9 and NO emissive; the
        // old code also wrote the texture into
        // _EmissionMap at 0.22/0.12, so books,
        // keys, hooks, shelves and the exit door
        // glowed by themselves in the dark.
        // Emission now only opens when the source
        // material itself is emissive (none are).
        async System.Threading.Tasks.Task<GameObject>
            LoadTemplateRaw(string name)
        {
            // v0.6.73 audit: the nine prop templates
            // (~9.4MB of .bytes) never released
            // their TextAsset or the glTFast
            // materials replaced below -- the
            // ghost path fixed this in v0.6.52
            // (async load lands after boot's
            // UnloadUnusedAssets, so the assets
            // stayed resident all session); the
            // prop path was missed. The exception
            // path also left the template root
            // behind. Release on every exit.
            TextAsset bytes = null;
            GameObject root = null;
            try
            {
                bytes = Resources.Load<TextAsset>(name);
                if (bytes == null)
                {
                    Debug.LogError("[Elandrula] "
                        + name + " bytes missing");
                    return null;
                }
                root = new GameObject(name + "Template");
                root.transform.SetParent(transform, false);
                root.SetActive(false);
                var scene = new GameObject("Scene");
                scene.transform.SetParent(
                    root.transform, false);
                var gltf = new GltfImport();
                bool ok = await gltf.Load(bytes.bytes)
                    && await gltf
                        .InstantiateMainSceneAsync(
                            scene.transform);
                if (!ok)
                {
                    Debug.LogError("[Elandrula] "
                        + name + " glb load failed");
                    Destroy(root);
                    Resources.UnloadAsset(bytes);
                    return null;
                }
                var replacedMats =
                    new System.Collections.Generic
                        .List<Material>(); // v0.6.73
                foreach (var rend in scene
                    .GetComponentsInChildren<Renderer>(true))
                {
                    var origMats = rend.sharedMaterials;
                    replacedMats.AddRange(origMats);
                    var mats = new Material[origMats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var src = origMats[m];
                        mats[m] = new Material(Shader.Find(
                            "Universal Render Pipeline/Lit"));
                        mats[m].name = name + "Mat";
                        Texture baseTex = null;
                        // v0.6.72 audit: glTFast URP
                        // ShaderGraph materials name
                        // their properties
                        // baseColorTexture /
                        // baseColorFactor /
                        // normalTexture /
                        // emissiveFactor /
                        // emissiveTexture /
                        // metallicFactor /
                        // roughnessFactor -- there is
                        // no _BaseMap/_BumpMap/
                        // _EmissionColor/_Smoothness
                        // on them, so the v0.6.71
                        // mapping branches were dead
                        // code and the texture only
                        // survived via mainTexture's
                        // first-texture fallback.
                        // Read the real names, URP
                        // names as fallback.
                        // metallicRoughnessTexture
                        // is deliberately NOT copied
                        // into _MetallicGlossMap:
                        // glTF packs G=roughness
                        // B=metallic, URP wants
                        // R=metallic A=smoothness.
                        Color baseCol = Color.white;
                        float smooth = 0.1f;
                        float metal = 0f;
                        if (src != null)
                        {
                            if (src.HasProperty(
                                    "baseColorTexture"))
                                baseTex = src.GetTexture(
                                    "baseColorTexture");
                            if (baseTex == null
                                && src.HasProperty(
                                    "_BaseMap"))
                                baseTex = src.GetTexture(
                                    "_BaseMap");
                            if (baseTex == null)
                                baseTex = src.mainTexture;
                            if (src.HasProperty(
                                    "baseColorFactor"))
                                baseCol = src.GetColor(
                                    "baseColorFactor");
                            Texture bump = null;
                            if (src.HasProperty(
                                    "normalTexture"))
                                bump = src.GetTexture(
                                    "normalTexture");
                            if (bump == null
                                && src.HasProperty(
                                    "_BumpMap"))
                                bump = src.GetTexture(
                                    "_BumpMap");
                            if (bump != null)
                            {
                                mats[m].SetTexture(
                                    "_BumpMap", bump);
                                mats[m].EnableKeyword(
                                    "_NORMALMAP");
                            }
                            Color em = Color.black;
                            Texture emTex = null;
                            if (src.HasProperty(
                                    "emissiveFactor"))
                                em = src.GetColor(
                                    "emissiveFactor");
                            else if (src.HasProperty(
                                    "_EmissionColor"))
                                em = src.GetColor(
                                    "_EmissionColor");
                            if (src.HasProperty(
                                    "emissiveTexture"))
                                emTex = src.GetTexture(
                                    "emissiveTexture");
                            else if (src.HasProperty(
                                    "_EmissionMap"))
                                emTex = src.GetTexture(
                                    "_EmissionMap");
                            if (em.maxColorComponent
                                    > 0.001f)
                            {
                                mats[m].EnableKeyword(
                                    "_EMISSION");
                                mats[m].SetColor(
                                    "_EmissionColor", em);
                                if (emTex != null)
                                    mats[m].SetTexture(
                                        "_EmissionMap",
                                        emTex);
                            }
                            if (src.HasProperty(
                                    "roughnessFactor"))
                                smooth = Mathf.Clamp(
                                    1f - src.GetFloat(
                                        "roughnessFactor"),
                                    0f, 0.3f);
                            else if (src.HasProperty(
                                    "_Smoothness"))
                                smooth = Mathf.Clamp(
                                    src.GetFloat(
                                        "_Smoothness"),
                                    0f, 0.3f);
                            if (src.HasProperty(
                                    "metallicFactor"))
                                metal = Mathf.Clamp(
                                    src.GetFloat(
                                        "metallicFactor"),
                                    0f, 0.6f);
                            else if (src.HasProperty(
                                    "_Metallic"))
                                metal = Mathf.Clamp(
                                    src.GetFloat(
                                        "_Metallic"),
                                    0f, 0.6f);
                        }
                        if (baseTex != null)
                        {
                            baseTex.anisoLevel = 8;
                            mats[m].SetTexture(
                                "_BaseMap", baseTex);
                        }
                        mats[m].color = baseCol;
                        mats[m].SetFloat(
                            "_Smoothness", smooth);
                        mats[m].SetFloat(
                            "_Metallic", metal);
                    }
                    rend.materials = mats;
                    var col = rend.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                }
                // v0.6.73: originals destroyed only
                // after every renderer is remapped
                // (a shared material must stay alive
                // until the last reader); textures
                // survive via the new materials.
                foreach (var srcMat in replacedMats)
                    if (srcMat != null)
                        Destroy(srcMat);
                Resources.UnloadAsset(bytes);
                Debug.Log("[Elandrula] " + name
                    + " model loaded");
                return root;
            }
            catch (Exception e)
            {
                Debug.LogError("[Elandrula] " + name
                    + " load exception: " + e.Message);
                if (root != null) Destroy(root);
                if (bytes != null)
                    Resources.UnloadAsset(bytes);
                return null;
            }
        }

        // v0.6.148 audit: the nine prop
        // templates (flashlight, two books,
        // two keys, hook, exit frame and
        // leaves) stayed inactive under the
        // game root all session after their
        // clones landed -- a whole dead
        // GameObject/Transform/Renderer
        // hierarchy each, never read again
        // (every clone site is inside the
        // one-shot LoadBookKeyModels; a
        // restart reloads the scene and
        // rebuilds them). v0.6.73 released
        // the TextAsset and replaced
        // materials but missed the template
        // hierarchies. Destroy each group
        // right after its last clone; the
        // clones share the mesh/material/
        // texture assets, which destroying
        // the template hierarchy does not
        // touch.
        static void DestroyTemplate(
            GameObject template)
        {
            if (template != null)
                Destroy(template);
        }

        // clone a template under a holder; scale and
        // centre are in template (model) space
        GameObject PlaceModelClone(GameObject template,
            Transform holder, Vector3 scale,
            Vector3 centre, Vector3 localPos)
        {
            if (template == null || holder == null)
                return null;
            var clone = Instantiate(template, holder);
            clone.SetActive(true);
            clone.transform.localPosition = localPos;
            clone.transform.localRotation =
                Quaternion.identity;
            clone.transform.localScale = scale;
            var scene = clone.transform.Find("Scene");
            if (scene != null)
                scene.localPosition = -centre;
            return clone;
        }

        // uniform scale to a target height, centred
        // v0.6.83 audit: returns whether a clone
        // really landed. The degenerate-bounds
        // early return used to fall through to
        // callers that hid the geometry fallback
        // unconditionally -- an invisible book/key
        // that still picked up -- and a missing
        // Scene child was a null reference.
        bool PlaceModelByHeight(GameObject template,
            Transform holder, float height)
        {
            if (template == null || holder == null)
                return false;
            var scene = template.transform.Find("Scene");
            if (scene == null) return false;
            var b = BoundsOf(scene.gameObject);
            if (b.size.y < 0.01f) return false;
            float sc = height / b.size.y;
            return PlaceModelClone(template, holder,
                new Vector3(sc, sc, sc), b.center,
                Vector3.zero) != null;
        }

        async void LoadBookKeyModels()
        {
            // v0.6.83 audit: eight templates load
            // sequentially; on a slow device the
            // player can start, die and hit restart
            // (scene reload) while this is still
            // in flight, and the continuation then
            // touched destroyed books/keys/hooks
            // (MissingReference in an async void,
            // nobody catches it). Bail out after
            // every await if this scene is gone;
            // the new scene runs its own load.
            // v0.6.130: held flashlight model.
            // Hunyuan quota recovered this round;
            // the geometry tube was only the
            // no-quota fallback. Raw model: long
            // axis X, head at -X (radius profile
            // 0.293 head / 0.187 tail), switch
            // bump +Y. glTFast mirrors X, so the
            // head arrives at +X; yaw -90 puts
            // the head toward +Z, switch up.
            // Target length 0.20m (geometry was
            // ~0.19m), centred on the held root;
            // position/sway/lens sync untouched.
            // Hide the geometry only when the
            // clone really lands; the lens disc
            // stays and shrinks onto the model
            // head face so switch glow still
            // reads. Load failure keeps the
            // geometry fallback exactly. Loaded
            // first: it is in the player's hand
            // from the first frame, books/keys
            // are out in the cellar.
            var flashTmpl = await LoadTemplateRaw(
                "Flashlight");
            if (this == null) return;
            // LoadBookKeyModels starts in
            // BuildHouse, one boot stage before
            // BuildPlayer builds the held root;
            // loading first must not race it.
            for (int w = 0; w < 600
                && heldFlashT == null; w++)
            {
                await System.Threading.Tasks
                    .Task.Yield();
                if (this == null) return;
            }
            if (flashTmpl != null
                && heldFlashT != null)
            {
                var holderF = heldFlashT.Find("Model");
                var sceneF = flashTmpl.transform
                    .Find("Scene");
                if (holderF != null && sceneF != null)
                {
                    var bf = BoundsOf(
                        sceneF.gameObject);
                    if (bf.size.x > 0.01f)
                    {
                        float scF = 0.20f / bf.size.x;
                        var cloneF = PlaceModelClone(
                            flashTmpl, holderF,
                            new Vector3(scF, scF, scF),
                            bf.center, Vector3.zero);
                        if (cloneF != null)
                        {
                            cloneF.transform
                                .localRotation =
                                Quaternion.Euler(
                                    0f, -90f, 0f);
                            foreach (var rendF in cloneF
                                .GetComponentsInChildren
                                    <Renderer>(true))
                                rendF.shadowCastingMode =
                                    ShadowCastingMode.Off;
                            // v0.6.157 audit: the
                            // geometry fallback was
                            // only hidden once the
                            // model landed, and
                            // nothing ever re-shows
                            // it (a restart reloads
                            // the scene and
                            // rebuilds it) -- a dead
                            // hierarchy resident
                            // under the held root
                            // all session, the next
                            // layer of the v0.6.148
                            // template leak.
                            // Destroy it on the
                            // same landed verdict
                            // that hid it; load
                            // failure keeps the
                            // geometry exactly.
                            // The lens disc is a
                            // sibling, untouched.
                            var fbF = heldFlashT
                                .Find("Fallback");
                            if (fbF != null)
                                Destroy(fbF.gameObject);
                            if (heldLensT != null)
                            {
                                heldLensT.localPosition =
                                    new Vector3(
                                        0f, 0f, 0.101f);
                                float lensDia =
                                    HeldLensDiameter(
                                        true);
                                heldLensT.localScale =
                                    new Vector3(
                                        lensDia, 0.004f,
                                        lensDia);
                            }
                        }
                    }
                }
            }
            DestroyTemplate(flashTmpl);
            var bookEye = await LoadTemplateRaw(
                "BookEye");
            if (this == null) return;
            var bookCross = await LoadTemplateRaw(
                "BookCross");
            if (this == null) return;
            var keyOct = await LoadTemplateRaw(
                "KeyOct");
            if (this == null) return;
            var keyTre = await LoadTemplateRaw(
                "KeyTre");
            if (this == null) return;
            var bookT = new[] { bookEye, bookCross };
            var keyT = new[] { keyOct, keyTre };
            for (int i = 0; i < books.Count; i++)
            {
                var t = bookT[i % 2];
                if (t == null) continue;
                // v0.6.83: hide the fallback only
                // once the model really landed
                if (!PlaceModelByHeight(t,
                    books[i].transform.Find("Model"),
                    0.62f)) continue;
                // v0.6.157: destroy, not hide
                // (see held flashlight above)
                var fb = books[i].transform
                    .Find("Fallback");
                if (fb != null)
                    Destroy(fb.gameObject);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                var t = keyT[i % 2];
                if (t == null) continue;
                if (!PlaceModelByHeight(t,
                    keys[i].transform.Find("Model"),
                    0.42f)) continue;
                // v0.6.157: destroy, not hide
                // (see held flashlight above)
                var fb = keys[i].transform
                    .Find("Fallback");
                if (fb != null)
                    Destroy(fb.gameObject);
            }
            DestroyTemplate(bookEye);
            DestroyTemplate(bookCross);
            DestroyTemplate(keyOct);
            DestroyTemplate(keyTre);
            // v0.6.65 wall hook at every key spot;
            // keys then hang in front of the hook
            // tip instead of flat on the wall
            var hookT = await LoadTemplateRaw(
                "Hook");
            if (this == null) return;
            if (hookT != null)
            {
                // v0.6.83: hookLoaded moves every
                // key out to the hook tip; only
                // claim it when a hook really
                // landed, else keys float off-wall
                bool anyHook = false;
                for (int i = 0; i < hooks.Count; i++)
                    anyHook |= PlaceModelByHeight(
                        hookT,
                        hooks[i].transform.Find("Model"),
                        0.30f);
                if (anyHook)
                {
                    hookLoaded = true;
                    for (int i = 0; i < keys.Count; i++)
                        PlaceKeyAt(i, lastKeyPreset);
                }
            }
            DestroyTemplate(hookT);
            // v0.6.76 user: shelf model removed
            // (not loaded, not placed); books
            // stay on the floor in room corners.
            // v0.6.65 exit double door: stone frame
            // + two leaves split from one generated
            // model, leaves ride the existing hinge
            // pivots so swing/sound/win logic is
            // untouched. All three parts share the
            // full-model scale/centre.
            var exitFrame = await LoadTemplateRaw(
                "ExitFrame");
            if (this == null) return;
            var exitL = await LoadTemplateRaw(
                "ExitLeafL");
            if (this == null) return;
            var exitR = await LoadTemplateRaw(
                "ExitLeafR");
            if (this == null) return;
            if (exitFrame != null && exitL != null
                && exitR != null && exitDoor != null
                && exitDoor.pivot2 != null)
            {
                var sc = new Vector3(0.889f, 1.328f,
                    1.123f);
                var holder = new GameObject(
                    "ExitDoorModel");
                holder.transform.SetParent(
                    transform, false);
                // v0.6.66 audit: leaves clipped at
                // the centre plane in the model, so
                // they meet instead of overlapping
                // 0.12m through each other for the
                // first ~25 degrees
                // v0.6.67 audit: glTFast converts
                // glTF right-handed to Unity
                // left-handed by negating X (not
                // Z), so every model arrives
                // mirrored left-right. The exit
                // leaves were placed by raw glb
                // coordinates: ExitLeafL (raw
                // x[-0.720,-0.025]) lands at Unity
                // x[0.025,0.720] yet hung on the
                // left hinge, i.e. each hinge
                // dragged the opposite half; the
                // closed door sat 0.044 east of
                // centre and the leaves scissored
                // through each other mid-swing.
                // Swap the leaves between hinges
                // and mirror the frame offset
                // (model opening centre raw
                // x=-0.025 arrives at +0.0222
                // scaled): leaves now meet at
                // x=0, outer edges +-0.618, each
                // turning on its own hinge.
                holder.transform.position =
                    exitDoor.pos
                    + new Vector3(-0.0222f, 1.3f, 0f);
                PlaceModelClone(exitFrame,
                    holder.transform, sc,
                    Vector3.zero, Vector3.zero);
                // v0.6.83 audit: geometry leaves
                // were hidden before the model
                // clones were made; a failed clone
                // left an invisible exit door
                // (collider still blocking). Clone
                // first, hide geometry only when
                // both leaves really landed.
                var geoRends = new System.Collections
                    .Generic.List<Renderer>();
                foreach (var lp in new[]
                    { exitDoor.pivot, exitDoor.pivot2 })
                    geoRends.AddRange(lp
                        .GetComponentsInChildren
                            <Renderer>(true));
                var leafR = PlaceModelClone(exitR,
                    exitDoor.pivot, sc, Vector3.zero,
                    new Vector3(0.5278f, 1.3f, 0f));
                var leafL = PlaceModelClone(exitL,
                    exitDoor.pivot2, sc, Vector3.zero,
                    new Vector3(-0.5722f, 1.3f, 0f));
                if (leafR != null && leafL != null)
                {
                    foreach (var r in geoRends)
                    {
                        r.enabled = false;
                        noCullRends.Add(r);
                    }
                }
                else
                {
                    if (leafR != null) Destroy(leafR);
                    if (leafL != null) Destroy(leafL);
                    Destroy(holder);
                }
            }
            DestroyTemplate(exitFrame);
            DestroyTemplate(exitL);
            DestroyTemplate(exitR);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                b.Encapsulate(rends[i].bounds);
            return b;
        }

        void BuildPlayer()
        {
            var go = new GameObject("Player");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0.05f, -32.5f);
            playerT = go.transform;
            cc = go.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.25f;
            // v0.6.48 audit: minMoveDistance was
            // left at Unity's 0.001m default, so a
            // sustained small stick tilt moved
            // nothing at all at high refresh: at
            // 144Hz any speed under 0.144m/s
            // (joyVec ~0.053) steps <0.001m a frame
            // and the whole Move is swallowed;
            // the threshold halves at 60Hz. Zero
            // lets slow creep work at any rate.
            cc.minMoveDistance = 0f;
            // v0.6.104: pin the default the door
            // clearance maths now assumes
            // (0.32 radius + 0.08 skin + 0.04
            // panel half-thickness = 0.44 contact)
            cc.skinWidth = 0.08f;

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(playerT, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camT = camGo.transform;
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 72f;
            cam.nearClipPlane = 0.05f;
            // v0.6.33 user feedback: far view showed
            // sky. Root cause: clearFlags was never
            // set, so the camera cleared with the
            // default skybox and backgroundColor
            // black was ignored; past the 45m far
            // plane (long corridors, map is ~135m)
            // the clipped end revealed sky. Solid
            // black clear + far 90m (black fog
            // Exp2 0.028 is ~99.8% at 90m, so the
            // far end fades to black, no edge).
            // Perf note: far plane 45 -> 90 draws
            // more wall meshes in frustum; offset
            // by this version's protrusion removal.
            cam.farClipPlane = 90f;
            cam.clearFlags =
                CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            // v0.6.58 audit: the camera rendered
            // every frame behind opaque UI (menu
            // picture + black panel, intro cover,
            // boot black cover) -- full HDR/MSAA/
            // post at 144Hz for a black clear the
            // overlay hides anyway (post vignette
            // never reaches overlay UI). Start
            // disabled; StartGameNow (the only
            // route into Playing) enables it under
            // the black fade. The AudioListener is
            // a separate component, unaffected.
            cam.enabled = false;
            RenderSettings.skybox = null;
            // v0.6.57 audit: the intro Ear listener
            // sat at the map origin forever and this
            // check then kept the camera listenerless,
            // so every 3D sound in the first session
            // attenuated/panned from the origin
            // (spawn doors ~0.08 gain, scream ~0.05)
            // while a scene reload got the camera
            // listener and sounded different. Move
            // the existing listener onto the camera;
            // the intro whoosh is 2D, unaffected.
            var ear0 = FindFirstObjectByType
                <AudioListener>();
            if (ear0 == null)
                camGo.AddComponent<AudioListener>();
            else if (ear0.gameObject != camGo)
            {
                ear0.transform.SetParent(
                    camGo.transform, false);
                ear0.transform.localPosition =
                    Vector3.zero;
                ear0.transform.localRotation =
                    Quaternion.identity;
            }

            var flashGo = new GameObject("Flashlight");
            flashT = flashGo.transform;
            flashGo.transform.SetParent(camT, false);
            flashGo.transform.localPosition =
                new Vector3(0.12f, -0.08f, 0.05f);
            flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.spotAngle = 58f;
            // v0.1.7 softer cone edge + radial cookie:
            // bright hotspot centre fading out, no hard rim
            flash.innerSpotAngle = 58f * 0.55f; // v0.6.4 gen-1 inner 32deg soft edge
            flash.range = 20f;
            flash.intensity = 75f; // v0.6.6 fixed brighter
            flash.color = new Color(1f, 0.93f, 0.82f);
            flash.cookie = null; // v0.6.5 gen-1 no cookie
            flash.shadows = LightShadows.None; // v0.6.5 gen-1
            flash.shadowStrength = 0.85f;
            flash.shadowBias = 0.02f;
            flash.shadowNormalBias = 0.25f;
            flash.shadowNearPlane = 0.08f;
            // faint warm spill so feet/near wall are not a
            // hard black cut outside the cone
            var spillGo = new GameObject("FlashSpill");
            spillGo.transform.SetParent(camT, false);
            spillGo.transform.localPosition =
                new Vector3(0.1f, -0.12f, 0.1f);
            flashSpill = spillGo.AddComponent<Light>();
            flashSpill.type = LightType.Point;
            flashSpill.range = 3.6f;
            flashSpill.intensity = 0f; // v0.6.5 gen-1 no spill
            flashSpill.enabled = false;
            flashSpill.color = new Color(1f, 0.9f, 0.78f);
            flashSpill.shadows = LightShadows.None;
            // v0.6.4 no fake beam cone (gen-1: spot only)
            BuildHeldFlashlight();
            yaw = 0f; pitch = 0f; prevYaw = 0f;
        }

        // v0.6.3 held flashlight: gen-1 has no held
        // torch model to reuse, so a restrained iron
        // tube + head + lens from primitives with the
        // shared rusty-iron PBR (Poly Haven CC0
        // https://polyhaven.com/a/rusty_metal_02).
        // Lower-right, small, never blocks the view;
        // sway/bob/lens sync in the flash update.
        void BuildHeldFlashlight()
        {
            var root = new GameObject("HeldFlashlight");
            heldFlashT = root.transform;
            heldFlashT.SetParent(camT, false);
            heldFlashT.localPosition =
                new Vector3(0.19f, -0.19f, 0.34f); // v0.6.4 shorter/thinner
            heldFlashT.localRotation =
                Quaternion.Euler(4f, -6f, 0f);
            var modelHolder = new GameObject("Model");
            modelHolder.transform.SetParent(
                heldFlashT, false);
            var fallback = new GameObject("Fallback");
            fallback.transform.SetParent(
                heldFlashT, false);
            // v0.6.71 effects: own tube material
            // (was the shared door-iron PBR at
            // metallic 1, read as white plastic
            // under the spot); 0.45/0.25 keeps a
            // metal read without the blow-out
            Material iron = new Material(
                ironMat != null ? ironMat : darkMat);
            iron.name = "HeldTubeMat";
            iron.color = new Color(0.38f, 0.36f,
                0.34f);
            iron.SetFloat("_Metallic", 0.45f);
            iron.SetFloat("_Smoothness", 0.25f);
            // tube along +Z (cylinder axis is Y)
            var tube = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder);
            tube.name = "HeldTube";
            tube.transform.SetParent(
                fallback.transform, false);
            tube.transform.localPosition =
                new Vector3(0f, 0f, -0.015f);
            tube.transform.localRotation =
                Quaternion.Euler(90f, 0f, 0f);
            tube.transform.localScale =
                new Vector3(0.028f, 0.065f, 0.028f);
            // head: wider short cylinder at the front
            var head = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder);
            head.name = "HeldHead";
            head.transform.SetParent(
                fallback.transform, false);
            head.transform.localPosition =
                new Vector3(0f, 0f, 0.065f);
            head.transform.localRotation =
                Quaternion.Euler(90f, 0f, 0f);
            head.transform.localScale =
                new Vector3(0.044f, 0.028f, 0.044f);
            // grip rings: two thin torus-like bands
            // (short wider cylinders) for silhouette
            foreach (float gz in new[] { -0.055f, -0.01f })
            {
                var ring = GameObject.CreatePrimitive(
                    PrimitiveType.Cylinder);
                ring.name = "HeldRing";
                ring.transform.SetParent(
                    fallback.transform, false);
                ring.transform.localPosition =
                    new Vector3(0f, 0f, gz);
                ring.transform.localRotation =
                    Quaternion.Euler(90f, 0f, 0f);
                ring.transform.localScale =
                    new Vector3(0.032f, 0.007f, 0.032f);
                var rr = ring.GetComponent<Renderer>();
                rr.sharedMaterial = iron;
                rr.shadowCastingMode =
                    ShadowCastingMode.Off;
                Destroy(ring.GetComponent<Collider>());
            }
            foreach (var part in new[] { tube, head })
            {
                var pr = part.GetComponent<Renderer>();
                pr.sharedMaterial = iron;
                pr.shadowCastingMode =
                    ShadowCastingMode.Off;
                Destroy(part.GetComponent<Collider>());
            }
            // lens disc: emissive warm when on, dark
            // glass when off (synced every frame)
            heldLensMat = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
            // v0.6.71 effects: lens base darker
            // and matte-er; emission peak capped
            // in the flash update (2.2 -> 0.6)
            heldLensMat.color = new Color(0.55f, 0.5f, 0.4f);
            heldLensMat.SetFloat("_Smoothness", 0.35f);
            heldLensMat.EnableKeyword("_EMISSION");
            var lens = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder);
            lens.name = "HeldLens";
            heldLensT = lens.transform;
            lens.transform.SetParent(heldFlashT, false);
            lens.transform.localPosition =
                new Vector3(0f, 0f, 0.094f);
            lens.transform.localRotation =
                Quaternion.Euler(90f, 0f, 0f);
            float lensDia0 =
                HeldLensDiameter(false);
            lens.transform.localScale =
                new Vector3(lensDia0, 0.004f,
                    lensDia0);
            var lr = lens.GetComponent<Renderer>();
            lr.sharedMaterial = heldLensMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(lens.GetComponent<Collider>());
            root.SetActive(false); // menu/intro: hidden
        }

        // v0.1.7 post FX (code-built URP Volume, same in
        // menu and game): vignette, fine film grain, very
        // slight chromatic aberration that strengthens
        // during a look-back encounter, ACES tonemapping,
        // mild desaturation/contrast for the cellar look.
        void BuildPostFX()
        {
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            var profile = ScriptableObject
                .CreateInstance<VolumeProfile>();
            var vig = profile.Add<Vignette>(true);
            postVig = vig;
            vig.intensity.Override(0.42f);
            vig.smoothness.Override(0.55f);
            vig.color.Override(Color.black);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0f); // v0.6.5 gen-1 post zero
            grain.response.Override(0.7f);
            postChroma = profile.Add<ChromaticAberration>(true);
            postChroma.intensity.Override(postChromaBase);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.None); // v0.6.5 gen-1
            var col = profile.Add<ColorAdjustments>(true);
            postColor = col; // v0.4.1 dark adaptation
            col.postExposure.Override(0f); // v0.6.3 darker black level
            col.contrast.Override(0f); // v0.6.5
            col.saturation.Override(0f); // v0.6.5
            // v0.4.5 regional tone starts neutral
            // (menu look unchanged); Update blends it
            postWhite = profile.Add<WhiteBalance>(true);
            postWhite.temperature.Override(0f);
            postWhite.tint.Override(0f);
            var volGo = new GameObject("PostFX");
            volGo.transform.SetParent(transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.profile = profile;
        }

        async void BuildGhost()
        {
            var go = new GameObject("Ghost");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0f, 30f);
            ghostT = go.transform;
            var modelRoot = new GameObject("GhostModel");
            modelRoot.transform.SetParent(ghostT, false);
            ghostModel = modelRoot.transform;
            ghostT.gameObject.SetActive(false);

            bool loaded = false;
            TextAsset ghostBytes = null; // v0.6.52
            try
            {
                var bytes = Resources.Load<TextAsset>(
                    "ElandrulaGhost");
                ghostBytes = bytes;
                bool newGhost = bytes != null;
                if (!newGhost)
                    { bytes = Resources.Load<TextAsset>(
                        "GhostWoman");
                      ghostBytes = bytes; }
                else
                    ghostYawOffset = 0f; // glTF front is +Z
                if (bytes != null)
                {
                    var gltf = new GltfImport();
                    if (await gltf.Load(bytes.bytes))
                        loaded = await gltf.InstantiateMainSceneAsync(
                            ghostModel);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[Elandrula] ghost glb load failed: "
                    + e.Message);
            }
            // v0.6.83 audit: restart (scene
            // reload) can land while the ghost
            // glb is still loading; the
            // continuation then touched the
            // destroyed ghostModel (async void,
            // uncaught). The new scene loads its
            // own ghost.
            if (this == null)
            {
                if (ghostBytes != null)
                    Resources.UnloadAsset(ghostBytes);
                return;
            }
            if (loaded)
            {
                ghostModel.localRotation = Quaternion.Euler(
                    0f, ghostYawOffset, 0f);
                var b = BoundsOf(ghostModel.gameObject);
                // v0.6.83 audit: degenerate bounds
                // still set ghostReady below, an
                // invisible encounter counting
                // stare time; treat as load failure
                // and take the placeholder path
                if (b.size.y <= 0.01f)
                {
                    for (int ci = ghostModel.childCount - 1;
                        ci >= 0; ci--)
                        Destroy(ghostModel.GetChild(ci)
                            .gameObject);
                    loaded = false;
                }
                else
                {
                    ghostModel.localScale *= 2.05f / b.size.y;
                    b = BoundsOf(ghostModel.gameObject);
                    ghostModel.position += new Vector3(
                        ghostT.position.x - b.center.x,
                        ghostT.position.y - b.min.y,
                        ghostT.position.z - b.center.z);
                }
            }
            if (loaded)
            {
                var replacedMats =
                    new System.Collections.Generic
                        .List<Material>(); // v0.6.52
                foreach (var rend in
                    ghostModel.GetComponentsInChildren<Renderer>(true))
                {
                    var origMats = rend.sharedMaterials;
                    replacedMats.AddRange(origMats);
                    var mats = new Material[origMats.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        // v0.6.5: glTFast PBR material had
                        // metallic=1 (device menu face
                        // invisible). Rebuild as plain
                        // URP Lit matte. v0.6.71 effects:
                        // the GLB carries BaseColor +
                        // metallic-roughness textures,
                        // emissive black, no normal;
                        // taking "the first texture in
                        // any slot" risked wearing the
                        // metallic-roughness map as the
                        // face. v0.6.72 audit: the
                        // glTFast property is named
                        // baseColorTexture, not
                        // _BaseMap; v0.6.71 only got
                        // the face via mainTexture's
                        // first-texture fallback
                        // (the metallic-roughness
                        // map is second by luck).
                        var src = origMats[i];
                        Texture gtex = null;
                        if (src != null)
                        {
                            if (src.HasProperty(
                                    "baseColorTexture"))
                                gtex = src.GetTexture(
                                    "baseColorTexture");
                            if (gtex == null
                                && src.HasProperty(
                                    "_BaseMap"))
                                gtex = src.GetTexture(
                                    "_BaseMap");
                            if (gtex == null)
                                gtex = src.mainTexture;
                        }
                        mats[i] = new Material(Shader.Find(
                            "Universal Render Pipeline/Lit"));
                        mats[i].name = "GhostMatte";
                        if (gtex != null)
                        {
                            gtex.anisoLevel = 8;
                            mats[i].SetTexture(
                                "_BaseMap", gtex);
                        }
                        mats[i].color = src != null
                            && src.HasProperty(
                                "baseColorFactor")
                            ? src.GetColor(
                                "baseColorFactor")
                            : Color.white;
                        mats[i].SetFloat(
                            "_Smoothness", 0.02f);
                        mats[i].SetFloat("_Metallic", 0f);
                        Debug.Log("[Elandrula] ghost mat tex="
                            + (gtex != null
                                ? gtex.name : "none"));
                    }
                    rend.materials = mats;
                    var col = rend.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                }
                // v0.6.52 audit: the glTFast originals
                // replaced above were never destroyed
                // and stayed resident all session.
                // Destroy after every renderer is done
                // (a material shared between renderers
                // must stay alive until the last one
                // has read its texture); textures
                // survive via the new materials.
                foreach (var srcMat in replacedMats)
                    if (srcMat != null)
                        Destroy(srcMat);
                ghostBaseScale = ghostModel.localScale;
                ghostReady = true; // v0.6.51
                if (state == State.Menu || state == State.Intro)
                    PlaceMenuGhost();
                Debug.Log("[Elandrula] ghost loaded, h="
                    + BoundsOf(ghostModel.gameObject).size.y
                        .ToString("F2"));
            }
            else
            {
                var cap = GameObject.CreatePrimitive(
                    PrimitiveType.Capsule);
                cap.transform.SetParent(ghostModel, false);
                cap.transform.localPosition = new Vector3(0f, 1f, 0f);
                cap.transform.localScale =
                    new Vector3(0.55f, 1.02f, 0.55f);
                // v0.6.17 audit: clone, menu tint must
                // not pollute the shared darkMat
                cap.GetComponent<Renderer>().sharedMaterial =
                    new Material(darkMat);
                Destroy(cap.GetComponent<Collider>());
                ghostReady = true; // v0.6.51
                Debug.LogError("[Elandrula] ghost model missing, "
                    + "capsule placeholder");
            }
            // v0.6.52 audit: BuildGhost is async, so
            // BootRoutine's UnloadUnusedAssets usually
            // ran before the model finished loading;
            // the 6.5MB glb TextAsset then stayed
            // resident all session. Release it now
            // that the scene is instantiated (the
            // byte array copy is already parsed).
            if (ghostBytes != null)
                Resources.UnloadAsset(ghostBytes);
        }


        // v0.6.129 audit: BuildMenuScene and
        // its only callees (dark veil / head
        // card sprite / dust-fog) removed.
        // Since v0.6.41 the menu is the pasted
        // picture with the camera off; the
        // scene builder returned right after
        // creating a never-activated root, so
        // ~540 lines stayed in the dll and
        // Update null-checked its lights and
        // sway every frame for nothing.

        // Her head only: model scaled up and sunk so the
        // body/dress are under the floor and in darkness,
        // face centred in the corridor end. Encounter code
        // resets scale/rotation when she spawns in game.
        void SetGhostTint(Color c)
        {
            if (ghostModel == null) return;
            foreach (var rend in ghostModel
                .GetComponentsInChildren<Renderer>(true))
                foreach (var m in rend.sharedMaterials)
                    if (m != null) m.color = c;
        }

        void PlaceMenuGhost()
        {
            // v0.6.35: the 3D model never shows
            // in the menu (picture menu since
            // v0.6.41); in-game encounter
            // placement is untouched. v0.6.129:
            // dead head-card write + per-menu
            // card=False log removed.
            if (ghostT != null)
                ghostT.gameObject.SetActive(false);
        }

        AudioSource MakeSource(float vol, bool loop)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.volume = vol;
            src.loop = loop;
            src.playOnAwake = false;
            return src;
        }

        void BuildAudio()
        {
            thudClip = Resources.Load<AudioClip>("Audio/low-thud");
            doorClip = Resources.Load<AudioClip>("Audio/door-open");
            creakClip = Resources.Load<AudioClip>("Audio/door-creak");
            flashClip = Resources.Load<AudioClip>(
                "Audio/sfx-flashclick");
            heartClip = Resources.Load<AudioClip>("Audio/sfx-heart");
            bookClip = Resources.Load<AudioClip>("Audio/sfx-book");
            keyClip = Resources.Load<AudioClip>("Audio/sfx-key");
            unlockClip = Resources.Load<AudioClip>("Audio/sfx-unlock");
            lockedClip = Resources.Load<AudioClip>("Audio/sfx-locked");
            exitClip = Resources.Load<AudioClip>("Audio/sfx-exit");
            screamClips = new[]
            {
                Resources.Load<AudioClip>(
                    "Audio/scream-seg1"),
                Resources.Load<AudioClip>(
                    "Audio/scream-seg2"),
                Resources.Load<AudioClip>(
                    "Audio/scream-seg3"),
            };
            for (int i = 0; i < screamClips.Length; i++)
                if (screamClips[i] != null)
                    screamClips[i].LoadAudioData();
            sighClip = Resources.Load<AudioClip>(
                "Audio/child-sigh");
            stingerClip = Resources.Load<AudioClip>(
                "Audio/sfx-stinger");
            if (stingerClip != null)
                stingerClip.LoadAudioData();
            stepClips = new[]
            {
                Resources.Load<AudioClip>("Audio/sfx-step1"),
                Resources.Load<AudioClip>("Audio/sfx-step2"),
                Resources.Load<AudioClip>("Audio/sfx-step3"),
            };
            dripLoopSrc = MakeSource(0.16f * sfxVol, true);
            if (DormantClipShouldLoad(
                    OnlyDoorFlashAudio))
                dripLoopSrc.clip =
                    Resources.Load<AudioClip>(
                        "Audio/drip"); // v0.6.126
            if (!OnlyDoorFlashAudio
                && dripLoopSrc.clip != null)
                dripLoopSrc.Play(); // v0.6.22 dormant: no silent decode
            ambLoopSrc = MakeSource(0.12f * sfxVol, true);
            if (DormantClipShouldLoad(
                    OnlyDoorFlashAudio))
                ambLoopSrc.clip =
                    Resources.Load<AudioClip>(
                        "Audio/ambient"); // v0.6.126
            if (!OnlyDoorFlashAudio
                && ambLoopSrc.clip != null) ambLoopSrc.Play();
            // v0.6.34: Demonic is the game's only
            // background music (user picked it after
            // listening; no second track, no low
            // layer). Menu and game share this one
            // source so it never breaks or restarts.
            musicSrc = MakeSource(0.18f * musicVol, true);
            musicSrc.clip = Resources.Load<AudioClip>(
                "Audio/music-demonic");
            // v0.6.155 audit: no build-time Play
            // for the live loops (music here,
            // door creak / breath / heartbeat
            // below). The v0.6.132/134 silent
            // gates only run in Update, which
            // idles until bootDone, so a build
            // Play decoded silence (creak/breath/
            // heart at volume 0, music at slider
            // 0) through preload + the async
            // unload. GateMusicLoop /
            // GateSilentLoop start each source on
            // the first frame its target is > 0,
            // volume curve unchanged.
            // v0.2.8 low layer: same track an octave
            // down through a 220Hz low-pass, only the
            // rumble bed remains; volume follows depth
            musicLowSrc = MakeSource(0f, true);
            musicLowSrc.clip = musicSrc.clip;
            musicLowSrc.pitch = 0.5f;
            var mlp = musicLowSrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            mlp.cutoffFrequency = 220f;
            if (!OnlyDoorFlashAudio
                && musicLowSrc.clip != null)
            {
                musicLowSrc.Play();
                musicLowSrc.timeSamples =
                    musicSrc.timeSamples;
            }
            stepSrc = MakeSource(0.5f, false);
            sfxSrc = MakeSource(0.9f, false);
            // v0.2.6: looping creak whose volume/pitch
            // follow the fastest nearby door's angular
            // speed (slow = thin, fast = coarse)
            doorCreakSrc = MakeSource(0f, true);
            doorCreakSrc.clip = creakClip;
            // v0.5.3: positioned at the moving door,
            // reverb of the space beyond it, occlusion
            // low-pass (own door excluded); min 2m so
            // standing at the door keeps old level
            doorCreakSrc.spatialBlend = 1f;
            doorCreakSrc.minDistance = 2f;
            doorCreakSrc.maxDistance = 24f;
            doorCreakSrc.dopplerLevel = 0f;
            doorCreakSrc.rolloffMode =
                AudioRolloffMode.Logarithmic;
            doorCreakReverb = AddReverb(doorCreakSrc);
            doorCreakLP = doorCreakSrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            doorCreakLP.cutoffFrequency = 16000f;
            // v0.6.155: gate starts it (above)
            var so = new GameObject("Scream");
            so.transform.SetParent(transform, false);
            screamSrc = so.AddComponent<AudioSource>();
            screamSrc.spatialBlend = 1f;
            screamSrc.minDistance = 1.5f;
            screamSrc.maxDistance = 30f;
            screamSrc.dopplerLevel = 0f;
            screamSrc.rolloffMode = AudioRolloffMode.Logarithmic;
            // v0.2.8 scream rings in the same space as
            // steps/doors; decay updated with the rest
            screamReverb = AddReverb(screamSrc);
            // v0.6.34 child sigh: 2D, quiet, under
            // the music bed; timer in Update
            sighSrc = MakeSource(0.35f * sfxVol, false);
            sighSrc.clip = sighClip;
            // v0.2.8 omen: faint cloth/air rustle at
            // her spawn point behind the player
            var oo = new GameObject("Omen");
            oo.transform.SetParent(transform, false);
            omenSrc = oo.AddComponent<AudioSource>();
            omenSrc.spatialBlend = 1f;
            omenSrc.minDistance = 1.2f;
            omenSrc.maxDistance = 12f;
            omenSrc.dopplerLevel = 0f;
            omenSrc.rolloffMode =
                AudioRolloffMode.Logarithmic;
            omenSrc.playOnAwake = false;
            AddReverb(omenSrc);
            var olp = oo.AddComponent<AudioLowPassFilter>();
            olp.cutoffFrequency = 650f;
            // v0.1.6 distant ambient events (3D, far away)
            var eo = new GameObject("AmbientEvent");
            eo.transform.SetParent(transform, false);
            eventSrc = eo.AddComponent<AudioSource>();
            eventSrc.spatialBlend = 1f;
            eventSrc.minDistance = 3f;
            eventSrc.maxDistance = 42f;
            eventSrc.dopplerLevel = 0f;
            eventSrc.rolloffMode =
                AudioRolloffMode.Logarithmic;
            eventSrc.playOnAwake = false;
            // v0.1.8: reverb on steps/doors/events; decay
            // follows the space (corridor long, room闷)
            stepReverb = AddReverb(stepSrc);
            sfxReverb = AddReverb(sfxSrc);
            eventReverb = AddReverb(eventSrc);
            // v0.2.3 occlusion low-pass (after reverb so
            // the tail muffles too); cutoff set per sound
            eventLP = eventSrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            eventLP.cutoffFrequency = 16000f;
            stepLP = stepSrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            stepLP.cutoffFrequency = 16000f;
            if (DormantClipShouldLoad(
                    OnlyDoorFlashAudio))
            {
                dripOneClip =
                    Resources.Load<AudioClip>(
                        "Audio/drip-one");
                rumbleClip =
                    Resources.Load<AudioClip>(
                        "Audio/rumble");
                creakWoodClip =
                    Resources.Load<AudioClip>(
                        "Audio/creak-wood");
            } // v0.6.126 dormant clips not loaded
            // 3D drip pool (positioned, pooled)
            for (int i = 0; i < 3; i++)
            {
                var dgo = new GameObject("Drip3D");
                dgo.transform.SetParent(transform, false);
                var ds = dgo.AddComponent<AudioSource>();
                ds.spatialBlend = 1f;
                ds.minDistance = 1.2f;
                ds.maxDistance = 26f;
                ds.dopplerLevel = 0f;
                ds.rolloffMode =
                    AudioRolloffMode.Logarithmic;
                ds.playOnAwake = false;
                AddReverb(ds);
                var dlp = ds.gameObject
                    .AddComponent<AudioLowPassFilter>();
                dlp.cutoffFrequency = 16000f;
                dripLPs.Add(dlp);
                dripPool.Add(ds);
            }
            // breath: gen-1 breathing loop. v0.6.60
            // user feedback: the clip itself is a
            // heavy ~1-breath/s pant, so at rest it
            // read as injured gasping all game.
            // Low-pass muffles the harsh top at
            // rest; Update opens it only while she
            // is seen (levels/pitch there too).
            breathSrc = MakeSource(0f, true);
            breathSrc.clip = Resources.Load<AudioClip>(
                "Audio/breathing");
            breathLP = breathSrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            breathLP.cutoffFrequency = 700f;
            // v0.6.155: gate starts it (above)
            // v0.6.60 lock-on stinger source (2D,
            // separate from the scream source)
            stingerSrc = MakeSource(0.9f * sfxVol, false);
            stingerSrc.clip = stingerClip;
            stingerSrc.pitch = 1f; // v0.6.61 0.65s hit
            // v0.6.44 heartbeat loop, volume/pitch
            // driven by stare time in Update
            heartSrc = MakeSource(0f, true);
            heartSrc.clip = heartClip;
            // v0.6.155: gate starts it (above)
            // v0.3.2 body cloth: wood-creak clip pitched
            // up through a low-pass reads as fabric;
            // one-shot per step / fast head turn, kept
            // far under the footsteps
            bodySrc = MakeSource(0.9f, false);
            var blp = bodySrc.gameObject
                .AddComponent<AudioLowPassFilter>();
            blp.cutoffFrequency = 1100f;
            // v0.4.2 echo pool: 3D, low-passed so the
            // return reads as stone reflection, gentle
            // rolloff so a far-end echo stays audible
            for (int i = 0; i < 4; i++)
            {
                var ego = new GameObject("Echo3D");
                ego.transform.SetParent(transform, false);
                var es = ego.AddComponent<AudioSource>();
                es.spatialBlend = 1f;
                es.minDistance = 6f;
                es.maxDistance = 34f;
                es.dopplerLevel = 0f;
                es.rolloffMode =
                    AudioRolloffMode.Logarithmic;
                es.playOnAwake = false;
                var elp = ego.AddComponent<
                    AudioLowPassFilter>();
                elp.cutoffFrequency = 1100f;
                echoPool.Add(es);
            }
            // v0.5.3 door one-shots: 3D at the door,
            // space reverb + occlusion set per play;
            // v0.6.0 audit: 4-source round-robin pool
            // so same-frame knob/panel/creak bursts
            // keep their own pitch/position/reverb
            for (int i = 0; i < 4; i++)
            {
                var dso = new GameObject("DoorSfx");
                dso.transform.SetParent(transform, false);
                var ds2 = dso.AddComponent<AudioSource>();
                ds2.spatialBlend = 1f;
                ds2.minDistance = 2f;
                ds2.maxDistance = 24f;
                ds2.dopplerLevel = 0f;
                ds2.rolloffMode =
                    AudioRolloffMode.Logarithmic;
                ds2.playOnAwake = false;
                doorReverbs.Add(AddReverb(ds2));
                var dlp2 = dso.AddComponent<
                    AudioLowPassFilter>();
                dlp2.cutoffFrequency = 16000f;
                doorLPs.Add(dlp2);
                doorPool.Add(ds2);
            }
            // v0.5.3 opening air + transmitted latch
            // thud share the 500Hz low-pass recipe:
            // whoosh pitched down reads as displaced
            // air, door clip through it as wall thud;
            // v0.6.0 audit: 3-source pool so an air
            // whoosh and a thud never overwrite each
            // other's pitch
            whooshClip = Resources.Load<AudioClip>(
                "Audio/intro-whoosh");
            for (int i = 0; i < 3; i++)
            {
                var dao = new GameObject("DoorAir");
                dao.transform.SetParent(transform, false);
                var da2 = dao.AddComponent<AudioSource>();
                da2.spatialBlend = 1f;
                da2.minDistance = 1.5f;
                da2.maxDistance = 16f;
                da2.dopplerLevel = 0f;
                da2.rolloffMode =
                    AudioRolloffMode.Logarithmic;
                da2.playOnAwake = false;
                doorAirReverbs.Add(AddReverb(da2));
                var dalp = dao.AddComponent<
                    AudioLowPassFilter>();
                dalp.cutoffFrequency = 500f;
                doorAirPool.Add(da2);
            }
            ApplySfxVolume();
        }

        // v0.3.3: one-shot sources carry the user's
        // sfx choice in source.volume (PlayOneShot
        // scales by it); loop beds and music apply
        // their choice in Update targets instead.
        // v0.6.175 audit: the mute list was
        // allocated fresh on every call, and
        // ApplySfxVolume (every sfx slider
        // drag event) ends here -- a new
        // array plus 13 volume/mute/Stop/
        // enabled rewrites of sources that
        // were already silent and disabled,
        // on the slider's follow-the-finger
        // path. Cache the list once (the
        // sources are fixed after BuildAudio;
        // a scene reload builds a new game
        // object) and touch a source only
        // when it is not already silent.
        AudioSource[] dormantMute;
        void EnforceAudioGate()
        {
            if (!OnlyDoorFlashAudio) return;
            // v0.6.34 gate now lets through only:
            // Demonic music, Breviceps scream, child
            // sigh (plus door/flash/whoosh as before).
            // Everything else stays dormant.
            if (dormantMute == null)
                dormantMute = new[] { musicLowSrc,
                    ambLoopSrc, dripLoopSrc,
                    bodySrc, eventSrc, omenSrc };
            // v0.6.22 audit: mute alone left dormant
            // loops decoding and one-shots taking
            // voices; stop + disable so they truly
            // do not run (door/flash/whoosh untouched)
            foreach (var m in dormantMute)
                SilenceDormant(m);
            foreach (var ds in dripPool)
                SilenceDormant(ds);
            foreach (var es in echoPool)
                SilenceDormant(es);
        }
        static void SilenceDormant(AudioSource m)
        {
            if (m == null) return;
            if (m.volume != 0f) m.volume = 0f;
            if (!m.mute) m.mute = true;
            if (m.isPlaying) m.Stop();
            if (m.enabled) m.enabled = false;
        }

        void ApplySfxVolume(float oldVol = -1f)
        {
            if (sfxSrc != null) sfxSrc.volume = 0.9f * sfxVol;
            if (sighSrc != null)
                sighSrc.volume = 0.35f * sfxVol;
            if (stingerSrc != null)
                stingerSrc.volume = 0.9f * sfxVol;
            if (stepSrc != null) stepSrc.volume = 0.5f * sfxVol;
            // v0.6.175 audit: under the dormant
            // gate these 13 sources are silent
            // and disabled for good; writing
            // their volume here only for
            // EnforceAudioGate to write it back
            // to 0 on the same drag event was
            // pure steady-state churn. Skip
            // them while the gate is on; with
            // the gate off every write is as
            // before.
            if (!OnlyDoorFlashAudio)
            {
                if (bodySrc != null) bodySrc.volume = 0.9f * sfxVol;
                if (eventSrc != null) eventSrc.volume = sfxVol;
                if (omenSrc != null) omenSrc.volume = sfxVol;
                foreach (var ds in dripPool)
                    if (ds != null) ds.volume = sfxVol;
                foreach (var es in echoPool)
                    if (es != null) es.volume = sfxVol;
            }
            foreach (var ds3 in doorPool)
                if (ds3 != null) ds3.volume = sfxVol;
            foreach (var da3 in doorAirPool)
                if (da3 != null) da3.volume = sfxVol;
            // v0.6.10 audit: creak loop volume is
            // written in Update (dt=0 while paused),
            // so lowering the slider in pause left
            // the old level tailing after resume;
            // cap it now, slider applies at once
            if (doorCreakSrc != null)
                doorCreakSrc.volume = oldVol >= 0f
                    ? LoopVolumeRescaled(
                        doorCreakSrc.volume, oldVol,
                        sfxVol, 0.55f)
                    : Mathf.Min(doorCreakSrc.volume,
                        0.55f * sfxVol);
            // v0.6.46 audit: same cap for the
            // encounter loops/scream, whose volumes
            // are written in Update; lowering the
            // slider in pause left the old level
            // tailing after resume (breath ~2s)
            // v0.6.102: rescale by the slider
            // ratio (see LoopVolumeRescaled);
            // the boot call passes no old value
            // and keeps the plain cap
            if (breathSrc != null)
                breathSrc.volume = oldVol >= 0f
                    ? LoopVolumeRescaled(
                        breathSrc.volume, oldVol,
                        sfxVol, 0.52f)
                    : Mathf.Min(breathSrc.volume,
                        0.52f * sfxVol);
            if (heartSrc != null)
                heartSrc.volume = oldVol >= 0f
                    ? LoopVolumeRescaled(
                        heartSrc.volume, oldVol,
                        sfxVol, 0.9f)
                    : Mathf.Min(heartSrc.volume,
                        0.9f * sfxVol);
            // v0.6.57 audit: Min-cap only followed
            // the slider down; raising it in pause
            // left a playing/paused scream at the
            // old level (no Update writer, unlike
            // breath/heart/creak). Exact rewrite
            // from the tracked gain coefficient.
            if (screamSrc != null)
                screamSrc.volume =
                    sfxVol * screamGainK;
            EnforceAudioGate();
        }

        static AudioReverbFilter AddReverb(AudioSource src)
        {
            var rf = src.gameObject
                .AddComponent<AudioReverbFilter>();
            rf.reverbPreset = AudioReverbPreset.User;
            rf.room = -900f;
            rf.roomHF = -4500f;
            rf.decayTime = 1.4f;
            rf.decayHFRatio = 0.55f;
            rf.reflectionsLevel = -2600f;
            rf.reflectionsDelay = 0.02f;
            rf.reverbLevel = -1400f;
            rf.reverbDelay = 0.04f;
            rf.diffusion = 78f;
            rf.density = 85f;
            rf.hfReference = 4200f;
            rf.lfReference = 180f;
            return rf;
        }

        // v0.1.8: how big the space around the player
        // feels; corridors ring longer than small rooms
        // v0.6.105: static (only reads the Rooms
        // table) so the run-start reset below and
        // Smoke share the exact same decay values
        // v0.6.143 audit: the space-reverb block
        // rescanned all 84 Rooms rects every
        // Playing frame, including standing
        // still (the stillness mechanic rewards
        // exactly that) and pause (dt=0, the
        // ease cannot move) -- SpaceDecay is a
        // pure function of xz only, so an
        // unchanged xz cannot change the
        // target. Exact-equality hit rule, same
        // family as v0.6.140/141; moving frames
        // miss and recompute, values identical.
        static bool SpaceDecayCacheHit(bool valid,
            float cacheX, float cacheZ,
            float x, float z)
        {
            return valid && cacheX == x
                && cacheZ == z;
        }
        static float SpaceDecay(Vector3 p)
        {
            float best = 1.1f;
            for (int i = 0; i < Rooms.Length; i++)
            {
                var r = Rooms[i];
                if (p.x < r[0] || p.x > r[2]
                    || p.z < r[1] || p.z > r[3]) continue;
                float w = r[2] - r[0], d = r[3] - r[1];
                float area = w * d;
                float decay = i < RoomStart
                    ? 1.7f + Mathf.Clamp(
                        Mathf.Max(w, d) / 26f, 0f, 0.9f)
                    : 0.85f + Mathf.Clamp(
                        area / 90f, 0f, 0.75f);
                if (decay > best) best = decay;
            }
            return best;
        }

        // v0.6.105 audit: reverbDecay only ever
        // eased toward the current space while
        // Playing (0.7/s) and StartGameNow never
        // reset it, so a new run's first seconds
        // rang with the previous run's last
        // space (small room ~1.2 or long corridor
        // ~2.6 instead of the spawn space 2.1).
        // A fresh run starts at the spawn decay;
        // in-run space transitions still ease.
        static float RunStartReverbDecay(Vector3 spawn)
        {
            return SpaceDecay(spawn);
        }

        // v0.2.3: how many walls / closed doors sit on
        // the straight line from a sound to the player.
        // Geometry only (wall segments + door states),
        // no physics raycast. v0.6.101: a crossing
        // counts unless it passes through the real
        // door gap (along-wall within the 1.15m gap)
        // without crossing the actual leaf segment;
        // wall beside an open doorway counts, a
        // barely-open leaf counts, and a leaf swung
        // into the room counts even off the wall line.
        int OcclusionCount(Vector3 src,
            Door exclude = null)
        {
            if (playerT == null) return 0;
            return OcclusionCountFrom(src,
                playerT.position, exclude);
        }

        // v0.6.92 audit: same wall count measured
        // from an arbitrary point (the closest point
        // of this frame's movement segment), so a
        // swept pickup judges the wall from where
        // the player actually passed the item
        // v0.6.176 audit: cache verdict, pure
        // so Smoke can pin the table (see the
        // occCache field note)
        static bool OcclusionCacheHit(bool valid,
            bool sameSrc, bool sameFrom,
            bool sameExclude, bool sameVersion)
        {
            return valid && sameSrc && sameFrom
                && sameExclude && sameVersion;
        }

        int OcclusionCountFrom(Vector3 src,
            Vector3 from, Door exclude = null)
        {
            // v0.6.176 audit: the menu/end 0 and
            // the near-distance 0 stay ahead of
            // the cache so they are never stored
            if (state != State.Playing)
                return 0;
            Vector2 d0 = new Vector2(
                from.x - src.x, from.z - src.z);
            if (d0.sqrMagnitude < 0.04f) return 0;
            for (int i = 0; i < occCache.Length; i++)
            {
                var e = occCache[i];
                if (OcclusionCacheHit(e.valid,
                        e.src == src, e.from == from,
                        e.exclude == exclude,
                        e.version == doorAngleVersion))
                    return e.count;
            }
            int count = OcclusionCountScan(src,
                from, exclude);
            occCache[occCacheNext] =
                new OccCacheEntry
                {
                    src = src, from = from,
                    exclude = exclude,
                    version = doorAngleVersion,
                    count = count, valid = true
                };
            occCacheNext = (occCacheNext + 1) & 3;
            return count;
        }

        int OcclusionCountScan(Vector3 src,
            Vector3 from, Door exclude = null)
        {
            if (state != State.Playing)
                return 0;
            Vector2 a = new Vector2(src.x, src.z);
            Vector2 b = new Vector2(from.x, from.z);
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.04f) return 0;
            int count = 0;
            // v0.6.105: reused, see field note
            var counted = occlusionCounted;
            counted.Clear();
            foreach (var sg in wallSegs)
            {
                Vector2 c = new Vector2(sg[0], sg[1]);
                Vector2 e = new Vector2(sg[2], sg[3])
                    - c;
                float den = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(den) < 0.0001f) continue;
                Vector2 ca = c - a;
                float t = (ca.x * e.y - ca.y * e.x) / den;
                float u = (ca.x * d.y - ca.y * d.x) / den;
                if (t <= 0.02f || t >= 0.98f
                    || u < 0f || u > 1f) continue;
                Vector2 hit = a + d * t;
                bool wallHoriz = Mathf.Abs(e.y) < 0.01f;
                Door gapDoor = null;
                foreach (var dr in doors)
                {
                    if (dr.horiz != wallHoriz) continue;
                    float along = wallHoriz
                        ? hit.x - dr.pos.x
                        : hit.y - dr.pos.z;
                    float normal = wallHoriz
                        ? hit.y - dr.pos.z
                        : hit.x - dr.pos.x;
                    if (Mathf.Abs(normal) > 0.02f)
                        continue;
                    // near this door's frame: the
                    // leaf sweep below must not
                    // count the same door twice
                    if (Mathf.Abs(along) <= 0.72f
                        && !counted.Contains(dr))
                        counted.Add(dr);
                    if (Mathf.Abs(along) <= 0.575f)
                    { gapDoor = dr; break; }
                }
                if (gapDoor == null)
                {
                    count++;
                }
                else if (gapDoor == exclude)
                {
                    // v0.5.3: the sounding door
                    // itself is not a wall between
                    // player and sound -- v0.6.101
                    // only through its real gap,
                    // wall beside it counts above
                }
                else if (DoorLineBlocked(a, b,
                        new Vector2(gapDoor.pos.x,
                            gapDoor.pos.z),
                        gapDoor.horiz, gapDoor.angle,
                        gapDoor.exit))
                {
                    count++;
                }
                if (count >= 2) return count;
            }
            // v0.6.101: a leaf swung into the
            // corridor/room blocks the line even
            // where no wall line is crossed
            foreach (var dr in doors)
            {
                if (dr == exclude
                    || counted.Contains(dr)) continue;
                if (DoorLineBlocked(a, b,
                        new Vector2(dr.pos.x, dr.pos.z),
                        dr.horiz, dr.angle, dr.exit))
                {
                    count++;
                    if (count >= 2) break;
                }
            }
            return count;
        }

        // v0.2.3 occlusion -> low-pass cutoff + volume
        // scale: open air / one wall / deep through walls
        // v0.6.141 audit: occlusion low-pass
        // cutoff by wall count, extracted so
        // the write below can be change-only
        // (the creak loop re-applies occlusion
        // every frame a door swings; the count
        // usually holds still for the swing)
        static float OcclusionCutoff(int occ)
        {
            return occ == 0 ? 16000f
                : occ == 1 ? 900f : 450f;
        }

        void ApplyOcclusion(AudioLowPassFilter lp,
            Vector3 src, out float volScale,
            Door exclude = null)
        {
            int occ = OcclusionCount(src, exclude);
            if (lp != null
                && ValueNeedsWrite(
                    lp.cutoffFrequency,
                    OcclusionCutoff(occ)))
                lp.cutoffFrequency =
                    OcclusionCutoff(occ);
            volScale = occ == 0 ? 1f
                : occ == 1 ? 0.75f : 0.55f;
        }

        // v0.2.3 regional soundscape: 0 south hub,
        // 1 west road, 2 north/centre, 3 east road.
        // Subconscious wayfinding only, no narration.
        int SoundRegion()
        {
            if (state != State.Playing || playerT == null)
                return 0;
            float x = playerT.position.x;
            float z = playerT.position.z;
            if (x < -11.7f) return 1; // v0.6.3 map 1.3x
            if (x > 11.7f) return 3;
            return z > -6.5f ? 2 : 0;
        }

        // v0.6.57 audit: pure round-robin reused a
        // still-playing source while another sat
        // idle (one door burst fills the 4-source
        // door pool; the air whoosh tail runs
        // ~18s pitched down), and rewriting
        // pitch/position/LP/reverb bent and
        // teleported the previous clip's tail.
        // Prefer an idle source from the rotation
        // point; reuse busy only when all busy.
        int PickPool(List<AudioSource> pool,
            ref int idx)
        {
            int n = pool.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (idx + i) % n;
                if (pool[j] != null
                    && !pool[j].isPlaying)
                { idx = (j + 1) % n; return j; }
            }
            int r = idx % n;
            idx = (r + 1) % n;
            return r;
        }

        void PlaySfx(AudioClip clip, float vol = 1f,
            float pitch = 1f)
        {
            if (!SilentOneShotAllowed(sfxVol))
                return; // v0.6.135 silent decode
            if (OnlyDoorFlashAudio && clip != doorClip
                && clip != flashClip && clip != creakClip
                && clip != bookClip && clip != keyClip
                && clip != unlockClip && clip != lockedClip
                && clip != exitClip && clip != thudClip)
                return; // v0.6.44 only approved sfx;
            // v0.6.49 audit: thudClip (the once-only
            // low sting on seeing her) was missing
            // from the allowlist, so it never sounded
            if (clip != null && sfxSrc != null)
            {
                sfxSrc.pitch = pitch;
                sfxSrc.PlayOneShot(clip, vol);
            }
        }

        // v0.5.3: reverb decay of the space beyond
        // the door (the side it reveals when opening
        // / seals when closing): sample both sides
        // of the panel, take the far one from the
        // player. Small room short tail, long
        // corridor long tail (SpaceDecay values).
        // v0.6.141 audit: both sample points are
        // fixed per door, so both side decays are
        // constants, yet every call rescanned the
        // whole Rooms table in SpaceDecay -- and
        // the creak loop calls this every frame
        // while a door swings (150-300 full scans
        // per swing at 144Hz), plus once per door
        // one-shot / air whoosh. Compute both
        // sides once, cache on the door, and only
        // pick the far side per call; values and
        // side choice are exactly as before
        // (no player = a side, as before).
        float DoorSpaceDecay(Door d)
        {
            Vector3 n = d.horiz
                ? new Vector3(0f, 0f, 1f)
                : new Vector3(1f, 0f, 0f);
            Vector3 a = d.pos + n * 1.3f;
            Vector3 b = d.pos - n * 1.3f;
            if (float.IsNaN(d.decayA))
            {
                d.decayA = SpaceDecay(a);
                d.decayB = SpaceDecay(b);
            }
            if (playerT == null) return d.decayA;
            float da = (playerT.position - a)
                .sqrMagnitude;
            float db = (playerT.position - b)
                .sqrMagnitude;
            return da >= db ? d.decayA : d.decayB;
        }

        Vector3 DoorFarSide(Door d, float dist)
        {
            Vector3 n = d.horiz
                ? new Vector3(0f, 0f, 1f)
                : new Vector3(1f, 0f, 0f);
            Vector3 a = d.pos + n * dist;
            Vector3 b = d.pos - n * dist;
            if (playerT == null) return a;
            float da = (playerT.position - a)
                .sqrMagnitude;
            float db = (playerT.position - b)
                .sqrMagnitude;
            return da >= db ? a : b;
        }

        // v0.5.3: door one-shot at the door itself.
        // 0.9 factor keeps the old balance (sfxSrc
        // carried 0.9*sfxVol, door pool carries sfxVol)
        void PlayDoorSfx(Door d, AudioClip clip,
            float vol, float pitch = 1f)
        {
            if (clip == null
                || !SilentOneShotAllowed(sfxVol))
                return; // v0.6.135
            if (d == null || doorPool.Count == 0)
            { PlaySfx(clip, vol, pitch); return; }
            int di = PickPool(doorPool,
                ref doorPoolIdx); // v0.6.57 idle first
            var src = doorPool[di];
            Vector3 pos = d.pos + Vector3.up * 1.2f;
            src.transform.position = pos;
            if (doorReverbs[di] != null
                && ValueNeedsWrite(
                    doorReverbs[di].decayTime,
                    DoorSpaceDecay(d)))
                doorReverbs[di].decayTime =
                    DoorSpaceDecay(d); // v0.6.141
            float vs;
            ApplyOcclusion(doorLPs[di], pos, out vs, d);
            src.pitch = pitch;
            src.PlayOneShot(clip, vol * 0.9f * vs);
        }

        // v0.5.3: faint displaced air on opening
        // only; whoosh pitched down through the
        // 500Hz low-pass, far under the creak
        void PlayDoorAir(Door d)
        {
            if (d == null || doorAirPool.Count == 0
                || whooshClip == null
                || !SilentOneShotAllowed(sfxVol))
                return; // v0.6.135
            int ai = PickPool(doorAirPool,
                ref doorAirPoolIdx); // v0.6.57
            var asrc = doorAirPool[ai];
            asrc.transform.position =
                d.pos + Vector3.up * 1.2f;
            if (doorAirReverbs[ai] != null
                && ValueNeedsWrite(
                    doorAirReverbs[ai].decayTime,
                    DoorSpaceDecay(d)))
                doorAirReverbs[ai].decayTime =
                    DoorSpaceDecay(d); // v0.6.141
            asrc.pitch = 0.55f * d.pitch;
            asrc.PlayOneShot(whooshClip, 0.07f);
        }

        // v0.5.3: latch thud transmitted into the
        // space beyond the closed door, heard back
        // through the panel low-passed and delayed
        void ScheduleDoorThud(Door d)
        {
            if (d == null || state != State.Playing
                || paused || doorThudPend.Count >= 4)
                return;
            doorThudPend.Add(new DoorThudPend
            {
                at = Time.time + 0.06f,
                pos = DoorFarSide(d, 1.5f)
                    + Vector3.up * 1.1f,
                vol = 0.10f,
                pitch = d.pitch * 0.55f,
            });
        }

        void UpdateDoorThuds()
        {
            if (doorThudPend.Count == 0) return;
            if (paused || state != State.Playing)
            { doorThudPend.Clear(); return; }
            for (int i = doorThudPend.Count - 1;
                i >= 0; i--)
            {
                if (Time.time < doorThudPend[i].at)
                    continue;
                var t = doorThudPend[i];
                doorThudPend.RemoveAt(i);
                if (doorAirPool.Count == 0
                    || doorClip == null
                    || !SilentOneShotAllowed(sfxVol))
                    continue; // v0.6.135
                int ai = PickPool(doorAirPool,
                    ref doorAirPoolIdx); // v0.6.57
                var asrc = doorAirPool[ai];
                asrc.transform.position = t.pos;
                if (doorAirReverbs[ai] != null)
                    doorAirReverbs[ai].decayTime =
                        SpaceDecay(t.pos);
                asrc.pitch = t.pitch;
                asrc.PlayOneShot(doorClip, t.vol);
            }
        }

        // v0.4.2: schedule the corridor echo of a
        // step / door latch. Only long corridors
        // (>=14m) answer; small rooms and short
        // passages stay dry (reverb tail only). At a
        // junction of two long corridors the echo
        // splits along both axes, each fainter.
        void ScheduleEcho(AudioClip clip, Vector3 src,
            float baseVol, float pitch)
        {
            if (OnlyDoorFlashAudio || clip == null
                || state != State.Playing
                || paused || echoPend.Count >= 6) return; // v0.6.22 dormant echo
            int found = 0;
            for (int i = 0; i < RoomStart && found < 2; i++)
            {
                var r = Rooms[i];
                if (src.x < r[0] || src.x > r[2]
                    || src.z < r[1] || src.z > r[3])
                    continue;
                float w = r[2] - r[0], d = r[3] - r[1];
                float len = Mathf.Max(w, d);
                if (len < 14f) continue;
                bool horiz = w >= d;
                // toward the farther end of the axis
                float toLo = horiz ? src.x - r[0]
                    : src.z - r[1];
                float toHi = horiz ? r[2] - src.x
                    : r[3] - src.z;
                float dir = toHi >= toLo ? 1f : -1f;
                float reach = Mathf.Min(9f,
                    Mathf.Max(toLo, toHi) * 0.7f);
                Vector3 pos = src + (horiz
                    ? new Vector3(dir * reach, 0f, 0f)
                    : new Vector3(0f, 0f, dir * reach));
                pos.x = Mathf.Clamp(pos.x,
                    r[0] + 0.5f, r[2] - 0.5f);
                pos.z = Mathf.Clamp(pos.z,
                    r[1] + 0.5f, r[3] - 0.5f);
                pos.y = 1.2f;
                echoPend.Add(new EchoPend
                {
                    at = Time.time + Mathf.Clamp(
                        len / 40f, 0.28f, 0.55f)
                        + found * 0.09f,
                    clip = clip,
                    pos = pos,
                    // split echoes each carry less
                    vol = baseVol * 0.16f,
                    pitch = pitch * 0.92f,
                });
                found++;
            }
            // two ways out: soften both so the split
            // does not sum louder than a single echo
            if (found == 2)
                for (int i = echoPend.Count - 2;
                    i < echoPend.Count; i++)
                    echoPend[i].vol *= 0.7f;
        }

        void UpdateEchoes()
        {
            if (echoPend.Count == 0) return;
            // never sound inside the pause menu
            if (paused || state != State.Playing)
            { echoPend.Clear(); return; }
            for (int i = echoPend.Count - 1; i >= 0; i--)
            {
                if (Time.time < echoPend[i].at) continue;
                var e = echoPend[i];
                echoPend.RemoveAt(i);
                if (echoPool.Count == 0) continue;
                var es = echoPool[PickPool(echoPool,
                    ref echoPoolIdx)]; // v0.6.57
                es.transform.position = e.pos;
                es.pitch = e.pitch;
                es.PlayOneShot(e.clip, e.vol);
            }
        }

        static Font UiFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static bool HasCjk(string text)
        {
            if (text == null) return false;
            foreach (char c in text)
                if (c >= '\u4e00' && c <= '\u9fff')
                    return true;
            return false;
        }

        Font PickFont(string text, Font fallback)
        {
            // v0.6.6 Chinese = Long Cang subset,
            // English keeps the current hand font
            if (HasCjk(text) && cnFont != null)
                return cnFont;
            return fallback;
        }

        Text MakeText(Transform parent, string text, int size,
            Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Text", typeof(RectTransform),
                typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = PickFont(text,
                enFont != null ? enFont : UiFont());
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            // hand font line height is ~1.62x font size;
            // default Truncate clipped whole menu words
            // when the box was shorter than one line
            // (v0.1.3 title/PLAY/HELP/Quit invisible).
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        Image MakePanel(Transform parent, Color color)
        {
            var go = new GameObject("Panel", typeof(RectTransform),
                typeof(Image));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Button MakeButton(Transform parent, string label,
            Vector2 anchor, Vector2 pos, Vector2 size, int fontSize,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform),
                typeof(Image), typeof(GuardedButton));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.35f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            // v0.1.7 press feedback: word punches and settles
            // v0.6.55 audit: rapid re-clicks stacked
            // WordPunch coroutines on the same rt;
            // the older one finishing snapped scale
            // back to 1 mid-punch. One at a time.
            Coroutine punch = null;
            btn.onClick.AddListener(() =>
            {
                if (punch != null) StopCoroutine(punch);
                punch = StartCoroutine(WordPunch(rt));
            });
            var t = MakeText(go.transform, label, fontSize,
                new Color(0.92f, 0.90f, 0.85f));
            Stretch(t.rectTransform);
            return btn;
        }

        // v0.1.3 menu: red handwritten words, no button
        // boxes (layout direction from the user's reference;
        // font is Shadows Into Light OFL, art is our own).
        Button MakeWordButton(Transform parent, string label,
            Vector2 anchor, Vector2 pos, Vector2 size,
            int fontSize, float tilt, Font font,
            UnityEngine.Events.UnityAction onClick,
            bool spanAnchors = false)
        {
            // v0.6.122 audit: word buttons were
            // plain Buttons, the one group without
            // the GuardedButton click rules every
            // other button follows (v0.6.50/53/
            // 79/87): press Quit, slide off to
            // cancel, slide back and release --
            // uGUI only checks the release lands
            // on the same object, so the app quit
            // anyway; same drag-return started
            // the game from PLAY, and a second
            // finger clicked twice. Same guard
            // as MakeButton; hotspot, press glow
            // and punch below are unchanged, and
            // a plain tap (<50px drift) behaves
            // exactly as before.
            var go = new GameObject("WordButton",
                typeof(RectTransform), typeof(Image),
                typeof(GuardedButton));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            if (spanAnchors)
            {
                // v0.6.91: hotspot as a fraction
                // of the menu picture (see
                // MenuWordSpan), so it shrinks
                // with the printed word below
                // 16:9 instead of overlapping
                // its neighbour
                var span = MenuWordSpan(size);
                rt.anchorMin = anchor - span * 0.5f;
                rt.anchorMax = anchor + span * 0.5f;
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = anchor;
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            rt.rotation = Quaternion.Euler(0f, 0f, tilt);
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            // v0.3.8 unified word feedback (PLAY/HELP/
            // Quit/Back): hover/press brightens and
            // swells a touch, release settles, click
            // punches like the plain buttons
            Coroutine punch = null; // v0.6.55 one at a time
            btn.onClick.AddListener(() =>
            {
                if (punch != null) StopCoroutine(punch);
                punch = StartCoroutine(WordPunch(rt));
            });
            var t = MakeText(go.transform, label, fontSize,
                new Color(0.88f, 0.10f, 0.07f));
            if (font != null) t.font = font;
            Stretch(t.rectTransform);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(4f, -4f);
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.25f, 0f, 0f, 0.85f);
            ol.effectDistance = new Vector2(2f, -2f);
            var baseCol = t.color;
            var hotCol = new Color(1f, 0.24f, 0.16f);
            if (menuRoot != null
                && (parent == menuRoot.transform
                    || parent.IsChildOf(menuRoot.transform)))
            {
                // v0.6.41 words already in bg image:
                // transparent hotspot, faint press glow
                baseCol = new Color(1f, 0.24f, 0.16f, 0f);
                hotCol = new Color(1f, 0.24f, 0.16f, 0.12f); // v0.6.81 effects: press feedback only, do not cover the printed word
                t.color = baseCol;
            }
            var wpv = go.AddComponent<WordPressVisual>();
            wpv.label = t; // v0.6.88
            wpv.baseCol = baseCol;
            wpv.hotCol = hotCol; // v0.6.174
            var trig = go.AddComponent<EventTrigger>();
            void AddTrig(EventTriggerType type,
                UnityEngine.Events.UnityAction<BaseEventData> act)
            {
                var e = new EventTrigger.Entry();
                e.eventID = type;
                e.callback.AddListener(act);
                trig.triggers.Add(e);
            }
            // v0.6.174: routed through the
            // owner-guarded visual (see
            // WordPressVisual); colours and
            // scales are the same values
            AddTrig(EventTriggerType.PointerEnter, e =>
                wpv.OnWordEnter(
                    ((PointerEventData)e).pointerId));
            AddTrig(EventTriggerType.PointerDown, e =>
                wpv.OnWordDown(
                    ((PointerEventData)e).pointerId));
            AddTrig(EventTriggerType.PointerUp, e =>
                wpv.OnWordUp(
                    ((PointerEventData)e).pointerId));
            AddTrig(EventTriggerType.PointerExit, e =>
                wpv.OnWordExit(
                    ((PointerEventData)e).pointerId));
            return btn;
        }

        IEnumerator WordPunch(RectTransform rt)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.22f)
            {
                float k = (Time.realtimeSinceStartup - t0)
                    / 0.22f;
                float sc = 1f + Mathf.Sin(k * Mathf.PI) * 0.13f;
                if (rt != null)
                    rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        // Old-school mobile-horror joystick art (user 00:50-51:
        // Granny/Slendrina-era big translucent grey-white disc
        // + thick white ring + solid knob; no glass/neon/
        // gradient, drawn here, no copied assets).
        static Sprite UiSprite(string path)
        {
            var tex = Resources.Load<Texture2D>(path);
            return tex == null ? null : Sprite.Create(tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite JoyDiscSprite(bool knob)
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32,
                false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(
                        new Vector2(x, y),
                        new Vector2(S / 2f, S / 2f)) / (S / 2f);
                    // v0.6.3 plain black (user): base is
                    // one thin grey ring, centre fully
                    // transparent; knob is a solid
                    // grey-black disc, no highlight,
                    // no layered decoration
                    Color c;
                    if (knob)
                        c = d > 0.98f
                            ? new Color(0.05f, 0.05f, 0.05f, 0f)
                            : new Color(0.07f, 0.07f, 0.07f,
                                0.92f);
                    else
                        c = (d > 0.94f && d <= 0.99f)
                            ? new Color(0.45f, 0.45f, 0.45f,
                                0.75f) // single thin ring
                            : new Color(0f, 0f, 0f, 0f);
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S),
                new Vector2(0.5f, 0.5f));
        }

        // v0.3.3 settings slider: dark track, blood-red
        // fill, pale round-ish handle; value 0..1 exactly
        // as shown (percent label is the same number).
        Slider MakeSettingSlider(Transform parent,
            float y, float value,
            UnityEngine.Events.UnityAction<float> onChange,
            float x = 0f, float w = 760f) // v0.6.33 landscape pause
        {
            var go = new GameObject("SettingSlider",
                typeof(RectTransform),
                typeof(ScrollFriendlySlider)); // v0.6.31
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, 64f);
            var bg = MakePanel(go.transform,
                new Color(0.16f, 0.15f, 0.14f, 0.95f));
            var brt = bg.rectTransform;
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(1f, 0.5f);
            brt.offsetMin = new Vector2(0f, -9f);
            brt.offsetMax = new Vector2(0f, 9f);
            bg.raycastTarget = true;
            var fillArea = new GameObject("FillArea",
                typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0f, 0.5f);
            fart.anchorMax = new Vector2(1f, 0.5f);
            fart.offsetMin = new Vector2(8f, -9f);
            fart.offsetMax = new Vector2(-8f, 9f);
            var fill = MakePanel(fillArea.transform,
                new Color(0.62f, 0.08f, 0.05f, 0.98f));
            var handleArea = new GameObject("HandleArea",
                typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            var hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = new Vector2(0f, 0.5f);
            hart.anchorMax = new Vector2(1f, 0.5f);
            hart.offsetMin = new Vector2(24f, -24f);
            hart.offsetMax = new Vector2(-24f, 24f);
            var handle = MakePanel(handleArea.transform,
                new Color(0.92f, 0.90f, 0.85f, 0.98f));
            handle.raycastTarget = true;
            var hrt = handle.rectTransform;
            hrt.sizeDelta = SliderHandleSizeDelta(); // v0.6.97
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.direction = Slider.Direction.LeftToRight;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = hrt;
            slider.targetGraphic = handle;
            slider.value = Mathf.Clamp01(value);
            slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        Text MakePauseText(Transform parent, string text,
            int size, float y, Color color, Font font,
            float x = 0f, float w = 900f) // v0.6.33
        {
            var t = MakeText(parent, text, size, color);
            t.font = PickFont(text, font != null
                ? font : UiFont());
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, 92f);
            return t;
        }

        Button MakePauseButton(Transform parent, string label,
            float y, Font font,
            UnityEngine.Events.UnityAction onClick,
            float x = 0f, float w = 720f) // v0.6.33
        {
            var btn = MakeButton(parent, label,
                new Vector2(0.5f, 1f), new Vector2(x, y),
                new Vector2(w, 104f), 46, onClick);
            var t = btn.GetComponentInChildren<Text>();
            if (t != null) t.font = PickFont(label,
                font != null ? font : UiFont());
            return btn;
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var eventSystem =
                FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var es = new GameObject("EventSystem",
                    typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
                eventSystem = es.GetComponent<EventSystem>();
            }
            // v0.6.128 audit: WASD/arrows are the
            // movement keys (Horizontal/Vertical
            // axes in HandleInput), but uGUI's
            // StandaloneInputModule reads the
            // same axes as navigation move events
            // and Space/Enter as Submit. Pressing
            // any button/slider makes it the
            // EventSystem selection (and hiding
            // it never clears that), so after
            // tapping PLAY, walking navigated
            // between the HUD gear/interact/flash
            // buttons and Space could fire one;
            // in pause/settings A/D stepped the
            // selected volume slider. No
            // firstSelectedGameObject was ever
            // set, so keyboard/gamepad navigation
            // was never a usable path -- only a
            // conflict. Pointer/touch input and
            // the game's own keys are unaffected.
            eventSystem.sendNavigationEvents = false;
            var root = canvas.transform;

            // blood veins (gen-1 blood splat art, four corners)
            veinRoot = new GameObject("Veins", typeof(RectTransform));
            veinRoot.transform.SetParent(root, false);
            Stretch(veinRoot.GetComponent<RectTransform>());
            var bloodTex = Resources.Load<Texture2D>("Map/blood");
            Sprite bloodSpr = bloodTex != null
                ? Sprite.Create(bloodTex,
                    new Rect(0, 0, bloodTex.width, bloodTex.height),
                    new Vector2(0.5f, 0.5f))
                : null;
            // v0.6.38 blood edge: CC0 splatter (OpenGameArt
            // AlejandroHaibi) on the four edge midpoints,
            // original four-corner veins kept: blood wraps
            // the whole screen and creeps inward
            var edgeTex = Resources.Load<Texture2D>(
                "Map/blood-edge");
            Sprite edgeSpr = edgeTex != null
                ? Sprite.Create(edgeTex,
                    new Rect(0, 0, edgeTex.width,
                        edgeTex.height),
                    new Vector2(0.5f, 0.5f))
                : bloodSpr;
            veinImgs = new Image[8];
            var anchors = new[]
            {
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            };
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject("Vein" + i,
                    typeof(RectTransform), typeof(Image));
                go.transform.SetParent(veinRoot.transform, false);
                var img = go.GetComponent<Image>();
                img.sprite = i < 4 ? bloodSpr : edgeSpr;
                img.color = new Color(0.72f, 0.03f, 0.03f, 0f);
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = anchors[i];
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = i < 4
                    ? new Vector2(820f, 600f)
                    : new Vector2(900f, 520f);
                rt.rotation = Quaternion.Euler(0f, 0f, i * 90f + 20f);
                veinImgs[i] = img;
            }
            veinRoot.SetActive(false);

            whiteFade = MakePanel(root, new Color(1f, 1f, 1f, 0f));
            blackFade = MakePanel(root, new Color(0f, 0f, 0f, 0f));
            // v0.6.2 named so smoke can assert the
            // cover really cleared after the intro
            blackFade.gameObject.name = "BlackFade";

            // HUD
            hudRoot = new GameObject("HUD", typeof(RectTransform));
            hudRoot.transform.SetParent(root, false);
            Stretch(hudRoot.GetComponent<RectTransform>());
            // HUD layout follows the user's reference layout
            // (gear TL, Books top-centre, key TR, joystick BL);
            // icons/font are licence-clean ready-made assets,
            // nothing copied from the reference image.
            // v0.6.34 English = Scrawling Darkly
            // (Chase Burns, SIL OFL 1.1, user pick;
            // real ink scrawl, bouncy baseline).
            // Chinese stays Long Cang. Symbol
            // ownership, checked against both cmaps:
            // whole string renders in one font by
            // HasCjk, so symbols never mix in a line.
            // CJK punctuation 。（），： only occur in
            // Chinese strings -> Long Cang (has all;
            // Scrawling lacks them). · / % : . - in
            // English strings -> Scrawling (has all;
            // Long Cang lacks ·, and the lone · dot
            // has no CJK so it takes Scrawling).
            // % in Chinese slider labels -> Long
            // Cang (has %). No tofu either way.
            var handFont = Resources.Load<Font>("UI/scrawling");
            enFont = handFont;
            cnFont = Resources.Load<Font>("UI/longcang");
            // v0.6.71 effects: HUD quieter
            // (66px/0.95 -> 56px/0.88)
            countText = MakeText(hudRoot.transform, "Books  0 / 8",
                56, new Color(0.95f, 0.94f, 0.92f, 0.88f));
            if (handFont != null) countText.font = handFont;
            var crt = countText.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -78f);
            crt.sizeDelta = new Vector2(760f, 96f);
            // gear = settings / exit (pause menu)
            var gear = MakePanel(hudRoot.transform,
                new Color(1f, 1f, 1f, 0.92f));
            gear.sprite = UiSprite("UI/gear");
            gear.raycastTarget = true;
            gear.gameObject.name = "Gear";
            var grt = gear.rectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(0f, 1f);
            grt.anchoredPosition = new Vector2(104f, -104f);
            grt.sizeDelta = new Vector2(118f, 118f);
            var gearBtn = gear.gameObject.AddComponent<GuardedButton>();
            // v0.6.30 audit: targetGraphic was never
            // set, so the press tint had no target and
            // the gear gave zero press feedback unlike
            // every MakeButton button
            gearBtn.targetGraphic = gear;
            gearBtn.onClick.AddListener(TogglePause);
            // yellow key + count, top right
            var keyImg = MakePanel(hudRoot.transform,
                new Color(1f, 1f, 1f, 0.85f)); // v0.6.71 effects
            keyImg.sprite = UiSprite("UI/key");
            var krt = keyImg.rectTransform;
            krt.anchorMin = krt.anchorMax = new Vector2(1f, 1f);
            krt.anchoredPosition = new Vector2(-196f, -104f);
            krt.sizeDelta = new Vector2(104f, 104f);
            keyText = MakeText(hudRoot.transform, "0", 56,
                new Color(0.95f, 0.94f, 0.92f, 0.88f),
                TextAnchor.MiddleLeft);
            if (handFont != null) keyText.font = handFont;
            var ktrt = keyText.rectTransform;
            ktrt.anchorMin = ktrt.anchorMax = new Vector2(1f, 1f);
            ktrt.anchoredPosition = new Vector2(-96f, -104f);
            ktrt.sizeDelta = new Vector2(110f, 96f);
            fpsText = MakeText(hudRoot.transform, "", 30,
                new Color(0.8f, 0.8f, 0.8f, 0.45f), // v0.6.71 effects
                TextAnchor.MiddleLeft);
            // v0.6.15 audit: created empty, never got
            // the hand font; FPS digits rendered in
            // the builtin font unlike Books/key
            if (handFont != null) fpsText.font = handFont;
            var frt = fpsText.rectTransform;
            frt.anchorMin = frt.anchorMax = new Vector2(0f, 1f);
            frt.anchoredPosition = new Vector2(90f, -196f);
            frt.sizeDelta = new Vector2(180f, 44f);
            var dot = MakeText(hudRoot.transform, "·", 40,
                new Color(1f, 1f, 1f, 0.55f));
            var drt = dot.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = Vector2.zero;
            drt.sizeDelta = new Vector2(40f, 40f);

            // ready-made joystick art (user 00:53: from the
            // web, not self-drawn; Kenney rejected as cartoon):
            // DarkDevPars Mobile Joystick UI Pack, CC0 1.0
            // (see CHECKPOINT), translucent overlay
            joyBase = MakePanel(hudRoot.transform,
                new Color(1f, 1f, 1f, 0.92f));
            joyBase.sprite = JoyDiscSprite(false);
            var jbrt = joyBase.rectTransform;
            jbrt.anchorMin = jbrt.anchorMax = new Vector2(0f, 0f);
            jbrt.anchoredPosition = new Vector2(278f, 278f);
            jbrt.sizeDelta = new Vector2(392f, 392f);
            joyKnob = MakePanel(hudRoot.transform,
                new Color(1f, 1f, 1f, 0.97f));
            joyKnob.sprite = JoyDiscSprite(true);
            var jkrt = joyKnob.rectTransform;
            jkrt.anchorMin = jkrt.anchorMax = new Vector2(0f, 0f);
            jkrt.anchoredPosition = new Vector2(278f, 278f);
            jkrt.sizeDelta = new Vector2(210f, 210f); // v0.6.3 plain knob inside ring
            // fixed bottom-left like the reference layout:
            // always visible, thin dark ring + big dark knob

            interactBtn = MakeButton(hudRoot.transform, "",
                new Vector2(1f, 0f), new Vector2(-230f, 330f),
                new Vector2(240f, 110f), 40, OnInteract);
            interactLabel = interactBtn.GetComponentInChildren<Text>();
            interactBtn.gameObject.SetActive(false);
            var flashBtn = MakeButton(hudRoot.transform, "手电",
                new Vector2(1f, 0f), new Vector2(-150f, 150f),
                new Vector2(170f, 100f), 38, ToggleFlash);
            flashBtnLabel =
                flashBtn.GetComponentInChildren<Text>();
            flashBtnImg = flashBtn.GetComponent<Image>();
            if (cnFont != null)
            {
                interactLabel.font = cnFont;
                flashBtnLabel.font = cnFont;
            }
            RefreshFlashButton(); // v0.6.30
            // v0.1.1: no sprint button (gen-1 2026-12-22):
            // push the joystick fully forward to sprint.
            hudRoot.SetActive(false);

            // menu (v0.1.3: layout after the user's
            // Slendrina-The-Cellar reference; background is
            // our own cellar textures + our ghost face dimmed
            // at the corridor end, nothing copied)
            menuRoot = new GameObject("Menu", typeof(RectTransform));
            menuRoot.transform.SetParent(root, false);
            Stretch(menuRoot.GetComponent<RectTransform>());
            // v0.1.4: no flat menu-bg picture (black rectangle
            // + tiny white ghost, user screenshot). The menu
            // backdrop is a real 3D corridor (BuildMenuScene)
            // with only her head in the darkness at its end;
            // UI keeps just a soft vignette over it.
            var bgPanel = MakePanel(menuRoot.transform,
                Color.black);
            var bgTex = Resources.Load<Texture2D>(
                "Map/menu-bg");
            if (bgTex != null)
            {
                var bgGo = new GameObject("MenuBg",
                    typeof(RectTransform), typeof(RawImage),
                    typeof(AspectRatioFitter));
                bgGo.transform.SetParent(
                    menuRoot.transform, false);
                Stretch(bgGo.GetComponent<RectTransform>());
                var raw = bgGo.GetComponent<RawImage>();
                raw.texture = bgTex;
                raw.raycastTarget = false;
                var fit = bgGo.GetComponent<
                    AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter
                    .AspectMode.FitInParent;
                fit.aspectRatio = (float)bgTex.width
                    / bgTex.height;
                menuBgRt = bgGo.GetComponent<RectTransform>();
            }
            // v0.6.45 audit: hotspots were screen
            // fractions tuned for a 20:9 display;
            // the FitInParent picture moves on
            // 16:9 / 4:3 screens but the hotspots
            // did not, leaving the left half of
            // Quit and the right edge of HELP /
            // SETTINGS outside their tap area.
            // Parent them to the picture itself
            // with anchors at the printed words'
            // centres inside the image (measured
            // on menu-bg.png), so they track the
            // picture at any aspect and breathe
            // with it. On 20:9 they land where
            // they already were. Picture missing:
            // fall back to the old screen anchors.
            Transform menuBtnParent = menuBgRt != null
                ? (Transform)menuBgRt : menuRoot.transform;
            bool onBg = menuBgRt != null;
            MakeWordButton(menuBtnParent, "PLAY",
                onBg ? new Vector2(0.156f, 0.514f)
                     : new Vector2(0.22f, 0.50f),
                Vector2.zero,
                new Vector2(480f, 210f), 110, 16f, handFont,
                StartGame, onBg); // v0.6.91 span
            MakeWordButton(menuBtnParent, "HELP",
                onBg ? new Vector2(0.856f, 0.512f)
                     : new Vector2(0.78f, 0.50f),
                Vector2.zero,
                new Vector2(480f, 210f), 110, -16f, handFont,
                () => { if (MenuTapAllowed(
                            startingGame,
                            restartTransition))
                        { helpRoot.SetActive(true);
                          ResetScroll(
                              helpScrollRect); } },
                onBg); // v0.6.91 span
            MakeWordButton(menuBtnParent, "SETTINGS",
                onBg ? new Vector2(0.869f, 0.330f)
                     : new Vector2(0.78f, 0.33f),
                Vector2.zero,
                new Vector2(620f, 170f), 84, -10f, handFont,
                () => { if (MenuTapAllowed(
                            startingGame,
                            restartTransition))
                        { settingsRoot
                              .SetActive(true);
                          ResetScroll(
                              settingsScrollRect); } },
                onBg); // v0.6.91 span
            MakeWordButton(menuBtnParent, "Quit",
                onBg ? new Vector2(0.081f, 0.120f)
                     : new Vector2(0.165f, 0.075f),
                Vector2.zero,
                new Vector2(340f, 170f), 78, 5f, handFont,
                // v0.6.56 audit: menu layer stays up
                // through the PLAY fade-out; Quit
                // tapped in that window (or during
                // the back-to-menu fade-in) quit the
                // app mid-transition. Same guard as
                // back key / PLAY.
                () => { if (MenuTapAllowed(
                        startingGame,
                        restartTransition)
                        // v0.6.177: no double-tap
                        // Back -> Quit hand-off
                        && QuitTapAllowed(
                            Time.realtimeSinceStartup,
                            quitGuardUntil))
                    {
                        // v0.6.74 audit: quitting
                        // inside the 0.5s debounce
                        // window lost the volume
                        // just set in SETTINGS
                        FlushPrefsSave();
                        Application.Quit();
                    } }, onBg); // v0.6.91 span
            var ver = MakeText(menuRoot.transform, AppVersion(), 30,
                new Color(0.7f, 0.7f, 0.7f, 0.75f),
                TextAnchor.MiddleRight);
            // v0.6.15 audit: menu version was builtin
            // font while pause/settings version is
            // hand font; same number, two faces
            if (handFont != null) ver.font = handFont;
            var vrt2 = ver.rectTransform;
            vrt2.anchorMin = vrt2.anchorMax = new Vector2(0.97f, 0.045f);
            // v0.6.45 audit: centred 300-wide box
            // at 0.97W put the right edge 150
            // units past the screen and the
            // right-aligned version lost its
            // last digit; align the right edge
            // with the ghost toggle above it
            vrt2.anchoredPosition = new Vector2(-130f, 0f);
            vrt2.sizeDelta = new Vector2(300f, 44f);
            // v0.6.44 user: ghost toggle back at
            // its original menu corner (bottom
            // right, above version), synced with
            // settings/pause, default on, remembered
            var menuGhostBtn = MakeButton(menuRoot.transform,
                ghostEnabled ? "她：开" : "她：关（测试）",
                new Vector2(0.97f, 0.095f), new Vector2(-150f, 0f),
                new Vector2(340f, 64f), 34,
                // v0.6.158: same transition guard
                // as Quit (see MenuTapAllowed)
                () => { if (MenuTapAllowed(
                            startingGame,
                            restartTransition))
                        ToggleGhost(); });
            menuGhostLabel =
                menuGhostBtn.GetComponentInChildren<Text>();
            if (cnFont != null) menuGhostLabel.font = cnFont;
            menuGhostLabel.alignment = TextAnchor.MiddleRight;
            menuGhostLabel.color =
                new Color(0.85f, 0.83f, 0.80f, 0.85f);
            var mgImg = menuGhostBtn.GetComponent<Image>();
            if (mgImg != null)
                mgImg.color = new Color(0f, 0f, 0f, 0f);
            // HELP page
            helpRoot = new GameObject("Help", typeof(RectTransform));
            helpRoot.transform.SetParent(root, false);
            Stretch(helpRoot.GetComponent<RectTransform>());
            MakePanel(helpRoot.transform, new Color(0f, 0f, 0f, 0.88f))
                .raycastTarget = true; // v0.6.7 no tap-through to PLAY/Quit
            var helpTitle = MakeText(helpRoot.transform, "HELP",
                96, new Color(0.90f, 0.11f, 0.07f));
            if (handFont != null) helpTitle.font = handFont;
            var htrt = helpTitle.rectTransform;
            htrt.anchorMin = htrt.anchorMax = new Vector2(0.5f, 0.86f);
            htrt.anchoredPosition = Vector2.zero;
            htrt.sizeDelta = new Vector2(700f, 130f);
            // v0.2.1 HELP body scrolls (long text wraps,
            // reachable to the bottom on small screens)
            var helpScroll = new GameObject("HelpScroll",
                typeof(RectTransform), typeof(Image),
                typeof(RectMask2D),
                typeof(GuardedScrollRect));
            helpScroll.transform.SetParent(helpRoot.transform,
                false);
            var hsrt = helpScroll.GetComponent<RectTransform>();
            hsrt.anchorMin = hsrt.anchorMax =
                new Vector2(0.5f, 0.5f);
            hsrt.anchoredPosition = new Vector2(0f, -10f);
            hsrt.sizeDelta = new Vector2(1420f, 640f);
            helpScroll.GetComponent<Image>().color =
                new Color(0f, 0f, 0f, 0f);
            var helpContent = new GameObject("HelpContent",
                typeof(RectTransform));
            helpContent.transform.SetParent(
                helpScroll.transform, false);
            var hcrt = helpContent
                .GetComponent<RectTransform>();
            hcrt.anchorMin = new Vector2(0f, 1f);
            hcrt.anchorMax = new Vector2(1f, 1f);
            hcrt.pivot = new Vector2(0.5f, 1f);
            hcrt.anchoredPosition = Vector2.zero;
            hcrt.sizeDelta = new Vector2(0f, 760f);
            var scrollRect = helpScroll
                .GetComponent<ScrollRect>();
            helpScrollRect = scrollRect;
            scrollRect.content = hcrt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType =
                ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 42f;
            var helpBody = MakeText(helpContent.transform,
                "摇杆移动，推满疾跑\n" +
                "滑动转视角\n" +
                // v0.6.91 audit: "点按开关" read
                // as tapping the door itself;
                // the flashlight button and
                // walk-over key pickup were
                // never mentioned at all
                "靠近门，点按开关门\n" +
                "手电点按开关\n" +
                "找齐 8 本书，走近自动拿起\n" +
                "钥匙走近自动拿起\n" +
                "钥匙开锁着的门\n" +
                "集齐后回出口逃出\n" +
                "回头时，小心身后\n\n" +
                "Elandrula: The Cellar\n" +
                "github.com/liyuzhou79-star/Elandrula-The-Cellar",
                50, new Color(0.92f, 0.90f, 0.86f));
            helpBody.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            helpBody.verticalOverflow =
                VerticalWrapMode.Overflow;
            helpBody.alignment = TextAnchor.UpperCenter;
            var hbrt = helpBody.rectTransform;
            hbrt.anchorMin = new Vector2(0f, 1f);
            hbrt.anchorMax = new Vector2(1f, 1f);
            hbrt.pivot = new Vector2(0.5f, 1f);
            hbrt.anchoredPosition = new Vector2(0f, -16f);
            hbrt.sizeDelta = new Vector2(-80f, 720f);
            // v0.6.31 audit: the repository line was dead
            // text (raycastTarget=false, nothing to tap,
            // nothing to copy on a phone). Transparent
            // button over that line (8th line: top -16,
            // 50-unit line height, centre -391) opens the
            // same homepage in the browser; the browser
            // needs no INTERNET permission from us.
            // Inside the scroll content, so a scroll drag
            // still scrolls instead of opening the link.
            var linkGo = new GameObject("HelpLink",
                typeof(RectTransform), typeof(Image),
                typeof(GuardedButton));
            linkGo.transform.SetParent(
                helpContent.transform, false);
            var lrt2 = linkGo.GetComponent<RectTransform>();
            lrt2.anchorMin = lrt2.anchorMax =
                new Vector2(0.5f, 1f);
            // v0.6.91: 12-line body, repo line
            // centre from HelpRepoCentreY
            lrt2.anchoredPosition = new Vector2(0f,
                HelpRepoCentreY(12));
            lrt2.sizeDelta = new Vector2(1000f, 70f);
            var linkImg = linkGo.GetComponent<Image>();
            linkImg.color = new Color(0f, 0f, 0f, 0f);
            linkImg.raycastTarget = true;
            var linkBtn = linkGo.GetComponent<Button>();
            linkBtn.targetGraphic = linkImg;
            linkBtn.onClick.AddListener(() =>
                Application.OpenURL(
                    "https://github.com/liyuzhou79-star/Elandrula-The-Cellar"));
            MakeWordButton(helpRoot.transform, "Back",
                new Vector2(0.09f, 0.09f), Vector2.zero,
                new Vector2(320f, 110f), 72, 5f, handFont,
                () => { helpRoot.SetActive(false);
                        quitGuardUntil =
                            Time.realtimeSinceStartup
                            + 0.45f; }); // v0.6.177
            helpRoot.SetActive(false);

            // pause (v0.6.33 user order): instant,
            // solid black, blood-wrapped, landscape
            // layout. Content stays minimal: her
            // toggle + music/sfx sliders + continue
            // + menu + version, Long Cang.
            pauseRoot = new GameObject("Pause",
                typeof(RectTransform), typeof(CanvasGroup));
            pauseRoot.transform.SetParent(root, false);
            Stretch(pauseRoot.GetComponent<RectTransform>());
            // solid black fill, no game showing through
            MakePanel(pauseRoot.transform, Color.black)
                .raycastTarget = true; // v0.6.7 no tap-through
            // blood wrap: existing gen-1 blood splat
            // art in the four corners + thin dark-red
            // frame strips; no generated images
            var bloodAnchors = new[]
            {
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
            };
            for (int i = 0; i < 4; i++)
            {
                var bgo = new GameObject("PauseBlood" + i,
                    typeof(RectTransform), typeof(Image));
                bgo.transform.SetParent(
                    pauseRoot.transform, false);
                var bimg = bgo.GetComponent<Image>();
                bimg.sprite = bloodSpr;
                bimg.color =
                    new Color(0.72f, 0.03f, 0.03f, 0.85f);
                bimg.raycastTarget = false;
                var brt = bimg.rectTransform;
                brt.anchorMin = brt.anchorMax =
                    bloodAnchors[i];
                brt.anchoredPosition = Vector2.zero;
                brt.sizeDelta = new Vector2(820f, 600f);
                brt.rotation =
                    Quaternion.Euler(0f, 0f, i * 90f + 20f);
            }
            var frameCol = new Color(0.45f, 0.02f, 0.02f, 1f);
            void BloodStrip(Vector2 anchor, Vector2 pos,
                Vector2 size)
            {
                var s = MakePanel(pauseRoot.transform,
                    frameCol);
                var srt = s.rectTransform;
                srt.anchorMin = srt.anchorMax = anchor;
                srt.anchoredPosition = pos;
                srt.sizeDelta = size;
            }
            BloodStrip(new Vector2(0.5f, 1f),
                new Vector2(0f, -24f),
                new Vector2(1872f, 6f));
            BloodStrip(new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(1872f, 6f));
            BloodStrip(new Vector2(0f, 0.5f),
                new Vector2(24f, 0f),
                new Vector2(6f, 1032f));
            BloodStrip(new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f),
                new Vector2(6f, 1032f));
            var pauseTitle = MakeText(pauseRoot.transform,
                "PAUSED", 104,
                new Color(0.88f, 0.10f, 0.07f));
            if (handFont != null) pauseTitle.font = handFont;
            var ptrt = pauseTitle.rectTransform;
            ptrt.anchorMin = ptrt.anchorMax =
                new Vector2(0.5f, 0.93f);
            ptrt.anchoredPosition = Vector2.zero;
            ptrt.sizeDelta = new Vector2(900f, 150f);
            var psh = pauseTitle.gameObject
                .AddComponent<Shadow>();
            psh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            psh.effectDistance = new Vector2(4f, -4f);
            // landscape content: wide viewport, rows
            // laid out horizontally; ScrollRect kept
            // so overflow still scrolls to the bottom
            var pauseScroll = new GameObject("PauseScroll",
                typeof(RectTransform), typeof(Image),
                typeof(RectMask2D),
                typeof(GuardedScrollRect));
            pauseScroll.transform.SetParent(
                pauseRoot.transform, false);
            var psrt = pauseScroll.GetComponent<RectTransform>();
            psrt.anchorMin = psrt.anchorMax =
                new Vector2(0.5f, 0.5f);
            psrt.anchoredPosition = new Vector2(0f, -70f);
            psrt.sizeDelta = new Vector2(1720f, 780f);
            pauseScroll.GetComponent<Image>().color =
                new Color(0f, 0f, 0f, 0f);
            var pauseContent = new GameObject("PauseContent",
                typeof(RectTransform));
            pauseContent.transform.SetParent(
                pauseScroll.transform, false);
            var pcrt = pauseContent
                .GetComponent<RectTransform>();
            pcrt.anchorMin = new Vector2(0f, 1f);
            pcrt.anchorMax = new Vector2(1f, 1f);
            pcrt.pivot = new Vector2(0.5f, 1f);
            pcrt.anchoredPosition = Vector2.zero;
            pcrt.sizeDelta = new Vector2(0f, 780f);
            var pauseRect = pauseScroll
                .GetComponent<ScrollRect>();
            pauseScrollRect = pauseRect;
            pauseRect.content = pcrt;
            pauseRect.horizontal = false;
            pauseRect.vertical = true;
            pauseRect.movementType =
                ScrollRect.MovementType.Clamped;
            pauseRect.scrollSensitivity = 42f;
            var pc = pauseContent.transform;
            var ghostBtn = MakePauseButton(pc,
                ghostEnabled
                    ? "她：开（回头会出现）"
                    : "她：关（测试，不会出现）",
                -84f, handFont, ToggleGhost, 0f, 980f);
            ghostToggleLabel =
                ghostBtn.GetComponentInChildren<Text>();
            musicVolLabels.Add(MakePauseText(pc,
                "音乐音量  " + Mathf.RoundToInt(
                    musicVol * 100f) + "%",
                50, -224f,
                new Color(0.94f, 0.92f, 0.88f), handFont,
                -545f, 350f));
            musicSliders.Add(MakeSettingSlider(pc, -224f,
                musicVol, SetMusicVolume, 210f, 980f));
            sfxVolLabels.Add(MakePauseText(pc,
                "音效音量  " + Mathf.RoundToInt(
                    sfxVol * 100f) + "%",
                50, -364f,
                new Color(0.94f, 0.92f, 0.88f), handFont,
                -545f, 350f));
            sfxSliders.Add(MakeSettingSlider(pc, -364f,
                sfxVol, SetSfxVolume, 210f, 980f));
            MakePauseButton(pc, "继 续", -514f,
                handFont, TogglePause, -360f, 640f);
            MakePauseButton(pc, "回主菜单", -514f,
                handFont, () => FadeToMenu(), 360f, 640f);
            MakePauseText(pc, AppVersion(), 30, -664f,
                new Color(0.62f, 0.60f, 0.57f), handFont);
            pauseRoot.SetActive(false);


            // v0.6.6 settings page (from menu):
            // two sliders, her toggle, version
            settingsRoot = new GameObject("Settings",
                typeof(RectTransform));
            settingsRoot.transform.SetParent(root, false);
            Stretch(settingsRoot.GetComponent<RectTransform>());
            MakePanel(settingsRoot.transform,
                new Color(0f, 0f, 0f, 0.88f))
                .raycastTarget = true; // v0.6.7 no tap-through
            var setTitle = MakeText(settingsRoot.transform,
                "SETTINGS", 96,
                new Color(0.90f, 0.11f, 0.07f));
            if (handFont != null) setTitle.font = handFont;
            var strt = setTitle.rectTransform;
            strt.anchorMin = strt.anchorMax =
                new Vector2(0.5f, 0.86f);
            strt.anchoredPosition = Vector2.zero;
            strt.sizeDelta = new Vector2(900f, 130f);
            var setScroll = new GameObject("SettingsScroll",
                typeof(RectTransform), typeof(Image),
                typeof(RectMask2D),
                typeof(GuardedScrollRect));
            setScroll.transform.SetParent(
                settingsRoot.transform, false);
            var ssrt = setScroll.GetComponent<RectTransform>();
            ssrt.anchorMin = ssrt.anchorMax =
                new Vector2(0.5f, 0.5f);
            ssrt.anchoredPosition = new Vector2(0f, -40f);
            ssrt.sizeDelta = new Vector2(1040f, 700f);
            setScroll.GetComponent<Image>().color =
                new Color(0f, 0f, 0f, 0f);
            var setContent = new GameObject("SettingsContent",
                typeof(RectTransform));
            setContent.transform.SetParent(
                setScroll.transform, false);
            var scrt = setContent.GetComponent<RectTransform>();
            scrt.anchorMin = new Vector2(0f, 1f);
            scrt.anchorMax = new Vector2(1f, 1f);
            scrt.pivot = new Vector2(0.5f, 1f);
            scrt.anchoredPosition = Vector2.zero;
            scrt.sizeDelta = new Vector2(0f, 860f);
            var setRect = setScroll.GetComponent<ScrollRect>();
            settingsScrollRect = setRect;
            setRect.content = scrt;
            setRect.horizontal = false;
            setRect.vertical = true;
            setRect.movementType =
                ScrollRect.MovementType.Clamped;
            setRect.scrollSensitivity = 42f;
            var sc = setContent.transform;
            musicVolLabels.Add(MakePauseText(sc,
                "音乐音量  " + Mathf.RoundToInt(
                    musicVol * 100f) + "%",
                50, -78f,
                new Color(0.94f, 0.92f, 0.88f), handFont));
            musicSliders.Add(MakeSettingSlider(sc, -164f,
                musicVol, SetMusicVolume));
            sfxVolLabels.Add(MakePauseText(sc,
                "音效音量  " + Mathf.RoundToInt(
                    sfxVol * 100f) + "%",
                50, -304f,
                new Color(0.94f, 0.92f, 0.88f), handFont));
            sfxSliders.Add(MakeSettingSlider(sc, -390f,
                sfxVol, SetSfxVolume));
            var setGhostBtn = MakePauseButton(sc,
                ghostEnabled
                    ? "她：开（回头会出现）"
                    : "她：关（测试，不会出现）",
                -534f, handFont, ToggleGhost);
            settingsGhostLabel =
                setGhostBtn.GetComponentInChildren<Text>();
            MakePauseText(sc, AppVersion(), 30, -678f,
                new Color(0.62f, 0.60f, 0.57f), handFont);
            MakeWordButton(settingsRoot.transform, "Back",
                new Vector2(0.09f, 0.09f), Vector2.zero,
                new Vector2(320f, 110f), 72, 5f, handFont,
                () => { settingsRoot.SetActive(false);
                        quitGuardUntil =
                            Time.realtimeSinceStartup
                            + 0.45f; }); // v0.6.177
            settingsRoot.SetActive(false);

            // v0.6.56 audit: white/black fade were
            // built first, under hud/menu/help/
            // pause/settings; the opaque menu image
            // and pause panel covered them, so the
            // PLAY fade-out and the back-to-menu
            // fade never showed (menu just popped).
            // Lift both above those layers; end and
            // the boot loading line are built after
            // this and stay above the fades, so the
            // settlement buttons remain visible on
            // the black/white sheet. raycastTarget
            // is already false: no touch blocking.
            if (whiteFade != null)
                whiteFade.transform.SetAsLastSibling();
            if (blackFade != null)
                blackFade.transform.SetAsLastSibling();

            // end
            endRoot = new GameObject("End", typeof(RectTransform));
            endRoot.transform.SetParent(root, false);
            Stretch(endRoot.GetComponent<RectTransform>());
            endTitle = MakeText(endRoot.transform, "", 96,
                new Color(0.85f, 0.82f, 0.78f));
            if (cnFont != null) endTitle.font = cnFont;
            var ert = endTitle.rectTransform;
            ert.anchorMin = ert.anchorMax = new Vector2(0.5f, 0.62f);
            ert.anchoredPosition = Vector2.zero;
            ert.sizeDelta = new Vector2(1400f, 140f);
            // v0.6.56 audit: direct Restart left
            // FadeRestart uncalled (dead branch)
            // and let this button reload the scene
            // mid-FadeToMenu; route through the
            // fade so restartTransition makes the
            // two end buttons mutually exclusive
            MakeButton(endRoot.transform, "再来一次",
                new Vector2(0.5f, 0.38f), Vector2.zero,
                new Vector2(420f, 115f), 50, FadeRestart);
            // v0.6.18 audit: settlement had no way
            // back to the menu (only scene reload +
            // 10s intro replay, back key dead in
            // Dead/Won); same FadeToMenu as pause
            MakeButton(endRoot.transform, "回主菜单",
                new Vector2(0.5f, 0.25f), Vector2.zero,
                new Vector2(420f, 115f), 50, FadeToMenu);
            endRoot.SetActive(false);

            // v0.6.45 audit: a scene reload
            // (death/win -> restart) skips the
            // intro, so the whole build ran
            // behind a bare black cover with no
            // sign of life. Same loading line as
            // the intro, shown only on that path
            // (Start), hidden by ShowMenu.
            bootLoadText = MakeText(root,
                "正在打开地窖…", 34,
                new Color(0.75f, 0.73f, 0.68f, 0.55f));
            if (cnFont != null) bootLoadText.font = cnFont;
            bootLoadText.raycastTarget = false;
            var blrt = bootLoadText.rectTransform;
            blrt.anchorMin = blrt.anchorMax =
                new Vector2(0.5f, 0f);
            blrt.anchoredPosition = new Vector2(0f, 150f);
            blrt.sizeDelta = new Vector2(1200f, 60f);
            bootLoadText.gameObject.SetActive(false);
        }

        bool paused;

        // v0.6.10 audit: pause -> menu unfroze the
        // retained door/flash one-shots and they
        // resumed over the menu; creak loop volume
        // froze at dt=0 and tailed in the menu.
        // Entering the menu silences retained audio.
        void StopRetainedAudio()
        {
            if (sfxSrc != null) sfxSrc.Stop();
            if (sighSrc != null) sighSrc.Stop();
            foreach (var ds5 in doorPool)
                if (ds5 != null) ds5.Stop();
            foreach (var da5 in doorAirPool)
                if (da5 != null) da5.Stop();
            if (doorCreakSrc != null)
                doorCreakSrc.volume = 0f;
            // v0.6.47 audit: heartbeat (v0.6.44),
            // breath loop and the footstep
            // one-shot were missing here, so
            // pause -> menu unfroze them over
            // the menu (heart ~0.56s, breath
            // ~2s at encounter level). Loops
            // keep running silent; Update
            // climbs them back next run.
            if (stepSrc != null) stepSrc.Stop();
            // v0.6.137 audit: the encounter
            // stinger (v0.6.60) was the last
            // live source missing here. Pausing
            // froze it mid-hit; FadeToMenu
            // unfreezes event sources before
            // ShowMenu, so the rest of the hit
            // played out over the menu. Same
            // family as the v0.6.47 heart/
            // breath/step fix above.
            if (stingerSrc != null) stingerSrc.Stop();
            if (heartSrc != null) heartSrc.volume = 0f;
            if (breathSrc != null)
                breathSrc.volume = 0f;
            doorThudPend.Clear();
            echoPend.Clear();
        }

        // v0.6.55 audit: FadeToMenuRoutine calls
        // this mid-transition; clearing
        // restartTransition here unguarded the
        // menu fade-in (back quit the app, PLAY
        // started a second fade fighting the
        // first). The routine clears it at its
        // own end instead.
        void ShowMenu(bool keepTransition = false)
        {
            if (bootLoadText != null)
                bootLoadText.gameObject.SetActive(false);
            StopRetainedAudio(); // v0.6.10
            // v0.6.129: picture menu, no 3D menu
            // scene root to switch off
            if (cc != null) cc.enabled = false;
            // v0.6.58 audit: menu picture is opaque
            // overlay UI; stop rendering the cellar
            // behind it (see BuildPlayer)
            if (cam != null) cam.enabled = false;
            // v0.6.119: player stage may have
            // failed soft; menu must still open
            if (playerT != null)
            {
                playerT.position =
                    new Vector3(0f, 0f, 74.2f);
                playerT.rotation =
                    Quaternion.identity;
            }
            if (camT != null)
                camT.localRotation =
                    Quaternion.Euler(2.5f, 0f, 0f);
            ClearEncounterState(); // v0.6.9
            PlaceMenuGhost();
            if (menuRoot != null)
                menuRoot.SetActive(true);
            if (settingsRoot != null)
                settingsRoot.SetActive(false);
            // v0.6.29 audit: interact prompt stayed
            // active under the hidden HUD and flashed
            // its stale label at spawn next run
            if (interactBtn != null)
                interactBtn.gameObject.SetActive(false);
            nearDoor = null; lastNearDoor = null;
            nearExit = false;
            if (hudRoot != null)
                hudRoot.SetActive(false);
            if (endRoot != null)
                endRoot.SetActive(false);
            if (pauseRoot != null)
                pauseRoot.SetActive(false);
            if (helpRoot != null) helpRoot.SetActive(false);
            if (blackFade != null)
                blackFade.color = new Color(0f, 0f, 0f, 0f);
            // v0.6.18 audit: win white fade was never
            // reset; returning to menu from Won left
            // an opaque white sheet over the menu
            if (whiteFade != null)
                whiteFade.color = new Color(1f, 1f, 1f, 0f);
            startingGame = false;
            // v0.5.0 audit: teleport (menu/spawn)
            // must refresh distance culling now,
            // not up to 0.5s later
            nextCullAt = 0f;
            if (!keepTransition)
                restartTransition = false;
            // v0.3.0 audit: explicit state (Start
            // overrides to Intro right after, first run)
            state = State.Menu;
            paused = false;
            ClearTouchState(); // v0.6.8
            Time.timeScale = 1f;
        }

        void StartGame()
        {
            // v0.2.1 PLAY fades to black, swaps to the
            // spawn point, fades back in
            if (startingGame || restartTransition)
                return; // v0.6.55 no PLAY mid-transition
            if (state == State.Menu && blackFade != null)
            {
                startingGame = true;
                StartCoroutine(StartGameFade(++fadeGen));
                return;
            }
            StartGameNow();
        }

        IEnumerator StartGameFade(int gen)
        {
            float t = 0f;
            while (t < 0.45f)
            {
                if (gen != fadeGen) yield break; // v0.6.55
                t += Time.unscaledDeltaTime;
                float fk = Mathf.Clamp01(t / 0.45f);
                blackFade.color = new Color(0f, 0f, 0f, fk);
                // v0.6.1 menu bed sinks with the
                // picture instead of playing full
                // over the black
                playFadeK = 1f - 0.8f * fk;
                yield return null;
            }
            if (gen != fadeGen) yield break; // v0.6.55
            blackFade.color = Color.black;
            playFadeK = 0.2f;
            // v0.6.119: start refused (stage
            // output missing) already lifted
            // the cover and reset the flags
            if (!StartGameNow()) yield break;
            t = 0f;
            while (t < 0.6f)
            {
                // v0.6.55 pause -> menu during the
                // fade-in supersedes this routine;
                // FadeToMenu owns blackFade/playFadeK
                // and the startingGame flag from here
                if (gen != fadeGen) yield break;
                t += Time.unscaledDeltaTime;
                float fk = Mathf.Clamp01(t / 0.6f);
                blackFade.color = new Color(0f, 0f, 0f,
                    1f - fk);
                playFadeK = 0.2f + 0.8f * fk;
                yield return null;
            }
            if (gen != fadeGen) yield break; // v0.6.55
            blackFade.color = new Color(0f, 0f, 0f, 0f);
            playFadeK = 1f;
            startingGame = false;
        }

        bool StartGameNow()
        {
            // v0.6.119: never enter Playing (or
            // sit under the black fade) when a
            // failed boot stage left the player
            // or the menu/HUD roots missing
            if (!RunStartReady(playerT != null,
                    camT != null, menuRoot != null,
                    hudRoot != null))
            {
                state = State.Menu;
                startingGame = false;
                playFadeK = 1f;
                if (blackFade != null)
                    blackFade.color =
                        new Color(0f, 0f, 0f, 0f);
                if (hudRoot != null)
                    hudRoot.SetActive(false);
                if (menuRoot != null)
                    menuRoot.SetActive(true);
                Debug.LogError("[Elandrula] start "
                    + "refused: player stage "
                    + "incomplete");
                return false;
            }
            state = State.Playing;
            // v0.6.58 audit: camera was off behind
            // the menu picture; on again here,
            // still under the black fade
            if (cam != null) cam.enabled = true;
            // v0.3.0 audit: no pause residue into game
            paused = false;
            ClearTouchState(false); // v0.6.20
            Time.timeScale = 1f;
            if (pauseRoot != null) pauseRoot.SetActive(false);
            if (settingsRoot != null)
                settingsRoot.SetActive(false);
            // v0.6.17 audit: HELP tapped during the
            // PLAY fade stayed open over the HUD
            if (helpRoot != null) helpRoot.SetActive(false);
            if (ghostT != null)
            {
                ghostT.gameObject.SetActive(false);
                ghostT.localScale = Vector3.one;
                ghostT.rotation = Quaternion.identity;
                ghostT.position = new Vector3(0f, 0f, 30f);
            }
            ClearEncounterState(); // v0.6.9
            SetGhostTint(Color.white); // v0.6.6
            playerT.position = new Vector3(0f, 0.05f, -32.5f);
            yaw = 0f; pitch = 0f; prevYaw = 0f; prevPitch = 0f; // v0.6.64
            // v0.6.16 audit: movement residue from the
            // last run (fall speed, planar/sprint,
            // step/exertion, sway reference) rode into
            // spawn; a big yaw gap read as a fast head
            // turn on frame one (torch whip + collar
            // rustle at spawn). Reset all of it.
            velY = 0f; movePlanar = 0f; moveSprint = false;
            stepAcc = 0f; exertion = 0f;
            swayPrevYaw = 0f; swayPrevPitch = 0f;
            flashSway = Vector2.zero;
            flashSwayVel = Vector2.zero;
            bobPhase = 0f; bobAmp = 0f;
            playerT.rotation = Quaternion.Euler(0f, yaw, 0f);
            camT.localRotation = Quaternion.identity;
            camT.localPosition = new Vector3(0f, 1.62f, 0f);
            if (cc != null) cc.enabled = true;
            playStart = Time.time;
            // v0.6.30 audit: fps accumulator ran through
            // menu/intro, so the first gameplay reading
            // was the menu frame rate; restart the
            // window and clear the stale text, and
            // re-sync the flash button (flashOn
            // persists across runs)
            fpsAcc = 0f; fpsFrames = 0;
            // v0.6.47 audit: dynamic-resolution
            // timers rode across menu round-trips
            // at full scale (menu recovery only
            // clears them while scale < 1), so a
            // near-threshold low-fps tally from
            // the last run stepped the new run
            // down on its first slow frame
            lowFpsFor = 0f; highFpsFor = 0f;
            fpsShowAt = Time.time + 0.5f;
            lastFpsShown = -1;
            if (fpsText != null) fpsText.text = "";
            RefreshFlashButton();
            // v0.2.8 menu->game: depth resets, low
            // layer resyncs under the main track
            musicDepth = 0f;
            musicGapUntil = 0f;
            // v0.6.105: no previous-space reverb
            // tail into the opening seconds (see
            // RunStartReverbDecay); the filters
            // sync on the first Update write
            reverbDecay = RunStartReverbDecay(
                playerT.position);
            // v0.6.37: scream rotation continues
            // across runs (resetting made every
            // run's first encounter segment 1);
            // first ever run picks a random start.
            // sigh timer picks a new random
            // 70/80/85/90/95s countdown
            if (screamSegIdx < 0)
                screamSegIdx = UnityEngine.Random
                    .Range(0, 3);
            sighWait = 0f;
            sighTimer = SighChoices[UnityEngine.Random
                .Range(0, SighChoices.Length)];
            if (musicLowSrc != null && musicSrc != null
                && musicLowSrc.clip != null)
                musicLowSrc.timeSamples =
                    musicSrc.timeSamples;
            // v0.3.2 fresh soundscape seed each run:
            // drip/event placement and timing differ
            // every game, regional character stays
            runRng = new System.Random(
                System.Environment.TickCount
                ^ (int)(Time.realtimeSinceStartup * 1000f));
            nextDripAt = Time.time + RRange(1.5f, 4f);
            nextEventAt = Time.time + RRange(6f, 14f);
            stillFor = 0f; stillK = 0f; pantK = 0f;
            // v0.4.0 audit: no menu/encounter timer
            // residue into the run (flash
            // flicker/sputter, music duck)
            darkAdapt = 0f; // v0.4.1 no residue
            // v0.4.5 regional tone restarts neutral
            regionTemp = 0f; regionTint = 0f;
            regionSat = 0f; // v0.6.13 audit
            flashSputterUntil = 0f;
            musicDuckUntil = 0f;
            wasSprinting = false;
            nextCullAt = 0f; // v0.5.0 cull refresh
            // v0.5.0 audit: new-system residue
            echoPend.Clear();
            doorThudPend.Clear(); // v0.5.3
            flashAfterglow = 0f;
            // v0.5.8 no breath-mist residue into run
            breathMistTimer = 1.6f;
            if (breathMist != null) breathMist.Clear();
            // v0.6.0 audit: shadow/beam state from
            // the menu or a previous run must not
            // ride into the opening seconds (far
            // bias made the spawn door shadow float
            // before it glued); reset + write back
            beamLen = 9f;
            shadowBiasCur = 0.02f;
            shadowNormalCur = 0.25f;
            shadowStrengthCur = 0.85f;
            if (flash != null)
            {
                flash.shadowBias = shadowBiasCur;
                flash.shadowNormalBias =
                    shadowNormalCur;
                flash.shadowStrength =
                    shadowStrengthCur;
            }
            if (doorCreakSrc != null)
                doorCreakSrc.volume = 0f;
            lbNextAt = Time.time + UnityEngine.Random.Range(9f, 14f); // v0.6.36 user: slightly sooner
            lbGapStart = Time.time; // v0.6.51
            lbRetryUntil = 0f;
            // v0.6.1 menu drip / distant-event
            // one-shots must not tail into the run
            if (eventSrc != null) eventSrc.Stop();
            for (int i = 0; i < dripPool.Count; i++)
                if (dripPool[i] != null)
                    dripPool[i].Stop();
            // v0.6.18 audit: run counters rode across
            // menu round-trips into the next run
            deposited = 0; keysHeld = 0;
            // v0.6.20 audit: counters reset (v0.6.18)
            // but door/book/key state rode across menu
            // round-trips into the new run (open doors
            // stayed open, unlocked locks stayed open)
            foreach (var rd in doors)
            {
                rd.angle = 0f; rd.target = 0f;
                rd.vel = 0f; rd.shake = 0f;
                rd.knobTurn = 0f; rd.knobReturned = false;
                rd.knobLatch = 0f; // v0.6.78
                rd.latchPlayed = false; rd.swayT = -1f;
                // v0.6.96: no expired sway schedule
                // from the last run firing at once
                rd.swayNext = Time.time
                    + UnityEngine.Random.Range(9f, 26f);
                rd.locked = rd.wasLocked;
                if (rd.pivot != null)
                    rd.pivot.localRotation =
                        Quaternion.identity;
                if (rd.pivot2 != null)
                    rd.pivot2.localRotation =
                        Quaternion.identity;
                if (rd.knob != null)
                    rd.knob.localRotation =
                        Quaternion.identity;
                if (rd.knob2 != null)
                    rd.knob2.localRotation =
                        Quaternion.identity;
            }
            // v0.6.176 audit: angles were just
            // reset above; cached occlusion
            // verdicts from the last run miss
            doorAngleVersion++;
            // v0.6.42 spawn presets rotate in order
            // each run, then cycle (user order)
            // v0.6.45 audit: a negative stored
            // value made C# % negative and the
            // preset index crashed StartGameNow
            spawnPreset = PlayerPrefs.GetInt(
                "spawn_preset", 0) % BookPresets.Length;
            if (spawnPreset < 0)
                spawnPreset += BookPresets.Length;
            PlayerPrefs.SetInt("spawn_preset",
                (spawnPreset + 1) % BookPresets.Length);
            PlayerPrefs.Save();
            for (int i = 0; i < books.Count; i++)
            {
                if (books[i] == null) continue;
                PlaceBookAt(i, spawnPreset);
                books[i].SetActive(true);
            }
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] == null) continue;
                PlaceKeyAt(i, spawnPreset);
                keys[i].SetActive(true);
            }
            UpdateCount();
            // v0.6.29 audit: no stale prompt/hysteresis
            // into the new run (see ShowMenu)
            if (interactBtn != null)
                interactBtn.gameObject.SetActive(false);
            nearDoor = null; lastNearDoor = null;
            nearExit = false;
            if (whiteFade != null)
                whiteFade.color = new Color(1f, 1f, 1f, 0f);
            menuRoot.SetActive(false);
            hudRoot.SetActive(true);
            // (both checked by RunStartReady)
            // v0.6.33: pause hid the Books counter; a
            // pause -> menu -> new run must restore it
            if (countText != null)
                countText.gameObject.SetActive(true);
            PlaySfx(doorClip, 0.6f);
            return true; // v0.6.119
        }

        void Restart()
        {
            // v0.6.167: keep the music bed
            // continuous across the reload
            // (see MusicResumeSamples)
            if (musicSrc != null
                && musicSrc.isPlaying
                && musicSrc.clip != null)
            {
                musicResumeSamples =
                    musicSrc.timeSamples;
                musicResumeAt =
                    Time.realtimeSinceStartup;
            }
            else musicResumeSamples = -1;
            Time.timeScale = 1f;
            SceneManager.LoadScene(0);
        }

        // v0.3.3 restart / back-to-menu fade to black
        // first; unscaled so it runs while paused.
        void FadeRestart()
        {
            if (restartTransition) return;
            restartTransition = true;
            StartCoroutine(FadeRestartRoutine(++fadeGen));
        }

        IEnumerator FadeRestartRoutine(int gen)
        {
            // v0.6.58 audit: start from the current
            // alpha, not 0 -- from the death end
            // screen the black sheet is already
            // opaque, and resetting it flashed the
            // corpse scene before fading back
            float startA = blackFade != null
                ? blackFade.color.a : 0f;
            float t = 0f;
            while (t < 0.35f)
            {
                if (gen != fadeGen) yield break; // v0.6.55
                t += Time.unscaledDeltaTime;
                if (blackFade != null)
                    blackFade.color = new Color(0f, 0f, 0f,
                        Mathf.Lerp(startA, 1f,
                            Mathf.Clamp01(t / 0.35f)));
                yield return null;
            }
            if (blackFade != null)
                blackFade.color = Color.black;
            Restart();
        }

        // v0.6.1 back-to-menu used to reload the
        // scene and replay the 10s intro, same as
        // restart; go to the real menu instead
        void FadeToMenu()
        {
            if (restartTransition) return;
            restartTransition = true;
            StartCoroutine(FadeToMenuRoutine(++fadeGen));
        }

        IEnumerator FadeToMenuRoutine(int gen)
        {
            // v0.6.58 audit: start from the current
            // alpha/playFadeK, not 0/1 -- from the
            // death end screen (black already
            // opaque) or mid PLAY fade-in, the
            // reset popped the sheet off for a
            // frame before fading back to black
            float startA = blackFade != null
                ? blackFade.color.a : 0f;
            float startK = playFadeK;
            float t = 0f;
            while (t < 0.35f)
            {
                if (gen != fadeGen) yield break; // v0.6.55
                t += Time.unscaledDeltaTime;
                float fk = Mathf.Clamp01(t / 0.35f);
                if (blackFade != null)
                    blackFade.color = new Color(0f, 0f, 0f,
                        Mathf.Lerp(startA, 1f, fk));
                playFadeK = Mathf.Lerp(startK, 0.2f, fk);
                yield return null;
            }
            if (blackFade != null)
                blackFade.color = Color.black;
            paused = false;
            Time.timeScale = 1f;
            SetEventSourcesPaused(false);
            if (pauseRoot != null)
                pauseRoot.SetActive(false);
            if (eventSrc != null) eventSrc.Stop();
            ShowMenu(keepTransition: true); // v0.6.55
            t = 0f;
            while (t < 0.5f)
            {
                if (gen != fadeGen) yield break; // v0.6.55
                t += Time.unscaledDeltaTime;
                float fk = Mathf.Clamp01(t / 0.5f);
                if (blackFade != null)
                    blackFade.color = new Color(0f, 0f, 0f,
                        1f - fk);
                playFadeK = 0.2f + 0.8f * fk;
                yield return null;
            }
            if (gen != fadeGen) yield break; // v0.6.55
            if (blackFade != null)
                blackFade.color = new Color(0f, 0f, 0f, 0f);
            playFadeK = 1f;
            restartTransition = false;
        }

        // v0.6.7 Android back / Esc, gen-1
        // Menu.HandleBackKey route: intro never
        // skips or quits, top page closes first,
        // playing opens pause, paused resumes,
        // menu quits; transitions ignore it
        void HandleBackKey()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (state == State.Intro || startingGame
                || restartTransition)
                return;
            // v0.6.53 audit: settingsRoot is built
            // after helpRoot and stacks on top, so
            // with both open (simultaneous HELP +
            // SETTINGS taps) back must close the
            // top page first; closing help first
            // changed nothing on screen
            if (settingsRoot != null
                && settingsRoot.activeSelf)
            {
                settingsRoot.SetActive(false);
                quitGuardUntil = // v0.6.177
                    Time.realtimeSinceStartup + 0.45f;
            }
            else if (helpRoot != null && helpRoot.activeSelf)
            {
                helpRoot.SetActive(false);
                quitGuardUntil = // v0.6.177
                    Time.realtimeSinceStartup + 0.45f;
            }
            // v0.6.56 audit: paused/unpaused were
            // two branches doing the same toggle
            else if (state == State.Playing)
                TogglePause();
            // v0.6.21 audit: Dead/Won back did nothing
            // (v0.6.18 added the menu button, back key
            // was missed); same route as the button
            else if (state == State.Dead
                || state == State.Won)
                FadeToMenu();
            else if (state == State.Menu)
            {
                FlushPrefsSave(); // v0.6.74, see Quit
                Application.Quit();
            }
        }

        void TogglePause()
        {
            // v0.6.171 audit: no blind pause
            // under the PLAY fade-in sheet
            // (see HudControlAllowed); the
            // continue button shares this
            // callback, and startingGame is
            // already false whenever the
            // pause page is legitimately up
            if (!HudControlAllowed(startingGame))
                return;
            if (state != State.Playing
                || restartTransition) return;
            SetPaused(!paused);
        }

        // v0.6.33 user order: pause menu appears
        // instantly, no fade in or out.
        void SetPaused(bool opening)
        {
            if (opening)
            {
                paused = true;
                ClearTouchState(); // v0.6.8
                Time.timeScale = 0f;
                // v0.6.33: PAUSED title sat on top of
                // the Books counter; hide it paused
                if (countText != null)
                    countText.gameObject.SetActive(false);
                if (pauseRoot != null)
                    pauseRoot.SetActive(true);
                // v0.6.86: solid-black panel up,
                // stop rendering the cellar
                // behind it (see OverlayCamEnabled)
                if (cam != null)
                    cam.enabled = OverlayCamEnabled(
                        true, state == State.Playing);
                ResetScroll(pauseScrollRect);
                SetEventSourcesPaused(true);
            }
            else
            {
                paused = false;
                ClearTouchState(); // v0.6.8
                Time.timeScale = 1f;
                if (countText != null)
                    countText.gameObject.SetActive(true);
                if (pauseRoot != null)
                    pauseRoot.SetActive(false);
                if (cam != null)
                    cam.enabled = OverlayCamEnabled(
                        false, state == State.Playing);
                SetEventSourcesPaused(false);
            }
        }

        void SetEventSourcesPaused(bool pause)
        {
            // v0.3.0 audit: timeScale=0 freezes logic
            // but one-shot audio kept playing through
            // pause (scream included); pause the event
            // sources, resume them on unpause. The
            // music bed keeps its duck-to-35% instead.
            var evSrcs = new[]
            {
                screamSrc, stepSrc, sfxSrc, doorCreakSrc,
                omenSrc, eventSrc, bodySrc,
                // v0.6.46 audit: heartbeat (v0.6.44),
                // breath loop and child sigh were
                // missing here, so they sounded
                // through the pause panel while
                // their volumes decayed (breath up
                // to ~2s, sigh in full)
                heartSrc, breathSrc, sighSrc, stingerSrc,
            };
            foreach (var src in evSrcs)
            {
                if (src == null) continue;
                if (pause) src.Pause(); else src.UnPause();
            }
            foreach (var src in dripPool)
            {
                if (src == null) continue;
                if (pause) src.Pause(); else src.UnPause();
            }
            // v0.5.0 audit: sources added after the
            // v0.3.0 list (echo pool v0.4.2) kept
            // sounding through the pause menu;
            // freeze them too.
            foreach (var src in echoPool)
            {
                if (src == null) continue;
                if (pause) src.Pause(); else src.UnPause();
            }
            // v0.6.0 audit: door one-shot pools
            // (v0.5.3 sources, pooled this round)
            // freeze with the rest, never sound
            // through the pause panel
            foreach (var ds4 in doorPool)
            {
                if (ds4 == null) continue;
                if (pause) ds4.Pause();
                else ds4.UnPause();
            }
            foreach (var da4 in doorAirPool)
            {
                if (da4 == null) continue;
                if (pause) da4.Pause();
                else da4.UnPause();
            }
        }

        // v0.3.3 settings setters: apply immediately,
        // persist immediately, label = actual value.
        void SetMusicVolume(float v)
        {
            // v0.6.159: leaving-page drag/tap
            // is dead (see PauseControlAllowed);
            // snap the slider visual back to
            // the actual volume, persist nothing
            if (!PauseControlAllowed(
                    restartTransition))
            {
                foreach (var sl in musicSliders)
                    if (sl != null
                        && Mathf.Abs(sl.value
                            - musicVol) > 0.001f)
                        sl.SetValueWithoutNotify(
                            musicVol);
                return;
            }
            musicVol = CleanVol(v);
            PlayerPrefs.SetFloat("music_vol", musicVol);
            MarkPrefsDirty(); // v0.6.47 debounced
            int musicPct = Mathf.RoundToInt(
                musicVol * 100f);
            if (VolLabelNeedsWrite(
                    musicPctShown, musicPct))
            {
                musicPctShown = musicPct;
                foreach (var l in musicVolLabels)
                    if (l != null) l.text = "音乐音量  "
                        + musicPct + "%";
            }
            foreach (var sl in musicSliders)
                if (sl != null
                    && Mathf.Abs(sl.value - musicVol) > 0.001f)
                    sl.SetValueWithoutNotify(musicVol);
        }

        void SetSfxVolume(float v)
        {
            // v0.6.159: see SetMusicVolume
            if (!PauseControlAllowed(
                    restartTransition))
            {
                foreach (var sl in sfxSliders)
                    if (sl != null
                        && Mathf.Abs(sl.value
                            - sfxVol) > 0.001f)
                        sl.SetValueWithoutNotify(
                            sfxVol);
                return;
            }
            float oldVol = sfxVol; // v0.6.102
            sfxVol = CleanVol(v);
            PlayerPrefs.SetFloat("sfx_vol", sfxVol);
            MarkPrefsDirty(); // v0.6.47 debounced
            ApplySfxVolume(oldVol); // v0.6.102
            int sfxPct = Mathf.RoundToInt(
                sfxVol * 100f);
            if (VolLabelNeedsWrite(
                    sfxPctShown, sfxPct))
            {
                sfxPctShown = sfxPct;
                foreach (var l in sfxVolLabels)
                    if (l != null) l.text = "音效音量  "
                        + sfxPct + "%";
            }
            foreach (var sl in sfxSliders)
                if (sl != null
                    && Mathf.Abs(sl.value - sfxVol) > 0.001f)
                    sl.SetValueWithoutNotify(sfxVol);
        }

        void ToggleGhost()
        {
            // v0.6.159: blind tap on the
            // leaving pause page must not
            // toggle her (see
            // PauseControlAllowed); menu and
            // settings taps have no transition
            // running and pass unchanged
            if (!PauseControlAllowed(
                    restartTransition))
                return;
            ghostEnabled = !ghostEnabled;
            PlayerPrefs.SetInt("ghost_on", ghostEnabled ? 1 : 0);
            PlayerPrefs.Save();
            if (settingsGhostLabel != null)
                settingsGhostLabel.text = ghostEnabled
                    ? "她：开（回头会出现）"
                    : "她：关（测试，不会出现）";
            if (menuGhostLabel != null)
                menuGhostLabel.text = ghostEnabled
                    ? "她：开" : "她：关（测试）";
            if (ghostToggleLabel != null)
                ghostToggleLabel.text = ghostEnabled
                    ? "她：开（回头会出现）"
                    : "她：关（测试，不会出现）";
            // v0.6.45 audit: while she was off,
            // UpdateLookBack early-returned and
            // lbNextAt stayed in the past, so
            // switching her back on mid-run
            // spawned her behind the player on
            // the very next frame. Re-arm with
            // the first-encounter gap; a still
            // future lbNextAt (book pickup
            // acceleration) is left alone.
            if (ghostEnabled && lbNextAt < Time.time)
            {
                float gscale = Mathf.Max(0.35f,
                    1f - 0.09f * deposited);
                lbNextAt = Time.time
                    + UnityEngine.Random.Range(9f, 14f)
                    * gscale;
                lbGapStart = Time.time; // v0.6.51
            }
            if (!ghostEnabled && lbActive)
            {
                if (screamSrc != null) screamSrc.Stop();
                // v0.6.64 audit: the stinger source
                // (v0.6.60) was not stopped here;
                // toggling her off while paused left
                // it frozen, and unpausing resumed
                // the hit over a dead encounter
                if (stingerSrc != null) stingerSrc.Stop();
                lbFade = -1f;
                // v0.3.0 audit: no sputter/duck residue
                // after switching her off mid-encounter
                flashSputterUntil = 0f;
                musicDuckUntil = 0f;
                EndEncounter();
            }
        }

        // v0.6.30 audit: the flash button label/base
        // never changed with flashOn, and flashOn
        // persists across runs, so a run could start
        // pitch dark with the button looking identical
        // to the on state. Sync label + dim when off.
        void RefreshFlashButton()
        {
            if (flashBtnLabel != null)
            {
                flashBtnLabel.text = flashOn
                    ? "手电开" : "手电关";
                flashBtnLabel.color = flashOn
                    ? new Color(0.92f, 0.90f, 0.85f)
                    : new Color(0.45f, 0.44f, 0.42f);
            }
            if (flashBtnImg != null)
                flashBtnImg.color = new Color(0f, 0f, 0f,
                    flashOn ? 0.35f : 0.15f);
        }

        void ToggleFlash()
        {
            // v0.6.161: blind tap under the
            // PLAY fade-in sheet must not flip
            // the lamp (see HudControlAllowed)
            if (!HudControlAllowed(startingGame))
                return;
            flashOn = !flashOn;
            RefreshFlashButton(); // v0.6.30
            // v0.4.8 filament: cooling afterglow
            // when switched off (v0.6.121: the
            // warm-up half fed only unread heatK)
            flashAfterglow = flashOn ? 0f : 1f;
            PlaySfx(flashClip, flashOn ? 0.85f : 0.65f,
                flashOn ? 1.18f : 0.86f);
        }

        // v0.1.9 distance from a point to the door panel
        // segment at a given swing angle (XZ plane)
        float DoorPanelDist(Door d, float angle, Vector3 p)
        {
            float best = LeafDist(d.pivot.position, d.horiz,
                angle, d.exit ? 0.55f : 1.1f, 1f, p);
            // v0.2.1 exit second leaf swings mirrored
            if (d.pivot2 != null)
                best = Mathf.Min(best,
                    LeafDist(d.pivot2.position, d.horiz,
                        angle, 0.55f, -1f, p));
            return best;
        }

        static float LeafDist(Vector3 hingePos, bool horiz,
            float angle, float len, float sgn, Vector3 p)
        {
            Vector3 closedDir = (horiz
                ? Vector3.right : Vector3.forward) * sgn;
            Vector3 dir = Quaternion.Euler(0f,
                sgn * angle * Mathf.Rad2Deg, 0f)
                * closedDir;
            Vector3 rel = p - hingePos; rel.y = 0f;
            float t = Mathf.Clamp(Vector3.Dot(rel, dir),
                0f, len);
            Vector3 closest = hingePos + dir * t;
            float dx = p.x - closest.x;
            float dz = p.z - closest.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ---------- interaction ----------
        Door nearDoor;
        Door lastNearDoor; // v0.2.6 prompt hysteresis
        // v0.6.139 audit: nearBook/nearKey
        // deleted -- only ever written null
        // (menu, run start, RefreshInteract
        // head), never assigned or read;
        // pickup is the UpdatePickups sweep
        bool nearExit;

        // v0.6.92 audit: door prompt score, lower
        // wins. Facing term 0.012/deg: an edge door
        // at 54deg carries +0.65m, so the door
        // straight ahead wins unless it is much
        // farther; the hold door keeps a small
        // bonus so the prompt does not flicker
        // between two similar doors.
        static float DoorPickScore(float dist,
            float ang, bool hold)
        {
            return dist + ang * 0.012f
                - (hold ? 0.15f : 0f);
        }

        // v0.6.108 audit: the prompt occlusion
        // count excludes the candidate door
        // itself (like door sfx/creak since
        // v0.5.3); its own swung leaf between
        // player and door centre hid the
        // close prompt. Wall beside the gap
        // and other leaves still count.
        static bool DoorPromptOccluded(int occ)
        {
            return occ > 0;
        }

        // v0.6.112 audit: RefreshInteract ran
        // the full occlusion scan (every wall
        // segment + 29 door leaves) for every
        // admitted door, then computed the pick
        // score and threw the losers away. At a
        // junction 2-3 doors are admitted at
        // once, so the doors that could not win
        // paid the whole geometry scan every
        // frame at 144Hz. Score first; only a
        // door that can still win earns the
        // occlusion check. Admission, score
        // formula and tie handling unchanged.
        static bool ScoreCanWin(float score,
            float bestScore)
        {
            return score < bestScore;
        }

        // v0.6.115 audit: a door snapped onto
        // its target with no velocity and no
        // knob turn integrates to itself --
        // SmoothDamp returns the target and
        // the anti-clip check never fires --
        // yet all 29 doors paid the substep
        // loop every frame at 144Hz. Settled
        // doors skip the loop; a turning knob
        // still runs it (the substeps are
        // what decrement knobTurn).
        static bool DoorIntegrationSettled(
            float angle, float target,
            float vel, float knobTurn)
        {
            return angle == target && vel == 0f
                && knobTurn <= 0f;
        }

        // v0.6.116 audit: boot stages are
        // fail-soft (BootStage catches), but
        // MovePlayer dereferenced stepClips
        // and stepSrc unguarded. A BuildAudio
        // failure before either was assigned
        // threw on every stride, and since
        // MovePlayer runs before interact /
        // pickup / win / encounter in Update,
        // the throw soft-locked progression
        // while walking. Footsteps now need
        // both clips and source; stride
        // accounting is unchanged.
        static bool StepAudioReady(int clipCount,
            bool hasSource)
        {
            return clipCount > 0 && hasSource;
        }

        // v0.6.119 audit: boot stages fail soft
        // (BootStage catches, menu still shows),
        // but a player stage that died before
        // flash/playerT/camT existed left Update
        // throwing every frame on unguarded
        // flash writes, blocking menu sway,
        // input, movement, pickups, win and
        // the encounter behind it; PLAY faded
        // to black, StartGameNow threw on
        // playerT, the fade coroutine died and
        // startingGame never reset -- opaque
        // black, back key ignored, kill the
        // process or nothing. Stage outputs
        // are now checked before use, and a
        // run that cannot start returns to
        // the menu with the cover lifted.
        static bool PlayerStageReady(bool hasPlayer,
            bool hasCam, bool hasFlash)
        {
            return hasPlayer && hasCam && hasFlash;
        }
        static bool RunStartReady(bool hasPlayer,
            bool hasCamT, bool hasMenu, bool hasHud)
        {
            return hasPlayer && hasCamT
                && hasMenu && hasHud;
        }

        // v0.6.118 audit: OnlyDoorFlashAudio is
        // const true (v0.6.3: only door +
        // flashlight sounds stay, the rest
        // dormant), yet two dormant-layer
        // inputs were still computed every
        // frame -- musicDepth (spawn-distance
        // sqrt + a 29-door scan for a locked
        // door within 6m, smoothed) whose only
        // consumer is the gated low music
        // layer, and stillFor/stillK whose
        // only consumers are the gated drip
        // and ambience/drip loops. Gate both
        // computations on the layers being
        // live; flipping the const to re-add
        // sounds by taste restores the exact
        // old values (targets extracted
        // unchanged below).
        static bool DormantLayersLive(
            bool onlyDoorFlash)
        {
            return !onlyDoorFlash;
        }
        // v0.6.125 audit: EnforceAudioGate
        // mutes + stops + disables the dormant
        // sources (bodySrc / omenSrc among
        // them), but three PlayOneShot call
        // sites never took the gate: the
        // per-step cloth rustle, the puddle
        // splash and her spawn omen. Playing
        // a disabled AudioSource logs "Can
        // not play a disabled audio source"
        // every call -- walking spammed that
        // warning every step (~0.7s) for a
        // sound the gate already silences.
        // Same verdict as the collar rustle /
        // echo / drip layers: dormant
        // one-shots only fire when the layers
        // are live.
        static bool DormantOneShotAllowed(
            bool onlyDoorFlash)
        {
            return !onlyDoorFlash;
        }
        // v0.6.126 audit: every consumer of
        // the five dormant clips (drip loop,
        // ambience loop, pipe flow, drip
        // one-shot, distant rumble, wood
        // creak for cloth/omen/events) is
        // gated off while OnlyDoorFlashAudio
        // holds, yet BuildAudio still loaded
        // all of them every boot (~2.4MB of
        // source audio, ambience compressed-
        // in-memory resident all session) for
        // sounds that can never play. Load
        // them only when the dormant layers
        // are live; every consumer already
        // checks the gate or null first, and
        // flipping the const restores the
        // exact old loads. Sources/filters
        // and the gate itself are untouched.
        static bool DormantClipShouldLoad(
            bool onlyDoorFlash)
        {
            return !onlyDoorFlash;
        }
        static float MusicDepthTarget(
            float distSpawn, bool nearLocked)
        {
            float t = Mathf.Clamp01(
                (distSpawn - 10f) / 55f);
            return nearLocked
                ? Mathf.Clamp01(t + 0.25f) : t;
        }
        static float StillnessTargetK(float stillFor)
        {
            return stillFor > 4f ? 1f : 0f;
        }

        // v0.6.120 audit: invisible-state dead
        // simulation. The menu is a picture
        // with the camera off (v0.6.41/58),
        // pause is a solid panel with the
        // camera off (v0.6.86), yet the
        // 29-door loop ran every menu/intro
        // frame (and the whole loop at dt=0
        // in pause), the distance-cull sweep
        // scanned every atmo renderer twice
        // a second with the camera off, and
        // menu sway wrote player/camera/head
        // card/face-light/fog transforms for
        // a menu scene root that has not
        // been activated since v0.6.41. Door
        // state resets whole in
        // StartGameNow, the cull sweep runs
        // on the first frame back (run start
        // zeroes nextCullAt, unpause leaves
        // it due), and the menu picture's
        // own breathing scale stays live.
        // Death/win fades keep the door loop
        // (visible), the creak decay block
        // sits outside the loop and is
        // untouched.
        // v0.6.140 audit: once the fade ends,
        // EndRoutine opens the end layer and
        // switches the camera off (v0.6.86),
        // but Dead/Won matched neither gate
        // above, so all 29 doors kept
        // simulating every frame behind the
        // opaque settlement sheet until the
        // player went back to the menu or
        // restarted. endCovered is exactly
        // that covered state; the fade itself
        // (end layer not yet open) still
        // simulates, and menu/restart/new-run
        // reset door state whole, so frozen
        // angles are never seen or inherited.
        static bool DoorSimLive(bool menuOrIntro,
            bool paused, bool endCovered)
        {
            return !menuOrIntro && !paused
                && !endCovered;
        }
        static bool CullSweepLive(bool hasCam,
            bool camEnabled)
        {
            return hasCam && camEnabled;
        }
        // v0.6.129: menu-scene gate removed with
        // the dead 3D menu scene it gated.

        // v0.6.121 audit: flashlight dead chain.
        // Gen-1 lamp is fixed colour (v0.6.5),
        // micro-flicker was switched off with
        // false&&, and the door-spill light is
        // created disabled at intensity 0 and
        // never re-enabled anywhere, yet Update
        // still decayed a warm-up value feeding
        // only the unread heatK, tested a flick
        // factor that was always 1, ANDed a
        // constant-false sputter bool, and
        // eased doorSpillK toward a target that
        // was always 0 into a field nothing
        // read. The live values are unchanged:
        // switch fade level, the cooling tail
        // (afterglow squared, capped 16%) while
        // off in game, and 75 * eff * sputterK.
        static float FlashEff(float flashLevel,
            bool flashOn, bool playing,
            float afterglow)
        {
            if (!flashOn && playing)
                return Mathf.Max(flashLevel,
                    0.16f * afterglow * afterglow);
            return flashLevel;
        }
        static float FlashIntensity(float eff,
            float sputterK)
        {
            return 75f * eff * sputterK;
        }
        // v0.6.131 audit: held lens disc diameter.
        // Cylinder x/z scale is the diameter, not
        // the radius; v0.6.130 landed the model
        // with scale 0.024 where the design card
        // said diameter 0.048, so the switch glow
        // shrank to a dot at 0.42x the model head
        // face (~0.057 across). Model: 0.048
        // (0.84x head, same ratio as the geometry
        // fallback 0.038 on its 0.044 head).
        // Fallback value unchanged.
        static float HeldLensDiameter(
            bool modelLoaded)
        {
            return modelLoaded ? 0.048f : 0.038f;
        }

        // v0.6.92 audit: closest point on the XZ
        // segment a->b to point q (pickup sweep)
        static Vector3 SegmentClosestXZ(Vector3 a,
            Vector3 b, Vector3 q)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float lenSq = abx * abx + abz * abz;
            float t = lenSq < 0.000001f ? 0f
                : Mathf.Clamp01(((q.x - a.x) * abx
                    + (q.z - a.z) * abz) / lenSq);
            return new Vector3(a.x + abx * t, q.y,
                a.z + abz * t);
        }

        void RefreshInteract()
        {
            nearDoor = null;
            nearExit = false;
            if (state != State.Playing || paused)
            {
                if (interactBtn != null)
                    interactBtn.gameObject
                        .SetActive(false);
                return;
            }
            Vector3 p = playerT.position;
            Vector3 fwd = camT.forward; fwd.y = 0f; fwd.Normalize();
            float bestScore = float.MaxValue;
            foreach (var d in doors)
            {
                // v0.6.112: squared-distance coarse
                // gate (wider than the 2.65 hold
                // admission, exact check below
                // unchanged) so far doors skip the
                // per-frame sqrt
                Vector3 toD = d.pos - p;
                if (toD.sqrMagnitude > 2.66f * 2.66f)
                    continue;
                float dist = Vector3.Distance(p, d.pos);
                // v0.2.6 hysteresis: the current prompt
                // door holds a little farther / wider so
                // the button does not flicker at edges
                bool hold = d == lastNearDoor;
                // v0.6.73 audit: best doubles as the
                // picked door's distance; using it as
                // the admission limit let a hold door
                // at up to 2.65m raise the bar, so a
                // plain door beyond the 2.3m design
                // range (but nearer than the hold
                // door) stole the prompt and opened
                // from over-range. Admission is a
                // fixed per-door limit; best only
                // picks the nearest admitted door.
                if (dist > (hold ? 2.65f : 2.3f)) continue;
                Vector3 to = d.pos - p; to.y = 0f;
                float ang = Vector3.Angle(fwd, to);
                if (dist > 1.1f
                    && ang > (hold ? 68f : 55f)) continue;
                // v0.6.92 audit: picking purely by
                // centre distance let a door at the
                // edge of view (2.1m / 54deg) steal
                // the prompt from the door straight
                // ahead (2.2m / 0deg) at a junction,
                // so the tap opened the edge door --
                // and spent a key on it if locked.
                // Score distance plus a facing term;
                // admission limits above are unchanged
                // and a lone door is picked as before.
                float score = DoorPickScore(dist, ang,
                    hold);
                // v0.6.112: occlusion scan only for
                // a door that can still win (see
                // ScoreCanWin)
                if (!ScoreCanWin(score, bestScore))
                    continue;
                // v0.2.6 never prompt through a wall or
                // another closed door (geometry check
                // shared with sound occlusion)
                if (DoorPromptOccluded(
                        OcclusionCount(d.pos, d)))
                    continue; // v0.6.108 own leaf
                bestScore = score;
                nearDoor = d;
                nearExit = d.exit;
            }
            lastNearDoor = nearDoor;
            // v0.6.42 books/keys are walk-over
            // auto-pickup (UpdatePickups), no prompt
            string label = null;
            if (nearExit)
                // v0.6.76 user: exit locked until
                // 8 books; say so, and once open
                // it never toggles shut again
                // v0.6.119: nearDoor IS the exit
                // door here; exitDoor may be null
                // if its build stage failed
                label = deposited < BooksTotal
                    ? "锁着的"
                    : nearDoor.target > 1f
                        ? null : "打开";
            else if (nearDoor != null && !nearExit)
                // v0.6.68 audit: a locked door read
                // plain "开门" -- without a key the
                // tap only rattled it, with a key
                // it silently spent one. Say which.
                // (All four glyphs are in the Long
                // Cang subset, cmap-checked.)
                label = nearDoor.locked
                    ? (keysHeld > 0 ? "钥匙开门" : "锁着的")
                    : nearDoor.target > 1f ? "关门" : "开门";
            // v0.6.94: change-only (see helpers)
            // v0.6.119: UI writes guarded, the
            // pick above still runs for OnInteract
            if (interactBtn != null
                && interactBtn.gameObject.activeSelf
                    != (label != null))
                interactBtn.gameObject
                    .SetActive(label != null);
            if (label != null && interactLabel != null
                && TextNeedsWrite(
                    interactLabel.text, label))
                interactLabel.text = label;
        }

        void OnInteract()
        {
            // v0.6.161: blind tap under the
            // PLAY fade-in sheet must not work
            // a door unseen (see
            // HudControlAllowed)
            if (!HudControlAllowed(startingGame))
                return;
            if (state != State.Playing || paused) return;
            if (nearDoor == null) return;
            // v0.6.76 user device: the exit door
            // had no lock at all -- any press
            // toggled it open/closed, so short of
            // 8 books the player opened it press
            // by press, walked into the empty
            // chamber behind and could not win.
            // Locked dead until 8 books (rattle
            // only, like a locked room door);
            // at 8 one press opens it for good,
            // further presses never toggle it
            // shut; stepping through wins.
            if (nearDoor.exit)
            {
                if (deposited < BooksTotal)
                {
                    if (nearDoor.shake <= 0f)
                        nearDoor.shakePhase0
                            = shakePhase; // v0.6.96
                    nearDoor.shake = 0.55f;
                    nearDoor.knobTurn = 0.35f;
                    PlayDoorSfx(nearDoor, lockedClip,
                        0.85f, nearDoor.pitch);
                    PlayDoorSfx(nearDoor, creakClip,
                        0.35f, nearDoor.pitch * 0.85f);
                    PlayDoorSfx(nearDoor, doorClip,
                        0.55f, nearDoor.pitch * 0.55f);
                    return;
                }
                if (nearDoor.target > 1f) return;
                nearDoor.target = 1.75f;
                PlayDoorSfx(nearDoor, exitClip,
                    0.95f, nearDoor.pitch * 0.72f);
                nearDoor.knobTurn = 0.35f;
                PlayDoorSfx(nearDoor, flashClip,
                    0.32f, nearDoor.pitch * 1.9f);
                PlayDoorSfx(nearDoor, doorClip,
                    0.75f, nearDoor.pitch);
                PlayDoorSfx(nearDoor, creakClip,
                    0.22f, nearDoor.pitch * 0.94f);
                PlayDoorAir(nearDoor);
                return;
            }
            // v0.6.42 keys placed: locked doors need
            // a key, one key consumed per door
            if (nearDoor.locked)
            {
                if (keysHeld > 0)
                {
                    keysHeld--;
                    nearDoor.locked = false;
                    nearDoor.target = 1.75f;
                    nearDoor.knobTurn = 0.35f;
                    PlayDoorSfx(nearDoor, unlockClip,
                        0.8f, nearDoor.pitch);
                    PlayDoorSfx(nearDoor, doorClip,
                        0.9f, nearDoor.pitch);
                    PlayDoorSfx(nearDoor, creakClip,
                        0.55f, nearDoor.pitch * 0.94f);
                    PlayDoorAir(nearDoor);
                    UpdateCount();
                }
                else
                {
                    // no narration: it just rattles, locked
                    // v0.2.6 heavier: knob to the stop,
                    // panel shudder, latch + dull thud
                    if (nearDoor.shake <= 0f)
                        nearDoor.shakePhase0
                            = shakePhase; // v0.6.96
                    nearDoor.shake = 0.55f;
                    nearDoor.knobTurn = 0.35f;
                    PlayDoorSfx(nearDoor, lockedClip,
                        0.85f, nearDoor.pitch);
                    PlayDoorSfx(nearDoor, creakClip,
                        0.35f, nearDoor.pitch * 0.85f);
                    PlayDoorSfx(nearDoor, doorClip,
                        0.55f, nearDoor.pitch * 0.55f);
                }
                return;
            }
            nearDoor.target = nearDoor.target > 1f ? 0f : 1.75f;
            nearDoor.knobTurn = 0.35f;
            // v0.1.8 knob click separate from the swing
            PlayDoorSfx(nearDoor, flashClip, 0.32f,
                nearDoor.pitch * 1.9f);
            PlayDoorSfx(nearDoor, doorClip, 0.75f,
                nearDoor.pitch);
            PlayDoorSfx(nearDoor, creakClip, 0.22f,
                nearDoor.pitch * 0.94f); // v0.2.6 start tick, loop follows speed
            // v0.5.3 air only when opening
            if (nearDoor.target > 1f)
                PlayDoorAir(nearDoor);
        }

        // v0.6.42 walk-over auto-pickup; collecting
        // the 8th book clears every remaining book
        // and key from the cellar (user: player
        // should believe there were only 8)
        void UpdatePickups()
        {
            Vector3 p = playerT.position;
            foreach (var b in books)
            {
                if (b == null || !b.activeSelf) continue;
                Vector3 bp = b.transform.position;
                // v0.6.92 audit: sweep this frame's
                // movement segment instead of the
                // end point only -- a hitch frame
                // (dt up to ~0.333s) steps ~1.17m at
                // sprint and could jump clean over
                // the edge of the 1.1m pickup radius
                Vector3 bc = SegmentClosestXZ(
                    prevPlayerPos, p, bp);
                float dx = bp.x - bc.x, dz = bp.z - bc.z;
                if (dx * dx + dz * dz > 1.21f) continue;
                // v0.6.63 audit: corner books sit
                // 0.55 from the wall, player centre
                // ~0.445 from the far face, so the
                // 1.1 radius reached ~1.0 through
                // the wall -- locked-room books
                // (north8/east4) could be stolen
                // from the corridor without a key.
                // Block pickup across a wall; an
                // open door still allows it.
                if (OcclusionCountFrom(bp, bc) > 0)
                    continue;
                b.SetActive(false);
                deposited++;
                PlaySfx(bookClip, 0.75f);
                UpdateCount();
                // v0.6.51 audit: accelerating while she
                // was switched off left lbNextAt as
                // little as ~2.45s out, so switching
                // her back on spawned her almost at
                // once, bypassing the v0.6.45 re-arm
                if (!lbActive && ghostEnabled)
                {
                    float step = Mathf.Max(0.35f,
                        1f - 0.09f * deposited);
                    float cand = Time.time
                        + UnityEngine.Random.Range(7f, 12f)
                        * step;
                    if (cand < lbNextAt)
                    {
                        lbNextAt = cand;
                        lbGapStart = Time.time;
                    }
                }
                if (deposited >= BooksTotal)
                {
                    foreach (var rb in books)
                        if (rb != null) rb.SetActive(false);
                    foreach (var rk in keys)
                        if (rk != null) rk.SetActive(false);
                }
                break;
            }
            foreach (var k in keys)
            {
                if (k == null || !k.activeSelf) continue;
                Vector3 kp = k.transform.position;
                // v0.6.92 audit: same segment sweep
                // as books above
                Vector3 kc = SegmentClosestXZ(
                    prevPlayerPos, p, kp);
                float dx = kp.x - kc.x, dz = kp.z - kc.z;
                if (dx * dx + dz * dz > 1.21f) continue;
                // v0.6.63 audit: wall-hung keys were
                // likewise pickable from the far
                // side of the wall (~0.6 away)
                if (OcclusionCountFrom(kp, kc) > 0)
                    continue;
                k.SetActive(false);
                keysHeld++;
                PlaySfx(keyClip, 0.8f);
                UpdateCount();
                break;
            }
        }

        void UpdateCount()
        {
            if (countText != null)
                countText.text = "Books  " + deposited
                    + " / " + BooksTotal;
            if (keyText != null)
                keyText.text = keysHeld.ToString();
        }

        // ---------- per-frame ----------
        // v0.6.127 audit: retired ripple
        // chain removed whole. Puddles were
        // removed in v0.6.3; the spawn method
        // returned on its first line, the pool
        // was never built, and its update ran
        // a null check every frame.
        // v0.6.61 perf (36 FPS audit): the two
        // full-screen fade images drew every frame
        // even at alpha 0 (two full-screen
        // transparent blends at native res for
        // nothing). Sync Image.enabled with alpha
        // in LateUpdate, after the fade coroutines
        // (yield null) have written this frame's
        // alpha, so a fade never renders a frame
        // uncovered. Fade code/values unchanged.
        void LateUpdate()
        {
            if (blackFade != null)
            {
                bool on = blackFade.color.a > 0.001f;
                if (blackFade.enabled != on)
                    blackFade.enabled = on;
            }
            if (whiteFade != null)
            {
                bool on = whiteFade.color.a > 0.001f;
                if (whiteFade.enabled != on)
                    whiteFade.enabled = on;
            }
        }

        void Update()
        {
            // v0.3.5: scene still building under the
            // intro/black cover; nothing to simulate
            if (!bootDone) return;
            // v0.6.47 debounced volume save;
            // realtime so it also lands in pause
            if (prefsSavePending
                && Time.realtimeSinceStartup
                    >= prefsSaveAt)
                FlushPrefsSave();
            HandleBackKey(); // v0.6.7
            float dt = Time.deltaTime;
            // v0.6.68 audit: scream escape fade,
            // driven here so it also runs in Won
            // (see UpdateLookBack note). Paused
            // dt=0 freezes it with its paused
            // source, exactly as before.
            if (lbFade >= 0f && screamSrc != null)
            {
                lbFade += Mathf.Min(dt, 0.1f);
                float fk2 = Mathf.Clamp01(lbFade / 1.4f);
                // v0.6.146: change-only (paused
                // dt=0 froze fk2, same pitch and
                // volume rewritten all pause)
                float fadePitch =
                    ScreamFadePitch(fk2);
                if (ValueNeedsWrite(
                        screamSrc.pitch, fadePitch))
                    screamSrc.pitch = fadePitch;
                screamGainK = 1f - fk2; // v0.6.57
                float fadeVol = ScreamFadeVolume(
                    sfxVol, fk2);
                if (ValueNeedsWrite(
                        screamSrc.volume, fadeVol))
                    screamSrc.volume = fadeVol;
                if (fk2 >= 1f)
                { screamSrc.Stop(); lbFade = -1f; }
            }
            // v0.6.55 audit: door shake /
            // title flicker read
            // Sin(Time.time * 55..70); after hours
            // (menu left overnight) the float
            // argument quantizes to visible steps.
            // Accumulate wrapped phases instead;
            // scaled dt freezes in pause exactly
            // like Time.time did. 20pi keeps both
            // sin(x) and sin(2.7x) continuous.
            shakePhase = Mathf.Repeat(
                shakePhase + dt * 55f,
                Mathf.PI * 2f);
            // v0.6.106: slow-sine phase (see
            // SlowPhaseNext); seed once from the
            // absolute clock so values match the
            // old Sin(Time.time * k) at boot
            slowPhase = slowPhase < 0f
                ? Mathf.Repeat(Time.time,
                    Mathf.PI * 200f)
                : SlowPhaseNext(slowPhase, dt);
            UpdateEchoes(); // v0.4.2
            UpdateDoorThuds(); // v0.5.3
            // fps readout (v0.3.0 audit: paused frames
            // have dt=0 and inflated the count)
            // v0.6.163: HUD hidden outside Playing;
            // no window, no publish there (see
            // FpsWindowLive)
            bool fpsLive = FpsWindowLive(
                state == State.Playing);
            if (fpsLive && dt > 0f)
            { fpsAcc += dt; fpsFrames++; }
            // v0.6.30 audit: fpsShowAt starts at 0, so
            // the first frame after boot published a
            // single-frame instant value as if it were
            // the 0.5s window; require a real window
            if (fpsLive && Time.time >= fpsShowAt
                && fpsAcc >= 0.25f)
            {
                fpsShowAt = Time.time + 0.5f;
                int fpsShown = Mathf.RoundToInt(
                    fpsFrames / fpsAcc);
                if (fpsShown != lastFpsShown)
                {
                    lastFpsShown = fpsShown;
                    if (fpsText != null)
                        fpsText.text =
                            fpsShown + " FPS";
                }
                fpsAcc = 0f; fpsFrames = 0;
            }
            // v0.2.0 dynamic resolution guard (see fields)
            if (dt > 0f && state == State.Playing)
            {
                float fpsNow = 1f / Mathf.Max(dt, 0.0001f);
                // v0.6.11 audit: single-frame fpsNow
                // with hard reset starved both timers
                // (one 54fps frame in a 59fps run wiped
                // the 4s restore timer, lowered scale
                // never came back). Decay, don't reset;
                // thresholds/durations unchanged.
                // v0.6.55 audit: timers were uncapped,
                // so a long high-fps stretch banked
                // thousands of seconds in highFpsFor;
                // after a step-down the 2x decay took
                // just as long to fall back under 4,
                // and one high frame instantly undid
                // the step-down (mirror image at the
                // 0.70 floor with lowFpsFor). Cap at
                // threshold + epsilon; the opposite
                // stretch's decay then always brings
                // the stale timer back under.
                if (fpsNow < 45f)
                { lowFpsFor = Mathf.Min(1.21f,
                      lowFpsFor + dt);
                  highFpsFor = Mathf.Max(0f,
                      highFpsFor - dt * 2f); }
                else if (fpsNow > 55f)
                { highFpsFor = Mathf.Min(4.01f,
                      highFpsFor + dt);
                  lowFpsFor = Mathf.Max(0f,
                      lowFpsFor - dt * 2f); }
                else
                { lowFpsFor = Mathf.Max(0f,
                      lowFpsFor - dt * 2f);
                  highFpsFor = Mathf.Max(0f,
                      highFpsFor - dt * 2f); }
                // v0.6.109: fetch the pipeline
                // asset only when a step is due
                // (see RenderScaleStep)
                int scaleStep = RenderScaleStep(
                    lowFpsFor, highFpsFor,
                    renderScale);
                if (scaleStep != 0)
                {
                    var urp = GraphicsSettings
                        .currentRenderPipeline
                        as UniversalRenderPipelineAsset;
                    if (urp != null)
                    {
                        if (scaleStep < 0)
                        {
                            // v0.6.71 effects: step
                            // down 0.05 not 0.10, the
                            // clarity jump was visible;
                            // 0.70 floor unchanged
                            renderScale = Mathf.Max(
                                0.70f,
                                renderScale - 0.05f);
                            urp.renderScale =
                                renderScale;
                            lowFpsFor = 0f;
                        }
                        else
                        {
                            renderScale = Mathf.Min(
                                1f,
                                renderScale + 0.05f);
                            urp.renderScale =
                                renderScale;
                            highFpsFor = 0f;
                        }
                    }
                }
            }
            // v0.4.0 audit: dynamic resolution only
            // recovered while Playing, so a lowered
            // scale stayed lowered in menu/end.
            // Outside gameplay it now steps back to
            // native; the guard itself is unchanged.
            if (dt > 0f && state != State.Playing
                && renderScale < 1f)
            {
                // v0.6.58 audit: this used to add
                // dt*0.1 and write the URP asset
                // every frame, so the intermediate
                // render target was reallocated at
                // a new size every frame for ~3s
                // (432 reallocs at 144Hz) in the
                // menu. Step +0.05 every 0.5s
                // instead; same total recovery time,
                // asset written only on a step.
                renderScaleRecoverT += dt;
                if (renderScaleRecoverT >= 0.5f)
                {
                    renderScaleRecoverT = 0f;
                    renderScale = Mathf.Min(1f,
                        renderScale + 0.05f);
                    var urp2 = GraphicsSettings
                        .currentRenderPipeline
                        as UniversalRenderPipelineAsset;
                    if (urp2 != null)
                        urp2.renderScale = renderScale;
                }
                lowFpsFor = 0f; highFpsFor = 0f;
            }
            else renderScaleRecoverT = 0f;
            // doors swing: v0.1.6 eased (fast start, slow
            // settle) with a tiny overshoot-free stop; the
            // knob turns first, then the panel follows
            float creakVel = 0f, creakPitch = 1f;
            Door creakDoor = null; // v0.5.3
            // v0.6.26 audit: at the 0.333s dt cap
            // SmoothDamp (maxSpeed 3.4) jumps the
            // panel up to 1.13 rad in one frame and
            // the anti-clip check only saw the
            // endpoint, already past the player, so
            // the panel swung through them on a
            // hitch. Substep the swing to <=0.033s
            // and anti-clip every substep; normal
            // frame rates are a single step.
            // v0.6.115: steps depend only on dt,
            // computed once, not per door.
            int doorSteps = Mathf.Clamp(
                Mathf.CeilToInt(dt / 0.033f), 1, 12);
            float doorDt = dt / doorSteps;
            // v0.6.120: no door sim where nobody
            // can see it (see DoorSimLive)
            int doorCount = DoorSimLive(
                state == State.Menu
                    || state == State.Intro,
                paused,
                (state == State.Dead
                    || state == State.Won)
                    && endRoot != null
                    && endRoot.activeSelf)
                ? doors.Count : 0; // v0.6.140
            for (int di = 0; di < doorCount; di++)
            {
                var d = doors[di];
                // v0.6.76: exit stays shut until
                // 8 books on every path, not just
                // the interact press
                if (d.exit && deposited < BooksTotal)
                    d.target = 0f;
                float prevAngle = d.angle;
                // v0.6.115: settled doors skip the
                // integration substeps entirely
                // (see DoorIntegrationSettled)
                int stepsHere = DoorIntegrationSettled(
                    d.angle, d.target, d.vel,
                    d.knobTurn) ? 0 : doorSteps;
                for (int ds = 0; ds < stepsHere; ds++)
                {
                    // v0.2.6 knob first: panel holds
                    // while the knob turns (~0.12s),
                    // then ramps in. v0.6.48 audit:
                    // delay/knobTurn were per-frame
                    // while the swing substeps, so at
                    // 5fps the knob phase took 0.40s
                    // to reach full speed instead of
                    // 0.267s; both now run per substep
                    // (single-step frames unchanged).
                    float delay = d.knobTurn > 0.23f
                        ? 0.02f
                        : d.knobTurn > 0.1f ? 0.55f : 1f;
                    if (d.knobTurn > 0f)
                        d.knobTurn -= doorDt;
                    float stepPrev = d.angle;
                    float proposed = Mathf.SmoothDamp(
                        d.angle, d.target, ref d.vel,
                        0.42f, 3.4f, doorDt * delay);
                    proposed = Mathf.Clamp(proposed,
                        0f, 1.78f);
                    // v0.1.9 panel must not swing through
                    // the player: if the proposed panel
                    // segment would move into the
                    // player, hold here (no push, no
                    // clip); resumes when clear. Panel
                    // collider rides the pivot as before.
                    if (playerT != null
                        && Mathf.Abs(proposed - stepPrev)
                            > 0.0001f)
                    {
                        Vector3 pp = playerT.position;
                        float distNow = DoorPanelDist(d,
                            stepPrev, pp);
                        float distNext = DoorPanelDist(d,
                            proposed, pp);
                        if (distNext < 0.44f
                            && distNext < distNow - 0.001f)
                        {
                            proposed = stepPrev;
                            d.vel = 0f;
                        }
                    }
                    d.angle = proposed;
                }
                if (Mathf.Abs(d.angle - d.target) < 0.002f)
                { d.angle = d.target; d.vel = 0f; }
                // v0.6.176 audit: a real angle
                // change invalidates cached
                // occlusion verdicts (see
                // OcclusionCacheHit)
                if (d.angle != prevAngle)
                    doorAngleVersion++;
                // v0.1.9 latch settle sound on closing
                // v0.6.90: re-arm at the fire line,
                // not 0.3 (see LatchRearmed)
                if (LatchRearmed(d.angle))
                    d.latchPlayed = false;
                if (d.target < 0.01f && !d.latchPlayed
                    && prevAngle >= 0.06f && d.angle < 0.06f
                    && state == State.Playing)
                {
                    d.latchPlayed = true;
                    PlayDoorSfx(d, flashClip, 0.26f,
                        d.pitch * 1.35f);
                    PlayDoorSfx(d, doorClip, 0.32f,
                        d.pitch * 0.7f);
                    ScheduleDoorThud(d); // v0.5.3
                    // v0.4.2 latch echo down the corridor
                    // v0.5.0 audit: base = actual
                    // latch volume (0.9 src x 0.32)
                    // so echo is ~16% of it, not ~50%
                    ScheduleEcho(doorClip,
                        d.pos + Vector3.up * 1.2f,
                        0.29f, d.pitch * 0.7f);
                }
                // v0.1.9 under-door shadow fades open
                if (d.gapShadowMat != null)
                {
                    float a = 0.55f * (1f - Mathf.Clamp01(
                        d.angle / 1.2f));
                    // v0.4.0: write only on real
                    // change (was 29 material writes
                    // every frame, doors still or not)
                    if (TerminalWrite(a, d.gapAlpha)
                        || (a >= 0.55f
                            && d.gapAlpha != a))
                    {
                        d.gapAlpha = a;
                        d.gapShadowMat.color =
                            new Color(0f, 0f, 0f, a);
                    }
                }
                float sh = 0f;
                if (d.shake > 0f)
                {
                    d.shake -= dt;
                    sh = DoorShakeOffset(d.shake,
                        shakePhase - d.shakePhase0);
                }
                // v0.2.6 half-open air sway: settled
                // doors at 15-70deg occasionally drift
                // +-0.6deg over a few seconds, silent;
                // stops while swinging or player close
                float sway = 0f;
                bool settled = DoorSwaySettled(
                    d.angle, d.vel,
                    state == State.Playing, paused);
                if (settled)
                {
                    if (d.swayT < 0f && Time.time > d.swayNext)
                    {
                        d.swayT = 0f;
                        d.swayDir = UnityEngine.Random.value
                            < 0.5f ? -1f : 1f;
                        d.swayNext = Time.time
                            + UnityEngine.Random.Range(9f, 26f);
                    }
                    if (d.swayT >= 0f)
                    {
                        d.swayT += dt;
                        float ph = d.swayT / 3.2f;
                        if (ph >= 1f) d.swayT = -1f;
                        else sway = d.swayDir * 0.0105f
                            * Mathf.Sin(ph * Mathf.PI);
                    }
                }
                else d.swayT = -1f;
                sh += sway;
                // v0.6.101: shake/sway ride on top
                // of the anti-clip-checked angle;
                // cap them by the clearance left
                // so the panel never turns into a
                // player standing against it
                if (sh != 0f && playerT != null)
                    sh = DoorOffsetCapped(sh,
                        DoorPanelDist(d, d.angle,
                            playerT.position),
                        d.exit);
                // v0.2.6 track fastest nearby door for
                // the speed-following creak loop
                if (dt > 0f && playerT != null
                    && state == State.Playing)
                {
                    float angVel = Mathf.Abs(
                        d.angle - prevAngle) / dt;
                    // v0.6.112: squared coarse gate
                    // before the exact Distance, so
                    // 29 doors do not sqrt every
                    // frame just for the 7m check
                    Vector3 toDoor = d.pos
                        - playerT.position;
                    float pd = toDoor.sqrMagnitude
                            < 7.01f * 7.01f
                        ? Vector3.Distance(
                            playerT.position, d.pos)
                        : 99f;
                    if (pd < 7f && angVel > creakVel)
                    {
                        creakVel = angVel;
                        creakPitch = d.pitch;
                        creakDoor = d;
                    }
                }
                // v0.6.61 perf: still doors (29 of
                // them, every frame) skip the
                // transform write + dirty propagation
                float pivotDeg = (d.angle + sh)
                    * Mathf.Rad2Deg;
                if (pivotDeg != d.lastPivotDeg)
                {
                    d.lastPivotDeg = pivotDeg;
                    d.pivot.localRotation =
                        Quaternion.Euler(0f, pivotDeg, 0f);
                    if (d.pivot2 != null)
                        d.pivot2.localRotation =
                            Quaternion.Euler(0f,
                                -pivotDeg, 0f);
                }
                // v0.2.6 knob springs back just before
                // the panel settles (latch re-engages)
                // v0.6.78 audit: the latch pulse reused
                // knobTurn=0.18, and the visual reads
                // sin(knobTurn/0.35*pi)*55, so the knob
                // snapped 0->55deg in one frame; the
                // same knobTurn also fed the swing
                // delay (0.55x), slowing the panel's
                // final approach. Separate latch timer:
                // smooth 0->55->0 over 0.36s, panel
                // timing untouched.
                if (Mathf.Abs(d.angle - d.target) > 0.25f)
                    d.knobReturned = false;
                else if (!d.knobReturned
                    && d.knobTurn <= 0f
                    && Mathf.Abs(d.vel) > 0.05f)
                { d.knobReturned = true;
                  d.knobLatch = 0.36f; }
                if (d.knobTurn > 0f) d.knobLatch = 0f;
                if (d.knob != null)
                {
                    float turn = 0f;
                    if (d.knobTurn > 0f)
                    {
                        float k = Mathf.Clamp01(
                            d.knobTurn / 0.35f);
                        turn = Mathf.Sin(k * Mathf.PI) * 55f;
                    }
                    if (d.knobLatch > 0f)
                    {
                        float lk = 1f - Mathf.Clamp01(
                            d.knobLatch / 0.36f);
                        turn = Mathf.Max(turn,
                            Mathf.Sin(lk * Mathf.PI)
                            * 55f);
                        d.knobLatch -= dt;
                    }
                    if (turn != d.lastKnobDeg)
                    {
                        d.lastKnobDeg = turn;
                        // v0.6.93: turn around the
                        // panel normal (Z horiz, X
                        // vertical), not always Z
                        d.knob.localRotation =
                            Quaternion.Euler(
                                KnobTurnEuler(
                                    d.horiz, turn));
                        if (d.knob2 != null)
                            d.knob2.localRotation =
                                Quaternion.Euler(
                                    KnobTurnEuler(
                                        d.horiz,
                                        -turn));
                    }
                }
            }
            // v0.2.6 creak loop follows angular speed:
            // slow swing thin/high, fast swing coarse/
            // low, still = silent (smooth decay)
            if (doorCreakSrc != null)
            {
                float want = state == State.Playing && !paused
                    ? Mathf.Clamp01(creakVel / 2.2f)
                        * 0.55f * sfxVol
                    : 0f;
                // v0.5.3: loop sits on the moving door
                // with that door's space reverb; walls
                // between player and door muffle it
                if (creakDoor != null && creakVel > 0f)
                {
                    Vector3 cpos = creakDoor.pos
                        + Vector3.up * 1.2f;
                    // v0.6.141: same door, same
                    // spot all swing -- write the
                    // position / decay on change
                    // only, like the volume and
                    // pitch writers below
                    if (doorCreakSrc.transform
                            .position != cpos)
                        doorCreakSrc.transform
                            .position = cpos;
                    if (doorCreakReverb != null
                        && ValueNeedsWrite(
                            doorCreakReverb.decayTime,
                            DoorSpaceDecay(creakDoor)))
                        doorCreakReverb.decayTime =
                            DoorSpaceDecay(creakDoor);
                    float cvs;
                    ApplyOcclusion(doorCreakLP, cpos,
                        out cvs, creakDoor);
                    want *= cvs;
                }
                float creakVolNext = CreakVolumeNext(
                    doorCreakSrc.volume, want, dt);
                if (ValueNeedsWrite(
                        doorCreakSrc.volume,
                        creakVolNext))
                    doorCreakSrc.volume = creakVolNext;
                float creakPitchNext = creakPitch
                    * Mathf.Lerp(1.25f, 0.8f,
                        Mathf.Clamp01(creakVel / 2.2f));
                if (ValueNeedsWrite(
                        doorCreakSrc.pitch,
                        creakPitchNext))
                    doorCreakSrc.pitch = creakPitchNext;
                GateSilentLoop(doorCreakSrc, want);
            }
            // v0.6.62 wall-hung keys: no spin
            // v0.6.129: menu-light toggles gone
            // (lights only existed in the dead
            // 3D menu scene, always null here)
            // flashlight sputter during an encounter:
            // v0.2.2 rhythmic pulse synced with the vein/
            // chromatic swell (same trigger), not pure
            // random on/off; duration/values unchanged
            // v0.6.38 user: mostly bright, occasional
            // short dip, never long black (she must
            // stay visible). 0.45s cycle, 85% bright,
            // dip only to 0.30-0.45; held lens rides
            // the same sputterK below
            float sputterK = 1f;
            if (Time.time < flashSputterUntil)
            {
                // v0.6.46 audit: phase anchored to
                // the seen moment; absolute Time.time
                // put the reveal frame itself in the
                // dark dip 15% of encounters
                float sputterT = lbSeen && lbSeenAt > 0f
                    ? Time.time - lbSeenAt : Time.time;
                float cyc = (sputterT % 0.45f) / 0.45f;
                if (cyc > 0.85f)
                    sputterK = 0.30f + 0.15f * Mathf.Abs(
                        Mathf.Sin(sputterT * 31f));
            }
            // v0.1.7: switch fades in/out (~0.12s) instead
            // of a hard cut; rare micro-flicker while playing
            float flashTarget = flashOn
                && state == State.Playing ? 1f : 0f;
            // v0.6.81 effects: beam dust only
            // while playing, unpaused, lamp on;
            // off/pause/menu stops and clears so
            // no motes hang in the dark
            if (dust != null)
            {
                bool wantDust = flashOn && !paused
                    && state == State.Playing;
                if (wantDust != dustOn)
                {
                    dustOn = wantDust;
                    var dem = dust.emission;
                    dem.enabled = wantDust;
                    if (wantDust) dust.Play();
                    else dust.Stop(true,
                        ParticleSystemStopBehavior
                            .StopEmittingAndClear);
                }
            }
            // v0.5.0 audit: unscaled, so pausing
            // mid-fade does not freeze the lamp
            // half-lit behind the pause panel
            flashLevel = Mathf.MoveTowards(flashLevel,
                flashTarget,
                Time.unscaledDeltaTime / 0.12f);
            // v0.4.8 filament afterglow / warm-up: exp
            // decay (~0.30s cooling, ~0.16s heating);
            // only in game - menu/settlement keep no
            // residue, darkness floor unchanged
            if (state != State.Playing)
                flashAfterglow = 0f;
            // v0.5.0 audit: filament cools/heats in
            // real time; scaled dt froze the orange
            // tail for the whole pause
            float fdt = Time.unscaledDeltaTime;
            flashAfterglow *= Mathf.Exp(-fdt / 0.30f);
            if (flashAfterglow < 0.01f) flashAfterglow = 0f;
            // effective level: switch fade, plus a dim
            // cooling tail (<=16%) after switch-off;
            // same phase for both brightness tiers
            float flashEff = FlashEff(flashLevel,
                flashOn, state == State.Playing,
                flashAfterglow); // v0.6.121
            Color flashCol =
                new Color(1f, 0.93f, 0.82f); // v0.6.5 gen-1
            // v0.6.58 audit: constant colour, write
            // only on change (was every frame)
            // v0.6.119: flash may be missing if
            // the player stage failed soft; an
            // unguarded write here threw every
            // frame and blocked everything below
            if (flash != null && flash.color != flashCol)
                flash.color = flashCol;
            // v0.6.121: micro-flicker dead chain
            // removed (flick was always 1)
            bool flashLit = flashEff > 0.01f;
            if (flash != null
                && flash.enabled != flashLit)
                flash.enabled = flashLit;
            float flashInt = FlashIntensity(
                flashEff, sputterK); // v0.6.6 tier
            if (flash != null
                && flash.intensity != flashInt)
                flash.intensity = flashInt;
            // v0.5.5 dynamic shadow bias by distance
            // to the wall ahead (beamLen, already
            // smoothed): close up, small bias keeps
            // door-frame shadow edges glued (no light
            // leak / peter-panning); far down a
            // corridor, larger normal bias stops
            // grazing-angle acne stripes on stone.
            // Same phase for both brightness tiers.
            if (flash != null && flash.enabled
                && flash.shadows != LightShadows.None) // v0.6.22 gen-1 shadows off: no bias writes
            {
                float sk = Mathf.Clamp01(
                    (beamLen - 1.5f) / 7f);
                float tBias = Mathf.Lerp(0.012f,
                    0.032f, sk);
                float tNormal = Mathf.Lerp(0.10f,
                    0.42f, sk);
                float tStrength = Mathf.Lerp(0.92f,
                    0.85f, sk);
                float sdt = 1f - Mathf.Exp(
                    -Time.unscaledDeltaTime * 6f);
                shadowBiasCur = Mathf.Lerp(
                    shadowBiasCur, tBias, sdt);
                shadowNormalCur = Mathf.Lerp(
                    shadowNormalCur, tNormal, sdt);
                shadowStrengthCur = Mathf.Lerp(
                    shadowStrengthCur, tStrength, sdt);
                if (Mathf.Abs(flash.shadowBias
                        - shadowBiasCur) > 0.0005f)
                    flash.shadowBias = shadowBiasCur;
                if (Mathf.Abs(flash.shadowNormalBias
                        - shadowNormalCur) > 0.005f)
                    flash.shadowNormalBias =
                        shadowNormalCur;
                if (Mathf.Abs(flash.shadowStrength
                        - shadowStrengthCur) > 0.005f)
                    flash.shadowStrength =
                        shadowStrengthCur;
            }
            // v0.6.121: door-spill dead chain
            // removed (spill light disabled at
            // build, target always 0, result
            // never read)
            // v0.6.22 spill/dust disabled at build;
            // no per-frame writes for dead systems
            // v0.6.4 no visible beam cone (gen-1 spot
            // only); beamLen raycast kept for dynamic
            // shadow bias / door spill feel
            if (flash != null && flash.enabled
                && flash.shadows != LightShadows.None) // v0.6.22 shadows off: no raycast
            {
                float targetLen = 9f;
                Vector3 ro = camT.position
                    + camT.forward * 0.45f;
                RaycastHit hit;
                if (Physics.Raycast(ro, flashT.forward,
                        out hit, 9f))
                    targetLen = Mathf.Clamp(
                        hit.distance + 0.45f, 1f, 9f);
                beamLen = Mathf.Lerp(beamLen,
                    targetLen,
                    1f - Mathf.Exp(-dt * 10f));
            }
            // v0.2.2 beam lag/sway: head turns push the
            // cone the other way ~1-2deg, spring catches
            // up; steps add a gentle bob, sprint a touch
            // more. Restrained, no roll, not dizzy.
            if (flashT != null && dt > 0f)
            {
                float dYaw = Mathf.DeltaAngle(
                    swayPrevYaw, yaw);
                float dPitch = pitch - swayPrevPitch;
                swayPrevYaw = yaw; swayPrevPitch = pitch;
                if (state == State.Playing && !paused)
                {
                    // v0.3.2 collar rustle on a fast
                    // head turn only; slow turns silent,
                    // cooldown stops machine-gunning
                    if (!OnlyDoorFlashAudio
                        && Mathf.Abs(dYaw) > 2.6f
                        && Time.time >= collarCoolUntil
                        && bodySrc != null
                        && creakWoodClip != null)
                    {
                        collarCoolUntil = Time.time + 0.9f;
                        bodySrc.pitch =
                            UnityEngine.Random.Range(
                                1.7f, 2.1f);
                        bodySrc.PlayOneShot(
                            creakWoodClip, 0.05f);
                    }
                    flashSwayVel.x -= dYaw * 1.9f;
                    // v0.6.78 audit: pitch sway led the
                    // head instead of lagging it. Yaw
                    // pushes the cone the other way
                    // (above), but pitch added: looking
                    // down (pitch+, cam Euler x+) drove
                    // sway.y+, and flashT rotation x+
                    // tilts the beam further down --
                    // same direction, double-speed dip
                    // then spring back. Lag both axes.
                    flashSwayVel.y -= dPitch * 1.9f;
                }
                // v0.6.26 audit: explicit-Euler spring
                // (42/9.5) is numerically unstable at
                // dt >= ~0.15s; sustained ~5fps blew
                // flashSwayVel up exponentially toward
                // Inf/NaN (sway clamped, velocity not),
                // ending in a NaN flashlight rotation.
                // Substep to <=1/60s; >=60fps unchanged.
                int swaySteps = Mathf.Clamp(
                    Mathf.CeilToInt(dt * 60f), 1, 24);
                float swayDt = dt / swaySteps;
                for (int ss = 0; ss < swaySteps; ss++)
                {
                    Vector2 spring = -flashSway * 42f
                        - flashSwayVel * 9.5f;
                    flashSwayVel += spring * swayDt;
                    flashSway += flashSwayVel * swayDt;
                    flashSway = Vector2.ClampMagnitude(
                        flashSway, 2.2f);
                    // v0.6.109: land the tail
                    // (see SwaySettled)
                    if (SwaySettled(flashSway,
                            flashSwayVel))
                    {
                        flashSway = Vector2.zero;
                        flashSwayVel = Vector2.zero;
                        break;
                    }
                }
                float bobK = state == State.Playing
                    && !paused && movePlanar > 0.4f
                    ? (moveSprint ? 0.55f : 0.35f) : 0f;
                float bobPh = bobPhase; // v0.6.16 shared phase
                // v0.6.109: change-only, like
                // the held torch (v0.6.106)
                var flashRotNext = Quaternion.Euler(
                    flashSway.y
                        + Mathf.Sin(bobPh) * bobK,
                    flashSway.x
                        + Mathf.Sin(bobPh * 0.5f) * bobK
                            * 0.7f,
                    0f);
                if (QuatNeedsWrite(
                        flashT.localRotation,
                        flashRotNext))
                    flashT.localRotation =
                        flashRotNext;
            }
            // v0.6.3 held torch: visible only in game,
            // gentle bob + look lag, lens emissive
            // rides the same flashEff as the beam
            if (heldFlashT != null)
            {
                bool showHeld = state == State.Playing;
                if (heldFlashT.gameObject.activeSelf
                    != showHeld)
                    heldFlashT.gameObject
                        .SetActive(showHeld);
                if (showHeld)
                {
                    float bobK2 = !paused
                        && movePlanar > 0.4f
                        ? (moveSprint ? 1f : 0.6f) : 0f;
                    float ph2 = bobPhase; // v0.6.16
                    // v0.6.106: change-only (see
                    // VecNeedsWrite)
                    var heldPosNext = new Vector3(
                        0.19f + Mathf.Sin(ph2 * 0.5f)
                            * 0.006f * bobK2,
                        -0.19f + Mathf.Sin(ph2)
                            * 0.008f * bobK2,
                        0.34f); // v0.6.4 base matches build
                    if (VecNeedsWrite(
                            heldFlashT.localPosition,
                            heldPosNext))
                        heldFlashT.localPosition =
                            heldPosNext;
                    var heldRotNext = Quaternion.Euler(
                        4f + flashSway.y * 0.6f,
                        -6f + flashSway.x * 0.6f, 0f);
                    if (QuatNeedsWrite(
                            heldFlashT.localRotation,
                            heldRotNext))
                        heldFlashT.localRotation =
                            heldRotNext;
                    // v0.6.49 audit: unconditional
                    // material write every frame
                    // (144/s at full refresh) even
                    // standing still with the lamp
                    // steady; threshold like the
                    // breath-mist alpha write
                    float lensK = 0.6f * flashEff // v0.6.71 effects: lens emission peak 2.2->0.6, no white blob
                        * sputterK;
                    if (heldLensMat != null
                        && TerminalWrite(lensK,
                            heldLensKCur))
                    {
                        heldLensKCur = lensK;
                        heldLensMat.SetColor(
                            "_EmissionColor",
                            new Color(1f, 0.88f, 0.68f)
                            * lensK);
                    }
                }
            }
            // v0.6.3 strong edge vignette in menu
            // (pure black rim fading inward), normal
            // in game; post FX beats a texture overlay
            // (resolution-free, per-state strength)
            if (postVig != null)
            {
                float vigTarget = state == State.Playing
                    ? 0.42f : 0.88f;
                float vigNext = Mathf.MoveTowards(
                    postVig.intensity.value, vigTarget,
                    dt * 1.2f);
                if (ValueNeedsWrite(
                        postVig.intensity.value,
                        vigNext))
                    postVig.intensity.value = vigNext;
                // v0.6.58 audit: smoothness was
                // assigned instantly by state while
                // intensity eased, so the vignette
                // shape popped on game/menu/death
                // transitions; ease it too
                float vigSmNext = Mathf.MoveTowards(
                        postVig.smoothness.value,
                        state == State.Playing
                            ? 0.55f : 0.32f,
                        dt * 0.6f);
                if (ValueNeedsWrite(
                        postVig.smoothness.value,
                        vigSmNext))
                    postVig.smoothness.value =
                        vigSmNext;
            }
            // v0.1.7 chromatic aberration swells during a
            // look-back encounter, settles back after
            if (postChroma != null)
            {
float target = lbActive && lbSeen ? 0.65f : 0f; // v0.6.38 edge dispersion, face stays clear
                float cur = postChroma.intensity.value;
                float chrNext = Mathf.MoveTowards(
                    cur, target, dt * 1.6f);
                if (ValueNeedsWrite(cur, chrNext))
                    postChroma.intensity.value =
                        chrNext;
            }
            // v0.6.38 breathing zoom while she holds
            // the gaze; eases back on escape
            if (cam != null)
            {
                float fovT = lbActive && lbSeen
                    ? 72f - 1.6f * (0.5f + 0.5f
                        * Mathf.Sin(slowPhase * 4.5f))
                    : 72f;
                float fovNext = Mathf.MoveTowards(
                    cam.fieldOfView, fovT, dt * 14f);
                if (ValueNeedsWrite(
                        cam.fieldOfView, fovNext))
                    cam.fieldOfView = fovNext;
            }
            // v0.6.38 escape: blood withdraws in 0.3s
            // v0.6.49 audit: winning while seen set
            // veinFadeK=1 but this fade only ran in
            // Playing, so the blood sat at full
            // strength on the white win fade and
            // popped off at the end screen. Dead
            // keeps its veins (no fade) as before.
            if (veinRoot != null && veinRoot.activeSelf
                && !lbActive && (state == State.Playing
                    || state == State.Won))
            {
                veinFadeK -= dt / 0.3f;
                // v0.6.116: veinImgs may be null
                // if its build stage failed
                if (veinImgs != null)
                {
                    // v0.6.144: change-only (see
                    // VeinFadeColor); paused dt=0
                    // writes once, then never
                    Color veinCol =
                        VeinFadeColor(veinFadeK);
                    foreach (var img in veinImgs)
                        if (img != null
                            && ColorNeedsWrite(
                                img.color, veinCol))
                            img.color = veinCol;
                }
                if (veinFadeK <= 0f)
                    veinRoot.SetActive(false);
            }
            // v0.4.1 dark adaptation (see field note):
            // only Playing + flash off + no encounter
            // adapts, slowly; anything else (light on,
            // menu, encounter veins) presses it back
            // fast. Encounter sputter never adapts
            // (flashOn stays true). Floor = v0.2.2
            // audit values, ceiling still near-black.
            {
                bool adapting = state == State.Playing
                    && !flashOn && !lbActive && !paused;
                darkAdapt = Mathf.MoveTowards(darkAdapt,
                    adapting ? 1f : 0f,
                    dt / (adapting ? 6f : 0.35f));
                float ak = darkAdapt * darkAdapt
                    * (3f - 2f * darkAdapt);
                // v0.6.5 gen-1 fixed ambient/exposure
                // v0.6.58 audit: write only on change
                // (was unconditional 144x/s); the
                // fixed values and the insurance
                // semantics are unchanged
                var ambT = new Color(0.10f, 0.10f, 0.11f);
                if (RenderSettings.ambientLight != ambT)
                    RenderSettings.ambientLight = ambT;
                if (postColor != null
                    && postColor.postExposure.value != 0f)
                    postColor.postExposure.value = 0f;
            }
            // v0.4.5 regional post tone (see field
            // note): targets from the same region
            // split as soundscape/wall tints, blended
            // over ~3s so crossing a boundary never
            // snaps. Non-Playing = neutral (menu
            // unchanged); encounter freezes the blend
            // so veins/chroma keep priority; pause
            // holds. Saturation = -12 baseline, a
            // regional whisper, minus 6x depth.
            if (postWhite != null && postColor != null
                && !paused && !lbActive)
            {
                // v0.6.5 gen-1: no regional tone;
                // v0.6.115: targets are always 0,
                // the per-frame RegionAt call fed
                // a variable nothing read
                float tTemp = 0f, tTint = 0f, tSat = 0f;
                regionTemp = Mathf.MoveTowards(regionTemp,
                    tTemp, dt * 3f);
                regionTint = Mathf.MoveTowards(regionTint,
                    tTint, dt * 2f);
                regionSat = Mathf.MoveTowards(regionSat,
                    tSat, dt * 2f);
                // v0.6.58 audit: change-only writes
                if (postWhite.temperature.value
                    != regionTemp)
                    postWhite.temperature.value =
                        regionTemp;
                if (postWhite.tint.value != regionTint)
                    postWhite.tint.value = regionTint;
                if (postColor.saturation.value
                    != regionSat)
                    postColor.saturation.value =
                        regionSat;
            }
            // v0.1.7 atmosphere distance culling (26m:
            // beyond flashlight range + fog, invisible)
            if (Time.time >= nextCullAt
                && playerT != null // v0.6.119
                && CullSweepLive(cam != null,
                    cam != null && cam.enabled))
            {
                nextCullAt = Time.time + 0.5f;
                Vector3 pp = playerT.position;
                if (atmoPos != null)
                for (int i = 0; i < atmoRends.Count; i++)
                {
                    var r = atmoRends[i];
                    if (r == null) continue;
                    // v0.6.66 audit: hidden exit-door
                    // geometry (bands/studs/hinge
                    // barrels in this list) was
                    // resurrected by the sweep writing
                    // enabled=true on return, floating
                    // over the model leaves
                    if (noCullRends.Contains(r))
                    {
                        if (r.enabled) r.enabled = false;
                        continue;
                    }
                    float dx = atmoPos[i].x - pp.x;
                    float dz = atmoPos[i].z - pp.z;
                    // v0.4.0 hysteresis: on at the
                    // radius, off 1m later, so edge
                    // pieces do not toggle every sweep
                    float cr = atmoCullR != null
                        ? atmoCullR[i] : 26f;
                    if (atmoOn[i]) cr += 1f;
                    bool on = dx * dx + dz * dz
                        < cr * cr;
                    if (on != atmoOn[i])
                    {
                        atmoOn[i] = on;
                        r.enabled = on;
                    }
                }
            }
            // v0.1.8 space reverb follows the player:
            // corridors ring, small rooms stay闷
            if (stepReverb != null
                && playerT != null // v0.6.143
                && state == State.Playing)
            {
                // v0.6.143: unchanged xz reuses
                // the cached target (see
                // SpaceDecayCacheHit)
                Vector3 sp = playerT.position;
                float target;
                if (SpaceDecayCacheHit(
                        spaceDecayCacheValid,
                        spaceDecayCacheX,
                        spaceDecayCacheZ, sp.x, sp.z))
                    target = spaceDecayCacheVal;
                else
                {
                    target = SpaceDecay(sp);
                    spaceDecayCacheValid = true;
                    spaceDecayCacheX = sp.x;
                    spaceDecayCacheZ = sp.z;
                    spaceDecayCacheVal = target;
                }
                reverbDecay = Mathf.MoveTowards(reverbDecay,
                    target, dt * 0.7f);
                // v0.6.100: change-only (see
                // CreakVolumeNext); standing still
                // at the reached decay rewrote four
                // filter parameters every frame
                if (ValueNeedsWrite(
                        stepReverb.decayTime,
                        reverbDecay))
                    stepReverb.decayTime = reverbDecay;
                if (sfxReverb != null
                    && ValueNeedsWrite(
                        sfxReverb.decayTime,
                        reverbDecay))
                    sfxReverb.decayTime = reverbDecay;
                if (eventReverb != null
                    && ValueNeedsWrite(
                        eventReverb.decayTime,
                        reverbDecay * 1.25f))
                    eventReverb.decayTime =
                        reverbDecay * 1.25f;
                if (screamReverb != null
                    && ValueNeedsWrite(
                        screamReverb.decayTime,
                        reverbDecay * 1.3f))
                    screamReverb.decayTime =
                        reverbDecay * 1.3f;
            }
            // v0.1.8 breath: near-silent at rest, heavier
            // after sprinting, settles back down
            if (breathSrc != null)
            {
                if (state != State.Playing || paused)
                    exertion = Mathf.Max(0f,
                        exertion - dt * 0.15f);
                // v0.3.2 panting swell decays back into
                // the exertion breath layer
                pantK = Mathf.Max(0f, pantK - dt * 0.22f);
                // v0.6.60 user feedback: rest breath
                // was injured panting all game (heavy
                // clip at 0.03 + 0.92 pitch, sprint
                // layer 0.15 decaying slowly). Rest
                // is now barely there (0.008, slower
                // 0.78 pitch, low-pass shut); heavy
                // breathing only while she is seen.
                float bv = state == State.Playing && !paused
                    ? (0.008f + exertion * 0.05f
                        + pantK * 0.06f
                        + (lbActive && lbSeen ? 0.22f : 0f))
                        * sfxVol : 0f;
                // v0.6.46 audit: paused sources are
                // frozen (SetEventSourcesPaused);
                // do not decay their volume/pitch
                // behind the panel either, or breath
                // needs ~2s to climb back on resume
                if (!paused)
                {
                    // v0.6.103: change-only writes
                    // (see LoopLevelNext)
                    float breathVolNext = LoopLevelNext(
                            breathSrc.volume, bv,
                            Time.unscaledDeltaTime
                                * (pantK > 0.05f ? 0.9f : 0.25f));
                    if (ValueNeedsWrite(
                            breathSrc.volume,
                            breathVolNext))
                        breathSrc.volume = breathVolNext;
                    float breathPitchNext = 0.78f
                        + exertion * 0.18f
                        + pantK * 0.15f
                        + (lbActive && lbSeen ? 0.30f : 0f);
                    if (ValueNeedsWrite(
                            breathSrc.pitch,
                            breathPitchNext))
                        breathSrc.pitch = breathPitchNext;
                    if (breathLP != null)
                    {
                        float breathCutNext = 700f
                            + exertion * 500f
                            + (lbActive && lbSeen
                                ? 1200f : 0f);
                        if (ValueNeedsWrite(
                                breathLP.cutoffFrequency,
                                breathCutNext))
                            breathLP.cutoffFrequency =
                                breathCutNext;
                    }
                    GateSilentLoop(breathSrc, bv);
                }
                // v0.6.44 heartbeat: only while she is
                // seen, faster/louder the longer stared
                if (heartSrc != null)
                {
                    float hk = lbActive && lbSeen
                        && state == State.Playing && !paused
                        ? Mathf.Clamp01(lbStare / 2.2f) : 0f;
                    float hv = (lbActive && lbSeen
                        && state == State.Playing && !paused)
                        ? (0.35f + hk * 0.55f) * sfxVol : 0f;
                    if (!paused)
                    {
                        // v0.6.103: change-only
                        float heartVolNext =
                            LoopLevelNext(
                                heartSrc.volume, hv,
                                Time.unscaledDeltaTime
                                    * 1.6f);
                        if (ValueNeedsWrite(
                                heartSrc.volume,
                                heartVolNext))
                            heartSrc.volume =
                                heartVolNext;
                        float heartPitchNext =
                            0.85f + hk * 0.85f;
                        if (ValueNeedsWrite(
                                heartSrc.pitch,
                                heartPitchNext))
                            heartSrc.pitch =
                                heartPitchNext;
                        GateSilentLoop(heartSrc, hv);
                    }
                }
            }
            // v0.5.8 cold breath mist: one faint puff
            // per exhale, period driven by the breath
            // loop pitch + exertion/panting so picture
            // and sound quicken together. Rest/slow
            // walk only occasional and very faint;
            // sprinting blows it away (no puff), the
            // panting stop after is where it shows.
            // Visibility rides flashLevel (switch
            // fade), so lamp off = invisible even
            // through the filament afterglow.
            if (breathMist != null)
            {
                bool mistLive = state == State.Playing
                    && !paused && !lbActive;
                // v0.6.138: gate the system
                // itself, not just its particles
                // (see BreathMistShouldPlay).
                // Play lands before the timer /
                // Emit below, so the first live
                // frame is ready; stop+clear is
                // the same disappearance the
                // Clear() in the !mistLive arm
                // already did.
                if (BreathMistShouldPlay(mistLive))
                {
                    if (!breathMist.isPlaying)
                        breathMist.Play();
                }
                else if (breathMist.isPlaying)
                    breathMist.Stop(true,
                        ParticleSystemStopBehavior
                            .StopEmittingAndClear);
                if (!mistLive)
                {
                    if (breathMist.particleCount > 0)
                        breathMist.Clear();
                    // v0.6.0 audit: timer froze at its
                    // pre-pause value, so a puff could
                    // fire the instant pause/encounter
                    // ended, off the breath phase; hold
                    // at least one breath after resume
                    if (breathMistTimer < 1.4f)
                        breathMistTimer = 1.4f;
                }
                else
                {
                    breathMistTimer -= dt;
                    if (breathMistTimer <= 0f)
                    {
                        float bp = breathSrc != null
                            ? breathSrc.pitch : 0.92f;
                        float period = Mathf.Clamp(
                            4.9f / Mathf.Max(0.5f, bp)
                            - pantK * 1.3f, 2.0f, 5.4f);
                        breathMistTimer = period
                            * UnityEngine.Random.Range(
                                0.9f, 1.1f);
                        float k = Mathf.Clamp01(
                            exertion * 0.7f + pantK);
                        bool sprinting = moveSprint
                            && movePlanar > 0.4f;
                        float chance = pantK > 0.05f
                            || exertion > 0.35f ? 1f
                            : movePlanar > 0.4f
                                ? 0.75f : 0.55f;
                        if (!sprinting
                            && flashLevel > 0.5f
                            && UnityEngine.Random.value
                                < chance)
                        {
                            int count = Mathf.RoundToInt(
                                7f + 23f * k);
                            Vector3 dir = camT.forward;
                            dir.y *= 0.55f;
                            dir.Normalize();
                            Vector3 carry = camT.forward;
                            carry.y = 0f;
                            if (carry.sqrMagnitude > 0.001f)
                                carry.Normalize();
                            Vector3 origin =
                                camT.TransformPoint(
                                    new Vector3(0f,
                                        -0.16f, 0.38f));
                            float alpha = 0.04f
                                + 0.085f * k;
                            for (int i = 0; i < count; i++)
                            {
                                var ep = new ParticleSystem
                                    .EmitParams();
                                ep.position = origin
                                    + UnityEngine.Random
                                        .insideUnitSphere
                                        * 0.035f;
                                ep.velocity = dir
                                    * (0.32f + 0.3f * k)
                                    + carry * movePlanar
                                        * 0.5f
                                    + Vector3.down * 0.04f
                                    + UnityEngine.Random
                                        .insideUnitSphere
                                        * 0.05f;
                                ep.startLifetime =
                                    UnityEngine.Random.Range(
                                        1.1f, 1.8f);
                                ep.startSize =
                                    (0.055f + 0.05f * k)
                                    * UnityEngine.Random
                                        .Range(0.8f, 1.25f);
                                ep.startColor = new Color(
                                    0.82f, 0.86f, 0.88f,
                                    alpha);
                                ep.rotation =
                                    UnityEngine.Random.Range(
                                        0f, 360f);
                                breathMist.Emit(ep, 1);
                            }
                        }
                    }
                }
                if (breathMistMat != null)
                {
                    float mistA = mistLive
                        ? flashLevel * sputterK
                        : 0f;
                    // v0.6.0 audit: threshold write,
                    // was a material write every frame
                    if (TerminalWrite(mistA,
                            breathMistAlphaCur))
                    {
                        breathMistAlphaCur = mistA;
                        breathMistMat.SetColor(
                            "_BaseColor",
                            new Color(0.82f, 0.86f,
                                0.88f, mistA));
                    }
                }
            }
            // v0.3.2 stillness: standing still a few
            // seconds lets the ambience come forward
            // (drips clearer); moving fades it back
            // v0.6.118: consumers are dormant
            // layers only (see DormantLayersLive)
            if (DormantLayersLive(OnlyDoorFlashAudio))
            {
                if (state == State.Playing && !paused
                    && movePlanar <= 0.4f)
                    stillFor = Mathf.Min(10f,
                        stillFor + dt); // v0.6.55 cap
                // v0.5.0 audit: pausing reset the
                // stillness timer while stillK stayed
                // up, so ambience dipped after unpause
                else if (!paused) stillFor = 0f;
                stillK = Mathf.MoveTowards(stillK,
                    StillnessTargetK(stillFor),
                    dt * 0.18f);
            }
            // v0.1.8 positioned drips (3D, pooled): fall
            // near corridor walls, direction and
            // distance do the work
            if (!OnlyDoorFlashAudio
                && (state == State.Playing
                    || state == State.Menu)
                && !paused && dripOneClip != null
                && dripPool.Count > 0
                && Time.time >= nextDripAt)
            {
                // v0.2.1 menu drips farther apart,
                // quieter than in game; v0.2.3 west
                // road drips dense, east road sparse
                int dripRegion = SoundRegion();
                nextDripAt = Time.time
                    + (state == State.Menu
                        ? RRange(4.5f, 9f)
                        : dripRegion == 1
                            ? RRange(1.8f, 4.5f)
                        : dripRegion == 3
                            ? RRange(3.5f, 8.5f)
                            : RRange(2.5f, 7f));
                int dripIdx = PickPool(dripPool,
                    ref dripPoolIdx); // v0.6.57
                var ds = dripPool[dripIdx];
                // v0.6.136 audit: pipe/puddle
                // drip branches removed (lists
                // never filled; their RVal()
                // draws were short-circuited by
                // Count>0, so removal shifts
                // nothing). Menu placement
                // values kept as they were.
                if (state == State.Menu)
                {
                    float mz = RVal() < 0.34f ? 75.6f
                        : RVal() < 0.5f ? 78.3f : 81.2f;
                    ds.transform.position =
                        new Vector3(
                            mz < 77f ? -0.7f
                                : mz < 80f ? 0.55f
                                : -0.35f,
                            0f, mz)
                        + new Vector3(0f, 2.2f, 0f);
                }
                else
                {
                    var r = Rooms[runRng.Next(
                        RoomStart)];
                    ds.transform.position = new Vector3(
                        RRange(r[0], r[2]),
                        2.3f,
                        RRange(r[1], r[3]));
                }
                // v0.2.3 west drips lower, east higher;
                // through-wall drips muffle (low-pass)
                ds.pitch = dripRegion == 1
                    ? RRange(0.78f, 1.05f)
                    : dripRegion == 3
                        ? RRange(0.95f, 1.35f)
                        : RRange(0.85f, 1.25f);
                float dripVol;
                ApplyOcclusion(
                    dripIdx >= 0 && dripIdx < dripLPs.Count
                        ? dripLPs[dripIdx] : null,
                    ds.transform.position, out dripVol);
                ds.PlayOneShot(dripOneClip,
                    (state == State.Menu ? 0.32f
                        : 0.55f + stillK * 0.3f)
                    * dripVol);
                // v0.6.127 audit: retired ripple
                // call removed; drip placement
                // above unchanged.
            }
            // v0.1.6 distant ambient events while playing;
            // v0.1.7 also in the menu corridor;
            // v0.1.8 adds wood-structure creaks and a
            // far low rumble to the rotation
            if (!OnlyDoorFlashAudio
                && (state == State.Playing || state == State.Menu)
                && !paused
                && eventSrc != null && Time.time >= nextEventAt)
            {
                // v0.2.3 north/centre events a touch
                // more frequent (rumble country)
                int evRegion = SoundRegion();
                nextEventAt = Time.time
                    + (evRegion == 2
                        ? RRange(7f, 15f)
                        : RRange(9f, 20f));
                var far = doors[runRng.Next(
                    doors.Count)];
                eventSrc.transform.position =
                    state == State.Menu
                    ? new Vector3(
                        RVal() < 0.5f
                            ? -1.7f : 1.7f,
                        1.2f,
                        RRange(77f, 83f))
                    : far.pos + new Vector3(0f, 1.4f, 0f);
                // v0.2.3 occlusion: far sounds through
                // walls / closed doors arrive muffled;
                // opening the door restores them
                float evVol;
                ApplyOcclusion(eventLP,
                    eventSrc.transform.position, out evVol);
                float roll = RVal();
                // east road: more wood creaks; north:
                // rumble takes a bigger share, lower
                float creakEnd = evRegion == 3
                    ? 0.38f : 0.45f;
                float doorEnd = creakEnd + 0.2f;
                float woodEnd = evRegion == 3 ? 0.9f
                    : evRegion == 2 ? 0.78f : 0.85f;
                if (roll < creakEnd)
                {
                    eventSrc.pitch = far.pitch
                        * RRange(0.7f, 0.9f);
                    eventSrc.PlayOneShot(creakClip,
                        0.5f * evVol);
                    // v0.6.145: title flicker chain
                    // removed (see menuBgRt); the
                    // Menu RVal draw stays so the
                    // RNG sequence does not shift
                    if (state == State.Menu) RVal();
                }
                else if (roll < doorEnd)
                {
                    eventSrc.pitch = RRange(0.8f, 1.05f);
                    eventSrc.PlayOneShot(doorClip,
                        0.32f * evVol);
                    if (state == State.Menu) RVal();
                }
                else if (roll < woodEnd
                    && creakWoodClip != null)
                {
                    eventSrc.pitch = RRange(0.68f, 0.95f);
                    eventSrc.PlayOneShot(creakWoodClip,
                        0.42f * evVol);
                }
                else if (rumbleClip != null)
                {
                    eventSrc.pitch = evRegion == 2
                        ? RRange(0.62f, 0.85f)
                        : RRange(0.8f, 1.1f);
                    eventSrc.PlayOneShot(rumbleClip,
                        0.9f * evVol);
                }
            }
            // music duck under the scream; v0.2.1 menu
            // bed quieter/farther than in game, smooth
            bool inMenu = state == State.Menu
                || state == State.Intro;
            // v0.2.3 pause ducks the bed to ~35%;
            // unscaled time (scaled dt is 0 in pause)
            float udt = Time.unscaledDeltaTime;
            float pauseK = paused ? 0.35f : 1f;
            // v0.2.8 exploration depth: distance from
            // spawn (0,-25), plus a step near locked
            // doors; smoothed slow so layers breathe
            // v0.6.118: only consumer is the
            // dormant low layer (see
            // DormantLayersLive); skip the
            // sqrt + 29-door scan while dormant
            if (DormantLayersLive(OnlyDoorFlashAudio))
            {
                float depthT = 0f;
                if (state == State.Playing
                    && playerT != null)
                {
                    float dx = playerT.position.x;
                    float dz = playerT.position.z + 25f;
                    float distSpawn = Mathf.Sqrt(
                        dx * dx + dz * dz);
                    bool nearLocked = false;
                    for (int i = 0; i < doors.Count; i++)
                    {
                        if (!doors[i].locked) continue;
                        float lx = doors[i].pos.x
                            - playerT.position.x;
                        float lz = doors[i].pos.z
                            - playerT.position.z;
                        if (lx * lx + lz * lz < 36f)
                        { nearLocked = true; break; }
                    }
                    depthT = MusicDepthTarget(
                        distSpawn, nearLocked);
                }
                musicDepth = Mathf.MoveTowards(
                    musicDepth, depthT, udt * 0.06f);
            }
            bool musicGap = Time.time < musicGapUntil;
            // v0.6.103: change-only loop writes
            // (see LoopLevelNext); targets and
            // rates unchanged
            if (musicSrc != null)
            {
                float musicTarget = (musicGap
                        ? 0.015f
                        : Time.time < musicDuckUntil
                            ? 0.03f
                        : inMenu ? 0.18f
                        : 0.24f)
                    * pauseK * musicVol * playFadeK;
                float musicVolNext = LoopLevelNext(
                    musicSrc.volume, musicTarget,
                    udt * (musicGap ? 1.6f : 0.8f));
                if (ValueNeedsWrite(musicSrc.volume,
                        musicVolNext))
                    musicSrc.volume = musicVolNext;
                // v0.6.134: slider at 0 stops the
                // voice once silent (see
                // MusicLoopShouldPlay)
                GateMusicLoop(musicTarget);
            }
            if (!OnlyDoorFlashAudio && musicLowSrc != null)
            {
                float lowVolNext = LoopLevelNext(
                    musicLowSrc.volume,
                    (inMenu || musicGap ? 0f
                        : musicDepth * 0.3f)
                        * pauseK * musicVol * playFadeK,
                    udt * 0.2f);
                if (ValueNeedsWrite(
                        musicLowSrc.volume, lowVolNext))
                    musicLowSrc.volume = lowVolNext;
            }
            if (!OnlyDoorFlashAudio && ambLoopSrc != null)
            {
                float ambVolNext = LoopLevelNext(
                    ambLoopSrc.volume,
                    (inMenu ? 0.065f
                        : 0.12f + stillK * 0.05f)
                        * pauseK * sfxVol * playFadeK,
                    udt * 0.25f);
                if (ValueNeedsWrite(
                        ambLoopSrc.volume, ambVolNext))
                    ambLoopSrc.volume = ambVolNext;
            }
            if (!OnlyDoorFlashAudio && dripLoopSrc != null)
            {
                float dripVolNext = LoopLevelNext(
                    dripLoopSrc.volume,
                    (inMenu ? 0.07f
                        : 0.16f + stillK * 0.09f)
                        * pauseK * sfxVol * playFadeK,
                    udt * 0.25f);
                if (ValueNeedsWrite(
                        dripLoopSrc.volume, dripVolNext))
                    dripLoopSrc.volume = dripVolNext;
            }
            if (state == State.Menu || state == State.Intro)
            {
                // slow breathing sway
                float sp = slowPhase; // v0.6.106
                // v0.6.145: title flicker write
                // removed with the dead title
                // chain (see menuBgRt)
                // v0.6.129: player/camera/head/
                // fog menu sway removed with the
                // dead 3D menu scene (gated恒假
                // since v0.6.120); the picture
                // breathing scale below stays.
                if (menuBgRt != null)
                {
                    float bs = 1f + Mathf.Sin(sp * 0.5f)
                        * 0.004f;
                    menuBgRt.localScale =
                        new Vector3(bs, bs, 1f);
                }
            }
            if (state != State.Playing || paused) return;

            HandleInput(dt);
            prevPlayerPos = playerT.position;
            MovePlayer(dt);
            // v0.6.106: change-only (see
            // QuatNeedsWrite); live comparison,
            // so the menu sway rotation written
            // above is never mistaken for this
            var camRotNext = Quaternion.Euler(
                pitch, 0f, 0f);
            if (QuatNeedsWrite(camT.localRotation,
                    camRotNext))
                camT.localRotation = camRotNext;
            var playerRotNext = Quaternion.Euler(
                0f, yaw, 0f);
            if (QuatNeedsWrite(playerT.rotation,
                    playerRotNext))
                playerT.rotation = playerRotNext;
            RefreshInteract();
            UpdatePickups();
            // v0.6.18 audit: win line checked position
            // only; with the exit door openable in the
            // scene version, walking out with zero
            // books won the game. Escape needs the
            // full deposit; short of it the passage
            // just leads back in, no narration.
            // v0.6.76 user: no empty room behind
            // the door -- stepping through the
            // doorway (door face z=-36.4, win at
            // -37.0, black backdrop seals the
            // view at -37.55) settles the run at
            // once. Short of 8 books the door is
            // locked dead and cannot be opened.
            // v0.6.98: tested before the encounter
            // update (see WinReached) so crossing
            // the line cannot be pre-empted by a
            // same-frame stare/proximity death.
            if (WinReached(deposited,
                    playerT.position.z,
                    playerT.position.x))
            {
                Win();
                return;
            }
            UpdateLookBack(dt);
            // v0.6.56 audit: Die inside
            // UpdateLookBack flips state to Dead;
            // the sigh timer still ran that frame
            // and a due sigh sounded over the
            // death fade. Nothing below runs once
            // the run has ended.
            if (state != State.Playing) return;
            UpdateChildSigh(dt);
        }

        // v0.1.1: gen-1 (Inside, Still) current touch logic,
        // ported after reading unity-trial Game.cs HandleTouch /
        // ApplyLookDelta. Old problems and their gen-1 fixes:
        //  - look used position-minus-last, which jumped whenever
        //    a finger was added/removed -> per-finger
        //    deltaPosition, clamped and lightly smoothed.
        //  - a look finger could start on the left half once the
        //    joystick finger was down -> strict side split, a
        //    finger keeps its role until it lifts.
        //  - button zones were a hand-drawn rectangle guess ->
        //    EventSystem.IsPointerOverGameObject(fingerId).
        //  - no dead zone -> 0.12 dead zone, radius 0.14*height.
        //  - mouse look ran while fingers were down -> never.
        // Roll is never written by input (cam Euler pitch,0,0),
        // so strafing left cannot tilt the screen.
        void ApplyLookDelta(Vector2 d, float sens,
            float dt)
        {
            if (float.IsNaN(d.x) || float.IsNaN(d.y)
                || float.IsInfinity(d.x) || float.IsInfinity(d.y))
                return;
            // v0.6.48 audit: the 70px clamp and
            // 0.55/frame smoothing were per-frame,
            // so low fps capped turning at
            // 70*fps px/s (700 at 10fps vs 4200
            // at 60) and stretched the smoothing
            // time constant ~14x from 144 to
            // 10fps. Scale the clamp by dt (70px
            // per 60fps frame, never tighter) and
            // make smoothing exponential in dt
            // (exactly 0.55 at 60fps, feel kept).
            float maxDelta = 70f * Mathf.Max(1f,
                dt * 60f);
            d = Vector2.ClampMagnitude(d, maxDelta);
            float lk = 1f - Mathf.Exp(-47.9f
                * Mathf.Max(dt, 0.0001f));
            lookSmooth = Vector2.Lerp(lookSmooth, d, lk);
            yaw = Mathf.Repeat(
                yaw + lookSmooth.x * sens + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(
                pitch - lookSmooth.y * sens, -75f, 75f);
        }

        // v0.6.3 input self-heal (user: on entering
        // the game nothing slid and buttons did not
        // react until he tapped the view once):
        // IsPointerOverGameObject(fingerId) can carry
        // a stale menu verdict into the first gameplay
        // touch, and a finger that began during the
        // PLAY fade was never registered. Button
        // verdict now comes from a real raycast that
        // only counts actual Buttons / the gear, and
        // an unregistered sliding finger is adopted
        // by side below.
        readonly System.Collections.Generic.List<
            UnityEngine.EventSystems.RaycastResult>
            uiHits = new System.Collections.Generic
                .List<UnityEngine.EventSystems
                    .RaycastResult>();
        UnityEngine.EventSystems.PointerEventData
            uiPed; // v0.6.108 reused, see below
        bool TouchOverButton(Touch t)
        {
            if (EventSystem.current == null) return false;
            // v0.6.108 audit: a held third finger
            // re-ran this every frame (adoptable
            // path), allocating a PointerEventData
            // at 144Hz in gameplay; uiHits was
            // already reused, reuse the event too
            if (uiPed == null)
                uiPed = new UnityEngine.EventSystems
                    .PointerEventData(
                        EventSystem.current);
            var ped = uiPed;
            ped.position = t.position;
            uiHits.Clear();
            EventSystem.current.RaycastAll(ped, uiHits);
            for (int i = 0; i < uiHits.Count; i++)
            {
                var go = uiHits[i].gameObject;
                if (go == null) continue;
                if (go.GetComponentInParent<
                        UnityEngine.UI.Button>() != null)
                    return true;
                if (go.name == "Gear") return true;
            }
            return false;
        }

        // v0.6.8 audit: HandleInput only runs while
        // Playing unpaused, so a finger lifted during
        // pause/menu/end never got its Ended handled:
        // stale joyTouchId/joyRaw walked the player on
        // resume and a stale lookTouchId blocked every
        // new look finger. Clear on every state swap;
        // fingers still down are ignored until lift.
        void ClearTouchState(bool heldAreUi = true)
        {
            joyTouchId = -1; lookTouchId = -1;
            joyRaw = Vector2.zero; joyVec = Vector2.zero;
            joyKnobVec = Vector2.zero;
            lookSmooth = Vector2.zero; mouseLook = false;
            uiTouchIds.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                var ht = Input.GetTouch(i);
                // v0.6.20 audit: at game start only a
                // finger actually on a button (the PLAY
                // finger) stays UI; a finger pressed
                // during the PLAY fade must remain
                // adoptable (v0.6.3), registering every
                // held finger re-broke that fix
                if (heldAreUi || TouchOverButton(ht))
                    uiTouchIds.Add(ht.fingerId);
            }
            if (joyKnob != null)
                joyKnob.rectTransform.anchoredPosition =
                    new Vector2(278f, 278f);
            RestJoyVisual(joyBase, joyKnob); // v0.6.87
        }

        void HandleInput(float dt)
        {
            for (int ti = 0; ti < Input.touchCount; ti++)
            {
                var t = Input.GetTouch(ti);
                // v0.6.11 audit: TouchOverButton allocs
                // PointerEventData + RaycastAll; it was
                // run for every finger every frame, but
                // overUI only matters on Began and when
                // adopting an unregistered finger.
                bool adoptable =
                    (t.phase == TouchPhase.Moved
                        || t.phase
                            == TouchPhase.Stationary)
                    && t.fingerId != joyTouchId
                    && t.fingerId != lookTouchId
                    && !uiTouchIds.Contains(t.fingerId);
                bool overUI =
                    (t.phase == TouchPhase.Began
                        || adoptable)
                    && TouchOverButton(t);
                switch (t.phase)
                {
                    case TouchPhase.Began:
                        if (overUI)
                        {
                            // v0.6.8 sliding off the
                            // button must not turn this
                            // finger into joy/look
                            uiTouchIds.Add(t.fingerId);
                            break;
                        }
                        uiTouchIds.Remove(t.fingerId);
                        if (t.position.x < Screen.width * 0.45f
                            && joyTouchId < 0)
                        {
                            joyTouchId = t.fingerId;
                            // fixed joystick centre (bottom-left
                            // 278,278 in 1920x1080 canvas units)
                            float uiScale = Screen.height / 1080f;
                            joyOrigin = new Vector2(
                                278f * uiScale, 278f * uiScale);
                            joyRaw = Vector2.zero;
                            ShowJoyVisual(joyBase,
                                joyKnob); // v0.6.86
                        }
                        else if (t.position.x
                                >= Screen.width * 0.45f
                            && lookTouchId < 0)
                        {
                            lookTouchId = t.fingerId;
                            lookSmooth = Vector2.zero;
                        }
                        else
                        {
                            // v0.6.53 audit: this side's
                            // role is already owned; the
                            // finger used to stay
                            // unregistered and was adopted
                            // the frame the owner lifted,
                            // joyRaw jumping to wherever
                            // it happened to rest (full
                            // backward-left from the
                            // corner). Dead until lift,
                            // like a button finger.
                            uiTouchIds.Add(t.fingerId);
                        }
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        // v0.6.3 adopt a finger that began
                        // during the fade/menu so sliding
                        // works immediately, no first tap
                        if (t.fingerId != joyTouchId
                            && t.fingerId != lookTouchId
                            && !uiTouchIds.Contains(
                                t.fingerId))
                        {
                            // v0.6.89: occupied role
                            // or over a button is
                            // dead until lift, same
                            // as the Began path
                            int verdict = AdoptVerdict(
                                t.position.x
                                    < Screen.width * 0.45f,
                                joyTouchId < 0,
                                lookTouchId < 0,
                                overUI);
                            if (verdict == 2)
                                uiTouchIds.Add(
                                    t.fingerId);
                            else if (verdict == 0)
                            {
                                joyTouchId = t.fingerId;
                                float uiScale2 =
                                    Screen.height / 1080f;
                                joyOrigin = new Vector2(
                                    278f * uiScale2,
                                    278f * uiScale2);
                                joyRaw = Vector2.zero;
                                // v0.6.86: adopted
                                // finger gets the
                                // pressed visual too
                                ShowJoyVisual(joyBase,
                                    joyKnob);
                            }
                            else if (verdict == 1)
                            {
                                lookTouchId = t.fingerId;
                                lookSmooth = Vector2.zero;
                            }
                        }
                        if (t.fingerId == joyTouchId)
                        {
                            // v0.6.53 audit: origin was
                            // captured in pixels at Began;
                            // a split-screen / fold /
                            // display-size change moved
                            // the canvas joystick but not
                            // the origin, skewing joyRaw
                            // until re-press. Recompute
                            // from the current height
                            // (radius already was).
                            float uiScale3 =
                                Screen.height / 1080f;
                            joyOrigin = new Vector2(
                                278f * uiScale3,
                                278f * uiScale3);
                            Vector2 d = t.position - joyOrigin;
                            float radius = Mathf.Max(1f,
                                Screen.height * 0.14f);
                            Vector2 v = Vector2.ClampMagnitude(
                                d / radius, 1f);
                            // heavy damped feel (user 00:51):
                            // dead zone 0.13 remapped, then
                            // response curve pow 1.5
                            float mag = v.magnitude;
                            if (mag < 0.13f) joyRaw = Vector2.zero;
                            else
                            {
                                float remapped = Mathf.Clamp01(
                                    (mag - 0.13f) / 0.87f);
                                joyRaw = v / mag
                                    * Mathf.Pow(remapped, 1.5f);
                            }
                        }
                        else if (t.fingerId == lookTouchId)
                            ApplyLookDelta(t.deltaPosition, 0.16f, dt);
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        uiTouchIds.Remove(t.fingerId);
                        if (t.fingerId == joyTouchId)
                        {
                            joyTouchId = -1;
                            joyRaw = Vector2.zero;
                            // knob springs back damped (below),
                            // not instant; visuals hide once home
                            RestJoyVisual(joyBase,
                                joyKnob); // v0.6.87
                        }
                        if (t.fingerId == lookTouchId)
                        {
                            lookTouchId = -1;
                            lookSmooth = Vector2.zero;
                        }
                        break;
                }
            }
            // frame-rate-independent exponential smoothing,
            // sharpness 8.5 starting / 11 stopping (heavy,
            // damped; sensitive would be ~14)
            Vector2 target = joyTouchId >= 0
                ? joyRaw : Vector2.zero;
            // v0.6.103: snap to the held vector
            // (see JoyVecNext); rates unchanged
            joyVec = JoyVecNext(joyVec, target, dt);
            // knob visual follows the smoothed value with a
            // little extra lag
            // v0.6.100: snap + change-only write
            // (see KnobVecNext)
            joyKnobVec = KnobVecNext(
                joyKnobVec, joyVec, dt);
            if (joyKnob != null)
            {
                Vector2 knobPos = new Vector2(
                    278f, 278f) + joyKnobVec * 58f;
                if (joyKnob.rectTransform
                        .anchoredPosition != knobPos)
                    joyKnob.rectTransform
                        .anchoredPosition = knobPos;
            }
            // desktop fallback: never while any finger is down
            if (Input.touchCount > 0) mouseLook = false;
            else
            {
                if (Input.GetMouseButtonDown(0)
                    && Input.mousePosition.x
                        > Screen.width * 0.45f
                    && (EventSystem.current == null
                        || !EventSystem.current
                            .IsPointerOverGameObject()))
                {
                    mouseLook = true;
                    mouseLast = Input.mousePosition;
                    lookSmooth = Vector2.zero;
                }
                if (Input.GetMouseButtonUp(0)) mouseLook = false;
                if (mouseLook && Input.GetMouseButton(0))
                {
                    Vector2 d = (Vector2)Input.mousePosition
                        - mouseLast;
                    mouseLast = Input.mousePosition;
                    ApplyLookDelta(d, 0.18f, dt);
                }
            }
            if (Input.GetKeyDown(KeyCode.E)) OnInteract();
            if (Input.GetKeyDown(KeyCode.F)) ToggleFlash();
        }

        void MovePlayer(float dt)
        {
            // v0.6.119: no controller/camera,
            // no movement (stage failed soft)
            if (!PlayerStageReady(playerT != null,
                    camT != null, cc != null))
                return;
            Vector2 move = joyVec;
            move.x += Input.GetAxisRaw("Horizontal");
            move.y += Input.GetAxisRaw("Vertical");
            move = Vector2.ClampMagnitude(move, 1f);
            // gen-1 v2.11/v2.74: joystick fully forward =
            // sprint, forward-only (no backward/strafe sprint)
            // v0.6.16 audit: move.y>=0.98 made desktop
            // W alone sprint; joystick full-forward is
            // already covered by joyRaw above
            bool sprint = (joyTouchId >= 0 && joyRaw.y > 0.92f)
                || (Input.GetKey(KeyCode.LeftShift)
                    && move.y > 0.5f);
            float speed = sprint ? 3.5f : 2.7f; // v0.6.3 sprint 4.7->3.5 (user: too fast), walk unchanged
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f)
                * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f)
                * Vector3.right;
            Vector3 wish = (fwd * move.y + right * move.x) * speed;
            // v0.6.26 audit: fall speed was unbounded;
            // flat floor keeps velY at -1, the clamp
            // only stops a long airborne spell from
            // stepping through the floor in one Move
            velY = cc.isGrounded ? -1f
                : Mathf.Max(velY - 18f * dt, -10f);
            wish.y = velY;
            // v0.6.16 audit: planar from actual
            // displacement, not wish speed; pushing
            // into a wall/closed door used to step,
            // bob and drain exertion standing still
            Vector3 beforeMove = playerT.position;
            // v0.6.26 audit: one cc.Move per frame at
            // the 0.333s dt cap steps 1.17m sprinting,
            // more than wall 0.25 + capsule 0.64 and
            // door panel 0.08 + 0.64, so very low fps
            // could tunnel walls/closed doors. Substep
            // to <=0.08m; 60fps sprint (0.058m) is
            // still a single step, unchanged.
            Vector3 stepVec = wish * dt;
            int subSteps = Mathf.Clamp(
                Mathf.CeilToInt(stepVec.magnitude / 0.08f),
                1, 24);
            Vector3 subVec = stepVec / subSteps;
            for (int si = 0; si < subSteps; si++)
                cc.Move(subVec);
            Vector3 movedBy = playerT.position - beforeMove;
            float planar = dt > 0f
                ? new Vector2(movedBy.x, movedBy.z).magnitude / dt
                : 0f;
            movePlanar = planar; moveSprint = sprint;
            // v0.3.2 sprint stop: panting swell scaled
            // by how spent he is, then settles
            bool sprintingNow = sprint && planar > 0.4f;
            if (wasSprinting && !sprintingNow
                && planar <= 0.4f && exertion > 0.35f)
                pantK = Mathf.Clamp01(exertion);
            wasSprinting = sprintingNow;
            // v0.1.8 exertion drives breath volume/pitch
            exertion = Mathf.Clamp01(exertion + dt
                * (sprint && planar > 0.4f ? 0.22f
                    : planar > 0.4f ? -0.05f : -0.09f));
            if (planar > 0.4f && cc.isGrounded)
            {
                stepAcc += planar * dt;
                float stride = sprint ? 2.25f : 2.0f;
                if (stepAcc >= stride)
                {
                    // v0.6.48 audit: zeroing threw
                    // away the overshoot, so the
                    // real stride rounded up to a
                    // whole frame-step (10fps sprint
                    // 2.45m vs the nominal 2.25m,
                    // steps ~9% sparse). Carry it.
                    stepAcc -= stride;
                    if (!StepAudioReady(
                            stepClips != null
                                ? stepClips.Length : 0,
                            stepSrc != null))
                        goto StepDone; // v0.6.116
                    int idx = UnityEngine.Random.Range(
                        0, stepClips.Length);
                    if (idx == lastStep)
                        idx = (idx + 1) % stepClips.Length;
                    lastStep = idx;
                    var clip = stepClips[idx];
                    if (clip != null) // v0.6.44 footsteps on
                    {
                        // v0.6.136 audit: puddle scan
                        // removed (empty list since
                        // v0.6.3; wet/steppedIn were
                        // constant false). Stone
                        // floor step, threshold
                        // check below as before.
                        // v0.2.3 surfaces: wooden door
                        // threshold thuds woody
                        // (v0.1.6)
                        bool thresh = false;
                        foreach (var dr in doors)
                        {
                            float dx = dr.pos.x
                                - playerT.position.x;
                            float dz = dr.pos.z
                                - playerT.position.z;
                            if (dx * dx + dz * dz
                                < 0.64f)
                            { thresh = true; break; }
                        }
                        if (stepLP != null)
                            stepLP.cutoffFrequency = thresh
                                ? 1100f : 16000f;
                        stepSrc.pitch = thresh
                            ? UnityEngine.Random.Range(
                                0.62f, 0.72f)
                            : UnityEngine.Random.Range(
                                0.9f, 1.08f);
                        float stepVol = (sprint ? 0.55f
                            : 0.42f)
                            * (thresh ? 1.1f : 1f);
                        if (SilentOneShotAllowed(
                                sfxVol))
                            stepSrc.PlayOneShot(
                                clip, stepVol);
                        // v0.4.2 step echo (long corridors
                        // only; rooms stay dry)
                        // v0.5.0 audit: base includes
                        // the 0.5 source volume, echo
                        // lands at ~16% of the step
                        ScheduleEcho(clip,
                            playerT.position,
                            stepVol * 0.5f,
                            stepSrc.pitch);
                        // v0.3.2 cloth rustle synced to
                        // the step, alternating pitch by
                        // foot, far under the step itself
                        if (DormantOneShotAllowed(
                                OnlyDoorFlashAudio)
                            && bodySrc != null
                            && creakWoodClip != null)
                        {
                            bodySrc.pitch =
                                (idx % 2 == 0 ? 1.55f
                                    : 1.75f)
                                * UnityEngine.Random
                                    .Range(0.92f, 1.08f);
                            bodySrc.PlayOneShot(
                                creakWoodClip,
                                sprint ? 0.075f : 0.045f);
                        }
                        // v0.6.130: grate metallic ring
                        // removed with drainPts (never
                        // fired; Random inside it was
                        // never consumed either)
                    }
                }
            }
            StepDone:; // v0.6.116
            // gentle head bob (v0.6.16 audit: phase
            // accumulates and amplitude eases; the old
            // Sin(Time.time*freq) snapped camera y on
            // walk/sprint switch and at the 0.4 gate)
            // v0.6.55 audit: unwrapped phase lost
            // float precision over hours of walking
            // (camera/torch bob quantized); 4pi is
            // the joint period of sin(ph)/sin(ph/2)
            bobPhase = Mathf.Repeat(bobPhase
                + dt * (sprint ? 11f : 8.5f),
                Mathf.PI * 4f);
            bobAmp = Mathf.MoveTowards(bobAmp,
                planar > 0.4f ? 0.022f : 0f, dt * 0.09f);
            var camPosNext = new Vector3(0f,
                1.62f + Mathf.Sin(bobPhase)
                    * bobAmp, 0f);
            if (VecNeedsWrite(camT.localPosition,
                    camPosNext))
                camT.localPosition = camPosNext;
        }

        // ---------- look-back encounter ----------
        // v0.6.9 audit: leaving mid-encounter (pause ->
        // menu, or menu -> new run) must not carry the
        // veins / lbActive into the menu or next run
        void ClearEncounterState()
        {
            lbActive = false;
            lbSeen = false;
            lbStare = 0f;
            lbAge = 0f;
            lbSide = 0f;
            lbStung = false;
            lbFade = -1f;
            lbSeenAt = -1f; lbScreamAt = -1f;
            lbRetryUntil = 0f; lbTwPhase = 0f; // v0.6.51
            lbLocking = false; lbLockT = 0f; // v0.6.60
            lbAwaySpeed = 0f; // v0.6.104
            lbLosLostT = 0f; lbUnseenLosT = 0f; lbRepos = 0;
            lbReposRetryAt = 0f; // v0.6.70
            veinFadeK = 0f;
            flashSputterUntil = 0f;
            musicDuckUntil = 0f;
            // v0.6.49 audit: the post-escape music
            // gap was not cleared here, so pause ->
            // menu after an escape kept the menu bed
            // near-silent for up to ~2.6s
            musicGapUntil = 0f;
            if (cam != null) cam.fieldOfView = 72f;
            if (veinRoot != null) veinRoot.SetActive(false);
            if (screamSrc != null) screamSrc.Stop();
            if (stingerSrc != null) stingerSrc.Stop();
        }

        void EndEncounter()
        {
            bool wasSeen = lbSeen; // v0.6.38
            lbActive = false;
            lbSeen = false;
            lbStare = 0f;
            lbAge = 0f;
            lbSide = 0f;
            lbStung = false;
            // v0.6.38 escape: blood withdraws in 0.3s
            // (fade driven in Update), FOV/dispersion
            // ease back, music returns after the gap
            if (wasSeen && veinRoot != null
                && veinRoot.activeSelf)
                // v0.6.88: fade from current pulse
                // alpha, never jump brighter first
                veinFadeK = veinImgs != null
                    && veinImgs.Length > 0
                    && veinImgs[0] != null
                    ? VeinFadeStart(
                        veinImgs[0].color.a)
                    : 1f;
            else if (veinRoot != null)
                veinRoot.SetActive(false);
            lbSeenAt = -1f; lbScreamAt = -1f;
            // v0.6.46 audit: sputter runs for the
            // seen encounter only; escape left it
            // dipping the lamp for up to ~2s after
            // she was gone (ghost-off path cleared
            // it since v0.3.0, escape did not).
            // Die() does not come through here, so
            // the death fade keeps its sputter.
            flashSputterUntil = 0f;
            if (ghostT != null) ghostT.gameObject.SetActive(false);
            // step-wise: each deposited book shortens the
            // gap (8 books: down to ~0.35x at the end)
            float scale = Mathf.Max(0.35f, 1f - 0.09f * deposited);
            lbNextAt = Time.time
                + UnityEngine.Random.Range(13f, 24f) * scale; // v0.6.36 user: slightly more often
            lbGapStart = Time.time; // v0.6.51
            lbRetryUntil = 0f;
            lbLocking = false; lbLockT = 0f; // v0.6.60
            lbAwaySpeed = 0f; // v0.6.104
            lbLosLostT = 0f; lbUnseenLosT = 0f; lbRepos = 0;
            lbReposRetryAt = 0f; // v0.6.70
        }

        // v0.6.80: occlusion rays to her face /
        // spawn point stop this far short of the
        // axis (see the los check); proximity
        // end/death only counts with line of
        // sight. Static so Smoke can assert the
        // decision table by reflection.
        static float LosRayLength(float dist)
        {
            return Mathf.Max(0f, dist - 0.15f);
        }
        static bool ProximityEnds(float dist, bool los)
        {
            return los && dist < 0.85f;
        }
        // v0.6.107 audit: the forced lock-on
        // suspends escape checks until the
        // crosshair lands (stare, fast swipe,
        // side timer and los-loss all wait),
        // but the two range checks above the
        // lock branch did not. Seen at ~10.9m
        // while sprinting away, crossing 11m
        // during the whip ended the encounter
        // mid-lock: she vanished in plain
        // sight with the view still being
        // yanked onto her. Seen close while
        // sprinting toward her (spawn can be
        // 1.2m out), joystick momentum alone
        // covers the 0.35m to the proximity
        // line inside the lock window, so
        // the player died with escape still
        // suspended and no input able to
        // save the run. Both range verdicts
        // now wait for the lock like every
        // other escape/death check; the
        // frame the lock lands they apply
        // exactly as before (11m / 0.85m /
        // los values unchanged), and the
        // unseen paths (never locking) are
        // untouched.
        static bool RangeEscapeEnds(float dist,
            bool locking)
        {
            return dist > 11f && !locking;
        }
        static bool ProximityDeathEnds(float dist,
            bool los, bool locking)
        {
            return ProximityEnds(dist, los)
                && !locking;
        }

        // v0.6.82: twitch amplitude ramp after
        // she is seen (see the twitch block).
        // Static so Smoke can assert the table.
        static float TwitchSeenK(bool seen,
            float seenAt, float now)
        {
            if (!seen) return 0f;
            if (seenAt <= 0f) return 1f;
            return Mathf.Clamp01(
                (now - seenAt) / 0.12f);
        }

        void UpdateLookBack(float dt)
        {
            // v0.6.26 audit: raw dt let one 0.333s
            // hitch frame eat 15% of the 2.2s stare
            // budget while turnRate (angle/dt) was
            // diluted and swipeSpeed decayed to 13.5%,
            // so a fast escape swipe during a hitch
            // could not register. Clamp the encounter
            // clock to 0.1s; >=10fps unchanged.
            dt = Mathf.Min(dt, 0.1f);
            // v0.6.68 audit: the scream escape fade
            // (lbFade) moved to the main Update --
            // it only ran here, so winning while
            // she was seen left the scream at full
            // volume over the white fade / end
            // screen (UpdateLookBack stops at Won)
            if (!ghostEnabled)
            {
                if (lbActive) EndEncounter();
                prevYaw = yaw; prevPitch = pitch;
                return;
            }
            float yawRateSigned = dt > 0f
                ? Mathf.DeltaAngle(prevYaw, yaw) / dt
                : 0f; // v0.6.104 signed, see AwayRate
            float turnRate = Mathf.Abs(yawRateSigned);
            // v0.6.64 audit: adsorption pulls yaw
            // and pitch and the stare angle is 3D,
            // but fast-swipe speed measured yaw
            // only. Flicking up to the -75 pitch
            // clamp left the angle at ~67-72deg
            // (<75), inside the stare branch:
            // lbSide reset every frame, stare
            // counted at 0.45x and full pitch pull
            // dragged back, stare death in ~4.9s
            // looking at the ceiling, while the
            // same flick down (~78-83deg) escaped
            // via the side timer. Fast swipe now
            // takes the faster of the two axes;
            // the spawn turning trigger below
            // still reads yaw turnRate only.
            float pitchRateSigned = dt > 0f
                ? (pitch - prevPitch) / dt : 0f;
            // v0.6.104: the unsigned swipeSpeed
            // decay lived here; escape/pull now
            // read lbAwaySpeed (signed, below)
            prevYaw = yaw; prevPitch = pitch;

            if (!lbActive)
            {
                // v0.6.51 audit: the turning early
                // window (6+books s) outgrew the
                // book-shrunk gap (min 0.35x): from
                // 6 books the window opened before
                // the gap even started, so escaping
                // and turning spawned her again with
                // zero gap (5 books 64%, 4 books
                // 24%). Turning may now pull her at
                // most to the gap's midpoint. The
                // spawn-fail retry gate also binds
                // turning: before, a player turning
                // in a corner retried 10 sphere+ray
                // casts every frame instead of
                // waiting out the 1.5s pity retry.
                bool due = Time.time >= lbNextAt;
                bool turning = turnRate > 55f
                    && Time.time >= lbNextAt - (6f + deposited)
                    && Time.time >= lbGapStart
                        + 0.5f * (lbNextAt - lbGapStart);
                if ((due || turning)
                    && Time.time >= lbRetryUntil
                    && Time.time - playStart > 8f)
                    SpawnBehind();
                return;
            }

            // v0.6.119: encounter without her
            // transform or the camera cannot
            // run; end it instead of throwing
            // every frame before sigh/win paths
            if (ghostT == null || cam == null
                || camT == null || playerT == null)
            {
                EndEncounter();
                return;
            }
            Vector3 p = playerT.position;
            Vector3 toP = p - ghostT.position; toP.y = 0f;
            if (toP.sqrMagnitude > 0.01f)
            {
                // v0.6.146: change-only (standing
                // still after the glide the facing
                // is constant, was dirtied 144Hz)
                var ghostRotNext =
                    Quaternion.LookRotation(
                        toP.normalized, Vector3.up);
                if (QuatNeedsWrite(
                        ghostT.rotation, ghostRotNext))
                    ghostT.rotation = ghostRotNext;
            }
            // v0.6.38 user: gen-1 head twitch, not a
            // dead static tilt. Head snaps left/right
            // ~2Hz with a sharp waveform, leans
            // forward at each extreme, body twists
            // and breathes; no bones in the model, so
            // whole-body procedural motion (head,
            // torso and arms move as one living mass)
            if (ghostModel != null)
            {
                // v0.6.51 audit: phase was
                // Time.time * (seen ? 13 : 7), so
                // the seen frame jumped the phase
                // to an unrelated value and head
                // roll/lean/twist snapped by a
                // median ~15deg (max ~34deg) on
                // the jumpscare frame itself.
                // Accumulate instead; rates and
                // amplitudes unchanged.
                // v0.6.55 wrap: 40pi is the joint
                // period of sin(x)/sin(2.7x)/sin(x/2)
                // v0.6.82 audit (L-G1): v0.6.51 made
                // the phase continuous, but the
                // amplitudes still switched binary
                // on lbSeen -- roll snap*5->*13,
                // lean 2->4+7|sin|, twist *5->*12
                // and the phase rate 7->13 all in
                // the first seen frame (median
                // ~9.8deg combined one-frame pose
                // snap). Ramp every amplitude and
                // the rate over 0.12s after she is
                // seen: a held beat, then the full
                // v0.6.38 twitch, value-identical
                // after the ramp. Lock-on, scream,
                // veins and stare timing untouched.
                float seenK = TwitchSeenK(lbSeen,
                    lbSeenAt, Time.time);
                lbTwPhase = Mathf.Repeat(lbTwPhase
                    + dt * Mathf.Lerp(7f, 13f, seenK),
                    Mathf.PI * 40f);
                float tw = lbTwPhase;
                float snap = Mathf.Sin(tw)
                    + 0.45f * Mathf.Sin(tw * 2.7f);
                float roll = snap
                    * Mathf.Lerp(5f, 13f, seenK);
                float lean = Mathf.Lerp(2f,
                    4f + 7f * Mathf.Abs(Mathf.Sin(tw)),
                    seenK);
                float twist = Mathf.Sin(tw * 0.5f)
                    * Mathf.Lerp(5f, 12f, seenK);
                ghostModel.localRotation =
                    Quaternion.Euler(lean,
                        ghostYawOffset + twist, roll);
                float br = 1f + 0.015f
                    * Mathf.Sin(slowPhase * 2.2f);
                ghostModel.localScale = new Vector3(
                    ghostBaseScale.x,
                    ghostBaseScale.y * br,
                    ghostBaseScale.z);
            }

            Vector3 face = ghostT.position + Vector3.up * 1.75f;
            // v0.6.57 audit: scream source was placed
            // once on the seen frame; her 0.3m glide
            // and player movement then split the
            // voice from the face. Follow while seen
            // (escape fade tail stays where she was).
            // v0.6.146: change-only (face is
            // constant once the glide ends;
            // player movement never moves it)
            if (lbSeen && screamSrc != null
                && VecNeedsWrite(
                    screamSrc.transform.position,
                    face))
                screamSrc.transform.position = face;
            Vector3 toG = face - camT.position;
            float ang = Vector3.Angle(camT.forward, toG);
            float dist = toG.magnitude;
            lbAge += dt;
            // v0.6.80 audit: the los ray stopped
            // 0.45m short of her face, so a closed
            // door/wall within that band in front
            // of her was invisible to the check --
            // closing a door on her at close range
            // left los true through the panel and
            // the stare kept counting to death
            // against a shut door. She has no
            // collider and spawn clearance keeps
            // walls >=0.45m behind her axis, so
            // stopping 0.15m short still cannot
            // hit the wall behind her.
            bool los = !Physics.Raycast(camT.position,
                toG.normalized, LosRayLength(dist), ~0,
                QueryTriggerInteraction.Ignore);
            // v0.6.104: away-only swipe speed
            // (see AwayRate). prevYaw/prevPitch
            // are synced after lock/adsorption,
            // so the signed rates above are the
            // player's own turning. Locking
            // suspends escape, so it also holds
            // the away speed at zero.
            float awayNow = 0f;
            float towardNow = 0f; // v0.6.104
            if (lbSeen && !lbLocking)
            {
                float awayYawTo = Mathf.DeltaAngle(
                    yaw, Mathf.Atan2(toG.x, toG.z)
                        * Mathf.Rad2Deg);
                float awayPitchTo =
                    -Mathf.Atan2(toG.y,
                        new Vector2(toG.x, toG.z)
                            .magnitude)
                        * Mathf.Rad2Deg - pitch;
                awayNow = AwayRate(yawRateSigned,
                    pitchRateSigned, awayYawTo,
                    awayPitchTo);
                towardNow = TowardRate(
                    yawRateSigned, pitchRateSigned,
                    awayYawTo, awayPitchTo);
                // v0.6.113: reversal toward her
                // drops the decaying peak (see
                // AwaySpeedNext)
                lbAwaySpeed = AwaySpeedNext(
                    lbAwaySpeed, awayNow,
                    towardNow, dt);
            }
            else lbAwaySpeed = 0f;
            Vector3 vp = cam.WorldToViewportPoint(face);
            // v0.6.60 user feedback: the old +-8%
            // viewport margin counted her seen with
            // her face still off-screen -- blood
            // veins and scream fired, she was never
            // actually visible. Seen now requires
            // the face truly inside the frame.
            bool onScreen = vp.z > 0f
                && vp.x > 0.03f && vp.x < 0.97f
                && vp.y > 0.03f && vp.y < 0.97f;

            if (!lbSeen && SeenAdmitted(
                    onScreen, los, dist))
            {
                lbSeen = true;
                lbSeenAt = Time.time;
                lbSpawnPos = ghostT.position;
                // v0.6.51 audit: freeze the glide
                // direction and total here (below)
                {
                    Vector3 toMe0 = p - lbSpawnPos;
                    toMe0.y = 0f;
                    float d00 = toMe0.magnitude;
                    lbGlideDir = d00 > 0.01f
                        ? toMe0 / d00 : Vector3.zero;
                    lbGlideMax = Mathf.Min(0.3f,
                        Mathf.Max(0f, d00 - 0.95f));
                    lbGlideAdv = 0f;
                }
                veinFadeK = 1f;
                lbBeatPhase = 0f; // v0.6.99
                lbAwaySpeed = 0f; // v0.6.104
                if (veinRoot != null)
                    veinRoot.SetActive(true);
                // v0.6.116 audit: unguarded
                // veinImgs threw on the seen
                // frame before lock-on / scream
                // were armed, and lbSeen was
                // already true so the block
                // never re-ran -- stare death
                // with no lock and no scream.
                if (veinImgs != null)
                    foreach (var img in veinImgs)
                        if (img != null)
                            img.color = new Color(
                                0.72f, 0.03f, 0.03f,
                                0.92f);
                if (!lbStung)
                {
                    lbStung = true;
                    PlaySfx(thudClip, 1f); // Qvantor CC0, once
                }
                // v0.6.60 user: forced lock-on first
                // (Landrina-style), normal adsorption
                // after. v0.6.61 user: the 0.65s hit
                // plays the instant the pull starts,
                // and again the moment the crosshair
                // lands on her (below); it may overlap
                // her scream.
                lbLocking = true;
                lbLockT = 0f;
                lbLockStartAng = ang; // v0.6.64
                lbLosLostT = 0f;
                if (stingerSrc != null
                    && stingerClip != null)
                {
                    stingerSrc.Stop();
                    stingerSrc.volume = 0.9f * sfxVol;
                    stingerSrc.pitch = 1f;
                    if (SilentOneShotAllowed(sfxVol))
                        stingerSrc.Play();
                }
                flashSputterUntil = Time.time + 2.6f; // v0.6.38 whole seen encounter, 85% bright
                musicDuckUntil = Time.time + 2.2f;
                // v0.6.84 audit: this was the one
                // screamSrc dereference without a
                // null guard (Die/Win/PlayNextScream
                // all guard, v0.6.56); a failed
                // BuildAudio stage threw here and
                // lbScreamAt below never got set
                if (screamSrc != null)
                {
                    screamSrc.transform.position = face;
                    // v0.6.34 Breviceps scream, three
                    // start segments rotated within
                    // the run so repeats never sound
                    // identical
                    screamSrc.pitch = 1f;
                    screamSrc.volume = sfxVol;
                }
                screamGainK = 1f; // v0.6.57
                lbFade = -1f;
                // v0.6.60 scream after the lock whip
                // (stinger covers the lock itself;
                // the two stay separate sounds)
                lbScreamAt = Time.time + 0.3f;
            }
            if (lbScreamAt > 0f && Time.time >= lbScreamAt)
            {
                lbScreamAt = -1f;
                if (lbSeen) PlayNextScream();
            }
            if (lbSeen && lbSeenAt > 0f)
            {
                // v0.6.38 she glides ~0.3m closer over
                // the first second, feet still, never
                // closer than 0.95m: pressure without
                // a teleport
                float ak = Mathf.Clamp01(
                    (Time.time - lbSeenAt) / 1f);
                // v0.6.51 audit: direction and cap
                // were recomputed from the player's
                // current position every frame, so
                // strafing orbited her around the
                // spawn point (into side walls) and
                // walking at her made her retreat
                // to hold 0.95m. Glide is now the
                // frozen vector from the seen frame,
                // monotonic, and a candidate that
                // fails the not-in-wall sphere
                // leaves her where she stands.
                float adv = GlideAdvance(
                    lbGlideAdv,
                    Mathf.Min(0.3f * ak,
                        lbGlideMax), dt); // v0.6.99
                if (adv > lbGlideAdv)
                {
                    Vector3 cand = lbSpawnPos
                        + lbGlideDir * adv;
                    // v0.6.93: all three clearance
                    // spheres, skirt included (was
                    // waist + head only, skirt could
                    // glide through a wall corner)
                    if (GhostPosClear(cand))
                    {
                        ghostT.position = cand;
                        lbGlideAdv = adv;
                    }
                }
                // v0.6.38 blood creeps inward as the
                // stare deepens + heartbeat pulse
                // (~1.1s a beat, faster the longer)
                float creep = Mathf.Clamp01(
                    lbStare / 2.2f);
                float beatHz = 0.9f + creep * 0.9f;
                lbBeatPhase = Mathf.Repeat(
                    lbBeatPhase
                    + dt * beatHz * 6.2831853f,
                    6.2831853f); // v0.6.99
                float pulse = VeinPulse(lbBeatPhase);
                for (int i = 0; veinImgs != null
                    && i < veinImgs.Length; i++)
                {
                    var img = veinImgs[i];
                    if (img == null) continue;
                    // v0.6.146: change-only (size
                    // follows creep/stare only, so
                    // it is constant through the
                    // forced lock and side timer;
                    // colour pulse still writes
                    // every frame it changes)
                    var veinColNext = new Color(
                        0.72f, 0.03f, 0.03f,
                        0.92f * pulse);
                    if (ColorNeedsWrite(
                            img.color, veinColNext))
                        img.color = veinColNext;
                    var veinSizeNext =
                        VeinSize(i, creep);
                    if (img.rectTransform.sizeDelta
                            != veinSizeNext)
                        img.rectTransform.sizeDelta =
                            veinSizeNext;
                }
            }
            if (!lbSeen && ProximityEnds(dist, los))
            {
                // backed into her unseen: she was never there
                // v0.6.80: only with line of sight --
                // a wall/closed door between at
                // <0.85m is not backing into her;
                // the unseen reposition/expiry
                // paths below govern instead
                EndEncounter();
                return;
            }
            // v0.6.60 user feedback: searching a
            // room, she spawned behind deeper in
            // the room; walking out left her walled
            // in unseen until expiry, so turning
            // out of a room almost never met her
            // (sim: los blocked 100% after exit).
            // Unseen and walled off / left behind,
            // she repositions behind the player
            // (same spawn checks, max twice), so
            // the next turn back locks onto her.
            if (!lbSeen)
            {
                lbUnseenLosT = los ? 0f
                    : lbUnseenLosT + dt;
                // v0.6.70 audit: a failed reposition
                // (player backed into a corner, every
                // behind/side candidate in a wall)
                // left the condition true, so
                // TrySpawnPos re-ran its 10 random +
                // 60 sweep candidates (sphere + ray
                // each) every frame until the 14s
                // unseen expiry -- up to ~8.5s of
                // that at full refresh. Throttle
                // retries to 2/s like the spawn-fail
                // pity gate; a first attempt is
                // still immediate.
                if (lbRepos < 2 && lbAge > 3f
                    && (lbUnseenLosT > 2.5f
                        || dist > 6.5f)
                    && Time.time >= lbReposRetryAt)
                {
                    if (!TrySpawnPos(out Vector3 repos))
                    {
                        lbReposRetryAt =
                            Time.time + 0.5f;
                    }
                    else
                    {
                    ghostT.position = repos;
                    Vector3 toP1 = p - repos;
                    toP1.y = 0f;
                    if (toP1.sqrMagnitude > 0.01f)
                        ghostT.rotation =
                            Quaternion.LookRotation(
                                toP1.normalized,
                                Vector3.up);
                    lbRepos++;
                    lbUnseenLosT = 0f;
                    lbAge = Mathf.Min(lbAge, 6f);
                    return;
                    }
                }
            }
            if ((!lbSeen && lbAge > 14f)
                || RangeEscapeEnds(dist,
                    lbLocking)) // v0.6.36 pity: unseen wait 7->14s; v0.6.107 lock waits
            {
                // v0.6.80 audit: seen far (turning
                // back after the repositions ran
                // out) then stepping past 11m was
                // the one escape path with no
                // scream fade / music gap -- her
                // scream played out at full volume
                // after she vanished. Same tail as
                // every other escape.
                if (lbSeen)
                {
                    lbFade = 0f;
                    musicGapUntil = Time.time + 2.6f;
                }
                EndEncounter();
                return;
            }
            // v0.6.60: los loss ends the encounter
            // only sustained 0.4s after the lock;
            // a door frame flicking across the
            // face ray used to end it the frame
            // after seen (blood flash, no ghost)
            if (lbSeen && !los && !lbLocking)
            {
                lbLosLostT += dt;
                if (lbLosLostT > 0.4f)
                {
                    lbFade = 0f;
                    musicGapUntil = Time.time + 2.6f;
                    EndEncounter();
                    return;
                }
            }
            else if (los) lbLosLostT = 0f;
            // v0.6.80: proximity death needs line
            // of sight too -- a door shut between
            // at <0.85m goes through the los-loss
            // escape above, not death through
            // the panel
            if (lbSeen && ProximityDeathEnds(
                    dist, los, lbLocking))
            {
                Die();
                return;
            }
            // v0.6.60 user: forced lock-on. The
            // crosshair is whipped onto her face
            // first (900deg/s, stinger playing);
            // escape checks are suspended until
            // locked, so a fast turn-back can no
            // longer satisfy the escape condition
            // the frame she appears at the edge
            // (the <0.5s blood-flash-no-ghost bug).
            // Once locked, normal adsorption and
            // fast-swipe escape below take over.
            if (lbSeen && lbLocking)
            {
                lbLockT += dt;
                float lockYaw = Mathf.Atan2(toG.x, toG.z)
                    * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw,
                    lockYaw, 900f * dt);
                float lockPitch = -Mathf.Atan2(toG.y,
                    new Vector2(toG.x, toG.z).magnitude)
                    * Mathf.Rad2Deg;
                pitch = Mathf.MoveTowards(pitch,
                    Mathf.Clamp(lockPitch, -60f, 60f),
                    900f * dt);
                prevYaw = yaw; prevPitch = pitch;
                if (ang < 6f || lbLockT > 0.35f)
                {
                    lbLocking = false;
                    // v0.6.61 user: hit again as the
                    // crosshair lands on her (skipped
                    // only when she was already centred
                    // and the start hit just fired).
                    // v0.6.64 audit: the gate was
                    // lbLockT > 0.15s, but seen needs
                    // her face in frame (start angle
                    // at most ~58deg) and 900deg/s
                    // lands in ~0.06s (sim 24-144fps:
                    // lbLockT always <=0.125s), so the
                    // second hit never fired in normal
                    // play -- and did fire on the
                    // 0.35s timeout, when the crosshair
                    // never landed on her at all. Gate
                    // on actually landing (ang < 6)
                    // from a not-centred start instead.
                    if (ang < 6f && lbLockStartAng > 12f
                        && stingerSrc != null
                        && stingerClip != null)
                    {
                        stingerSrc.Stop();
                        stingerSrc.volume =
                            0.9f * sfxVol;
                        stingerSrc.pitch = 1f;
                        if (SilentOneShotAllowed(
                                sfxVol))
                            stingerSrc.Play();
                    }
                }
            }
            // v0.6.46 audit: fast-swipe escape
            // (moved >55deg) was unreachable at
            // 55-75deg because the stare branch
            // below (ang < 75) ran first; check
            // escape before stare/pull
            else if (lbSeen && ang > 55f
                && lbAwaySpeed > 170f) // v0.6.104 away only
            {
                lbFade = 0f; // fast swipe escaped
                musicGapUntil = Time.time + 2.6f;
                EndEncounter();
            }
            else if (lbSeen && los && ang < 75f)
            {
                lbStare += dt * (ang < 35f ? 1f : 0.45f);
                lbSide = 0f;
                float targetYaw = Mathf.Atan2(toG.x, toG.z)
                    * Mathf.Rad2Deg;
                // v0.6.38 adsorption with inertia:
                // fast pull to her face, slight
                // overshoot oscillation decaying like
                // being yanked and held; slow swipe
                // still pulls back, fast swipe escapes
                // v0.6.38 user correction: slow swipe
                // cannot beat the adsorption and gets
                // dragged back onto her face (stare
                // keeps counting); only a fast swipe
                // (>170deg/s) breaks it, adsorption
                // drops to 25% and the view tears away
                float pull = Mathf.Min(170f,
                    80f + lbStare * 55f) * dt
                    * (lbAwaySpeed > 170f ? 0.25f : 1f); // v0.6.104
                float over = lbSeenAt > 0f
                    ? 6f * Mathf.Exp(
                        -(Time.time - lbSeenAt) * 3.5f)
                        * Mathf.Sin(
                            (Time.time - lbSeenAt) * 14f)
                    : 0f;
                yaw = Mathf.MoveTowardsAngle(yaw,
                    targetYaw + over, pull);
                float targetPitch = -Mathf.Atan2(toG.y,
                    new Vector2(toG.x, toG.z).magnitude)
                    * Mathf.Rad2Deg;
                pitch = Mathf.MoveTowards(pitch,
                    Mathf.Clamp(targetPitch, -60f, 60f), pull * 0.85f);
                // v0.6.46 audit: prevYaw was recorded
                // before this pull, so next frame's
                // turnRate subtracted the adsorption
                // itself; a sustained 200deg/s swipe
                // measured ~158 net, swipeSpeed fell
                // under 170 and full pull dragged the
                // player back to stare death. Measure
                // player input only. v0.6.64 same
                // for pitch (fast-swipe speed).
                prevYaw = yaw; prevPitch = pitch;
                if (lbStare >= 2.2f) Die();
            }
            else if (lbSeen && ang > 85f)
            {
                lbFade = 0f; // fast swipe escaped
                musicGapUntil = Time.time + 2.6f;
                EndEncounter();
            }
            else if (lbSeen)
            {
                // v0.6.104: turning back toward
                // her holds the side timer instead
                // of accumulating toward escape
                if (towardNow <= awayNow)
                    lbSide += dt;
                if (lbSide > 1.2f)
                {
                    lbFade = 0f;
                    musicGapUntil = Time.time + 2.6f;
                    EndEncounter();
                }
            }
        }

        // v0.6.34 child ghost sigh: timed ambient
        // false omen only. Random pick from
        // 70/80/85/90/95s, sigh plays, 1s later a
        // fresh random pick restarts the countdown.
        // Never triggers her, never touches the
        // look-back probability. dt-driven from
        // the Playing path, so pause freezes it
        // and the menu never hears it.
        void UpdateChildSigh(float dt)
        {
            if (sighTimer < 0f) return;
            if (sighWait > 0f)
            {
                sighWait -= dt;
                if (sighWait <= 0f)
                    sighTimer = SighChoices[
                        UnityEngine.Random.Range(
                            0, SighChoices.Length)];
                return;
            }
            sighTimer -= dt;
            if (sighTimer > 0f) return;
            sighTimer = 0f;
            sighWait = 1f
                + (sighClip != null ? sighClip.length : 0f);
            if (sighSrc != null && sighClip != null)
            {
                sighSrc.volume = 0.35f * sfxVol;
                if (SilentOneShotAllowed(sfxVol))
                    sighSrc.Play();
            }
        }

        // v0.6.60 spawn placement shared by the
        // first spawn and the unseen reposition:
        // 10 random tries (78% behind arc, 22%
        // side), then a deterministic sweep of
        // the behind/side arcs x distances. Sim:
        // random-only succeeded just 73.5% right
        // after exiting a room (candidates behind
        // mostly walled, only the doorway gap
        // works); the sweep finds that gap.
        // v0.6.172 audit: the deterministic
        // sweep tables were local array
        // literals, so every spawn /
        // reposition that fell through the
        // 10 random tries (sim: ~26% right
        // after exiting a room, and every
        // 1.5s spawn-fail retry) allocated
        // two fresh arrays on the encounter
        // frame for constants that never
        // change -- the GhostClearSpheres /
        // SighChoices tables already live
        // static for exactly this. Values
        // and sweep order are identical.
        static readonly float[] SpawnSweepOffs =
        {
            180f, 165f, 195f, 150f, 210f,
            135f, 225f, 120f, 240f, 65f,
            -65f, 55f, -55f, 75f, -75f,
        };
        static readonly float[] SpawnSweepDists =
            { 1.6f, 2.0f, 1.3f, 2.4f };
        bool TrySpawnPos(out Vector3 pos)
        {
            Vector3 p = playerT.position;
            for (int i = 0; i < 10; i++)
            {
                float a = (yaw + (UnityEngine.Random.value < 0.22f
                    ? UnityEngine.Random.Range(50f, 80f)
                        * (UnityEngine.Random.value < 0.5f ? -1f : 1f)
                    : 180f + UnityEngine.Random.Range(-35f, 35f)))
                    * Mathf.Deg2Rad;
                float d = UnityEngine.Random.Range(1.2f, 2.4f); // v0.6.36 user: slightly closer
                if (SpawnPosOk(p, a, d, out pos))
                    return true;
            }
            foreach (float off in SpawnSweepOffs)
                foreach (float d in SpawnSweepDists)
                    if (SpawnPosOk(p,
                            (yaw + off) * Mathf.Deg2Rad,
                            d, out pos))
                        return true;
            pos = Vector3.zero;
            return false;
        }

        bool SpawnPosOk(Vector3 p, float a, float d,
            out Vector3 pos)
        {
            pos = new Vector3(
                p.x + Mathf.Sin(a) * d, 0f,
                p.z + Mathf.Cos(a) * d);
            // v0.2.2 bounds follow map v10 (was stale
            // old-map +-15.4/+-10.4: most of v10 could
            // never spawn her); values/logic unchanged
            if (Mathf.Abs(pos.x) > 66f
                || Mathf.Abs(pos.z) > 49f) return false;
            // v0.6.51 audit: model half-width is
            // 0.33m (measured per height band);
            // the old 0.38 sphere left 5cm, but
            // unseen roll sweeps the skirt to
            // 0.42m and seen head/waist to
            // 0.42m, so tight spawns clipped the
            // wall. 0.45 still fits a doorway
            // centre (0.575m clearance).
            // v0.6.71 effects: skirt and tilted
            // head (y=1.75) checked too; one
            // waist sphere let both clip wall
            // corners the waist cleared. Radii
            // still fit a doorway centre (0.575m).
            // v0.6.72 audit: the skirt sphere
            // shipped at y=0.35 r=0.42, so its
            // bottom (y=-0.07) overlapped the
            // floor box (top y=0, collider kept)
            // at EVERY candidate -- SpawnPosOk
            // always failed and she could never
            // spawn or reposition in v0.6.71.
            // Centre y=0.46 keeps the same
            // horizontal clearance against walls
            // and shelves, bottom 0.04 above
            // the floor.
            // v0.6.93: shared GhostPosClear table
            // (waist/skirt/head), same values;
            // the glide path now checks all three
            if (!GhostPosClear(pos)) return false;
            Vector3 eye = camT.position;
            Vector3 target = pos + Vector3.up * 1.6f;
            // v0.6.80 audit: same short-ray hole
            // as the encounter los check, worse:
            // stopping 0.5m short let candidates
            // just behind a closed door/wall
            // (sphere clearance puts the panel
            // ~0.45m from the axis) pass as
            // visible and spawn sealed on the
            // far side. 0.15m short still cannot
            // reach the wall behind the candidate
            // (clearance >=0.45m).
            if (Physics.Raycast(eye,
                    (target - eye).normalized,
                    LosRayLength(Vector3.Distance(
                        eye, target)), ~0,
                    QueryTriggerInteraction.Ignore))
                return false;
            return true;
        }

        void SpawnBehind()
        {
            if (!ghostEnabled) return;
            // v0.6.51 audit: the model loads async;
            // spawning before it (or its placeholder)
            // is ready made an invisible encounter
            // that still counted stare time
            if (!ghostReady)
            {
                lbNextAt = Time.time + 1.5f;
                lbRetryUntil = lbNextAt;
                return;
            }
            Vector3 p = playerT.position;
            if (TrySpawnPos(out Vector3 pos))
            {
                ghostT.position = pos;
                // v0.6.51 audit: she rendered one
                // frame with the previous encounter's
                // facing/pose (side spawns sit at the
                // screen edge); face the player in
                // the unseen pose before activating
                {
                    Vector3 toP0 = p - pos; toP0.y = 0f;
                    if (toP0.sqrMagnitude > 0.01f)
                        ghostT.rotation =
                            Quaternion.LookRotation(
                                toP0.normalized,
                                Vector3.up);
                    if (ghostModel != null)
                    {
                        ghostModel.localRotation =
                            Quaternion.Euler(2f,
                                ghostYawOffset, 0f);
                        ghostModel.localScale =
                            ghostBaseScale;
                    }
                }
                ghostT.gameObject.SetActive(true);
                lbActive = true;
                lbSeen = false;
                lbStung = false;
                lbStare = 0f;
                lbAge = 0f;
                lbSide = 0f;
                lbTwPhase = 0f; // v0.6.51
                lbLocking = false; lbLockT = 0f; // v0.6.60
            lbAwaySpeed = 0f; // v0.6.104
                lbLosLostT = 0f; lbUnseenLosT = 0f;
                lbRepos = 0; lbReposRetryAt = 0f; // v0.6.70
                lbSeenAt = -1f; lbScreamAt = -1f;
                lbGlideMax = 0f; lbGlideAdv = 0f;
                lbTiltDir = UnityEngine.Random.value < 0.5f
                    ? -1f : 1f;
                // v0.2.8 omen rustle: barely-there
                // cloth/air sound at her position,
                // before she is seen; values unchanged
                if (DormantOneShotAllowed(
                        OnlyDoorFlashAudio)
                    && omenSrc != null
                    && creakWoodClip != null)
                {
                    omenSrc.transform.position =
                        pos + Vector3.up * 1.4f;
                    omenSrc.pitch = UnityEngine.Random
                        .Range(1.7f, 2.1f);
                    omenSrc.PlayOneShot(
                        creakWoodClip, 0.1f);
                }
                Debug.Log("[Elandrula] she is behind you at " + pos);
                return;
            }
            lbNextAt = Time.time + 1.5f; // v0.6.36 pity: spawn-fail retry 5->1.5s
            lbRetryUntil = lbNextAt; // v0.6.51 turning cannot bypass
        }

        // v0.6.37: next of the three pre-cut
        // segments, rotating, never repeating
        // back to back, no seek
        void PlayNextScream()
        {
            if (screamClips == null
                || screamClips.Length == 0) return;
            if (screamSegIdx < 0)
                screamSegIdx = UnityEngine.Random
                    .Range(0, screamClips.Length);
            var clip = screamClips[
                screamSegIdx % screamClips.Length];
            screamSegIdx = (screamSegIdx + 1)
                % screamClips.Length; // v0.6.55 wrap
            if (clip == null || screamSrc == null)
                return; // v0.6.56 audit: see Die
            screamSrc.clip = clip;
            screamSrc.time = 0f;
            if (!SilentOneShotAllowed(sfxVol))
                return; // v0.6.135 silent decode
            screamSrc.Play();
            Debug.Log("[Elandrula] scream seg "
                + clip.name + " len="
                + clip.length.ToString("0.00"));
        }

        // v0.6.84 audit: long-tail gameplay
        // audio outlived the run. The child
        // sigh (4.29s, 0.35, non-spatial) and
        // the door-air whoosh (10s intro clip
        // at 0.55 pitch, ~18s tail) were only
        // stopped on the way back to the menu
        // (StopRetainedAudio), so both kept
        // sounding over the death/win screen
        // for seconds -- same family as the
        // v0.6.56 due-sigh and v0.6.68 scream
        // settlement fixes. Winning also cuts
        // the stinger hit; dying keeps it
        // (overlap with the scream is the
        // v0.6.61 design). Scream, music,
        // breath/heart decay, creak decay and
        // the short door/book/key tails are
        // untouched.
        void StopEndAudio(bool won)
        {
            if (sighSrc != null) sighSrc.Stop();
            foreach (var da6 in doorAirPool)
                if (da6 != null) da6.Stop();
            if (won && stingerSrc != null)
                stingerSrc.Stop();
        }

        void Die()
        {
            if (state != State.Playing) return;
            state = State.Dead;
            // v0.3.0 audit: encounter flag off so the
            // chromatic swell settles; she and the
            // veins stay visible for the death fade
            lbActive = false;
            if (veinRoot != null)
                veinRoot.SetActive(true);
            // v0.6.56 audit: the null check sat in
            // the else-if after screamSrc was
            // already dereferenced (dead guard);
            // a failed BuildAudio stage made Die
            // throw and the settlement never open
            if (screamSrc != null
                && !screamSrc.isPlaying)
            {
                screamGainK = 1f; // v0.6.57
                screamSrc.volume = sfxVol;
                screamSrc.pitch = 1f;
                PlayNextScream();
            }
            else if (screamSrc != null)
            {
                // stare death: same scream tops out
                lbFade = -1f;
                screamGainK = 1f; // v0.6.57
                screamSrc.pitch = 1f;
                screamSrc.volume = sfxVol;
            }
            StopEndAudio(false); // v0.6.84
            if (hudRoot != null)
                hudRoot.SetActive(false);
            StartCoroutine(EndRoutine(false));
        }

        void Win()
        {
            if (state != State.Playing) return;
            state = State.Won;
            // v0.6.68 audit: winning while she was
            // seen (backing out of the exit facing
            // her) hid her the same frame, before
            // the white fade covered anything, and
            // her scream played out at full volume
            // over the settlement (v0.6.49 fixed
            // the veins on this path, not her or
            // the scream). Keep her standing
            // through the fade -- the opaque white
            // sheet and the menu/new-run paths
            // hide her as before -- and fade the
            // scream like an escape. A fade already
            // running keeps its place.
            bool wasSeen = lbActive && lbSeen;
            EndEncounter();
            if (wasSeen && ghostT != null)
                ghostT.gameObject.SetActive(true);
            if (lbFade < 0f && screamSrc != null
                && screamSrc.isPlaying)
                lbFade = 0f;
            StopEndAudio(true); // v0.6.84
            if (hudRoot != null)
                hudRoot.SetActive(false);
            StartCoroutine(EndRoutine(true));
        }

        IEnumerator EndRoutine(bool won)
        {
            int gen = fadeGen; // v0.6.55 superseded?
            float t = 0f;
            while (t < 1.4f)
            {
                // v0.6.50 audit: back key during the
                // end fade returns to the menu; this
                // routine must not then open the end
                // layer over the menu
                if (gen != fadeGen
                    || (state != State.Dead
                        && state != State.Won))
                    yield break;
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 1.4f);
                if (won)
                {
                    if (whiteFade != null)
                        whiteFade.color =
                            new Color(1f, 1f, 1f, k);
                }
                else if (blackFade != null)
                    blackFade.color =
                        new Color(0f, 0f, 0f, k);
                yield return null;
            }
            // v0.6.55 audit: boundary frame -- the
            // loop-top check passed, then back ->
            // menu landed before this resume; do
            // not open the end layer over the menu
            if (gen != fadeGen
                || (state != State.Dead
                    && state != State.Won))
                yield break;
            if (endTitle != null)
            {
                endTitle.text = won ? "你逃出来了。" : "";
                endTitle.color = won
                    ? new Color(0.16f, 0.15f, 0.14f)
                    : new Color(0.85f, 0.82f, 0.78f);
            }
            if (endRoot != null)
                endRoot.SetActive(true);
            if (veinRoot != null)
                veinRoot.SetActive(false);
            // v0.6.86: the black/white sheet is
            // opaque now and the end layer sits
            // on it; stop rendering the cellar
            // behind it. ShowMenu keeps the
            // camera off, StartGameNow is the
            // only route back to Playing and
            // turns it on under the fade.
            if (cam != null)
                cam.enabled = OverlayCamEnabled(
                    true, false);
        }

        // ---------- Tuxun intro v10 (gen-1 layers/timing) ----------
        static float[][] IntroBoxes =
        {
            new float[] { 675, 294, 1072, 690 },
            new float[] { 883, 433, 1044, 581 },
            new float[] { 1018, 380, 1215, 584 },
            new float[] { 1176, 444, 1319, 583 },
            new float[] { 1303, 430, 1528, 583 },
            new float[] { 866, 585, 1507, 627 },
        };
        static float Clamp01(float v) =>
            float.IsNaN(v) || float.IsInfinity(v)
                ? 0f : Mathf.Clamp01(v);
        static float EaseOutQuint(float t) =>
            1f - Mathf.Pow(1f - t, 5f);
        static float EaseOutCubic(float t) =>
            1f - Mathf.Pow(1f - t, 3f);
        static float EaseInOut(float t) => t * t * (3f - 2f * t);

        // v0.6.52 audit: intro layer textures were
        // still referenced by the intro sprites when
        // BootRoutine ran UnloadUnusedAssets, and
        // destroying the overlay alone left the
        // runtime sprites + textures (plus the
        // introTexCache references) resident for the
        // whole session. Destroy the sprites, drop
        // the cache, unload what is now unused.
        void ReleaseIntroAssets(Image[] imgs,
            Image unityIcon)
        {
            if (imgs != null)
                foreach (var im in imgs)
                    if (im != null && im.sprite != null)
                        Destroy(im.sprite);
            if (unityIcon != null
                && unityIcon.sprite != null)
                Destroy(unityIcon.sprite);
            introTexCache = null;
            // v0.6.160 audit: IntroBoxes is read
            // once while building the intro
            // layers; the intro never replays in
            // a session (introPlayed, and a
            // restart reloads the scene), so the
            // table was dead resident after this
            // release point. Drop it with the
            // texture cache.
            IntroBoxes = null;
            Resources.UnloadUnusedAssets();
        }

        // v0.6.114 audit: the loaded==0
        // fallback below (all six intro layers
        // missing) went straight to ShowMenu
        // and never unpaused the music
        // BootRoutine had paused for the intro
        // (bootMusicPaused), so the menu and
        // the whole run stayed music-silent
        // until a restart skipped the intro.
        // Both intro exits resume through here.
        static bool IntroMusicShouldResume(
            bool bootPaused, bool wasPlaying)
        {
            return bootPaused || wasPlaying;
        }
        void ResumeIntroMusic(bool musicWas)
        {
            if (IntroMusicShouldResume(
                    bootMusicPaused, musicWas)
                && musicSrc != null)
            {
                // v0.6.155 audit: the bed is no
                // longer Play()ed at build, so
                // UnPause alone leaves it stopped
                // until the gate's next frame;
                // start it here (slider 0 stays
                // silent, the gate owns stopping)
                musicSrc.UnPause();
                if (!musicSrc.isPlaying
                    && musicSrc.clip != null
                    && musicVol > 0f)
                    musicSrc.Play();
            }
            bootMusicPaused = false;
        }

        IEnumerator IntroRoutine()
        {
            const float S = 1080f / 976f;
            const float OX = (1920f - 2192f * S) / 2f;
            var logoX = new Vector2(981.0f, 542.2f);
            var overlay = new GameObject("Intro",
                typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            Stretch(overlay.GetComponent<RectTransform>());
            var bg = overlay.GetComponent<Image>();
            bg.color = Color.black;
            bg.raycastTarget = true;
            overlay.transform.SetAsLastSibling();

            RectTransform MakeGroup(string name, Vector2 centre)
            {
                var g = new GameObject(name, typeof(RectTransform));
                g.transform.SetParent(overlay.transform, false);
                var rt = g.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = Vector2.zero;
                rt.anchoredPosition =
                    new Vector2(centre.x - 960f, 540f - centre.y);
                return rt;
            }
            var xunG = MakeGroup("IntroXun", logoX);
            var tuG = MakeGroup("IntroTu", new Vector2(960f, 540f));
            var imgs = new Image[6];
            int loaded = 0;
            for (int i = 0; i < 6; i++)
            {
                var tex = introTexCache != null
                    ? introTexCache[i] : null; // v0.6.6 preloaded
                if (tex == null) continue;
                var go = new GameObject("IntroLayer" + i,
                    typeof(RectTransform), typeof(Image));
                bool xun = i >= 2;
                go.transform.SetParent(xun ? xunG : tuG, false);
                var rt = go.GetComponent<RectTransform>();
                float[] b = IntroBoxes[i];
                float w = (b[2] - b[0]) * S, h = (b[3] - b[1]) * S;
                float cx = OX + (b[0] + b[2]) / 2f * S;
                float cy = (b[1] + b[3]) / 2f * S;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w, h);
                Vector2 pivot = xun ? logoX : new Vector2(960f, 540f);
                rt.anchoredPosition =
                    new Vector2(cx - pivot.x, pivot.y - cy);
                var img = go.GetComponent<Image>();
                img.sprite = Sprite.Create(tex,
                    new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f);
                img.raycastTarget = false;
                imgs[i] = img;
                loaded++;
            }
            if (loaded == 0)
            {
                // v0.6.2 same black-screen trap:
                // never reveal the cover before the
                // menu exists
                // v0.6.33: release the boot wait or it
                // deadlocks waiting for the animation
                introElapsed = 10f;
                introAnimDone = true;
                while (!bootDone) yield return null;
                ReleaseIntroAssets(imgs, null);
                Destroy(overlay);
                // v0.6.114: music was built and
                // paused by BootRoutine on this
                // path too; resume it (see
                // ResumeIntroMusic)
                ResumeIntroMusic(false);
                ShowMenu();
                Debug.Log("[Elandrula] intro done "
                    + "(no layers) menuActive="
                    + (menuRoot != null
                        && menuRoot.activeSelf)
                    + " blackAlpha=" + (blackFade != null
                        ? blackFade.color.a.ToString("0.00")
                        : "none") + " state=" + state);
                yield break;
            }
            Image unityIcon = null;
            var iconTex = introTexCache != null
                ? introTexCache[6] : null; // v0.6.6
            if (iconTex != null)
            {
                var go = new GameObject("IntroUnityIcon",
                    typeof(RectTransform), typeof(Image));
                go.transform.SetParent(overlay.transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 64f);
                rt.sizeDelta = new Vector2(72f, 72f);
                unityIcon = go.GetComponent<Image>();
                unityIcon.sprite = Sprite.Create(iconTex,
                    new Rect(0, 0, iconTex.width, iconTex.height),
                    new Vector2(0.5f, 0.5f), 100f);
                unityIcon.raycastTarget = false;
            }
            // v0.6.6 intro TX whoosh added back
            // alone (door/flash kept, rest dormant)
            // v0.6.24 audit: reuse the clip preloaded
            // (and decoded) in Start; load only if
            // that preload somehow missed
            var whoosh = whooshClip != null ? whooshClip
                : Resources.Load<AudioClip>(
                    "Audio/intro-whoosh");
            AudioSource src = null;
            // v0.6.137 audit: the intro whoosh
            // missed the v0.6.135 silent
            // one-shot gate; at sfxVol=0 it
            // still decoded the 10s stereo
            // clip at volume 0. The preload
            // stays (door-air reuses the clip).
            if (whoosh != null
                && SilentOneShotAllowed(sfxVol))
            {
                src = MakeSource(0.9f * sfxVol, false);
                src.clip = whoosh;
                src.Play();
                Debug.Log("[Elandrula] intro whoosh"
                    + " playing=" + src.isPlaying
                    + " listener=" + (FindFirstObjectByType
                        <AudioListener>() != null)
                    + " t=" + introElapsed.ToString("0.00"));
            }
            // v0.6.2 faint loading line, only shown
            // if the device build outlasts the intro
            // (was: pure black, looked dead)
            var loadText = MakeText(overlay.transform, "",
                34, new Color(0.75f, 0.73f, 0.68f, 0.55f));
            // v0.6.14 audit: created empty, PickFont
            // gave builtin; Chinese filled later must
            // still be Long Cang like the rest
            if (cnFont != null) loadText.font = cnFont;
            loadText.raycastTarget = false;
            var lrt = loadText.rectTransform;
            lrt.anchorMin = lrt.anchorMax =
                new Vector2(0.5f, 0f);
            lrt.anchoredPosition = new Vector2(0f, 150f);
            lrt.sizeDelta = new Vector2(1200f, 60f);
            bool musicWas = musicSrc != null && musicSrc.isPlaying;
            if (musicSrc != null) musicSrc.Pause();
            float bgFadeStart = -1f;
            while (true)
            {
                // v0.6.14 audit: accumulate played time;
                // wall clock counted backgrounding and
                // skipped the unskippable intro on return
                introElapsed += Mathf.Min(
                    Time.unscaledDeltaTime, 0.1f);
                float t = introElapsed;
                // v0.6.2 end needs BOTH: animation
                // played out (not skippable) AND the
                // scene/menu actually built
                // v0.6.33: animation played out; boot
                // may start now (black cover + loading
                // line stay until it finishes)
                if (t >= 10.0f) introAnimDone = true;
                if (bootDone && bgFadeStart < 0f
                    && t >= 9.70f)
                    bgFadeStart = t;
                if (t >= 10.0f && bgFadeStart >= 0f
                    && t - bgFadeStart >= 0.30f) break;
                string loadNext = t >= 9.70f
                        && !bootDone
                    ? BootLoadLabel(bootStage) : "";
                if (TextNeedsWrite(
                        loadText.text, loadNext))
                    loadText.text = loadNext;
                float fadeOp = 1f - EaseInOut(Clamp01((t - 4.90f) / 1.80f));
                float finalOp = 1f - EaseInOut(Clamp01((t - 8.20f) / 1.50f));
                float cu = EaseInOut(Clamp01((t - 4.90f) / 1.80f));
                // v0.6.142: change-only writes
                // (see ColorNeedsWrite)
                if (ActiveNeedsWrite(
                        xunG.gameObject.activeSelf,
                        t >= 1.10f))
                    xunG.gameObject.SetActive(
                        t >= 1.10f);
                if (t >= 1.10f)
                {
                    float k, angle; Vector2 pc;
                    if (t < 1.35f)
                    {
                        float u = Clamp01((t - 1.10f) / 0.25f);
                        k = 30f - 18f * u * u;
                        float s = 0.10f * u * u;
                        pc = new Vector2(960f + (logoX.x - 960f) * s,
                            540f + (logoX.y - 540f) * s);
                        angle = -7f + 4.5f * u * u;
                    }
                    else if (t < 4.85f)
                    {
                        float v = Clamp01((t - 1.35f) / 3.50f);
                        k = 1f + 11f * Mathf.Pow(1f - v, 3f);
                        float s = 0.10f + 0.90f * EaseOutQuint(v);
                        pc = new Vector2(960f + (logoX.x - 960f) * s,
                            540f + (logoX.y - 540f) * s);
                        angle = -2.5f * (1f - v) * (1f - v);
                    }
                    else { k = 1f; pc = logoX; angle = 0f; }
                    pc = new Vector2(pc.x + 92.09f * cu, pc.y - 2f * cu);
                    var xunPos = new Vector2(
                        pc.x - 960f, 540f - pc.y);
                    if (xunG.anchoredPosition
                            != xunPos)
                        xunG.anchoredPosition = xunPos;
                    var xunScale =
                        new Vector3(k, k, 1f);
                    if (VecNeedsWrite(
                            xunG.localScale, xunScale))
                        xunG.localScale = xunScale;
                    var xunRot = Quaternion.Euler(
                        0f, 0f, angle);
                    if (QuatNeedsWrite(
                            xunG.localRotation, xunRot))
                        xunG.localRotation = xunRot;
                }
                if (ActiveNeedsWrite(
                        tuG.gameObject.activeSelf,
                        t >= 3.70f))
                    tuG.gameObject.SetActive(
                        t >= 3.70f);
                if (t >= 3.70f)
                {
                    float u = Clamp01((t - 3.70f) / 1.60f);
                    float dx = -840f * (1f - EaseOutQuint(u))
                        + 242.09f * cu;
                    float dy = -4f * cu;
                    var tuPos = new Vector2(dx, -dy);
                    if (tuG.anchoredPosition != tuPos)
                        tuG.anchoredPosition = tuPos;
                    var tuRot = Quaternion.Euler(
                        0f, 0f,
                        -1.6f * (1f - EaseOutCubic(u)));
                    if (QuatNeedsWrite(
                            tuG.localRotation, tuRot))
                        tuG.localRotation = tuRot;
                }
                for (int i = 0; i < 6; i++)
                {
                    if (imgs[i] == null) continue;
                    float a = (i == 0 || i == 2) ? finalOp : fadeOp;
                    var layerCol =
                        new Color(1f, 1f, 1f, a);
                    if (ColorNeedsWrite(
                            imgs[i].color, layerCol))
                        imgs[i].color = layerCol;
                }
                if (unityIcon != null)
                {
                    var iconCol = new Color(
                        1f, 1f, 1f,
                        Clamp01(t / 1.10f) * finalOp);
                    if (ColorNeedsWrite(
                            unityIcon.color, iconCol))
                        unityIcon.color = iconCol;
                }
                float bgA = bgFadeStart < 0f ? 1f
                    : 1f - EaseInOut(Clamp01(
                        (t - bgFadeStart) / 0.30f));
                var bgCol = new Color(0f, 0f, 0f, bgA);
                if (ColorNeedsWrite(bg.color, bgCol))
                    bg.color = bgCol;
                yield return null;
            }
            if (src != null) { src.Stop(); Destroy(src.gameObject); }
            ReleaseIntroAssets(imgs, unityIcon);
            Destroy(overlay);
            // v0.3.5: music built during the intro was
            // paused by BootRoutine; resume it now
            // v0.6.114: shared with the no-layers
            // fallback (see ResumeIntroMusic)
            ResumeIntroMusic(musicWas);
            // v0.6.2 belt and braces: menu visible,
            // black cover fully cleared, asserted
            ShowMenu();
            Debug.Log("[Elandrula] intro done menuActive="
                + (menuRoot != null && menuRoot.activeSelf)
                + " blackAlpha=" + (blackFade != null
                    ? blackFade.color.a.ToString("0.00")
                    : "none") + " state=" + state);
        }
    }
}
