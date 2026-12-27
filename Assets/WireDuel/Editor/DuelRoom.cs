using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using V = UnityEngine.Vector3;

namespace WireDuel
{
    // Generates a self-contained set. The imported device never enters these batches.
    public sealed class DuelRoom
    {
        const string Path = "Assets/WireDuel/Art/Room/";
        const string Root = "Basement | Service bay";
        Transform room;
        Material frame, steel, brass, concrete, plate, enamel, black, warning, light, ice, ember;
        readonly Dictionary<Material, List<CombineInstance>> Parts = new();
        readonly Dictionary<PrimitiveType, Mesh> Shapes = new();
        readonly int[] Sides = { -1, 1 };

        T Save<T>(T asset, string name, string ext = ".asset") where T : Object
        {
            string path = Path + name + ext;
            asset.name = name;
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
            EditorUtility.CopySerialized(asset, existing);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            Object.DestroyImmediate(asset);
            return existing;
        }

        // Broad mottling, fine corrosion and tool marks. No runtime generation.
        Texture2D Grain(bool horizontal)
        {
            const int n = 512;
            var rng = new System.Random(319);
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { anisoLevel = 4 };
            Color32[] pixels = new Color32[n*n];
            for (int y=0; y<n; ++y)
            for (int x=0; x<n; ++x)
            {
                float u = x / (float)n, v = y / (float)n;
                float a = Mathf.PerlinNoise(u*5+14, v*5+6);
                float b = Mathf.PerlinNoise(u*27+4, v*27+19);
                float c = horizontal ? Mathf.PerlinNoise(u*7, v*188) : Mathf.PerlinNoise(u*80, v*5);
                float stain = Mathf.Clamp01((.41f - a*.58f - b*.42f)*5);
                float g = .43f + .3f*a + .23f*b + .22f*c + (float)rng.NextDouble()*.2f;
                pixels[y*n+x] = new Color(g - stain*.18f, g - stain*.34f, g - stain*.48f, 1);
            }
            if (horizontal)
            for (int i=0; i<1450; i++)
            {
                int x = rng.Next(n), y = rng.Next(n);
                float angle = (float)rng.NextDouble() * 3.1416f;
                int len = rng.Next(3, i%9 == 0 ? 115 : 14);
                for (int j=0; j<len; ++j)
                {
                    int k = ((n+y+(int)(Mathf.Sin(angle)*j))%n)*n + (n+x+(int)(Mathf.Cos(angle)*j))%n;
                    pixels[k] = Color.Lerp(pixels[k], i%4 == 0 ? Color.black : Color.white, (float)rng.NextDouble()*.6f);
                }
            }
            t.SetPixels32(pixels);
            t.Apply();
            return Save(t, horizontal ? "Scuffed steel" : "Oxide");
        }

        Material Paint(string name, string hex, Texture2D texture=null, float gloss=.12f,
            float metal=0, float unlit=0)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/" + (unlit > 0 ? "Unlit" : "Lit")));
            ColorUtility.TryParseHtmlString("#"+hex, out var color);
            color *= unlit > 0 ? unlit : 1;
            color.a = 1;
            mat.SetColor("_BaseColor", color);
            if (texture) mat.SetTexture("_BaseMap", texture);
            if (unlit <= 0)
            {
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Smoothness", gloss);
            }
            return Save(mat, name, ".mat");
        }

        void Piece(PrimitiveType type, Material mat, V center, V size, Quaternion rot)
        {
            if (!Shapes.TryGetValue(type, out Mesh mesh))
            {
                var go = GameObject.CreatePrimitive(type);
                Shapes[type] = mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(go);
            }
            if (!Parts.TryGetValue(mat, out var batch)) Parts[mat] = batch = new();
            batch.Add(new CombineInstance { mesh=mesh, transform=Matrix4x4.TRS(center, rot, size) });
        }

        void Box(Material m, float x,float y,float z, float w,float h,float d, float angle=0)
            => Piece(PrimitiveType.Cube, m, new V(x,y,z), new V(w,h,d), Quaternion.Euler(0,angle,0));

        void Rod(Material m, V a, V b, float r)
            => Piece(PrimitiveType.Cylinder, m, (a+b)*.5f, new V(2*r, (b-a).magnitude*.5f,2*r),
                Quaternion.FromToRotation(V.up,b-a));

        void Post(Material m, float x, float z, float a, float b, float r)
            => Rod(m, new V(x,a,z), new V(x,b,z), r);

        void Render(string label, Mesh mesh, Material m)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(room, false);
            go.GetComponent<MeshFilter>().sharedMesh = Save(mesh, label);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
            if (m==light || m==ice || m==ember) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Batch(string label)
        {
            foreach (var kv in Parts)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true, false);
                Render(label+" - "+kv.Key.name, mesh, kv.Key);
            }
            Parts.Clear();
        }

        void Pool(string name, V pos, string hex, float power, float range)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.SetParent(room, false);
            go.transform.position = pos;
            var source = go.GetComponent<Light>();
            source.type = LightType.Point;
            ColorUtility.TryParseHtmlString("#"+hex, out var col);
            source.color = col;
            source.range = range;
            source.intensity = power;
            source.shadows = LightShadows.None;
        }

        void Bench()
        {
            Box(frame, 0,-.19f,-.7f, 7,.27f,3.6f);
            Box(plate, 0,-.03f,-.55f, 1.68f,.06f,3.18f);
            foreach (int s in Sides)
            {
                Box(steel, s*.865f,-.032f,-.55f, .038f,.063f,3.18f);
                Box(plate, s*2.17f,-.03f,-.55f, 2.55f,.06f,3.18f);
                Box(enamel, s*.78f,.001f,.05f, .009f,.002f,1.54f);
                for (int i=0; i<21; ++i)
                    Box(warning, s*.966f,.0005f,-.97f+i*.095f, .108f,.002f,.045f, s*35);
                for (int i=0; i<8; ++i)
                {
                    float z = -.93f+i*.265f;
                    Post(frame,s*.82f,z,0,.005f,.014f);
                    Post(steel,s*.82f,z,.005f,.009f,.009f);
                    Post(frame,s*1.076f,z,0,.006f,.015f);
                }
                // Bolted backstop and a slotted grille in each worktop wing.
                Box(frame,s*1.83f,.022f,1.013f, 2.15f,.044f,.07f);
                Box(steel,s*1.724f,.004f,-.065f, .33f,.009f,.747f);
                for (int i=0; i<16; ++i)
                    Box(frame,s*1.724f,.01f,-.381f+i*.042f, .277f,.003f,.022f);
                for (int i=0; i<3; ++i)
                    Box(enamel,s*(1.31f+.038f*i),.001f,-.287f, .015f,.002f,.11f, 32);
            }
            Batch("01 Workbench");
        }

        void Beacon()
        {
            const float x=-1.208f, z=.46f;
            Post(frame,x,z,0,.046f,.196f);
            Post(steel,x,z,.045f,.085f,.173f);
            Post(brass,x,z,.085f,.11f,.127f);
            Post(frame,x,z,.11f,.168f,.122f);
            Post(light,x,z,.168f,.443f,.084f);
            Post(steel,x,z,.443f,.487f,.126f);
            Post(frame,x,z,.486f,.531f,.094f);
            Post(brass,x,z,.53f,.551f,.052f);
            for(int i=0; i<9; ++i)
            {
                float a=2*Mathf.PI*i/9;
                Post(frame,x+Mathf.Sin(a)*.108f,z+Mathf.Cos(a)*.108f,.16f,.46f,.006f);
            }
            for(int i=0; i<3; ++i)
            {
                float y=.189f+i*.116f;
                for(int j=0; j<20; ++j)
                {
                    V Ring(int n) => new V(x+Mathf.Sin(Mathf.PI*n/10)*.111f,y,z+Mathf.Cos(Mathf.PI*n/10)*.111f);
                    Rod(brass,Ring(j),Ring(j+1),.005f);
                }
            }
            Pool("Inspection lamp", new V(x,.306f,z-.036f), "FF893A", .52f, 1.78f);
            Batch("02 Inspection lamp");
        }

        void Architecture(Material wash)
        {
            Box(frame,0,.1f,4, 13,6,.3f);
            for (int i=-4;i<=4;++i)
            for (int j=-1;j<=1;++j)
                Box(concrete, i*1.41f, j*1.94f,3.82f,1.39f,1.918f,.14f);
            foreach(float x in new[]{-3.54f,-.7f,.7f,3.54f})
            {
                Box(frame,x,.3f,3.54f,.22f,5,.35f);
                Box(steel,x,.3f,3.345f,.285f,5,.05f);
                for (int j=0; j<9; ++j)
                    Box(frame,x,-1.54f+j*.466f,3.30f,.328f,.062f,.07f);
            }
            // Service hatch behind the opponent receives a cool pool of grazing light.
            Box(frame,2,.25f,3.636f,2.12f,3.29f,.17f);
            Box(wash,2,.26f,3.521f,1.986f,3.1f,.07f);
            Box(steel,2,1.79f,3.32f,1.51f,.16f,.226f);
            Box(ice,2,1.746f,3.2f,1.324f,.052f,.03f);
            Box(frame,2,1.88f,3.213f,1.59f,.115f,.341f);
            foreach (int s in Sides)
            {
                Box(frame, 2+s*.944f,.21f,3.456f, .044f,3.028f,.063f);
                for(int i=0;i<8;i++)
                    Box(steel,2+s*.957f,-.97f+i*.342f,3.407f,.087f,.066f,.042f);
            }
            Pool("Fluorescent spill",new V(2,1.41f,2.73f),"6BE4EE", 4.4f,2.68f);
            // Exhaust louvres across the left wall.
            Box(frame,-2.14f,.77f,3.554f, 2.276f,2.48f,.194f);
            for (int i=0; i<18; ++i)
                Piece(PrimitiveType.Cube, steel,new V(-2.136f,-.293f+i*.122f,3.409f),
                    new V(2.025f,.034f,.157f),Quaternion.Euler(37,0,0));
            Box(frame,-2.136f,.78f,3.274f,.037f,2.475f,.056f);
            Box(ember,-2.73f,1.697f,3.314f,.408f,.029f,.029f);
            Pool("Vent pilot",new V(-2.76f,1.586f,3.04f),"FF6E30",.57f,1.52f);
            Batch("03 Service hatch");
        }

        void Ducts()
        {
            foreach (int s in Sides)
            {
                for (int i=0; i<3; ++i)
                {
                    float radius = .173f - i*.043f;
                    float x = s*(3.154f+i*.304f), z=2.34f+i*.192f;
                    Post(i==1 ? brass : steel,x,z,-2.9f,4,radius);
                    for (int j=0; j<4; ++j)
                    {
                        float y = -1.4f+j*.914f+.13f*i;
                        Post(frame,x,z,y,y+.134f,radius+.022f);
                        Post(steel,x,z,y+.021f,y+.097f,radius+.036f);
                    }
                }
                for(int i=0; i<2; ++i)
                    Rod(steel,new V(s*2.5f,-.16f-i*.33f,1.476f),new V(s*2.5f,-.16f-i*.33f,3.6f),.131f);
            }
            Post(frame,-.946f,2.41f,-2.6f,3.3f,.16f);
            Post(brass,-1.237f,2.603f,-2.6f,3.3f,.068f);
            for(int j=0; j<6; ++j)
                Post(steel,-1.237f,2.603f,j*.53f-.56f,j*.53f-.477f,.088f);
            Box(frame,-1.619f,.651f,2.273f,.696f,1.21f,.4f);
            Box(steel,-1.619f,.655f,2.067f,.637f,1.141f,.049f);
            Box(frame,-1.619f,.957f,2.031f,.422f,.283f,.033f);
            for(int i=0;i<5;i++)
            {
                Box(steel,-1.619f,.862f+i*.046f,2.006f,.37f,.013f,.016f);
                Box(i<2?ember:frame,-1.82f+i*.101f,.65f,2.032f,.058f,.031f,.023f);
            }
            Batch("04 Pipe gallery");
        }

        void Opponent()
        {
            // A continuous, featureless profile, hunched slightly towards the table.
            (float y,float radius,float depth,float lean)[] profile = {
                (-1,.706f,.29f, .18f), (.31f,.733f,.35f,.17f), (.57f,.734f,.36f,.15f),
                (.717f,.70f,.334f,.14f), (.819f,.644f,.316f,.134f), (.878f,.562f,.30f,.122f),
                (.937f,.422f,.274f,.11f), (1,.251f,.213f,.09f), (1.057f,.177f,.174f,.067f),
                (1.159f,.16f,.171f,.048f), (1.226f,.204f,.204f,.032f),
                (1.334f,.246f,.242f,.013f), (1.455f,.266f,.264f,0), (1.561f,.261f,.26f,-.018f),
                (1.664f,.228f,.222f,-.031f), (1.735f,.159f,.174f,-.043f),
                (1.769f,.083f,.114f,-.05f), (1.785f,.001f,.001f,-.053f)
            };
            const int n=28;
            var vertices = new List<V>();
            var triangles = new List<int>();
            for (int j=0; j<profile.Length; ++j)
            for (int i=0; i<n; ++i)
            {
                var p=profile[j];
                var a=2*Mathf.PI*i/n;
                vertices.Add(new V(1.399f+p.lean+Mathf.Sin(a)*p.radius,p.y,1.588f+p.lean*1.72f+Mathf.Cos(a)*p.depth));
                if(j==0) continue;
                int left=j*n+i,right=j*n+(i+1)%n;
                triangles.AddRange(new[]{left-n,right-n,left,right-n,right,left});
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            Render("05 Opponent",mesh,black);
        }

        public static void Create() => new DuelRoom().Generate();

        void Generate()
        {
            if (!AssetDatabase.IsValidFolder("Assets/WireDuel/Art"))
                AssetDatabase.CreateFolder("Assets/WireDuel","Art");
            if (!AssetDatabase.IsValidFolder("Assets/WireDuel/Art/Room"))
                AssetDatabase.CreateFolder("Assets/WireDuel/Art","Room");
            var old=GameObject.Find(Root);
            if (old) Object.DestroyImmediate(old);
            room = new GameObject(Root).transform;
            Parts.Clear();
            Shapes.Clear();
            var oxide = Grain(false);
            var grain = Grain(true);
            frame=Paint("Dark iron","161D21",oxide,.27f,.31f);
            steel=Paint("Gunmetal","445053",oxide,.43f,.49f);
            brass=Paint("Patina","754731",oxide,.34f,.42f);
            concrete=Paint("Cast wall","364349",oxide);
            plate=Paint("Work surface","404647",grain,.39f,.28f);
            enamel=Paint("Stencilling","9E9A80",grain,.15f);
            warning=Paint("Caution","A47938",grain,.18f);
            light=Paint("Sodium","FFAE5D",unlit:1.47f);
            ice=Paint("Strip light","94E7E9",unlit:1.24f);
            ember=Paint("Pilot","FF693D",unlit:1.36f);
            black=Paint("Silhouette","000000",unlit:1);
            var wash=Paint("Enamel door","536364",oxide,.146f,.068f);
            Bench();
            Beacon();
            Architecture(wash);
            Ducts();
            Opponent();
        }
    }
}

