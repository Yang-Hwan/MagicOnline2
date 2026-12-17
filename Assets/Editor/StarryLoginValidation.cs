using System;
using System.IO;
using System.Reflection;
using System.Linq;
using Assets.Scripts.Sight.Surface.Come;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class StarryLoginValidation
{
    static StarryLoginValidation()
    {
        EditorApplication.update += () =>
        {
            const string request = "Logs/login-starry-validation.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(request); Run();
        };
    }
    public static void Run()
    {
        UnityEngine.SceneManagement.Scene preview = default;
        try
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Login/StarrySky.png");
            importer.textureType = TextureImporterType.Default; importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            preview = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Come.unity");
            var roots = preview.GetRootGameObjects();
            var panel = roots.SelectMany(r => r.GetComponentsInChildren<PnlLogin>(true)).Single();
            foreach (Transform sibling in panel.transform.parent) sibling.gameObject.SetActive(sibling == panel.transform);
            var id = panel.transform.Find("InpId").GetComponent<TMP_InputField>();
            var pw = panel.transform.Find("InpPw").GetComponent<TMP_InputField>();
            var login = panel.transform.Find("BtnLogin").GetComponent<Button>();
            var register = panel.transform.Find("BtnEntry").GetComponent<Button>();
            var msg = roots.SelectMany(r => r.GetComponentsInChildren<TextMeshProUGUI>(true)).Single(t => t.name == "TxtRetMsg");
            Require(StarryLoginView.Apply(panel, id, pw, login, register, msg, "google"), "View apply failed");
            var guest = panel.transform.Find("BtnGuest").GetComponent<Button>();
            Require(guest.gameObject.activeSelf && guest.GetComponentInChildren<TMP_Text>().text.Contains("바로 시작하기"), "Guest button missing");
            var view=panel.GetComponent<StarryLoginView>();
            Require(view.NaverButton && view.GoogleButton, "Social buttons missing");
            Require(!view.NaverButton.interactable && !view.GoogleButton.interactable, "Unconfigured providers must be disabled");
            view.SetSocialAvailability(true,false);
            Require(view.NaverButton.interactable && !view.GoogleButton.interactable, "Provider availability is ignored");
            view.SetSocialAvailability(true,true);view.SetSocialInteractable(false);
            Require(!view.NaverButton.interactable && !view.GoogleButton.interactable, "Social buttons must respect login busy state");
            view.SetSocialInteractable(true);
            Require(view.NaverButton.interactable && view.GoogleButton.interactable, "Social buttons did not recover after login");
            panel.transform.Find("BtnHashKey").gameObject.SetActive(false);
            void Set(Type type, string name, object value) => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(panel, value);
            Set(typeof(PnlLogin), "inpId", id); Set(typeof(PnlLogin), "inpPw", pw);
            Set(typeof(PnlLogin), "imgId", id.GetComponent<Image>()); Set(typeof(PnlLogin), "imgPw", pw.GetComponent<Image>());
            Set(typeof(LoginBase), "txtMsg", msg);
            Require(panel.transform.Find("StarryNightBackplate"), "Backplate missing");
            Require(!panel.transform.Find("BtnLoginTemp").gameObject.activeSelf, "Test login 1 must stay hidden");
            Require(!panel.transform.Find("BtnLoginTemp2").gameObject.activeSelf, "Test login 2 must stay hidden");
            Require(pw.contentType == TMP_InputField.ContentType.Password, "Password is not masked");
            var popup=panel.transform.Find("Credentials");
            Require(!popup.gameObject.activeSelf && !panel.transform.Find("SocialHeading"),"Credentials must start closed");
            register.onClick.Invoke();
            Require(popup.gameObject.activeSelf && !guest.interactable && !view.GoogleButton.interactable,"Credentials did not isolate input");
            var authenticate = typeof(PnlLogin).GetMethod("Authenticate", BindingFlags.Instance | BindingFlags.NonPublic);
            id.text = ""; pw.text = ""; authenticate.Invoke(panel, new object[]{false,false,false,false});
            Require(msg.text.Contains("아이디"), "Empty login validation failed");
            id.text = "preview_user"; authenticate.Invoke(panel, new object[]{false,false,false,false});
            Require(msg.text.Contains("비밀번호"), "Empty password validation failed");
            id.text = ""; pw.text = ""; msg.text = "";
            id.GetComponent<Image>().color = Color.clear; pw.GetComponent<Image>().color = Color.clear;
            var canvas = panel.GetComponentInParent<Canvas>();
            var camera = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
            camera.scene = preview;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            camera.rect = new Rect(0, 0, 1, 1); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            Render(1920,1080,"Logs/login-credentials.png");
            pw.text="preview";
            popup.Find("Card/Reveal").GetComponent<Button>().onClick.Invoke();
            Require(pw.inputType==TMP_InputField.InputType.Standard,"Reveal failed");
            typeof(StarryLoginView).GetMethod("ShowCredentials",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{false});
            Require(!popup.gameObject.activeSelf && pw.text=="" && pw.inputType==TMP_InputField.InputType.Password && guest.interactable,"Close failed");
            Render(1920, 1080, "Logs/login-starry-actual.png");
            Render(1024, 768, "Logs/login-starry-4x3.png");
            Render(1000, 800, "Logs/login-social-free-aspect.png");
            Render(2560, 1080, "Logs/login-social-wide.png");
            File.WriteAllText("Logs/login-starry-validation.json", "{\"passed\":true,\"emptyLogin\":true,\"emptyPassword\":true,\"passwordMasked\":true,\"socialAvailability\":true,\"renders\":5}");
            if (Application.isBatchMode) EditorApplication.Exit(0);

            void Render(int width, int height, string path)
            {
                var rt = new RenderTexture(width, height, 24); camera.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                typeof(StarryLoginView).GetMethod("Resize", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel.GetComponent<StarryLoginView>(), null);
                Canvas.ForceUpdateCanvases();
                foreach(var control in new Selectable[]{id,pw,login,register,guest,view.NaverButton,view.GoogleButton})
                {
                    if(!control.gameObject.activeInHierarchy)continue;
                    var corners=new Vector3[4];((RectTransform)control.transform).GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        var screen=camera.WorldToScreenPoint(corner);
                        Require(screen.x>=-1&&screen.x<=width+1&&screen.y>=-1&&screen.y<=height+1,"Login control outside viewport: "+control.name+" "+width+"x"+height);
                    }
                }
                camera.Render();
                var previous = RenderTexture.active; RenderTexture.active = rt;
                var image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                RenderTexture.active = previous; camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(rt);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e); File.WriteAllText("Logs/login-starry-validation-error.txt", e.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
        finally { if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview); }
    }
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
}
