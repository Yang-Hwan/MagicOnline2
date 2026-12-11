using System;
using System.IO;
using Assets.Scripts.Sight.Surface.Pavilion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class SentimentPreparationValidation
{
    static SentimentPreparationValidation(){EditorApplication.update+=()=>{
        const string request="Logs/sentiment-preparation.request";
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(request))return;
        File.Delete(request);Run();
    };}
    public static void Run()
    {
        var scene=EditorSceneManager.NewPreviewScene();int count=0;
        try {
            var cloth=new GameObject("Cloth").transform;SceneManager.MoveGameObjectToScene(cloth.gameObject,scene);cloth.localScale=new Vector3(8,1,4);
            foreach(string code in new[]{"s1_4","s5_8","s5_9","s5_10","s5_11","s8_5"}){
                var go=new GameObject(code);SceneManager.MoveGameObjectToScene(go,scene);go.SetActive(false);
                var actor=go.AddComponent<PracticeSentimentActor>();actor.ConfigurePracticeTableEffects(cloth);
                foreach(var path in actor.PreparationPaths)if(!Resources.Load(path))throw new Exception("Missing "+path);
                actor.PrepareResources();if(!actor.ResourcesPrepared||go.activeSelf)throw new Exception("Actor activated during preparation");
                GameObject root=null;
                if(go.TryGetComponent<PracticeBombExplosion>(out var bomb)){root=bomb.VisualRoot;if(!bomb.Finished)throw new Exception("Bomb played");}
                if(go.TryGetComponent<PracticeTableStorm>(out var storm))root=storm.VisualRoot;
                if(go.TryGetComponent<PracticeSkullCurse>(out var skull))root=skull.VisualRoot;
                if(go.TryGetComponent<PracticeTableDemolition>(out var demo))root=demo.VisualRoot;
                if(go.TryGetComponent<PracticeTearFountain>(out var tears))root=tears.VisualRoot;
                if(go.TryGetComponent<PracticeProudHalo>(out var halo))root=halo.VisualRoot;
                if(!root||root.activeSelf)throw new Exception("Prepared visuals must be hidden: "+code);
                int children=root.GetComponentsInChildren<Transform>(true).Length;
                actor.PrepareResources();
                if(root.GetComponentsInChildren<Transform>(true).Length!=children)throw new Exception("Duplicate preparation");
                foreach(var source in go.GetComponents<AudioSource>())if(source.isPlaying)throw new Exception("Preparation played sound");
                count++;
            }
            int audioCount=0;
            foreach(string guid in AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets/Resources/Audio"})) {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                string code=Path.GetFileNameWithoutExtension(path);
                bool sentiment=Assets.Scripts.Often.SentimentAudioPlayer.Supports(code);
                foreach(string category in new[]{"Anger","Encourage","Disappoint","Grumble","Despair","Joy","Thanks","Relief"})
                    if(code.StartsWith(category+"_",StringComparison.Ordinal))sentiment=true;
                if(!sentiment)continue;
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                if(!importer.loadInBackground)throw new Exception("Blocking emotion audio import: "+path);
                audioCount++;
            }
            if(audioCount!=36)throw new Exception("Expected 36 emotion clips, found "+audioCount);
            var artwork=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Practice/Art/Sentiment/s2b.png");
            if(!artwork)throw new Exception("Missing s2_3 artwork");
            var imageActorObject=new GameObject("s2_3");
            SceneManager.MoveGameObjectToScene(imageActorObject,scene);imageActorObject.SetActive(false);
            var imageActor=imageActorObject.AddComponent<PracticeSentimentActor>();imageActor.artwork=artwork;
            var previous=RenderTexture.active;
            var preparation=SentimentPreparation.Run(new[]{imageActor});
            int frames=0;
            while(preparation.MoveNext()) {
                frames++;
                if(imageActorObject.activeSelf)throw new Exception("Image preparation became visible");
                if(RenderTexture.active!=previous)throw new Exception("Preparation changed the render target");
            }
            if(!imageActor.ResourcesPrepared||frames<3)throw new Exception("Image preparation skipped frame spreading");
            File.WriteAllText("Logs/sentiment-preparation-result.txt","PASS: "+count+" effects; 36 background emotion audio imports; s2_3 image GPU preparation, hidden across frames, render target restored; resource reuse and silent preparation.");
        }catch(Exception e){File.WriteAllText("Logs/sentiment-preparation-result.txt",e.ToString());Debug.LogException(e);}
        finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
