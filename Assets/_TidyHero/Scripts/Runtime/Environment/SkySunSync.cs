using UnityEngine;

namespace TidyHero.Environment
{
    /// <summary>Feeds the sun light's direction and color to the CozySky skybox.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Light))]
    public class SkySunSync : MonoBehaviour
    {
        static readonly int SunDirId = Shader.PropertyToID("_TH_SunDir");
        static readonly int SunColorId = Shader.PropertyToID("_TH_SunColor");

        Light sun;

        void OnEnable()
        {
            sun = GetComponent<Light>();
            Push();
        }

        void LateUpdate() => Push();

        void Push()
        {
            if (!sun) return;
            Vector3 toSun = -transform.forward;
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Color c = sun.color;
            Shader.SetGlobalVector(SunColorId, new Vector4(c.r, c.g, c.b, 1f));
        }
    }
}
