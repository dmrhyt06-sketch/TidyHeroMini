using UnityEngine;

namespace TidyMini
{
    /// <summary>
    /// Pick up, carry, rotate, drop and place items (trigger: Key press).
    /// Right stand: latch click + the hero's own sound + a combo note that climbs a scale when
    /// items are placed quickly one after another (trigger: Speed). Wrong stand: a soft "bonk".
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        public Camera view;
        public Transform holdPoint;
        public PlayerMotor motor;
        public float reach = 3.2f;
        public float comboWindow = 5f;

        TidyItem held;
        float holdDistance = 1.0f;
        int combo = -1;
        float lastPlace = -99f;

        public TidyItem Held => held;
        public int Combo => combo;
        /// <summary>One line telling the player what the use key does right now ("" = nothing).</summary>
        public string Prompt { get; private set; } = "";

        string lastPromptItem;
        Object lastPromptTarget;

        void Update()
        {
            var game = MiniGame.I;
            if (game == null || !game.Playing)
            {
                if (motor != null) motor.lookLocked = false;
                return;
            }

            bool use = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E);
            var ray = new Ray(view.transform.position, view.transform.forward);
            Physics.Raycast(ray, out var hit, reach, ~0, QueryTriggerInteraction.Ignore);
            var col = hit.collider;

            if (held == null)
            {
                var item = col != null ? col.GetComponentInParent<TidyItem>() : null;
                if (item != null && item.Placed) item = null;
                SetPrompt(item, item != null ? "[E / Click]  Pick up " + item.displayName : "");
                if (item != null && use) PickUp(item);
            }
            else
            {
                var stand = col != null ? col.GetComponentInParent<HeroStand>() : null;
                if (stand != null)
                {
                    SetPrompt(stand, "[E / Click]  Place on " + stand.hero + "'s stand    [G]  Drop");
                    if (use) TryPlace(stand);
                }
                else
                {
                    SetPrompt(this, "[G]  Drop    [Right mouse]  Rotate    [Wheel]  Closer / further");
                }
                if (held != null && Input.GetKeyDown(KeyCode.G)) Drop();
            }

            UpdateHeld();
        }

        void SetPrompt(Object target, string text)
        {
            // Build the string only when the target changes (no per-frame string building).
            if (target == lastPromptTarget && (held == null || held.displayName == lastPromptItem)) return;
            lastPromptTarget = target;
            lastPromptItem = held != null ? held.displayName : null;
            Prompt = text;
        }

        void UpdateHeld()
        {
            bool rotating = held != null && Input.GetMouseButton(1);
            if (motor != null) motor.lookLocked = rotating;
            if (held == null) return;

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) holdDistance = Mathf.Clamp(holdDistance + wheel * 0.1f, 0.7f, 1.6f);
            holdPoint.localPosition = new Vector3(0f, -0.2f, holdDistance);

            if (rotating)
            {
                float dx = Input.GetAxisRaw("Mouse X") * 4f, dy = Input.GetAxisRaw("Mouse Y") * 4f;
                held.transform.Rotate(view.transform.up, -dx, Space.World);
                held.transform.Rotate(view.transform.right, dy, Space.World);
            }
            held.transform.position = Vector3.Lerp(held.transform.position, holdPoint.position,
                1f - Mathf.Exp(-20f * Time.deltaTime));
        }

        public void PickUp(TidyItem item)
        {
            if (held != null || item == null || item.Placed) return;
            held = item;
            item.SetHeld(true);
            item.transform.SetParent(holdPoint, true);
            lastPromptTarget = null;
            var lib = SoundLibrary.I;
            if (lib != null) lib.Play2D(item.PickKey, lib.sfx, 0.8f, Random.Range(0.95f, 1.05f));
        }

        public void Drop()
        {
            if (held == null) return;
            var item = held;
            held = null;
            item.transform.SetParent(null, true);
            item.SetHeld(false);
            item.Body.linearVelocity = view.transform.forward * 1.5f + Vector3.up * 0.5f;
            lastPromptTarget = null;
            if (motor != null) motor.lookLocked = false;
        }

        /// <summary>Returns true if the held item went onto the stand.</summary>
        public bool TryPlace(HeroStand stand)
        {
            if (held == null || stand == null) return false;
            var lib = SoundLibrary.I;
            var item = held;
            if (!stand.Accepts(item))
            {
                if (lib != null) lib.PlayAt("wrong_bonk", stand.transform.position + Vector3.up, lib.sfx, 0.9f,
                    Random.Range(0.95f, 1.05f), 1.5f, 20f);
                combo = -1;
                if (MiniGame.I != null) MiniGame.I.ShowHint(stand.Full
                    ? stand.hero + "'s stand is already full."
                    : "That belongs to " + item.hero + ", not " + stand.hero + ".");
                return false;
            }

            held = null;
            item.transform.SetParent(null, true);
            stand.TryPlace(item);
            lastPromptTarget = null;
            if (motor != null) motor.lookLocked = false;

            combo = Time.time - lastPlace <= comboWindow ? Mathf.Min(combo + 1, 7) : 0;
            lastPlace = Time.time;

            if (lib != null)
            {
                Vector3 p = item.transform.position;
                lib.PlayAt("place_click", p, lib.sfx, 0.9f, 1f + combo * 0.02f, 1.5f, 25f);
                lib.PlayAt("hero_" + HeroInfo.Key(item.hero), p, lib.sfx, 0.75f, Random.Range(0.96f, 1.04f), 1.5f, 25f);
                var notes = lib.Get("combo");
                if (notes != null && notes.Length > 0)
                    lib.PlayClip(notes[Mathf.Min(combo, notes.Length - 1)], "combo", lib.sfx, 0.55f, 1f, false,
                        Vector3.zero, 1f, 20f);
            }
            if (MiniGame.I != null) MiniGame.I.OnItemPlaced(item);
            return true;
        }
    }
}
