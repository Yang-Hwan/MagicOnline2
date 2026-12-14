using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
[InitializeOnLoad] public static class HudCoinTargetValidation
{
    static HudCoinTargetValidation(){EditorApplication.update+=()=>{if(!File.Exists("Logs/coin-target.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/coin-target.request");Run();};}
    static void Run(){var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Pavilion.unity");RenderTexture rt=null;Camera camera=null;try{
        var panel=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<PnlMatch>(true)).First();
        for(Transform t=panel.transform;t;t=t.parent)t.gameObject.SetActive(true);
        var canvas=panel.GetComponentInParent<Canvas>();var cr=(RectTransform)canvas.transform;canvas.renderMode=RenderMode.WorldSpace;cr.position=Vector3.zero;cr.localScale=Vector3.one;cr.rotation=Quaternion.identity;
        var go=new GameObject("Coin target camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);camera=go.GetComponent<Camera>();camera.scene=scene;camera.orthographic=true;camera.orthographicSize=540;camera.transform.position=new Vector3(0,0,-100);camera.farClipPlane=2000;canvas.worldCamera=camera;
        var hud=MatchHudView.Install(panel.transform);int checks=0;
        foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(2340,1080),new Vector2Int(1440,1080)}){
            rt=new RenderTexture(size.x,size.y,24);camera.targetTexture=rt;camera.aspect=(float)size.x/size.y;cr.sizeDelta=size;((RectTransform)panel.transform).sizeDelta=size;
            typeof(MatchHudView).GetMethod("RefreshLayout",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);Canvas.ForceUpdateCanvases();
            for(int side=0;side<2;side++)foreach(var amount in new[]{"+600","+120,000"}){
                var text=panel.transform.Find("PlayerBoxs/"+(side==0?"PlayerSelf":"PlayerOther")+"/TxtMatchCoin").GetComponent<TMP_Text>();text.text=amount;text.ForceMeshUpdate();
                if(!hud.TryGetScoreCoinScreenPoint(side,out var point))throw new Exception("Missing HUD target");
                var destination=HudCoinFlight.Project(camera,point,100);var screen=(Vector2)camera.WorldToScreenPoint(destination);var expected=(Vector2)camera.WorldToScreenPoint(text.transform.TransformPoint(text.textBounds.center));
                if(Vector2.Distance(screen,expected)>.1f)throw new Exception("Coin target misaligned "+size+" side "+side);checks++;
            }
            camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);rt=null;
        }
        File.WriteAllText("Logs/coin-target-result.txt","PASS: "+checks+" targets; both sides, short/long totals, 16:9 / phone / 4:3; screen error < 0.1 px");
    }catch(Exception e){File.WriteAllText("Logs/coin-target-result.txt",e.ToString());}finally{if(camera)camera.targetTexture=null;if(rt)UnityEngine.Object.DestroyImmediate(rt);EditorSceneManager.ClosePreviewScene(scene);}}
}
