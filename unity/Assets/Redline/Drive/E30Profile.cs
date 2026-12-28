using UnityEngine;

namespace Redline
{
    // Explicit copies keep a live edit from mutating the saved asset.
    public sealed class E30Profile : ScriptableObject
    {
        public E30Tune setup=new E30Tune();
        public static E30Tune Copy(E30Tune value)=>
            JsonUtility.FromJson<E30Tune>(JsonUtility.ToJson(value));

        public static E30Tune ReadSetup()
        {
            var asset=Resources.Load<E30Profile>("E30Setup");
            return asset && asset.setup!=null ? Copy(asset.setup) : new E30Tune();
        }
    }
}
