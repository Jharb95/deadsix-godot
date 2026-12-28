using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadSixGraphics
{
    /// <summary>Temporary surface treatment for one actual Dead Six scene.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldSurfaces : MonoBehaviour
    {
        public string sceneName;
        public bool wet;
        public float GroundY => sceneName == "Hub" ? -.14f : 0f;
        // City uses one shared opaque shader path across all streamed blocks.
        public int Count => city ? 1 : swaps.Count;

        static readonly int CityFinish = Shader.PropertyToID("_DSGCityFinish");
        readonly List<(MeshRenderer target, int index, Material original, Material replacement)> swaps = new();
        readonly Dictionary<Material, (Material material, float water)> surfaces = new();
        Texture2D grain;
        bool city, applied;
        float previousCity;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            var scene = string.IsNullOrEmpty(sceneName) ? SceneManager.GetActiveScene() : SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded) return;
            sceneName = scene.name;
            city = sceneName == "City";
            if (city)
            {
                // CityMap.Show and the visibility system share the same atlas
                // with interiors. Its shader masks the outdoor road per pixel.
                previousCity = Shader.GetGlobalFloat(CityFinish);
                ApplyWater();
                return;
            }
            var shader = Resources.Load<Shader>("DSG/Asphalt");
            if (!shader || !shader.isSupported) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!Candidate(r)) continue;
                    var slots = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        Material source = slots[i];
                        if (!source || source.renderQueue > 2500) continue;
                        float water = Coverage(r,source);
                        if (water < 0) continue;
                        if (!surfaces.TryGetValue(source,out var entry))
                        {
                            var m = Adapt(source,shader);
                            if (!m) continue;
                            entry = (m,water);
                            surfaces.Add(source,entry);
                        }
                        swaps.Add((r,i,source,entry.material));
                        slots[i] = entry.material;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = slots;
                }
            ApplyWater();
        }

        // Avoid looking through every prop material in Downtown. Street decals
        // and trim are submeshes on the same renderer and stay in their slots.
        bool Candidate(MeshRenderer r)
        {
            switch (sceneName)
            {
                case "Menu": return r.name == "Floor";
                case "Home": return r.name == "Floor" || r.name == "Asphalt";
                case "Range": return r.name == "Field" || r.name == "Firing line";
                case "Hub": return r.name == "Ground" || r.transform.parent && r.transform.parent.name == "Ground";
                case "Downtown":
                    for (var p = r.transform; p; p = p.parent)
                        if (p.name == "Ground" || p.name.StartsWith("Street_4")) return true;
                    break;
            }
            return false;
        }

        float Coverage(MeshRenderer r, Material m)
        {
            string name = m.name;
            if (sceneName == "Downtown" && name.StartsWith("MI_Asphalt")) return .52f;
            if ((sceneName == "Downtown" || sceneName == "Home") && name == "Downtown asphalt") return .515f;
            if (sceneName == "Hub" && name.StartsWith("sand")) return .39f;
            if (sceneName == "Range" && r.name == "Field" && name == "Mountain dirt") return .33f;
            if (name == "Concrete") return sceneName == "Range" ? .47f : 0f;
            return -1f;
        }

        Material Adapt(Material original, Shader shader)
        {
            // Unity's Lit and glTFast's Shader Graph have different property names.
            bool gltf = original.HasTexture("baseColorTexture");
            string map = gltf ? "baseColorTexture" : "_BaseMap";
            string color = gltf ? "baseColorFactor" : "_BaseColor";
            if (!original.HasTexture(map) || !original.GetTexture(map)) return null;
            if (!grain) grain = MakeGrain();
            var copy = new Material(shader) { name = original.name + " (local finish)", hideFlags = HideFlags.DontSave };
            copy.SetTexture("_BaseMap",original.GetTexture(map));
            copy.SetTextureScale("_BaseMap",original.GetTextureScale(map));
            copy.SetTextureOffset("_BaseMap",original.GetTextureOffset(map));
            copy.SetColor("_BaseColor",original.HasColor(color) ? original.GetColor(color) : Color.white);
            copy.SetTexture("_DSGDetail",grain);
            if (gltf) copy.SetFloat("_Cull",0f);
            return copy;
        }

        // A seamless, mipmapped aggregate tile. RG holds micro slopes, B
        // grain, A broad depressions. Isolated PRNG preserves gameplay seeds.
        static Texture2D MakeGrain()
        {
            const int n = 256;
            var heights = new float[n*n];
            var random = new System.Random(3612);
            for (int i=0; i<heights.Length; i++) heights[i] = (float)random.NextDouble();
            float At(int x, int y) => heights[(x & (n-1)) + n*(y & (n-1))];
            float Basin(int x,int y,int size)
            {
                int a = x/size*size, b = y/size*size;
                float u = Mathf.SmoothStep(0,1,(x-a)/(float)size);
                float v = Mathf.SmoothStep(0,1,(y-b)/(float)size);
                return Mathf.Lerp(Mathf.Lerp(At(a,b),At(a+size,b),u),Mathf.Lerp(At(a,b+size),At(a+size,b+size),u),v);
            }
            var pixels = new Color32[n*n];
            for (int y=0; y<n; y++)
                for (int x=0; x<n; x++)
                    pixels[x+y*n] = new Color(.5f+.5f*(At(x-1,y)-At(x+1,y)),.5f+.5f*(At(x,y-1)-At(x,y+1)),At(x,y),
                        .54f*Basin(x,y,32)+.29f*Basin(x,y,16)+.17f*Basin(x,y,4));
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,true,true) {
                hideFlags=HideFlags.DontSave, name="World aggregate", wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear, anisoLevel=4
            };
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        void Update()
        {
            if (applied != wet) ApplyWater();
        }

        void ApplyWater()
        {
            applied = wet;
            if (city) Shader.SetGlobalFloat(CityFinish,wet ? 2 : 1);
            foreach (var pair in surfaces.Values)
                pair.material.SetFloat("_Smoothness",wet ? pair.water : 0);
        }

        void OnDisable()
        {
            if (city) Shader.SetGlobalFloat(CityFinish,previousCity);
            city = false;
            foreach (var s in swaps)
            {
                if (!s.target) continue;
                var slots = s.target.sharedMaterials;
                if (s.index >= slots.Length || slots[s.index] != s.replacement) continue;
                slots[s.index] = s.original;
                s.target.sharedMaterials = slots;
            }
            swaps.Clear();
            foreach (var pair in surfaces.Values) if (pair.material) Destroy(pair.material);
            surfaces.Clear();
            if (grain) Destroy(grain);
            grain = null;
        }
    }
}
