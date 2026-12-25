using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Snipers: looking through the scope on the gun. The gun layer gets a round window exactly where the scope's
    /// glass is on the screen, so you see the zoomed world through it. The drawing is in the shaders ScopeHole and ScopeLines.
    /// </summary>
    public class ScopeView
    {
        const float Distance = 0.02f;           // how far in front of the eye the drawing hangs
        const float Cover = 5f;                 // screen heights wide, enough for the widest screen

        static readonly int centerId = Shader.PropertyToID("_Center"), radiusId = Shader.PropertyToID("_Radius"),
            amountId = Shader.PropertyToID("_Amount"), psoId = Shader.PropertyToID("_Pso"), coverId = Shader.PropertyToID("_Cover");

        readonly Camera eye;
        readonly MeshRenderer[] layers;

        public ScopeView(Camera eye)
        {
            this.eye = eye;
            layers = new[] { Make("ScopeHole"), Make("ScopeLines") };
        }

        MeshRenderer Make(string shader)
        {
            var r = Looks.Quad(shader, new Material(Looks.Shader(shader)), eye.transform);
            r.gameObject.layer = Layers.Gun;
            r.transform.localPosition = new Vector3(0, 0, Distance);
            r.enabled = false;
            return r;
        }

        public void Show(GunModel gun, Place held, float aim)
        {
            var amount = gun.lensRadius > 0f ? Calc.Smooth(0.86f, 1f, aim) : 0f;
            foreach (var r in layers)
                r.enabled = amount > 0f;
            if (amount <= 0f)
                return;
            var tall = 2f * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad);          // how high the screen is, 1 metre away
            var size = Distance * tall * Cover;
            var glass = held * gun.lens;
            var away = Mathf.Max(0.02f, -glass.z);
            foreach (var r in layers)
            {
                r.transform.localScale = new Vector3(size, size, 1f);
                var m = r.sharedMaterial;
                m.SetVector(centerId, new Vector4(glass.x, glass.y) / (away * tall));
                m.SetFloat(radiusId, gun.lensRadius / (away * tall));
                m.SetFloat(amountId, amount);
                m.SetFloat(psoId, gun.stats.id == "svd" ? 1f : 0f);
                m.SetFloat(coverId, Cover);
            }
        }
    }
}
