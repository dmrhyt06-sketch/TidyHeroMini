using UnityEngine;

namespace TidyHero.World
{
    /// <summary>
    /// Lives on the sky creature's root. The event coroutine calls <see cref="Beat"/> every frame; if that stops (an
    /// exception, a script recompile during Play, the director gone) the creature removes itself instead of hanging in
    /// the sky as a frozen silhouette (owner playtest). Pauses (time scale 0) do not count.
    /// </summary>
    public sealed class SkyCreatureGuard : MonoBehaviour
    {
        public float lastBeat;

        public void Beat() => lastBeat = Time.time;

        void Update()
        {
            if (Time.timeScale > 0f && Time.time - lastBeat > 3f) Destroy(gameObject);
        }
    }
}
