using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Assets.Scripts.Sight.Surface.Pavilion;
[InitializeOnLoad]
public static class FoulAnxietyValidation
{
    static FoulAnxietyValidation(){EditorApplication.update+=Poll;}
    static void Poll(){
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Logs/anxiety-test.request"))return;
        File.Delete("Logs/anxiety-test.request");
        try{Run();}catch(Exception e){File.WriteAllText("Logs/anxiety-test-result.txt",e.ToString());}
    }
    public static void Run(){
        int count=0;
        void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;}
        bool Risk(Vector3 d,Vector3 v)=>PracticeSentimentActor.IsAnxietyApproach(d,v,.12f);
        Check(Risk(new Vector3(.5f,0,0),new Vector3(.3f,0,0)),"slow approach");
        Check(!Risk(new Vector3(.5f,0,0),new Vector3(-.3f,0,0)),"moving away");
        Check(!Risk(new Vector3(.5f,0,0),Vector3.zero),"stopped");
        Check(!Risk(new Vector3(.5f,0,0),Vector3.right),"fast shot");
        Check(!Risk(new Vector3(.5f,0,.2f),new Vector3(.3f,0,0)),"passing beside opponent");
        Check(!Risk(new Vector3(1,0,0),new Vector3(.3f,0,0)),"too far");
        Check(!Risk(new Vector3(.5f,0,0),new Vector3(.02f,0,0)),"too slow to reach soon");
        var root=new GameObject("Anxiety test");
        try{
            PracticeSentimentActor.EnsureAnxietyActors(root.transform);
            PracticeSentimentActor.EnsureAnxietyActors(root.transform);
            var actors=root.GetComponentsInChildren<PracticeSentimentActor>(true);
            Check(actors.Length==3,"three actors, no duplicates");
            foreach(var actor in actors){Check(actor.category==9 && actor.artwork && !actor.gameObject.activeSelf,"loaded anxiety sprite");}
        }finally{UnityEngine.Object.DestroyImmediate(root);}
        File.WriteAllText("Logs/anxiety-test-result.txt","PASS "+count+" checks");
    }
}
