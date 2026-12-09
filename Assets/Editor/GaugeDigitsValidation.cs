using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using Assets.Scripts.Sight.Surface.Pavilion;
[InitializeOnLoad]
public static class GaugeDigitsValidation
{
    static GaugeDigitsValidation(){EditorApplication.update+=Poll;}
    static void Poll(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/gauge-digits-test.request"))return;
        File.Delete("Logs/gauge-digits-test.request");try{Run();}catch(Exception e){File.WriteAllText("Logs/gauge-digits-test.txt",e.ToString());}}
    public static void Run(){
        int checks=0;void Check(bool b,string n){if(!b)throw new Exception(n);checks++;}
        Check(ElasticShotControls.HeldPercent(true,false,1,.75f,.2f)==75,"power");
        Check(ElasticShotControls.HeldPercent(true,false,2,.75f,.2f)==20,"follow");
        Check(ElasticShotControls.HeldPercent(false,false,1,.75f,.2f)==-1,"release hides immediately");
        Check(ElasticShotControls.HeldPercent(true,true,1,.75f,.2f)==-1,"blocked hides");
        Check(ElasticShotControls.HeldPercent(true,false,0,.75f,.2f)==-1,"unrelated control");
        Check(ElasticShotControls.HeldPercent(true,false,1,2,.2f)==100,"clamp");
        Check(ElasticShotControls.DigitColor(90)==ElasticShotControls.DigitColor(100),"red above 90");
        Check(ElasticShotControls.DigitColor(0).g>ElasticShotControls.DigitColor(0).r,"green zero");
        // Exercise the real controller callback, including the obsolete practice inMove=true field.
        foreach(var shotType in new[]{typeof(Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl),typeof(Assets.Scripts.Sight.Vital.Pavilion.ShotCtrl)}) {
            var go=new GameObject("Gauge callback regression");go.SetActive(false);
            bool saved=(bool)shotType.GetField("canControl").GetValue(null);
            try {
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var shot=go.AddComponent(shotType);
                var physicsField=shotType.GetField("physicsManager",flags);
                var physics=go.AddComponent(physicsField.FieldType);physicsField.SetValue(shot,physics);
                shotType.GetField("canControl").SetValue(null,true);
                var target=shotType.GetField("_targetEquip",flags);
                target.SetValue(shot,Enum.Parse(target.FieldType,"SlidePull"));
                var read=shotType.GetMethod("HeldGaugeValue",flags);
                Check((int)read.Invoke(shot,new object[]{true})>=0,"real callback permits idle held follow "+shotType.Namespace);
                target.SetValue(shot,Enum.Parse(target.FieldType,"SlidePower"));
                Check((int)read.Invoke(shot,new object[]{true})>=0,"real callback permits held power");
                Check((int)read.Invoke(shot,new object[]{false})==-1,"real callback release");
                physicsField.FieldType.GetProperty("inMove").GetSetMethod(true).Invoke(physics,new object[]{true});
                Check((int)read.Invoke(shot,new object[]{true})==-1,"real physics movement hides");
            }finally{shotType.GetField("canControl").SetValue(null,saved);UnityEngine.Object.DestroyImmediate(go);}
        }
        var scene=EditorSceneManager.NewPreviewScene();
        try{
            var root=new GameObject("Preview",typeof(RectTransform),typeof(Canvas));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            root.GetComponent<RectTransform>().sizeDelta=Vector2.zero;
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            var camGO=new GameObject("Camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGO,scene);
            var cam=camGO.GetComponent<Camera>();cam.scene=scene;cam.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);cam.orthographic=true;cam.orthographicSize=65;cam.transform.position=new Vector3(0,30,-10);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.03f,.07f,.055f);canvas.worldCamera=cam;
            int[] values={0,25,60,90,100};
            for(int i=0;i<values.Length;i++){
                var go=new GameObject("Test",typeof(RectTransform));go.transform.SetParent(root.transform,false);go.SetActive(false);
                var view=go.AddComponent<ElasticShotControls>();
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                void Set(string n,object v)=>typeof(ElasticShotControls).GetField(n,flags).SetValue(view,v);
                Set("canvasRoot",root.GetComponent<RectTransform>());Set("panel",go.GetComponent<RectTransform>());
                int value=values[i];Set("heldValue",(Func<int>)(()=>value));
                typeof(ElasticShotControls).GetMethod("BuildHeldLabel",flags).Invoke(view,new object[]{TMP_Settings.defaultFontAsset});
                var label=(TMP_Text)typeof(ElasticShotControls).GetField("heldLabel",flags).GetValue(view);
                var update=typeof(ElasticShotControls).GetMethod("UpdateHeldLabel",flags);
                update.Invoke(view,new object[]{false,1f,0f});Check(label.gameObject.activeSelf && label.text==value.ToString(),"visible "+value);
                Check(label.font.HasCharacters("0123456789"),"font digits");
                Check(label.font.faceInfo.familyName=="Coiny","rounded font loaded");
                value=-1;update.Invoke(view,new object[]{false,1f,0f});Check(!label.gameObject.activeSelf,"hidden release");
                value=values[i];update.Invoke(view,new object[]{false,1f,40f});Check(label.rectTransform.anchoredPosition.y==48,"follows cap");
                label.rectTransform.anchoredPosition=new Vector2((i-2)*125-56,0);
                label.ForceMeshUpdate();
            }
            Canvas.ForceUpdateCanvases();var rt=new RenderTexture(700,130,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;
            var tex=new Texture2D(700,130,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,700,130),0,0);tex.Apply();File.WriteAllBytes("Logs/gauge-digits-preview.png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
        File.WriteAllText("Logs/gauge-digits-test.txt","PASS "+checks+" checks");
    }
}
