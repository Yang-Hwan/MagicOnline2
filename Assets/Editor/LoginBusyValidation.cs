using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Come;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class LoginBusyValidation
{
    static bool running;
    static LoginBusyValidation(){EditorApplication.update+=()=>{
        if(running||!File.Exists("Logs/login-busy.request")||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete("Logs/login-busy.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Login Busy Lock")]
    public static async void Run()
    {
        if(running)return;running=true;
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Come.unity");
        bool offline=GameApiClient.OfflineForDevelopmentTest;int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        try{
            GameApiClient.OfflineForDevelopmentTest=true;
            var roots=scene.GetRootGameObjects();
            var panel=roots.SelectMany(r=>r.GetComponentsInChildren<PnlLogin>(true)).Single();
            foreach(Transform sibling in panel.transform.parent)sibling.gameObject.SetActive(sibling==panel.transform);
            var id=panel.transform.Find("InpId").GetComponent<TMP_InputField>();
            var pw=panel.transform.Find("InpPw").GetComponent<TMP_InputField>();
            var login=panel.transform.Find("BtnLogin").GetComponent<Button>();
            var entry=panel.transform.Find("BtnEntry").GetComponent<Button>();
            var guest=panel.transform.Find("BtnGuest").GetComponent<Button>();
            var message=roots.SelectMany(r=>r.GetComponentsInChildren<TextMeshProUGUI>(true)).Single(t=>t.name=="TxtRetMsg");
            Check(StarryLoginView.Apply(panel,id,pw,login,entry,message),"Login view exists");
            var view=panel.GetComponent<StarryLoginView>();view.SetSocialAvailability(true,true);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Set(string name,object value)=>typeof(PnlLogin).GetField(name,flags).SetValue(panel,value);
            Set("inpId",id);Set("inpPw",pw);Set("imgId",id.GetComponent<Image>());Set("imgPw",pw.GetComponent<Image>());
            Set("btnLogin",login);Set("btnEntry",entry);Set("btnGuest",guest);
            typeof(LoginBase).GetField("txtMsg",flags).SetValue(panel,message);
            var run=typeof(PnlLogin).GetMethod("RunLogin",flags);
            var setBusy=typeof(PnlLogin).GetMethod("SetLoginBusy",flags);
            Task Run(Func<Task<bool>> operation)=>(Task)run.Invoke(panel,new object[]{operation});
            panel.transform.Find("BtnHashKey").gameObject.SetActive(false);
            var operations=OperationsPanel.Install((RectTransform)panel.transform,id.fontAsset,true,()=>login.interactable);
            var news=panel.transform.Find("Operations/Announcements").GetComponent<Button>();
            var support=panel.transform.Find("Operations/Support").GetComponent<Button>();
            var controls=new Selectable[]{id,pw,login,entry,guest,view.NaverButton,view.GoogleButton,news,support};
            var canvas=panel.GetComponentInParent<Canvas>();var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();camera.scene=scene;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            camera.rect=new Rect(0,0,1,1);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            void Render(string name,int width,int height,bool checkLinks)
            {
                var target=new RenderTexture(width,height,24);camera.targetTexture=target;
                var previous=RenderTexture.active;
                try{
                    Canvas.ForceUpdateCanvases();typeof(StarryLoginView).GetMethod("Resize",flags).Invoke(view,null);Canvas.ForceUpdateCanvases();camera.Render();
                    if(checkLinks){
                        var raycaster=canvas.GetComponent<GraphicRaycaster>();
                        foreach(var link in new[]{news,support}){
                            var rect=(RectTransform)link.transform;
                            var label=link.GetComponentInChildren<TMP_Text>();
                            var corners=new Vector3[4];rect.GetWorldCorners(corners);
                            Check(corners.Select(c=>camera.WorldToScreenPoint(c)).All(p=>p.x>=0&&p.x<=width&&p.y>=0&&p.y<=height),name+" footer outside safe area");
                            Check(!label.isTextTruncated&&!label.isTextOverflowing,name+" clipped "+link.name);
                            // Probe the icon center and the text separately.
                            foreach(float x in new[]{label.rectTransform.anchoredPosition.x-37,rect.rect.width*.62f}){
                                var point=camera.WorldToScreenPoint(rect.TransformPoint(new Vector2(x,rect.rect.center.y)));
                                var hits=new System.Collections.Generic.List<RaycastResult>();
                                raycaster.Raycast(new PointerEventData(EventSystem.current){position=point},hits);
                                Check(hits.Count>0&&hits[0].gameObject==link.gameObject,name+" blocked "+link.name);
                            }
                        }
                    }
                    RenderTexture.active=target;var image=new Texture2D(width,height,TextureFormat.RGB24,false);
                    try{image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();Directory.CreateDirectory("Logs");File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());}
                    finally{UnityEngine.Object.DestroyImmediate(image);}
                }finally{RenderTexture.active=previous;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);}
            }
            Render("login-footer",1920,1080,true);
            Render("login-footer-tablet",1024,768,true);
            Render("login-footer-wide",2560,1080,true);
            Check(panel.transform.Find("Operations").GetSiblingIndex()<panel.transform.Find("Credentials").GetSiblingIndex(),"Credentials shade covers footer links");
            news.onClick.Invoke();
            Check(operations.Showing&&panel.transform.Find("Notices/Retry"),"Offline announcements show retry");
            panel.transform.Find("Notices/Back/Button").GetComponent<Button>().onClick.Invoke();
            support.onClick.Invoke();
            Check(operations.Showing&&panel.transform.Find("Notices/Done"),"Account help opens");
            panel.transform.Find("Notices/Done/Button").GetComponent<Button>().onClick.Invoke();
            Check(!operations.Showing,"Return to login from help");
            var authenticated=new TaskCompletionSource<bool>();var profileReady=new TaskCompletionSource<bool>();
            var loading=Run(async()=>{await authenticated.Task;view.SetBusyMessage("플레이어 정보를 준비하고 있습니다.");await profileReady.Task;return true;});
            Check(controls.All(c=>!c.IsInteractable()),"Every button and input is locked during authentication");
            news.onClick.Invoke();support.onClick.Invoke();
            Check(!operations.Showing,"Busy login guards footer callbacks");
            var group=panel.GetComponent<CanvasGroup>();
            Check(group&&!group.interactable&&group.blocksRaycasts,"Root group prevents mouse/keyboard interaction without click-through; group="+(group?$"{group.interactable}/{group.blocksRaycasts}":"missing")+" operation="+loading.Status+" error="+loading.Exception?.GetBaseException());
            var overlay=panel.transform.Find("LoginBusyOverlay");
            Check(overlay&&overlay.gameObject.activeSelf&&overlay.GetComponent<Image>().raycastTarget,"Visible progress overlay blocks pointer input");
            Check(overlay.GetComponent<Canvas>().overrideSorting&&overlay.GetComponent<GraphicRaycaster>(),"Progress overlay stays above other UI and has its own input blocker");
            Check(overlay.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("로그인 중입니다")),"Busy status is visible");
            authenticated.SetResult(true);await Task.Yield();
            Check(!loading.IsCompleted&&controls.All(c=>!c.IsInteractable()),"Finishing social authentication does not unlock pending profile preparation");
            view.SetSocialAvailability(false,true);
            Check(!view.GoogleButton.IsInteractable()&&!view.NaverButton.IsInteractable(),"Late provider availability cannot unlock a login in progress");
            panel.BtnGuest_Click();
            Check(!loading.IsCompleted&&!group.interactable,"Repeated login/guest clicks cannot replace pending operation");
            var future=new GameObject("FutureButton",typeof(RectTransform),typeof(Image),typeof(Button));future.transform.SetParent(panel.transform,false);
            Check(!future.GetComponent<Button>().IsInteractable(),"New child controls inherit login lock");UnityEngine.Object.DestroyImmediate(future);

            Render("login-busy",1920,1080,false);
            profileReady.SetResult(true);await loading;
            Check(!group.interactable&&overlay.gameObject.activeSelf,"Successful handoff stays locked until login scene is replaced");
            setBusy.Invoke(panel,new object[]{false});
            try{await Run(()=>Task.FromException<bool>(new InvalidOperationException("TestConnectionFailed")));throw new Exception("Failure did not propagate");}
            catch(InvalidOperationException ex){Check(ex.Message=="TestConnectionFailed","Network failure is propagated for user-facing message");}
            Check(group.interactable&&!overlay.gameObject.activeSelf,"Failure clears progress overlay and restores interaction");
            Check(login.IsInteractable()&&entry.IsInteractable()&&guest.IsInteractable()&&id.IsInteractable()&&pw.IsInteractable(),"Manual retry controls are restored after failure");
            Check(!view.NaverButton.IsInteractable()&&view.GoogleButton.IsInteractable(),"Failure preserves provider availability");
            Check(news.IsInteractable()&&support.IsInteractable(),"Failure restores footer links");
            await Run(()=>Task.FromResult(false));
            Check(group.interactable&&!overlay.gameObject.activeSelf,"Missing auto-login credentials do not leave screen locked");
            File.WriteAllText("Logs/login-busy-result.txt",$"PASS: {checks} login footer, lock, delayed profile handoff, progress overlay and retry checks.");
        }catch(Exception ex){File.WriteAllText("Logs/login-busy-result.txt",ex.ToString());Debug.LogException(ex);}
        finally{GameApiClient.OfflineForDevelopmentTest=offline;EditorSceneManager.ClosePreviewScene(scene);running=false;}
    }
}
