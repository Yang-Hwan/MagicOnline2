using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.ChartData;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MatchPhaseValidation
{
    static MatchPhaseValidation()
    {
        EditorApplication.update += () => {
            const string request = "Logs/match-phase.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(request); Run();
        };
    }
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    [MenuItem("Tools/Magic Online/Validate Match Phase Motion")]
    public static void Run()
    {
        checks = 0;
        var fixture = new GameObject("Match phase fixture", typeof(RectTransform), typeof(Canvas));
        try
        {
            fixture.GetComponent<RectTransform>().sizeDelta = new Vector2(1200, 700);
            foreach (string name in new[] { "ready", "start", "finish" })
            {
                var art = Resources.Load<Texture2D>("Gameplay/match-" + name);
                Check(art && art.width > 1000 && art.height > 300, "Missing high resolution " + name);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(art));
                Check(importer.alphaIsTransparency && !importer.mipmapEnabled, "Title transparency/import " + name);
            }
            foreach (string name in new[] { "MatchReady", "MatchGo", "MatchFinish" })
                Check(Resources.Load<AudioClip>("Audio/" + name), "Missing sound " + name);
            MatchPhaseMotion.BeginMatch(fixture);
            Check(MatchPhaseMotion.BlocksInput && !MatchPhaseMotion.OpeningComplete, "Input must wait before READY");
            var presenter = fixture.GetComponent<MatchPhaseMotion>();
            double now = 10; int completed = 0;
            var routine = (IEnumerator)typeof(MatchPhaseMotion).GetMethod("Open", Private).Invoke(presenter,
                new object[] { (Action)(() => completed++), 10.5, (Func<double>)(() => now) });
            var stack = new Stack<IEnumerator>(); stack.Push(routine);
            // Manually advance the same nested timeline with a deterministic network clock.
            for (int frame = 0; stack.Count > 0 && frame < 400; frame++, now += .01)
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                    break;
                }
                if (now < 10.5 + MatchPhaseMotion.OpeningDuration - .001)
                    Check(completed == 0 && MatchPhaseMotion.BlocksInput, "Clock/input released before START exit");
            }
            Check(completed == 1 && MatchPhaseMotion.OpeningComplete && !MatchPhaseMotion.BlocksInput, "START completion callback exactly once");
            Check(!fixture.transform.Find("Match Phase Overlay").gameObject.activeSelf, "Opening overlay did not hide");
            var finish = MatchPhaseMotion.Finish(); Check(finish.MoveNext(), "FINISH was skipped");
            Check(!MatchPhaseMotion.Finish().MoveNext(), "FINISH repeated on server status update");
            MatchPhaseMotion.HideFinish();
            MatchPhaseMotion.BeginMatch(fixture);
            Check(MatchPhaseMotion.NeedsFinish && !MatchPhaseMotion.OpeningComplete, "Rematch did not reset presentation");
            presenter.enabled = false;
            Check(!MatchPhaseMotion.BlocksInput, "Disabled presenter retained input blocker");
            presenter.enabled = true;
            MatchPhaseMotion.BeginMatch(fixture);
            fixture.SetActive(false);
            Check(!MatchPhaseMotion.BlocksInput, "Leaving match retained input blocker");

            var hall = new SkillMatchData { HallIdx = 1, MatchBall = 3, TargetHit = 5, MatchCushion = 3, MatchTotMin = 5 };
            var session = new MatchStartSession("test", "rules", MatchConfiguration.Online(hall, "A", "B", 0, 0, 30), 1, 2, 0);
            session.AcceptConfiguration(1, "test", "rules"); session.AcceptConfiguration(2, "test", "rules");
            session.MarkSceneReady(1, "test", "rules");
            Check(!session.CommitStart(1, "test", 20), "Started before both players loaded");
            session.MarkSceneReady(2, "test", "rules");
            Check(!session.CommitStart(2, "test", 20), "Peer supplied start clock");
            Check(!session.CommitStart(1, "test", double.NaN), "Invalid start clock accepted");
            Check(session.CommitStart(1, "test", 20) && session.PresentationStartTime == 20, "Shared start clock lost");
            Check(!session.CommitStart(1, "test", 21) && session.PresentationStartTime == 20, "Duplicate start reset clock");
            File.WriteAllText("Logs/match-phase-validation.txt", "PASS " + checks + " checks");
        }
        catch (Exception e) { File.WriteAllText("Logs/match-phase-validation.txt", e.ToString()); throw; }
        finally { UnityEngine.Object.DestroyImmediate(fixture); }
    }
}
