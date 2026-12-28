using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSix
{
    /// <summary>Visuals only. The simulation owns every moving pivot and collider.</summary>
    public static class LabCarArt
    {
        const string Folder = "LabCars/";

        struct Part
        {
            public int pivots;
            public Mesh mesh;
            public Material paint;
        }

        static readonly Dictionary<string, Part[]> cars = new Dictionary<string, Part[]>();
        static Material[] finishes;
        static readonly VertexAttributeDescriptor[] layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2)
        };

        public static void Create(CarKind kind, Transform parent, Transform[] hubs, Transform[] brakes)
        {
            if (!cars.TryGetValue(kind.id, out var parts) || !parts[0].mesh)
                cars[kind.id] = parts = Load(kind.id);

            if(kind.id=="falke")
            {
                E30Nose.Create(parent,parts[0].paint);
                E30Wheels.Create(hubs);
            }
            foreach (var part in parts)
            {
                if(kind.id=="falke" && (part.pivots==10 || part.pivots==20) && part.paint==finishes[9])
                    continue;
                // Bit 0 is the body. Bits 1-4 are spinning wheels and 5-8 are calipers.
                for (int bit = 0; bit <= 8; ++bit)
                {
                    if ((part.pivots & (1 << bit)) == 0) continue;
                    var pivot = bit == 0 ? parent : bit <= 4 ? hubs[bit - 1] : brakes[bit - 5];
                    var piece = new GameObject(part.paint.name);
                    piece.transform.SetParent(pivot, false);
                    piece.AddComponent<MeshFilter>().sharedMesh = part.mesh;
                    var renderer = piece.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = part.paint;
                    if (part.paint == finishes[8]) renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static Part[] Load(string id)
        {
            if (finishes == null || !finishes[1]) finishes = Finishes();
            Color32 tint = id == "falke" ? new Color32(246, 16, 18, 255)
                         : id == "kaze"  ? new Color32(255, 184, 34, 255)
                                         : new Color32(40, 119, 223, 255);
            var coat = new Material(finishes[0]) { name = "Paint", color = tint };
            var source = Resources.Load<TextAsset>(Folder + id);
            if (!source) throw new System.IO.FileNotFoundException("Missing lab mesh " + id);
            try
            {
                // A little-endian stream of 16-bit words. Vertices are already in
                // Unity's coordinate frame, in metres relative to each pivot.
                var words = source.GetData<ushort>();
                if (words[0] != 0xD601) throw new System.IO.InvalidDataException(id);
                int count = words[1];
                var parts = new Part[count + (id == "falke" ? 4 : 0)];
                int offset = 2;
                for (int i = 0; i < count; ++i)
                {
                    int mask = words[offset++], mat = words[offset++];
                    int vertices = words[offset++], indices = words[offset++] * 3;
                    var finish = mat == 0 ? coat : finishes[mat];
                    var mesh = new Mesh { name = id + " " + finish.name };
                    mesh.SetVertexBufferParams(vertices, layout);
                    mesh.SetVertexBufferData(words, offset, 0, vertices * 12);
                    offset += vertices * 12;
                    mesh.SetIndexBufferParams(indices, IndexFormat.UInt16);
                    mesh.SetIndexBufferData(words, offset, 0, indices);
                    offset += indices;
                    mesh.subMeshCount = 1;
                    mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices));
                    mesh.RecalculateBounds();
                    mesh.UploadMeshData(true);
                    parts[i] = new Part { pivots = mask, mesh = mesh, paint = finish };
                }
                if (id == "falke") FalkeDetails(parts, count, coat);
                return parts;
            }
            finally
            {
                Resources.UnloadAsset(source);
            }
        }

        // Cache the wing and aerial alongside the original paint and trim.
        // The coordinates are local to the body, in metres above the road.
        static void FalkeDetails(Part[] parts, int first, Material coat)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                triangles.Add(points.Count); points.Add(a);
                triangles.Add(points.Count); points.Add(b);
                triangles.Add(points.Count); points.Add(c);
            }
            // Sweep a convex, counterclockwise profile along its normal.
            void Sweep(Vector3 start, Vector3 end, Vector3 u, Vector3 v, params Vector2[] profile)
            {
                Vector3 P(int i) => u*profile[i].x + v*profile[i].y;
                for (int i=0; i<profile.Length; ++i)
                {
                    var a=P(i);
                    var b=P((i+1)%profile.Length);
                    Face(start+a, start+b, end+b);
                    Face(start+a, end+b, end+a);
                    if (i>0 && i+1<profile.Length)
                    {
                        Face(start+P(0), start+b, start+a);
                        Face(end+P(0), end+a, end+b);
                    }
                }
            }
            void Save(int index, string name, Material material)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                parts[index] = new Part { pivots=1, mesh=mesh, paint=material };
                points.Clear();
                triangles.Clear();
            }
            Vector3 x=Vector3.right, y=Vector3.up, z=Vector3.forward;
            foreach(float side in new[]{-.658f,.658f})
                Sweep(x*(side-.052f), x*(side+.052f), y,z,
                    new(.913f,-2.094f), new(1.087f,-2.085f), new(1.11f,-2.071f),
                    new(1.101f,-1.933f), new(.934f,-1.759f));
            Sweep(-x*.685f,x*.685f,y,z,
                new(1.059f,-2.089f), new(1.108f,-2.093f), new(1.102f,-1.944f),
                new(1.083f,-1.89f), new(1.059f,-1.918f));
            // Body-colour plinth over the original shallow black trunk lip.
            for(int i=-12;i<12;++i)
            {
                Vector3 Lip(int j,float h,float depth)
                {
                    float t=j/12f;
                    return new Vector3(.683f*t,h-.024f*t*t,depth+.018f*t*t*t*t);
                }
                var a=Lip(i,.917f,-2.114f); var c=Lip(i,1.023f,-2.124f);
                var b=Lip(i+1,.917f,-2.114f); var d=Lip(i+1,1.023f,-2.124f);
                var e=Lip(i,.994f,-1.928f); var f=Lip(i+1,.994f,-1.928f);
                Face(a,c,d); Face(a,d,b); Face(c,e,f); Face(c,f,d);
                if(i==-12) Face(a,e,c);
                if(i==11) Face(b,d,f);
            }
            Save(first,"Falke wing",coat);

            Sweep(-x*.646f,x*.646f,y,z,
                new(1.109f,-2.078f),new(1.117f,-2.078f),new(1.105f,-1.956f),new(1.1f,-1.959f));
            void Rod(Vector3 a, Vector3 b, float radius)
            {
                var section = new Vector2[8];
                for (int i=0; i<8; i++)
                    section[i] = new Vector2(Mathf.Cos(i*Mathf.PI/4),Mathf.Sin(i*Mathf.PI/4))*radius;
                Sweep(a,b,Vector3.Cross(x,(b-a).normalized),x,section);
            }
            var foot = new Vector3(0,1.35f,.164f);
            var mast = new Vector3(0,.435f,-.154f);
            Rod(foot,foot+y*.031f,.024f);
            Rod(foot,foot+mast*.17f,.010f);
            Rod(foot,foot+mast,.0034f);
            Rod(foot+mast,foot+mast+y*.012f,.0055f);
            // Keep the inset black bumper stripe and the paired outlets on the left.
            Sweep(-x*.208f,x*.208f,y,z,
                new(.61f,-2.11f),new(.768f,-2.115f),new(.768f,-2.071f),new(.61f,-2.071f));
            void Pipe(float centre,float radius,float depth)
            {
                var ring = new Vector2[20];
                for(int i=0;i<ring.Length;i++)
                    ring[i]=new Vector2(Mathf.Cos(i*Mathf.PI/10),Mathf.Sin(i*Mathf.PI/10))*radius;
                Sweep(new(centre,.251f,depth),new(centre,.251f,-2.105f),x,y,ring);
            }
            foreach(float centre in new[]{-.414f,-.483f}) Pipe(centre,.027f,-2.183f);
            var graphite=new Material(finishes[2]) { name="Graphite", color=new Color32(24,24,27,255) };
            Save(first+1,"Falke trim",graphite);
            foreach(float centre in new[]{-.414f,-.483f}) Pipe(centre,.033f,-2.182f);
            // Stamp the local game plate into the mesh, without a font dependency.
            string[] plate={"110 111 010 110  111 111 101","101 100 101 101  100 010 101",
                            "101 110 111 101  111 010 010","101 100 101 101  001 010 101",
                            "110 111 101 110  111 111 101"};
            for(int j=0;j<5;j++)for(int i=0;i<plate[j].Length;i++)
            {
                if(plate[j][i]==' ')continue;
                if(plate[j][i]!='1')continue;
                Vector3 a=new((i-14f)*.0125f,.73f-j*.016f,-2.118f);
                Vector3 b=a+x*.0125f,c=a-y*.016f,d=b-y*.016f;
                Face(a,b,d); Face(a,d,c);
            }
            Save(first+2,"Falke plate and tailpipes",finishes[6]);
            parts[first+3]=FalkeLamps();
        }

        static Part FalkeLamps()
        {
            // Shared ribbed lens over each curved rear lamp housing.
            var texture=new Texture2D(256,64,TextureFormat.RGB24,true) {wrapMode=TextureWrapMode.Clamp};
            for(int row=0;row<64;row++) for(int column=0;column<256;column++)
            {
                Color colour=column<39 ? new Color32(225,221,210,255)
                    : column>=203 ? new Color32(255,125,18,255)
                    : row<32 ? new Color32(214,17,23,255) : new Color32(158,8,14,255);
                float rib=(column%4==0?.76f:1f)*(row%4==0?.83f:1f);
                if(row==31 || column==39 || column==202) rib=.22f;
                if(row==32 || column==40 || column==203) rib=1.18f;
                texture.SetPixel(column,row,colour*rib);
            }
            texture.Apply(true,true);
            var lens=new Material(finishes[10]) {name="Falke tail lights", mainTexture=texture};
            lens.SetFloat("_Glossiness",.72f);
            float[] widths={.327f,.4f,.5f,.6f,.68f,.72f,.76f,.8f,.825f,.831f};
            float[] depths={2.104f,2.101f,2.094f,2.083f,2.07f,2.06f,2.05f,2.032f,2.008f,1.973f};
            var vertices=new List<Vector3>(); var map=new List<Vector2>(); var indices=new List<int>();
            foreach(int sign in new[]{-1,1})
            for(int i=0;i<widths.Length;i++)
            {
                int n=vertices.Count;
                int j=sign==1?i:widths.Length-1-i;
                float t=(widths[j]-.327f)/.504f;
                vertices.Add(new(sign*widths[j],.609f-.014f*t,-depths[j]));
                vertices.Add(new(sign*widths[j],.768f-.009f*t,-depths[j]+.003f));
                map.Add(new(t,0)); map.Add(new(t,1));
                if(i>0) indices.AddRange(new[]{n-2,n-1,n+1,n-2,n+1,n});
            }
            var mesh=new Mesh {name="Falke tail lights"};
            mesh.SetVertices(vertices); mesh.SetUVs(0,map); mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals(); mesh.UploadMeshData(true);
            return new Part {pivots=1, mesh=mesh, paint=lens};
        }

        static Material[] Finishes()
        {
            var shader = Shader.Find("Standard");
            Material Surface(string name, Color tint, float gloss, float metal = 0f, string texture = null)
            {
                var m = new Material(shader) { name = name, color = tint };
                m.SetFloat("_Glossiness", gloss);
                m.SetFloat("_Metallic", metal);
                if (texture != null) m.mainTexture = Resources.Load<Texture2D>(Folder + texture);
                return m;
            }

            var glass = Surface("Glass", new Color32(163, 200, 219, 255), .86f, .32f, "parts_glass");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetFloat("_Mode", 3f);
            glass.SetInt("_SrcBlend", (int)BlendMode.One);
            glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.renderQueue = (int)RenderQueue.Transparent;

            return new[]
            {
                Surface("Paint", Color.white, .765f, .30f),
                Surface("Trim", Color.white, .28f, .06f, "parts_albedo"),
                Surface("Grain", new Color(.21f, .21f, .215f), .38f),
                Surface("Cloth", new Color(.35f, .35f, .36f), .08f, 0f, "cloth"),
                Surface("Carpet", new Color(.26f, .26f, .27f), 0f, 0f, "carpet"),
                Surface("Grille", Color.white, .55f, 0f, "mesh"),
                Surface("Headliner", new Color(.68f, .67f, .65f), .05f),
                Surface("Instrument panel", Color.white, .6f, 0f, "panel"),
                glass,
                Surface("Alloy", Color.white, .64f, .54f, "parts_albedo"),
                Surface("Lenses", Color.white, .87f, .04f, "parts_albedo")
            };
        }
    }
}
