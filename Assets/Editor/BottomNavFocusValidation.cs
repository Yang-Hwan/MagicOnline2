using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[InitializeOnLoad]
public static class BottomNavFocusValidation
{
    const string Folder="Logs/BottomNavFocus/";
    static BottomNavFocusValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Bottom Navigation Focus")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/Consist.unity");
        try
        {
            var legacy=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MainSwipe>(true)).Single();
            var view=BottomMenuView.Install(legacy);Check(view,"Actual menu installed");
            for(var current=view.transform;current;current=current.parent)current.gameObject.SetActive(true);
            var buttons=Enumerable.Range(0,5).Select(i=>view.DesignRoot.Find("Nav"+i).GetComponent<Button>()).ToArray();
            foreach(var button in buttons)
            {
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                var pointer=new PointerEventData(null){button=PointerEventData.InputButton.Left};
                button.OnPointerEnter(pointer);Check(button.targetGraphic.canvasRenderer.GetColor().a<.001f,"No pointer-over overlay: "+button.name);
                button.OnSelect(new BaseEventData(null));
                button.OnPointerDown(pointer);Check(button.targetGraphic.canvasRenderer.GetColor().a>.1f,"Pressed feedback still works: "+button.name);
                button.OnPointerUp(pointer);Check(button.targetGraphic.canvasRenderer.GetColor().a<.001f,"No retained selected overlay after release: "+button.name);
                button.OnPointerExit(pointer);button.OnPointerEnter(pointer);Check(button.targetGraphic.canvasRenderer.GetColor().a<.001f,"Re-entering clicked tab stays clear: "+button.name);
                var colors=button.colors;colors.selectedColor=new Color(1,1,1,.12f);button.colors=colors;
                ButtonHoverPolicy.Normalize(button);Check(button.targetGraphic.canvasRenderer.GetColor().a<.001f,"Existing focused overlay is cleared by global policy: "+button.name);
                button.OnDeselect(new BaseEventData(null));button.OnPointerExit(pointer);
            }
            buttons[1].onClick.Invoke();Check(view.CurrentPage==1,"Single-play navigation action remains intact");
            var underline=view.DesignRoot.Find("SelectedTab").GetComponent<Image>();var label=view.DesignRoot.Find("NavLabel1").GetComponent<TMP_Text>();
            Check(underline.gameObject.activeInHierarchy&&underline.color.a>.9f&&label.color.r>.9f&&label.color.g>.8f&&label.color.b<.1f,"Explicit current-page underline and yellow label preserved");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks. Five actual bottom tabs retain no hover/selected overlay after click and re-entry; pressed feedback, navigation and explicit page indicator remain intact.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
