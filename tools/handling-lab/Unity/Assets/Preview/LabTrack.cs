using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace DeadSix
{
    // Built once per session. No GameObjects per cone, tree or road stripe.
    // The driver supplies one flat ground collider. All scenery is visual.
    public static class LabTrack
    {
        const float Tau = 2 * PI;
        const int White = 0xf4f1df, Red = 0xd64632, Gold = 0xffbb32, Ink = 0x202830;
        static Color32 RGB(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);

        public static void Create(Camera eye)
        {
            Transform root = new GameObject("Alpine proving ground").transform;
            Lighting(eye, root);
            new Course().Build(root);
        }

        static void Lighting(Camera eye, Transform root)
        {
            eye.nearClipPlane = .12f;
            eye.farClipPlane = 1700;
            eye.clearFlags = CameraClearFlags.Skybox;
            eye.backgroundColor = RGB(0xc6dce5);
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                light.enabled = false;
            var sun = new GameObject("Early sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(30, -46, 26));
            sun.intensity = 1.02f;
            sun.color = RGB(0xfff1db);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .88f;
            sun.shadowBias = .08f;
            sun.shadowNormalBias = .23f;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = RGB(0xa8c0cf);
            RenderSettings.ambientEquatorColor = RGB(0x939ea7);
            RenderSettings.ambientGroundColor = RGB(0x77716b);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 105;
            RenderSettings.fogEndDistance = 1260;
            RenderSettings.fogColor = RGB(0xb6d0de);
            QualitySettings.shadowDistance = 85;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.antiAliasing = 4;

            var sky = Sky(-sun.transform.forward);
            var shader = Shader.Find("Skybox/Cubemap");
            if (shader)
            {
                var mat = new Material(shader) { name = "Blue hour" };
                mat.SetTexture("_Tex", sky);
                RenderSettings.skybox = mat;
            }
            else eye.clearFlags = CameraClearFlags.SolidColor;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = sky;
            RenderSettings.reflectionIntensity = .76f;
        }

        // The same sky lights the metallic paint and glass. Compute in direction space
        // to keep the clouds continuous across the six faces of the cubemap.
        static Cubemap Sky(Vector3 towardSun)
        {
            const int n = 128;
            var map = new Cubemap(n, TextureFormat.RGBA32, true) { name = "Alpine sky" };
            var pixels = new Color[n*n];
            for (int face = 0; face < 6; ++face)
            {
                for (int y = 0; y < n; ++y)
                for (int x = 0; x < n; ++x)
                {
                    float u = 2f * (x + .5f) / n - 1, v = 2f * (y + .5f) / n - 1;
                    Vector3 d = face switch
                    {
                        0 => new Vector3(1,-v,-u), 1 => new Vector3(-1,-v,u),
                        2 => new Vector3(u,1,v),   3 => new Vector3(u,-1,-v),
                        4 => new Vector3(u,-v,1),  _ => new Vector3(-u,-v,-1)
                    };
                    d.Normalize();
                    Color c = Color.Lerp(RGB(0xdbe8ed), RGB(0x2069b4), Pow(Max(d.y,0), .48f));
                    if (d.y > 0)
                    {
                        float a = 30 + 1.5f * d.x / (.03f + d.y), b = 30 + 1.5f * d.z / (.03f + d.y);
                        float f = .56f*PerlinNoise(a,b) + .29f*PerlinNoise(a*2,b*2) +
                            .15f*PerlinNoise(a*6,b*6);
                        c = Color.Lerp(c, Color.white, SmoothStep(0,.7f,(f-.5f)*3) * Clamp01(d.y*5));
                        c += new Color(.38f,.29f,.2f,0) * Pow(Max(0,Vector3.Dot(towardSun,d)),18);
                    }
                    else c = Color.Lerp(c, RGB(0x474b4d), -d.y*25);
                    pixels[y*n+x] = c;
                }
                map.SetPixels(pixels, (CubemapFace)face);
            }
            map.Apply(true, true);
            return map;
        }

        // Solids sample a point-filtered swatch atlas. This keeps flat-shaded facets
        // and multicolour signage in a single Standard material per batch.
        sealed class Batch
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> indices = new List<int>();
            readonly Dictionary<int,int> swatches = new Dictionary<int,int>();
            readonly float y, tile;
            const int Size = 128;

            public Batch(float height = 0, float repeat = 0) { y = height; tile = repeat; }

            void Vertex(Vector3 p, int col)
            {
                vertices.Add(p);
                if (tile > 0) uv.Add(new Vector2(p.x/tile, p.z/tile));
                else
                {
                    if (!swatches.TryGetValue(col, out int i)) swatches.Add(col,i = swatches.Count);
                    uv.Add(new Vector2((i%Size+.5f)/Size, (i/Size+.5f)/Size));
                }
            }
            public void Face(Vector3 a, Vector3 b, Vector3 c, int col)
            {
                int i = vertices.Count;
                Vertex(a,col); Vertex(b,col); Vertex(c,col);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col)
            {
                int i = vertices.Count;
                Face(a,b,c,col); Vertex(d,col);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            public void Rect(float x, float z, float width, float length, int col = White)
            {
                float u = width/2, v = length/2;
                Quad(new Vector3(x-u,y,z-v), new Vector3(x-u,y,z+v),
                     new Vector3(x+u,y,z+v), new Vector3(x+u,y,z-v),col);
            }
            public void Arc(float x, float z, float r0, float r1, float from, float to,
                            int col = White, int n = 128)
            {
                Vector3 Point(float a, float r) => new Vector3(x+Cos(a)*r,y,z+Sin(a)*r);
                for (int i = 0; i < n; ++i)
                {
                    float a = Lerp(from,to,(float)i/n), b = Lerp(from,to,(i+1f)/n);
                    int tint = col == -1 ? ((i&1)==0 ? Red : White) : col;
                    if (r0 == 0) Face(Point(a,0),Point(b,r1),Point(a,r1),tint);
                    else Quad(Point(a,r0),Point(b,r0),Point(b,r1),Point(a,r1),tint);
                }
            }
            public void Box(float x,float y0,float z,float w,float h,float depth,int col)
            {
                Vector3 o = new Vector3(x,y0,z), u = Vector3.right*w*.5f,
                        v = Vector3.up*h*.5f, d = Vector3.forward*depth*.5f;
                Quad(o-u-v-d,o-u+v-d,o+u+v-d,o+u-v-d,col);
                Quad(o+u-v+d,o+u+v+d,o-u+v+d,o-u-v+d,col);
                Quad(o+u-v-d,o+u+v-d,o+u+v+d,o+u-v+d,col);
                Quad(o-u-v+d,o-u+v+d,o-u+v-d,o-u-v-d,col);
                Quad(o-u+v-d,o-u+v+d,o+u+v+d,o+u+v-d,col);
                Quad(o-u-v+d,o-u-v-d,o+u-v-d,o+u-v+d,col);
            }

            public void Taper(float x,float z,float y0,float y1,float bottom,float top,int col,int n)
            {
                Vector3 Point(float a,float r,float h) => new Vector3(x+r*Cos(a),h,z+r*Sin(a));
                for (int i = 0; i < n; ++i)
                {
                    float a = i*Tau/n, b = (i+1)*Tau/n;
                    var p = Point(a,bottom,y0); var q = Point(b,bottom,y0); var t = Point(a,top,y1);
                    if (top > 0) Quad(p,t,Point(b,top,y1),q,col);
                    else Face(p,t,q,col);
                }
            }

            public void Commit(Transform root,string label, bool cast = false, Texture surface = null,
                               bool glow = false, float tint = 1)
            {
                var go = new GameObject(label);
                go.transform.SetParent(root,false);
                var geo = new Mesh { name = label };
                if (vertices.Count > 65535) geo.indexFormat = IndexFormat.UInt32;
                geo.SetVertices(vertices); geo.SetUVs(0,uv); geo.SetTriangles(indices,0);
                geo.RecalculateNormals();
                geo.UploadMeshData(true);
                go.AddComponent<MeshFilter>().sharedMesh = geo;
                if (!surface)
                {
                    var palette = new Texture2D(Size,Size,TextureFormat.RGBA32,false)
                        { filterMode = FilterMode.Point, name = label + " colours" };
                    var pixels = new Color32[Size*Size];
                    foreach (var pair in swatches) pixels[pair.Value] = RGB(pair.Key);
                    palette.SetPixels32(pixels);
                    palette.Apply(false,true);
                    surface = palette;
                }
                var mat = new Material(Shader.Find("Standard")) { name = label, mainTexture = surface };
                mat.SetFloat("_Glossiness", 0);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                mat.color = new Color(tint,tint,tint,1);
                if (glow)
                {
                    mat.color = Color.black;
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", surface);
                    mat.SetColor("_EmissionColor", Color.white);
                }
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        sealed class Course
        {
            readonly System.Random random = new System.Random(730752);
            readonly Batch road = new Batch(0,14), paint = new Batch(.013f), wear = new Batch(.005f,14);
            readonly Batch props = new Batch(), signals = new Batch();
            float R() => (float)random.NextDouble();

            Texture Grain(bool grass)
            {
                const int n = 512;
                var map = new Texture2D(n,n,TextureFormat.RGBA32,true)
                    { name = grass ? "Meadow" : "Aggregate", anisoLevel = 8, wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[n*n];
                for (int y = 0; y < n; ++y)
                for (int x = 0; x < n; ++x)
                {
                    float u = Tau*x/n, v = Tau*y/n;
                    float patch = Sin(u*3+2*Sin(2*v)) + Cos(5*v+Sin(4*u)) + Sin(v+u+Cos(3*u-2*v));
                    int k = (int)(patch*(grass?6:1.7f)+(R()+R()-1)*(grass?43:28)+(R()>.97f?18:0));
                    pixels[y*n+x] = grass
                        ? new Color32((byte)(113+k),(byte)(133+k),(byte)(87+k),255)
                        : new Color32((byte)(74+k),(byte)(77+k),(byte)(80+k),255);
                }
                map.SetPixels32(pixels);
                map.Apply(true,true);
                return map;
            }

            public void Build(Transform root)
            {
                Straight(0);
                Straight(155);
                Bend(350,0);
                Bend(-150,PI);
                Pad();
                Start();
                Pits();
                var lawn = new Batch(-.04f,31);
                lawn.Rect(77,100,1900,1900);
                lawn.Commit(root,"Meadow",surface:Grain(true));
                var asphalt = Grain(false);
                road.Commit(root,"Circuit",surface:asphalt);
                wear.Commit(root,"Rubber",surface:asphalt,tint:.86f);
                paint.Commit(root,"Grid and kerbs");
                props.Commit(root,"Pits and soft markers",true);
                signals.Commit(root,"Starting lights",glow:true);
                Hills(root,1,610,725,61,110,0x657985,0x869aa5);
                Hills(root,2,485,605,25,65,0x405453,0x768b80);
                Hills(root,3,365,575,12,32,0x56673d,0x425c51);
                Pines(root);
            }

            void Straight(int x)
            {
                road.Rect(x,100,28,500);
                for (int s = -1; s <= 1; s+=2)
                {
                    bool exit = x==0 && s==1;
                    float edge = x+s*11.7f;
                    if (exit)
                    {
                        paint.Rect(edge,-56,.2f,188);
                        paint.Rect(edge,241,.2f,218);
                    }
                    else paint.Rect(edge,100,.2f,500);
                    for (int z = -150; z < 350; z+=2)
                        if (z < -112 || z >= 310 || (x==0 && z>=-36 && z<38))
                            paint.Rect(x+s*12.35f,z+1,.95f,2,z%4==0?Red:White);
                    for (int z = -145; z < 350; z+=10)
                        paint.Rect(x+s*4.2f,z,.13f,4,0xc8cac4);
                    for (int z = -144; z < 350; z+=18)
                    {
                        if (exit && z>=18 && z<145) continue;
                        if (x==0 && s<0 && z>-48 && z<118) continue;
                        props.Box(x+s*15,.39f,z,.13f,.8f,.13f,White);
                        props.Box(x+s*15,.61f,z,.15f,.2f,.15f,Ink);
                    }
                }
                int wall = x==0?-17:172;
                for (int i = 0; i < 62; ++i)
                {
                    int z = -140 + 8*i;
                    if (wall < 0 && (z==60 || z==68)) continue;
                    props.Box(wall,.37f,z,.36f,.78f,7.99f,i%6<3?0xbfc3c1:0x49525a);
                    props.Box(wall,.8f,z,.4f,.11f,8,Gold);
                }
            }

            void Bend(float z,float a)
            {
                road.Arc(77.5f,z,63.5f,91.5f,a,a+PI);
                foreach (int s in new[]{-1,1})
                {
                    float r = 77.5f+s*11.7f;
                    paint.Arc(77.5f,z,r-.1f,r+.1f,a,a+PI);
                    paint.Arc(77.5f,z,r+(s<0?-1.15f:.2f),r+(s<0?-.2f:1.15f),a,a+PI,-1);
                }
                // A string of black and yellow direction boards on the outside of each turn.
                for (int i = 1; i < 14; ++i)
                {
                    float t = a + i*PI/14;
                    var center = new Vector3(77.5f+95*Cos(t),1.44f,z+95*Sin(t));
                    var right = new Vector3(Sin(t),0,-Cos(t));
                    var up = Vector3.up;
                    var push = new Vector3(-Cos(t),0,-Sin(t))*.025f;
                    props.Box(center.x,.46f,center.z,.13f,1,.13f,Ink);
                    props.Quad(center-right-up*.6f,center-right+up*.6f,
                               center+right+up*.6f,center+right-up*.6f,Ink);
                    center += push;
                    for (int k = -1; k<=1; k+=2)
                    {
                        var p = center + right*(k*.43f);
                        var tip = p+right*.45f;
                        props.Quad(p,p-right*.46f+up*.52f,p+up*.52f,tip,Gold);
                        props.Quad(tip,p-up*.52f,p-right*.46f-up*.52f,p,Gold);
                    }
                }
            }

            void Cone(float x,float z)
            {
                const int orange = 0xff5808;
                props.Box(x,.043f,z,.53f,.065f,.53f,Ink);
                props.Taper(x,z,.07f,.28f,.21f,.15f,orange,10);
                props.Taper(x,z,.28f,.41f,.15f,.114f,White,10);
                props.Taper(x,z,.41f,.56f,.114f,.073f,orange,10);
                props.Taper(x,z,.56f,.66f,.073f,.046f,White,10);
                props.Taper(x,z,.66f,.76f,.046f,.02f,orange,10);
            }

            void Pad()
            {
                road.Rect(27,85,26,94);
                road.Arc(78,85,0,47,0,Tau,White,160);
                paint.Arc(78,85,37.9f,38.1f,0,Tau,White,160);
                paint.Arc(78,85,23.92f,24.08f,0,Tau,0xc1c2bd);
                paint.Arc(78,85,10,10.22f,0,Tau,Gold);
                paint.Arc(78,85,43.5f,45,-2.23f,2.23f,-1,96);
                for (int i = 0; i < 16; ++i) Cone(78+24*Cos(i*Tau/16),85+24*Sin(i*Tau/16));
                for (int i = 0; i < 3; ++i)
                {
                    var p = new Vector3(16+i*3.5f,.013f,52);
                    var end = p + Vector3.right*1.75f;
                    var w = Vector3.right*.95f;
                    var h = Vector3.forward*2.2f;
                    paint.Quad(p+h,p+h+w,end+w,end,Gold);
                    paint.Quad(end,end+w,p-h+w,p-h,Gold);
                }
                for (int i=0; i<46; ++i)
                {
                    float a=R()*Tau, b=a+.4f+R()*4, r=7+R()*33, x=74+8*R(), z=81+8*R();
                    wear.Arc(x,z,r,r+.23f,a,b,Ink,52);
                    wear.Arc(x,z,r+1.48f,r+1.71f,a,b,Ink,52);
                }
            }

            void Start()
            {
                for (int i=0; i<40; ++i) for (int j=0; j<2; ++j)
                    paint.Rect((i-19.5f)*.58f,10+j*.58f,.58f,.58f,(i+j)%2==0?White:Ink);
                foreach (var (x,z) in new[]{(0,0),(-6,4),(6,-4),(-6,-12),(6,-20),(0,-27)})
                {
                    paint.Rect(x,z+2.9f,3.2f,.16f);
                    for (int s=-1; s<=1; s+=2)
                    {
                        paint.Rect(x+s*1.52f,z+2.18f,.16f,1.3f);
                        paint.Rect(x+s*1.52f,z-2.15f,.16f,1.25f);
                        paint.Rect(x+s*1.1f,z-2.7f,.99f,.15f);
                    }
                }
                for (int z=35; z<=310; z+=25)
                {
                    Cone(0,z);
                    paint.Rect(0,z,.85f,.85f);
                    paint.Rect(10.95f,z,1.25f,.2f,Gold);
                    paint.Rect(-10.95f,z,1.25f,.2f,Gold);
                }
                for (int i=0; i<20; ++i)
                {
                    float x = 12*R()-6, z = 85*R()-42, length=10+20*R();
                    Vector3 Point(float t,float side) => new Vector3(x+Sin(t*.075f)*1.45f+side,.005f,t);
                    for (int s=-1; s<=1; s+=2)
                    for (float t=z; t<z+length; ++t)
                    {
                        var p = Point(t,s*.72f); var q = Point(t+1,s*.72f);
                        var w = Vector3.right*.21f;
                        wear.Quad(p,q,q+w,p+w,Ink);
                    }
                }
                for (int s=-1; s<=1; s+=2)
                {
                    props.Box(13.55f*s,3.5f,29,.55f,7,1.18f,Ink);
                    props.Box(13.55f*s,.67f,29,1.05f,1.35f,1.62f,0xadb1ac);
                    props.Box(13.55f*s,4.12f,28.39f,.21f,5.5f,.05f,Gold);
                    props.Box(11.12f*s,6.95f,29,5.35f,1.07f,1.3f,Gold);
                    for (int i=0; i<3; ++i)
                    {
                        var p = new Vector3(s*(9.2f+i*.75f)-.32f,6.53f,28.32f);
                        var h = new Vector3(.42f,.84f,0);
                        props.Quad(p,p+h,p+h+Vector3.right*.34f,p+Vector3.right*.34f,Ink);
                    }
                }
                props.Box(0,6.95f,29,17.24f,1,1.2f,Ink);
                for (int i=-2; i<=2; ++i)
                {
                    props.Box(i*.95f,6.35f,29,.75f,.95f,1.65f,0x15191c);
                    signals.Box(i*.95f,6.3f,28.14f,.45f,.36f,.04f,0x47f89e);
                }
            }

            void Pits()
            {
                road.Rect(-24,29,20,164);
                props.Box(-35,3.45f,35,14,7,94,0x3e484e);
                props.Box(-33.8f,5.07f,35,13,.31f,96,0xb3b7b6);
                props.Box(-33.5f,6.62f,35,13,2.7f,93,0x344b57);
                props.Box(-34,8.05f,35,18,.34f,98,White);
                props.Box(-25,7.94f,35,.29f,.47f,98,Ink);
                props.Box(-25,7.79f,35,.31f,.12f,98,Gold);
                for (int i=0; i<12; ++i)
                {
                    float z = -8+i*7.8f;
                    props.Box(-27.9f,2.2f,z,.36f,4.4f,6.6f,Ink);
                    props.Box(-27.65f,2.12f,z,.26f,4.24f,6.13f,i%4==2?0x9c3c28:0x626d71);
                    props.Box(-27.5f,2.58f,z,.13f,.59f,5.7f,0x28343a);
                    props.Box(-26.85f,6.6f,z,.21f,2.8f,.11f,Ink);
                    props.Box(-26.85f,6.6f,z+3.9f,.21f,2.8f,.11f,Ink);
                    props.Box(-26.4f,4.53f,z,3.45f,.22f,7.8f,White);
                    props.Box(-24.7f,2.25f,z-3.85f,.14f,4.5f,.14f,0x3e4749);
                    paint.Rect(-22.5f,z-3.85f,4.4f,.1f,White);
                }
            }

            void Hills(Transform root,int layer,float rx,float rz,float low,float amplitude,int baseTint,int summitTint)
            {
                const int count=236, steps=10;
                var hills = new Batch();
                var previous = new Vector3[count];
                var height = new float[count];
                for (int i=0; i<count; ++i)
                {
                    float a = Tau*i/count;
                    height[i] = low+amplitude*(.64f+.26f*Cos(5*a+layer)+.16f*Sin(9*a+.7f*layer)
                        +.08f*Sin(23*a)+.12f*(R()-.5f));
                }
                for (int j=0; j<=steps; ++j)
                {
                    float k = (float)j/steps;
                    var row = new Vector3[count];
                    for (int i=0; i<count; ++i)
                    {
                        float a = Tau*i/count;
                        float radius = .71f+.29f*k+.06f*Cos(23*a+layer)+.025f*R();
                        float h = height[i]*k-4+amplitude*.09f*k*(R()-.5f);
                        row[i] = new Vector3(77+Sin(a)*rx*radius,h,100+Cos(a)*rz*radius);
                    }
                    if (j>0) for (int i=0; i<count; ++i)
                    {
                        int next=(i+1)%count;
                        void Facet(Vector3 p,Vector3 q,Vector3 r)
                        {
                            float mid = (p.y+q.y+r.y)/3;
                            bool snow = layer==1 && mid > 109+18*Sin(i*.2f)+15*R();
                            Color color = snow?RGB(0xdee9ed):Color.Lerp(RGB(baseTint),RGB(summitTint),k);
                            Color32 tint = color*(.93f+.07f*R()+.078f*Cos(i*1.3f));
                            hills.Face(p,q,r,(tint.r<<16)|(tint.g<<8)|tint.b);
                        }
                        Facet(previous[i],row[i],previous[next]);
                        Facet(row[i],row[next],previous[next]);
                    }
                    previous = row;
                }
                hills.Commit(root,"Ridgeline " + layer,glow:true);
            }

            void Pines(Transform root)
            {
                int[] leaves = { 0x315340,0x27473c,0x355844,0x446043,0x344e40 };
                for (int sector=0; sector<8; ++sector)
                {
                    var pines = new Batch();
                    for (int i=0; i<150; ++i)
                    {
                        float a = Tau*(sector*150+i)/1200, d = .63f+.36f*R();
                        float x = 77+264*d*Sin(a), z = 100+591*d*Cos(a);
                        // Leave the asphalt perimeter clear, even at the two hairpins.
                        float dz = z-Clamp(z,-150,350);
                        if ((x-77.5f)*(x-77.5f)+dz*dz < 108*108) continue;
                        float h = 4+15*Pow(R(),1.5f);
                        int col = leaves[random.Next(leaves.Length)];
                        pines.Taper(x,z,-.12f,h*.34f,h*.018f,h*.013f,0x665744,5);
                        pines.Taper(x,z,h*.18f,h*.79f,h*.207f,0,col,7);
                        pines.Taper(x,z,h*.38f,h*1.04f,h*.154f,0,col,7);
                    }
                    pines.Commit(root,"Pines " + sector);
                }
            }
        }
    }
}
