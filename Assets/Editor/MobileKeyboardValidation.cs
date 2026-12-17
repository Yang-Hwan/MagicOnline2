using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MobileKeyboardValidation
{
    const string Folder = "Logs/MobileKeyboard/";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    static MobileKeyboardValidation()
    {
        EditorApplication.update += () =>
        {
            if (!File.Exists(Folder+"run.request") || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Folder+"run.request");
            Run();
        };
    }

    [MenuItem("Tools/Magic Online/Validate Mobile Keyboard")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory(Folder);
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
        var target = new RenderTexture(2340,1080,24);
        try
        {
            var roots = scene.GetRootGameObjects();
            var menu = BottomMenuView.Install(roots.SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single());
            menu.transform.parent.gameObject.SetActive(true);
            menu.SelectPage(0);
            var canvas = menu.GetComponentInParent<Canvas>();
            var camera = roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
            camera.scene=scene; camera.enabled=false; camera.rect=new Rect(0,0,1,1); camera.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera; canvas.planeDistance=1;
            int checks=0;
            void Check(bool ok,string description) { if (!ok) throw new Exception(description); checks++; }
            void Call(string method,params object[] args) => typeof(BottomMenuView).GetMethod(method,Private).Invoke(menu,args);
            RectTransform Find(string name) => menu.GetComponentsInChildren<RectTransform>().FirstOrDefault(t=>t.name==name);
            void Layout()
            {
                Canvas.ForceUpdateCanvases(); menu.Resize(); Canvas.ForceUpdateCanvases(); camera.Render();
            }
            void Keyboard(RectTransform field,int height)
            {
                var layout=field.GetComponent<MobileKeyboardLayout>();
                Check(layout,field.name+" has a mobile layout");
                typeof(MobileKeyboardLayout).GetMethod("Apply",Private).Invoke(layout,
                    new object[]{(float)height,new Rect(85,0,target.width-211,target.height)});
                Layout();
            }
            void Visible(RectTransform rect,int height)
            {
                var corners=new Vector3[4]; rect.GetWorldCorners(corners);
                float low=camera.WorldToScreenPoint(corners[0]).y, high=camera.WorldToScreenPoint(corners[1]).y;
                Check(low>=height && high<=target.height && high>low,$"{rect.name} at {low}..{high}, IME {height}");
            }

            Call("OpenPlayerPage",0); Call("OpenPlayerNickname"); Layout();
            var nickname=Find("NicknameInput");
            var card=Find("PlayerDialogCard");
            var original=card.anchoredPosition;
            Keyboard(nickname,600);
            var input=nickname.GetComponent<TMP_InputField>();
            input.text="나야당구왕";
            Check(Find("NicknameCount").GetComponent<TMP_Text>().text=="5/24" && !Find("SaveNickname"),"Compact controls");
            Visible(card,600); Visible(nickname,600);
            var position=card.anchoredPosition;
            Keyboard(nickname,720); Visible(nickname,720);
            Keyboard(nickname,600); Check(Vector2.Distance(position,card.anchoredPosition)<.01f,"No accumulated offset");
            Keyboard(nickname,0);
            Check(Vector2.Distance(card.anchoredPosition,original)<.01f && card.rect.height==550 && Find("SaveNickname") &&
                  !Find("NicknameCount") && input.text=="나야당구왕","Nickname and original dialog restored");
            camera.rect=new Rect(0,.1f,1,.8f); Layout();
            Keyboard(nickname,600); Visible(card,600);
            Check(camera.WorldToScreenPoint(card.TransformPoint(card.rect.max)).y<=camera.pixelRect.yMax,"Letterbox safe area");
            Keyboard(nickname,0); camera.rect=new Rect(0,0,1,1); Layout();
            Call("ClosePlayerPage");
            Call("OpenFriendSearch"); Layout();
            var friends=Find("FriendsPanel");
            var search=(RectTransform)friends.Find("Nickname");
            Keyboard(search,780); Visible(search,780); Visible((RectTransform)friends.Find("검색"),780); Keyboard(search,0);
            Call("OpenGuild");
            typeof(BottomMenuView).GetField("guildState",Private).SetValue(menu,new GuildState {
                Guild=new GuildInfo { Id=Guid.NewGuid().ToString(),Name="길드",Tag="TEST",MyRole="Leader",JoinMode="Open" }
            });
            Call("DrawGuild"); Layout();
            var chat=Find("GuildMessage");
            var chatPosition=((RectTransform)chat.parent).anchoredPosition;
            Keyboard(chat,600); Visible(chat,600); Visible((RectTransform)chat.parent.Find("보내기"),600);
            Keyboard(chat,0); Check(Vector2.Distance(((RectTransform)chat.parent).anchoredPosition,chatPosition)<.01f,"Chat restored");
            Call("GuildEditForm"); Layout();
            var notice=Find("DialogCard").Find("Notice") as RectTransform;
            Keyboard(notice,600); Visible(notice,600);
            Keyboard(notice,950); Visible(notice,950);
            Keyboard(notice,0); Check(notice.localScale==Vector3.one,"Multi-line scale restored");
            var description=(RectTransform)notice.parent.Find("Description");
            var form=(RectTransform)description.parent;
            var start=form.anchoredPosition;
            Keyboard(description,760); Visible(description,760);
            form.anchoredPosition+=Vector2.up*44;
            Keyboard(description,760); Keyboard(description,0);
            Check(Vector2.Distance(form.anchoredPosition,start+Vector2.up*44)<.01f,"Preserve asynchronous panel offsets");
            File.WriteAllText(Folder+"result.txt","PASS "+checks);
        }
        catch (Exception e) { File.WriteAllText(Folder+"result.txt",e.ToString()); throw; }
        finally { EditorSceneManager.ClosePreviewScene(scene); UnityEngine.Object.DestroyImmediate(target); }
    }
}
