using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
using Assets.Scripts.Prack.BackSys.GameData;
[InitializeOnLoad] public static class ChatClarityPreview
{
    static ChatClarityPreview(){EditorApplication.update+=()=>{if(!File.Exists("Logs/chat-preview.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/chat-preview.request");Run();};}
    static void Run()
    {
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Camera camera=null;
        try {
            var root=new GameObject("Chat Preview",typeof(RectTransform),typeof(Canvas));EditorSceneManager.MoveGameObjectToScene(root,scene);
            var cameraGo=new GameObject("Preview camera",typeof(Camera));EditorSceneManager.MoveGameObjectToScene(cameraGo,scene);camera=cameraGo.GetComponent<Camera>();camera.scene=scene;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.03f,.16f,.07f);camera.orthographic=true;camera.orthographicSize=540;camera.transform.position=new Vector3(0,0,-10);
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var scaler=root.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1800,1080);
            var panel=new GameObject("Panel",typeof(RectTransform));panel.transform.SetParent(root.transform,false);var rect=(RectTransform)panel.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var chat=panel.AddComponent<MatchEquipmentChat>();chat.enabled=false;var type=typeof(MatchEquipmentChat);const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            void Set(string name,object value)=>type.GetField(name,flags).SetValue(chat,value);
            Set("font",Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF"));Set("rounded",type.GetMethod("CreateRoundedSprite",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null));
            var avatar=new GameObject("Avatar",typeof(RectTransform));avatar.transform.SetParent(panel.transform,false);var avatarRect=(RectTransform)avatar.transform;avatarRect.sizeDelta=new Vector2(100,100);avatarRect.anchoredPosition=new Vector2(-600,420);Set("ownAvatar",avatarRect);
            rt=new RenderTexture(900,540,24);camera.targetTexture=rt;Canvas.ForceUpdateCanvases();
            string[] phrases={"잘 부탁드립니다","조마조마하네요","한 수 가르쳐 주십시오","오, 공 진짜 잘 보셨네요","진짜 잘 쳤는데 안 맞았네요","재경기 하시죠","어 공 열렸다, 고맙다","치기 힘들텐데, 풀어보시오","이건 내 인생 샷이다","이걸 풀어내시네, 인정합니다","오, 공 진짜 잘 보셨네요","회전이 끝까지 살아있었네요.","첫 판부터 장난질이냐","젊은이 신사답게 행동해","확실하지 않으면 승부를 걸지 마라","내가 공쪽으로 내가 두드릉이야","손은 눈보다 빠르다","슬슬 오함마 준비해야 쓰것다"};
            var packs=Enumerable.Range(0,3).Select(i=>new MatchMessagePack{Name=new[]{"기본형","카리스마","영화광"}[i],Indices=Enumerable.Range(i*6,6).ToArray()}).ToArray();
            type.GetMethod("DrawPacks",flags).Invoke(chat,new object[]{new MatchEquipmentProfile{Messages=phrases,MessagePacks=packs}});
            foreach(var text in panel.GetComponentsInChildren<TMP_Text>())PopupTextClarity.Apply(text);
            Canvas.ForceUpdateCanvases();camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(900,540,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,900,540),0,0);image.Apply();File.WriteAllBytes("Logs/chat-clarity.png",image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);RenderTexture.active=old;
            File.WriteAllText("Logs/chat-preview.txt","PASS: three packs rendered at 900x540; "+panel.GetComponentsInChildren<TMP_Text>().Count()+" labels; normal weight="+panel.GetComponentsInChildren<TMP_Text>().First().fontSharedMaterial.GetFloat("_WeightNormal"));
        }catch(Exception e){File.WriteAllText("Logs/chat-preview.txt",e.ToString());}finally{if(camera)camera.targetTexture=null;if(rt)UnityEngine.Object.DestroyImmediate(rt);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
