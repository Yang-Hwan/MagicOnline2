#if UNITY_EDITOR
using System.IO;
using Assets.Scripts.Exert.BackSys;
using UnityEditor;
using UnityEngine;

// The selected resource is included in player builds as well as Editor Play Mode.
public static class GameApiServerMenu
{
    const string ConfigPath = "Assets/Resources/GameApiConfig.json";
    const string Railway = "https://gameapi-production-f56e5269.up.railway.app";
    const string Local = "http://127.0.0.1:5080";
    const string RailwayMenu = "Tools/Game API/서버 선택/Railway";
    const string LocalMenu = "Tools/Game API/서버 선택/Local (127.0.0.1)";

    [MenuItem(RailwayMenu)]
    static void SelectRailway() => Select(Railway);

    [MenuItem(LocalMenu)]
    static void SelectLocal() => Select(Local);

    [MenuItem(RailwayMenu, true)]
    static bool ValidateRailway() => Validate(RailwayMenu, Railway);

    [MenuItem(LocalMenu, true)]
    static bool ValidateLocal() => Validate(LocalMenu, Local);

    static bool Validate(string menu, string url)
    {
        var config = File.Exists(ConfigPath)
            ? JsonUtility.FromJson<GameApiClient.Config>(File.ReadAllText(ConfigPath)) : null;
        Menu.SetChecked(menu, config?.BaseUrl?.TrimEnd('/') == url);
        return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
    }

    static void Select(string url)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var config = new GameApiClient.Config { BaseUrl = url };
        File.WriteAllText(ConfigPath, JsonUtility.ToJson(config, true) + "\n", new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(ConfigPath, ImportAssetOptions.ForceSynchronousImport);
        GameApiClient.ReloadEndpointForEditor();
        Debug.Log("[Game API] 접속 서버: " + GameApiClient.BaseUrl +
            "\n다음 Play 및 빌드에 적용됩니다. 서버별 계정은 별개입니다.");
    }

    [MenuItem("Tools/Game API/현재 서버 확인")]
    static void ShowCurrent() => EditorUtility.DisplayDialog("Game API 접속 서버", GameApiClient.BaseUrl +
        "\n\n선택한 서버는 다음 빌드에도 적용됩니다.\nLocal은 현재 PC에서 실행 중인 서버를 사용합니다.", "확인");
}
#endif
