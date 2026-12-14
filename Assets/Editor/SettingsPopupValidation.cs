using System;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class SettingsPopupValidation
{
    static SettingsPopupValidation(){EditorApplication.update+=()=>{if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists("Logs/settings-popup.request"))return;File.Delete("Logs/settings-popup.request");Run();};}
    [MenuItem("Tools/Magic Online/Validate Settings Popup")]
    public static void Run()
    {
        var scene=EditorSceneManager.NewPreviewScene();RenderTexture target=null;Texture2D background=null;
        try {
            var go=new GameObject("Settings preview",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            var camGo=new GameObject("Preview camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo,scene);
            var camera=camGo.GetComponent<Camera>();camera.scene=scene;camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            target=new RenderTexture(1672,941,24);camera.targetTexture=target;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();
            var rect=new GameObject("Design",typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(go.transform,false);rect.sizeDelta=new Vector2(1672,941);
            if(File.Exists("Logs/BottomMenu/0.png")){
                background=new Texture2D(2,2);background.LoadImage(File.ReadAllBytes("Logs/BottomMenu/0.png"));
                var bg=new GameObject("Reference",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();bg.transform.SetParent(rect,false);bg.rectTransform.sizeDelta=rect.sizeDelta;bg.texture=background;
            }
            var view=go.AddComponent<BottomMenuView>();var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            typeof(BottomMenuView).GetField("design",flags).SetValue(view,rect);
            var font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            typeof(BottomMenuView).GetField("font",flags).SetValue(view,font);
            typeof(BottomMenuView).GetField("textMaterial",flags).SetValue(view,new Material(font.material));
            typeof(BottomMenuView).GetMethod("Settings",flags).Invoke(view,null);
            var sliders=go.GetComponentsInChildren<Slider>();if(sliders.Length!=3)throw new Exception("Expected three audio sliders");
            foreach(var slider in sliders)foreach(float value in new[]{0f,.3f,.65f,1f}){
                slider.SetValueWithoutNotify(value);Canvas.ForceUpdateCanvases();
                var corners=new Vector3[4];slider.fillRect.GetWorldCorners(corners);
                var handle=slider.handleRect.TransformPoint(slider.handleRect.rect.center);
                if(Mathf.Abs(corners[2].x-handle.x)>.05f)throw new Exception("Fill/handle mismatch "+slider.name+" "+value);
            }
            sliders[0].SetValueWithoutNotify(GameAudio.MusicVolume);sliders[1].SetValueWithoutNotify(GameAudio.GameVolume);sliders[2].SetValueWithoutNotify(GameAudio.UiVolume);
            var settingsPanel=rect.Find("Modal/SettingsPanel");
            if(settingsPanel.Find("Close")||settingsPanel.Find("CloseButton"))throw new Exception("Separate close button must not exist");
            if(!settingsPanel.Find("Done"))throw new Exception("Missing confirmation button");
            bool hadVibration=PlayerPrefs.HasKey(TurnFeedback.VibrationPreference),vibration=TurnFeedback.VibrationEnabled;
            try {
                var haptic=settingsPanel.Find("TurnVibration/Hit").GetComponent<Button>();
                haptic.onClick.Invoke();
                if(TurnFeedback.VibrationEnabled==vibration)throw new Exception("Turn vibration preference did not change");
                haptic.onClick.Invoke();
                if(TurnFeedback.VibrationEnabled!=vibration)throw new Exception("Turn vibration preference did not restore");
            }finally{TurnFeedback.VibrationEnabled=vibration;if(!hadVibration)PlayerPrefs.DeleteKey(TurnFeedback.VibrationPreference);PlayerPrefs.Save();}
            bool muted=GameAudio.Muted;bool hadMuted=PlayerPrefs.HasKey("Audio.Muted");
            try {
                settingsPanel.Find("SoundToggle/Hit").GetComponent<Button>().onClick.Invoke();
                if(GameAudio.Muted==muted)throw new Exception("Sound toggle did not change preference");
                settingsPanel.Find("SoundToggle/Hit").GetComponent<Button>().onClick.Invoke();
                if(GameAudio.Muted!=muted)throw new Exception("Sound toggle did not restore preference");
            }finally{GameAudio.SetMuted(muted);if(!hadMuted)PlayerPrefs.DeleteKey("Audio.Muted");PlayerPrefs.Save();}
            bool hadTrack=PlayerPrefs.HasKey("Audio.Track");int previousTrack=PlayerPrefs.GetInt("Audio.Track",0);
            try {
                var choice=rect.Find("Modal/SettingsPanel/MusicChoice");
                if(!choice)throw new Exception("Missing music selector");
                var dropdown=choice.GetComponentInChildren<TMP_Dropdown>();
                if(!dropdown||dropdown.options.Count!=GameAudio.MusicTitles.Length)throw new Exception("Missing music dropdown options");
                GameAudio.SelectMusic(0);
                for(int i=0;i<GameAudio.MusicTitles.Length;i++){
                    dropdown.value=i;
                    if(GameAudio.MusicSelection!=i||dropdown.captionText.text!=GameAudio.MusicTitles[i])throw new Exception("Music dropdown/persistence mismatch");
                }
                dropdown.value=0;
                var clip=Resources.Load<AudioClip>("Audio/BrightDay");
                if(!clip||clip.length<60)throw new Exception("Missing bright music loop");
            } finally {if(hadTrack)PlayerPrefs.SetInt("Audio.Track",previousTrack);else PlayerPrefs.DeleteKey("Audio.Track");PlayerPrefs.Save();}
            if(!go.GetComponentInChildren<ModalBackdrop>())throw new Exception("Missing outside dismissal");
            Canvas.ForceUpdateCanvases();foreach(var g in go.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);}Canvas.ForceUpdateCanvases();camera.Render();
            var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1672,941,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1672,941),0,0);image.Apply();File.WriteAllBytes("Logs/settings-popup.png",image.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);
            void CaptureAccount(string file)
            {
                // Run the same clarity pass as ModalSurface.LateUpdate in play mode.
                foreach(var text in go.GetComponentsInChildren<TMP_Text>()) PopupTextClarity.Apply(text);
                Canvas.ForceUpdateCanvases();
                foreach(var g in go.GetComponentsInChildren<Graphic>()){g.SetAllDirty();g.Rebuild(CanvasUpdate.PreRender);}
                Canvas.ForceUpdateCanvases();camera.Render();
                var old=RenderTexture.active;
                var output=camera.targetTexture;
                var shot=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);
                try {RenderTexture.active=output;shot.ReadPixels(new Rect(0,0,output.width,output.height),0,0);shot.Apply();File.WriteAllBytes("Logs/"+file+".png",shot.EncodeToPNG());}
                finally {RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(shot);}
            }
            foreach(bool guest in new[]{false,true})
            foreach(bool switching in new[]{true,false})
            {
                typeof(BottomMenuView).GetMethod("DrawSettings",flags).Invoke(view,new object[]{true,guest,"당구초보123456"});
                var actions=rect.Find("Modal/SettingsPanel/AccountActions");
                if(!actions || !rect.Find("Modal/SettingsPanel/Account") || actions.GetComponentsInChildren<Button>().Length!=2)
                    throw new Exception("Missing account controls");
                if(!guest && switching) {
                    var current=rect.Find("Modal/SettingsPanel");
                    var configure=typeof(BottomMenuView).GetMethod("ConfigureSettingsProvider",flags);
                    var naver=current.Find("NaverLink").GetComponent<Button>();var naverStatus=current.Find("NaverStatus").GetComponent<TMP_Text>();
                    var google=current.Find("GoogleLink").GetComponent<Button>();var googleStatus=current.Find("GoogleStatus").GetComponent<TMP_Text>();
                    configure.Invoke(view,new object[]{current,naver,naverStatus,"naver","네이버",true,true,new Func<bool>(()=>true)});
                    configure.Invoke(view,new object[]{current,google,googleStatus,"google","구글",false,false,new Func<bool>(()=>true)});
                    if(naver.interactable||naverStatus.text!="연동됨"||google.interactable||googleStatus.text!="준비 중")throw new Exception("Invalid linked/unavailable provider state");
                    configure.Invoke(view,new object[]{current,google,googleStatus,"google","구글",true,false,new Func<bool>(()=>true)});
                    if(!google.interactable||googleStatus.text!="연동하기")throw new Exception("Unlinked provider must allow linking");
                    CaptureAccount("settings-account");
                    foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1000,800),new Vector2Int(2560,1080)}) {
                        var renderTarget=new RenderTexture(size.x,size.y,24);camera.targetTexture=renderTarget;
                        camera.Render();Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                        foreach(var control in current.GetComponentsInChildren<Selectable>()) {
                            var corners=new Vector3[4];((RectTransform)control.transform).GetWorldCorners(corners);
                            foreach(var corner in corners){var screen=camera.WorldToScreenPoint(corner);if(screen.x< -1||screen.x>size.x+1||screen.y< -1||screen.y>size.y+1)throw new Exception("Settings control clipped: "+control.name+" "+size+" at "+screen+" canvas "+((RectTransform)go.transform).rect+" scale "+rect.localScale);}
                        }
                        CaptureAccount("settings-account-"+size.x+"x"+size.y);
                        camera.targetTexture=target;UnityEngine.Object.DestroyImmediate(renderTarget);
                    }
                    Canvas.ForceUpdateCanvases();view.Resize();Canvas.ForceUpdateCanvases();
                }
                actions.Find(switching?"SwitchAccount":"Logout").GetComponent<Button>().onClick.Invoke();
                var dialog=rect.Find("Modal/AccountExit");
                if(!dialog || (dialog.Find("ProtectGuest")!=null)!=guest ||
                    dialog.Find("ContinueLabel").GetComponent<TMP_Text>().text!=(switching?"계정 전환":"로그아웃"))
                    throw new Exception("Wrong account warning or action");
                if (guest && switching)CaptureAccount("settings-guest");
                dialog.Find("Cancel").GetComponent<Button>().onClick.Invoke();
                if(!rect.Find("Modal/SettingsPanel"))throw new Exception("Cancel did not return to settings");
            }
            // Shared backdrop delegates to this close method; test cleanup without changing volume preferences.
            rect.Find("Modal/SettingsPanel/Done").GetComponent<Button>().onClick.Invoke();
            if(rect.Find("Modal"))throw new Exception("Modal did not close");
            File.WriteAllText("Logs/settings-popup-result.txt","PASS: sound settings, account actions, switch/logout, guest warnings and cancel. Rendered settings-account.png and settings-guest.png.");
        }catch(Exception e){File.WriteAllText("Logs/settings-popup-result.txt","FAIL: "+e);Debug.LogException(e);}
        finally{if(target)UnityEngine.Object.DestroyImmediate(target);if(background)UnityEngine.Object.DestroyImmediate(background);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
