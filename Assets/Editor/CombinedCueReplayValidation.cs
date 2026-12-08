// Runs both the redesigned shop checks and the restored gameplay/replay checks.
[UnityEditor.InitializeOnLoad]
public static class CombinedCueReplayValidation
{
    static CombinedCueReplayValidation()
    {
        UnityEditor.EditorApplication.update += () => {
            const string request="Logs/combined-cue-replay.request";
            if(UnityEditor.EditorApplication.isCompiling||UnityEditor.EditorApplication.isUpdating||UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||!System.IO.File.Exists(request))return;
            System.IO.File.Delete(request);
            Run();
        };
    }
    public static void Run()
    {
        MatchReplayStateValidation.Run(false);
        CueAccessShopValidation.Run();
        PlayerCueDesignValidation.Run();
        GameplayViewportValidation.Run();
        AllCueDisplayValidation.Run();
        MultiplayerCueDisplayValidation.Run();
        MatchMenuValidation.Run();
    }
}
