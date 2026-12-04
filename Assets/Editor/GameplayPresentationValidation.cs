using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Often;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[InitializeOnLoad]
public static class GameplayPresentationValidation
{
    const string Folder="Logs/GameplayPresentation/";
    static GameplayPresentationValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Ball Dots And Button Hover")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);int checks=0,balls=0,buttons=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
        var scene=EditorSceneManager.NewPreviewScene();Sprite normal=null,hover=null,pressed=null;
        try
        {
            Check(new[]{null,"","match01","match02",Guid.NewGuid().ToString()}.All(id=>MatchBallSkins.Choose(id)==0),"Every match ID selects dots");
            foreach(var path in new[]{"Assets/Practice/Scenes/TableSet07.unity","Assets/Scenes/Pavilion.unity"})
            {
                var match=EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var renderers=match.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.GetComponent<SphereCollider>()&&r.sharedMaterial&&new[]{"BallWhite","BallYellow","BallRed"}.Any(c=>r.sharedMaterial.name.StartsWith(c,StringComparison.Ordinal))).ToArray();
                    Check(renderers.Length>0,"Gameplay ball fixtures exist in "+path);
                    foreach(var renderer in renderers)
                    {
                        string color=new[]{"BallWhite","BallYellow","BallRed"}.First(c=>renderer.sharedMaterial.name.StartsWith(c,StringComparison.Ordinal));
                        var filter=renderer.GetComponent<MeshFilter>();var scale=renderer.transform.localScale;var position=renderer.transform.position;
                        var collider=renderer.GetComponent<SphereCollider>();float radius=collider.radius;var center=collider.center;
                        MatchBallSkins.Apply(renderer.transform,2);
                        Check(renderer.sharedMaterial.name==color+"_Dots","Stars/stripe requests still render dots with original ball color");
                        Check(filter.sharedMesh&&radius==collider.radius&&center==collider.center&&scale==renderer.transform.localScale&&position==renderer.transform.position,"Pattern change preserves ball position, scale and collision sphere");balls++;
                    }
                }
                finally{EditorSceneManager.ClosePreviewScene(match);}
            }
            var eventNode=new GameObject("Test events",typeof(EventSystem));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(eventNode,scene);
            var events=eventNode.GetComponent<EventSystem>();
            var node=new GameObject("Test button",typeof(RectTransform),typeof(Image),typeof(Button));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(node,scene);
            var image=node.GetComponent<Image>();var button=node.GetComponent<Button>();button.targetGraphic=image;
            normal=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
            hover=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
            pressed=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
            image.sprite=normal;button.transition=Selectable.Transition.SpriteSwap;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.spriteState=new SpriteState{highlightedSprite=hover,pressedSprite=pressed,disabledSprite=hover};
            ButtonHoverPolicy.Normalize(button);
            var pointer=new PointerEventData(events){button=PointerEventData.InputButton.Left};button.OnPointerEnter(pointer);
            Check(image.overrideSprite==normal,"Pointer hover retains normal button image");
            button.OnPointerDown(pointer);Check(image.overrideSprite==pressed,"Press feedback remains enabled");
            int clicks=0;button.onClick.AddListener(()=>clicks++);button.OnPointerClick(pointer);Check(clicks==1,"Button click action still executes");
            Check(button.spriteState.disabledSprite==hover,"Disabled sprite remains intact");
            button.OnPointerUp(pointer);button.OnPointerExit(pointer);button.transition=Selectable.Transition.ColorTint;
            var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.yellow;colors.pressedColor=Color.gray;colors.disabledColor=Color.black;button.colors=colors;
            ButtonHoverPolicy.Normalize(button);
            Check(button.colors.highlightedColor==Color.white&&button.colors.pressedColor==Color.gray&&button.colors.disabledColor==Color.black,"Hover tint removed while pressed/disabled colors remain");
            button.transition=Selectable.Transition.Animation;button.animationTriggers=new AnimationTriggers{normalTrigger="Normal",highlightedTrigger="Hover",pressedTrigger="Press",selectedTrigger="Select",disabledTrigger="Disabled"};
            ButtonHoverPolicy.Normalize(button);Check(button.animationTriggers.highlightedTrigger=="Normal"&&button.animationTriggers.pressedTrigger=="Press","Animation hover maps to normal while press trigger remains");
            foreach(var path in new[]{"Assets/Scenes/Come.unity","Assets/Scenes/Consist.unity","Assets/Scenes/Hall.unity"})
            {
                var menu=EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach(var target in menu.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Button>(true)))
                    {
                        ButtonHoverPolicy.Normalize(target);Check(!target.spriteState.highlightedSprite&&target.colors.highlightedColor==target.colors.normalColor,"Scene menu button has no hover sprite or tint");buttons++;
                    }
                }
                finally{EditorSceneManager.ClosePreviewScene(menu);}
            }
            Check(buttons>0,"Actual menu buttons checked");
            File.WriteAllText(Folder+"result.txt","PASS: "+checks+" checks; "+balls+" gameplay balls and "+buttons+" menu buttons. Dots-only material, original colors/transforms/colliders, no hover swap/tint, retained press/disabled feedback and click action.");
        }
        catch(Exception e){File.WriteAllText(Folder+"result.txt",e.ToString());Debug.LogException(e);}
        finally{EditorSceneManager.ClosePreviewScene(scene);if(normal)UnityEngine.Object.DestroyImmediate(normal);if(hover)UnityEngine.Object.DestroyImmediate(hover);if(pressed)UnityEngine.Object.DestroyImmediate(pressed);}
    }
}
