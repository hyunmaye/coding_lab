using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WireDuel
{
    public static partial class DuelSetup
    {
        public const string Root = "Assets/WireDuel/";
        public const string ScenePath = Root + "Scenes/WireDuel.unity";
        const string Model = Root + "Models/WireCounter_CenterWires.fbx";
        const string PC = "Assets/Settings/PC_RPAsset.asset";
        const string QA = "Logs/WireQA/";

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!value) throw new InvalidOperationException("Missing " + path);
            return value;
        }

        static void Guard()
        {
            for (int i=0;i<SceneManager.sceneCount;i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("먼저 열려 있는 씬의 변경 사항을 저장하세요.");
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        }

        static Material Lit(Material original)
        {
            bool body = original.name == WireDevice.Names[6];
            string path = Root + "Art/" + original.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.name = original.name;
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetColor("_BaseColor", original.color);
            mat.SetFloat("_Metallic",body ? .42f : .04f);
            mat.SetFloat("_Smoothness",body ? .33f : .38f);
            if (!body)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",original.color.linear*.56f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static WireDevice Place()
        {
            var holder = new GameObject("Wire Counter  /  06");
            var device = holder.AddComponent<WireDevice>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Model),holder.transform);
            var r = device.surface = model.GetComponentInChildren<MeshRenderer>();
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            r.sharedMaterials = r.sharedMaterials.Select(Lit).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            var t = holder.transform;
            t.rotation=Quaternion.AngleAxis(68,Vector3.right)*Quaternion.Euler(0,180,0);
            t.localScale = Vector3.one * .80f;
            float low = float.MaxValue;
            var matrix = r.localToWorldMatrix;
            foreach (Vector3 v in mesh.vertices) low = Mathf.Min(low,matrix.MultiplyPoint3x4(v).y);
            t.position = new Vector3(0,.003f-low,-.25f);
            device.target = r.gameObject.AddComponent<MeshCollider>();
            device.target.convex = false;
            device.target.sharedMesh = mesh;
            Physics.SyncTransforms();
            device.Initialize();
            return device;
        }

        static Camera Stage()
        {
            RenderSettings.skybox=null;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.14f,.17f,.21f);
            RenderSettings.reflectionIntensity=.18f;
            var camera = new GameObject("Main Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            camera.tag="MainCamera";
            DuelTable.Frame(camera,Vector3.zero,0,16f/9);
            camera.nearClipPlane=.08f;
            camera.farClipPlane=24;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.014f,.023f,.026f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var key=new GameObject("Key  /  overhead").AddComponent<Light>();
            key.type=LightType.Directional;
            key.transform.rotation=Quaternion.Euler(46,33,-10);
            key.shadows=LightShadows.Soft;
            key.shadowStrength=.87f;
            key.intensity=.66f;
            key.color=new Color(1,.91f,.78f);
            RenderSettings.sun=key;
            var fill=new GameObject("Panel  /  cool bounce").AddComponent<Light>();
            fill.type=LightType.Point;
            fill.transform.position=new Vector3(.81f,1.32f,-1.52f);
            fill.color=new Color(.49f,.77f,1f);
            fill.range=2.9f;
            fill.intensity=.77f;
            return camera;
        }

        // Bake a visible point on each wire for opponent marks & automated mouse verification.
        // Prefer taps away from edges, and spread the marks vertically when wires run parallel.
        static void Probe(WireDevice device, Camera eye)
        {
            eye.aspect=16f/9;
            int[] pixels=new int[6];
            float[] best=Enumerable.Repeat(float.MaxValue,6).ToArray();
            float[] preferred={.35f,.28f,.38f,.33f,.44f,.30f};
            int body=0;
            for (int y=100;y<460;y++)
            for (int x=395;x<890;x++)
            {
                Vector2 uv = new Vector2(x/1280f,y/720f);
                int id=device.Hit(eye.ViewportPointToRay(uv),out var point);
                if (id < 0) { if(point!=Vector3.zero) body++; continue; }
                ++pixels[id];
                float score = Mathf.Abs(uv.y-preferred[id]) + Mathf.Abs(uv.x-.5f)*.03f;
                if (score>=best[id]) continue;
                for (int j=0;j<8;j++)
                {
                    float a = j*Mathf.PI/4;
                    var delta = new Vector2(Mathf.Cos(a)*1.65f/1280,Mathf.Sin(a)*1.65f/720);
                    if(device.Hit(eye.ViewportPointToRay(uv+delta),out _)!=id) score += .25f;
                }
                if(score>=best[id]) continue;
                best[id]=score;
                device.anchors[id]=point;
            }
            string log = $"Gray surface excluded: {body} rays\n";
            for(int i=0;i<6;i++)
            {
                var p=eye.WorldToViewportPoint(device.anchors[i]);
                if(pixels[i]<30 || device.Hit(eye.ViewportPointToRay(p),out _)!=i)
                    throw new Exception("No reliable hit for "+WireDevice.Names[i]);
                log += $"{WireDevice.Names[i]} {pixels[i]} visible pixels at 720p, test ({p.x*1280:F1}, {(1-p.y)*720:F1})\n";
            }
            eye.ResetAspect();
            File.WriteAllText(QA+"wire-hits.txt",log);
            Debug.Log(log);
        }

        [MenuItem("Wire Duel/Recreate 3D set")]
        public static void Create()
        {
            Guard();
            Directory.CreateDirectory(QA);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pipeline=Load<UniversalRenderPipelineAsset>(PC);
            GraphicsSettings.defaultRenderPipeline=pipeline;
            pipeline.msaaSampleCount=4;
            pipeline.shadowDistance=16;
            EditorUtility.SetDirty(pipeline);
            var eye=Stage();
            var device=Place();
            DuelRoom.Create();
            DuelTable.Frame(eye,device.transform.position,1,16f/9);
            Probe(device,eye);
            DuelTable.Frame(eye,device.transform.position,0,16f/9);
            Connect(eye,device);
            if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException(ScenePath);
            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(ScenePath,true)}
                .Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)
                .Select(s=>new EditorBuildSettingsScene(s.path,s.enabled && s.path!="Assets/Scenes/SampleScene.unity"))).ToArray();
            PlayerSettings.defaultScreenWidth=1280;
            PlayerSettings.defaultScreenHeight=720;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.defaultIsNativeResolution=false;
            AssetDatabase.SaveAssets();
            if (SceneView.lastActiveSceneView!=null)
                SceneView.lastActiveSceneView.LookAt(eye.transform.position+eye.transform.forward*3.6f,eye.transform.rotation,1.8f,false,true);
            if(!Application.isBatchMode) Preview();
        }

        static partial void Connect(Camera eye, WireDevice device);

        [MenuItem("Wire Duel/Preview")]
        public static void Preview()
        {
            var eye=Camera.main;
            var rt = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var old=RenderTexture.active;
            var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                eye.targetTexture=rt;
                eye.Render();
                RenderTexture.active=rt;
                texture.ReadPixels(new Rect(0,0,1280,720),0,0);
                texture.Apply();
                File.WriteAllBytes(QA+"set.png",texture.EncodeToPNG());
            }
            finally
            {
                eye.targetTexture=null; RenderTexture.active=old;
                UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}

