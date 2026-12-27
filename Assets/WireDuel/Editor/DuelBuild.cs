using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace WireDuel
{
    public static partial class DuelSetup
    {
        static partial void Connect(Camera eye, WireDevice device)
        {
            var table = new GameObject("Wire Duel  /  Game & HUD").AddComponent<DuelTable>();
            table.view=eye;
            table.device=device;
            table.regular=Load<Font>(Root+"Art/Fonts/DuelMedium.ttf");
            table.bold=Load<Font>(Root+"Art/Fonts/DuelBold.ttf");
            table.display=Load<Font>(Root+"Art/Fonts/DuelDisplay.ttf");
            table.speaker=table.gameObject.AddComponent<AudioSource>();
            table.speaker.playOnAwake=false;
            table.speaker.spatialBlend=0;
            table.buttonClick=Load<AudioClip>(Root+"Audio/Switch.wav");
            table.snip=Load<AudioClip>(Root+"Audio/Snip.wav");
            table.scanner=Load<AudioClip>(Root+"Audio/Scan.wav");
            table.relay=Load<AudioClip>(Root+"Audio/Relay.wav");
        }

        [MenuItem("Wire Duel/Check rules and saves")]
        public static void Check()
        {
            Directory.CreateDirectory(QA);
            string report=RuleChecks.Run()+"\n"+SaveChecks.Run()+"\n"+SessionChecks.Run();
            File.WriteAllText(QA+"rules.txt",report);
            Debug.Log(report);
        }

        [MenuItem("Wire Duel/Play checks")]
        public static void Play()
        {
            Guard();
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=ScenePath)
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
            Directory.CreateDirectory(QA);
            File.WriteAllText(QA+"play.request","check");
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Wire Duel/Build Windows x64")]
        public static void Release() => Build(false);

        [MenuItem("Wire Duel/Build test player")]
        public static void TestBuild() => Build(true);

        public static void BuildAndVerifyPlayers()
        {
            // Use the saved scene for both players. Test input is compiled out of the second one.
            Build(true);
            Build(false);
        }

        static void Build(bool test)
        {
            string directory = test ? "Builds/QA" : "Builds/Windows";
            string path=directory+(test ? "/WireDuelQA.exe" : "/WireDuel.exe");
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory(QA);
            string file=QA+(test ? "test-build.txt" : "build.txt");
            File.WriteAllText(file,"Building "+path);
            try
            {
                Guard();
                Check();
                var options = new BuildPlayerOptions
                {
                    target = BuildTarget.StandaloneWindows64,
                    scenes = new[]{ScenePath},
                    options = BuildOptions.StrictMode,
                    locationPathName = path,
                    extraScriptingDefines = test ? new[]{"WIRE_DUEL_QA"} : Array.Empty<string>()
                };
                var report=BuildPipeline.BuildPlayer(options);
                var r=report.summary;
                File.Copy(Root+"Art/Fonts/OFL.txt",directory+"/FontLicense.txt",true);
                var result=$"{r.result} {r.platform} {path}\n{r.totalErrors} errors, {r.totalWarnings} warnings, {r.totalSize} bytes, {r.totalTime}";
                File.WriteAllText(file,result);
                if(r.result!=BuildResult.Succeeded) throw new Exception(result);
                Debug.Log(result);
            }
            catch(Exception ex)
            {
                File.AppendAllText(file,"\n"+ex);
                Debug.LogException(ex);
                if(Application.isBatchMode) throw;
            }
        }
    }
}

