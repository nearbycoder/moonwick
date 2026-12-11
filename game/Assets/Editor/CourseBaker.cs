using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MW.EditorTools
{
    /// Bakes the course into Resources/course.bytes (see World/CourseBake.cs): generates it from the seed here in the
    /// editor, writes what came out, then rebuilds a second course from those bytes the way a player will and refuses if
    /// it isn't the same course (fingerprint, the world print to the bit, and CourseHash over every stop and piece).
    /// Builder runs it before every player build. On CI (CI set) or with MW_BAKE_STRICT=1 it also refuses when the fresh
    /// bake differs from the committed one, so a machine whose editor generates differently can't ship an untested climb.
    public static class CourseBaker
    {
        public const string Path = "Assets/Resources/course.bytes";
        /// Set by a bake, cleared after each build and by any script reload: a player build that didn't bake first stops.
        static bool fresh;
        public static bool Debug;   // write Temp/bake-generated.txt and Temp/bake-rebuilt.txt

        [MenuItem("Moonwick/Bake course")]
        public static void Menu() => UnityEngine.Debug.Log(Bake());

        /// Builder's pre-build step.
        public static void ForBuild()
        {
            bool strict = Environment.GetEnvironmentVariable("MW_BAKE_STRICT") == "1" || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"));
            UnityEngine.Debug.Log(Bake(strict));
        }

        public static string Bake(bool strict = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new BuildFailedException("MW BAKE: leave play mode first");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool keepNoAssists = Course.NoAssists; Course.NoAssists = false; Course.ForceLive = true;
            // an empty scene of its own: beside the open one, or (a command-line build starts in an unsaved, untitled scene,
            // which can't have another opened beside it) in place of it
            var keepScene = SceneManager.GetActiveScene();
            bool alone = !keepScene.IsValid() || string.IsNullOrEmpty(keepScene.path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, alone ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                // generate
                var gen = Make(c => c.GenerateFromSeed());
                byte[] bytes = gen.Baked;
                string fp = gen.Fingerprint, world = gen.WorldPrint, exact = gen.WorldExact; int hops = gen.nodes.Count, pieces = gen.pieces.Count;
                var genHash = CourseHash.Of(gen);
                var genList = new System.Text.StringBuilder(); gen.WorldHash(genList);
                long genMs = sw.ElapsedMilliseconds;
                Clear(gen);

                // rebuild from the bytes, as a player does
                var back = Make(c => c.LoadBake(bytes));
                var backHash = CourseHash.Of(back);
                var backList = new System.Text.StringBuilder(); back.WorldHash(backList);
                if (Debug) { File.WriteAllText("Temp/bake-generated.txt", genList.ToString()); File.WriteAllText("Temp/bake-rebuilt.txt", backList.ToString()); }
                string got = $"fingerprint {back.Fingerprint} world {back.WorldPrint} exact {back.WorldExact} coursehash {backHash.exact} hops {back.nodes.Count} pieces {back.pieces.Count}";
                string want = $"fingerprint {fp} world {world} exact {exact} coursehash {genHash.exact} hops {hops} pieces {pieces}";
                Clear(back);
                if (got != want) throw new BuildFailedException($"MW BAKE FAILED: the bake rebuilds into a different course\n  generated {want}\n  rebuilt   {got}");

                // the bake on disk
                byte[] old = File.Exists(Path) ? File.ReadAllBytes(Path) : null;
                var oh = Course.Header(old);
                bool same = old != null && old.AsSpan().SequenceEqual(bytes);
                if (!same && strict && old != null)
                    throw new BuildFailedException($"MW BAKE FAILED (strict): this editor generates {fp} world {world}, but the committed bake is {oh.fingerprint} world {oh.world}. " +
                                                   "Bake on the machine that ran the bot and commit Resources/course.bytes, or unset MW_BAKE_STRICT.");
                if (!same)
                {
                    File.WriteAllBytes(Path, bytes);
                    AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport);
                }
                fresh = true;
                return $"MW BAKE ok: {(same ? "unchanged" : old == null ? "new" : $"changed from {oh.fingerprint} world {oh.world}")}; {want}; {bytes.Length / 1024} KB; generated in {genMs} ms, checked in {sw.ElapsedMilliseconds - genMs} ms";
            }
            finally
            {
                Course.NoAssists = keepNoAssists; Course.ForceLive = false;
                if (!alone)
                {
                    if (keepScene.IsValid()) SceneManager.SetActiveScene(keepScene);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static Course Make(Func<Course, System.Collections.IEnumerator> build)
        {
            var c = new GameObject("Course (bake)").AddComponent<Course>();
            Course.I = c;   // (Awake doesn't run outside play)
            var e = build(c);
            try { while (e.MoveNext()) { } }
            catch { Clear(c); throw; }
            return c;
        }

        /// Outside play nothing's OnDestroy runs, so the lists the pieces and beacons put themselves on are emptied here.
        static void Clear(Course c)
        {
            if (c) UnityEngine.Object.DestroyImmediate(c.gameObject);
            Piece.Active.Clear(); Piece.Volumes.Clear(); Beacon.All.Clear();
            Course.I = null; Kit.Building = false;
            Physics.SyncTransforms();
        }

        /// A player build that skipped the bake (Unity's own Build window, say) stops here instead of shipping a bake that
        /// may be stale.
        class Check : IPreprocessBuildWithReport, IPostprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(BuildReport report)
            {
                if (!fresh) throw new BuildFailedException("MW BAKE: build with MW.EditorTools.Builder (it bakes the course first), or run Moonwick > Bake course just before");
            }
            public void OnPostprocessBuild(BuildReport report) => fresh = false;
        }
    }
}
