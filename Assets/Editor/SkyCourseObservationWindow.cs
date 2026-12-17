using System;
using QHop.Sky;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SkyCourseObservationWindow:EditorWindow
{
    SkyDerby game;
    RenderTexture preview;
    bool moving,refresh,restoreAfterSave,showSettings=true;
    int roadSeed,scenerySeed;
    double lastTick;
    double sceneryStart,lastSceneryFrame;
    SkyCourseObserver Observer=>game?game.Observer:null;
    [MenuItem("QHOP/Sky Islands/Observe full course")]
    static void Open()=>GetWindow<SkyCourseObservationWindow>("赛道观察");
    void OnEnable(){
        EditorApplication.update+=Tick;SceneView.duringSceneGui+=DrawLens;
        EditorSceneManager.sceneClosing+=SceneClosing;EditorSceneManager.sceneSaving+=SceneSaving;
        EditorSceneManager.sceneSaved+=SceneSaved;EditorApplication.playModeStateChanged+=PlayState;
        lastTick=EditorApplication.timeSinceStartup;
    }
    void OnDisable(){
        EditorApplication.update-=Tick;SceneView.duringSceneGui-=DrawLens;
        EditorSceneManager.sceneClosing-=SceneClosing;EditorSceneManager.sceneSaving-=SceneSaving;
        EditorSceneManager.sceneSaved-=SceneSaved;EditorApplication.playModeStateChanged-=PlayState;
        Release();if(preview)DestroyImmediate(preview);
    }
    void Release(){
        if(game && !Application.isPlaying)game.CloseObservation();
        game=null;moving=false;refresh=false;
    }
    void SceneClosing(Scene scene,bool removing){if(game && scene==game.gameObject.scene)Release();}
    void SceneSaving(Scene scene,string path){if(game && scene==game.gameObject.scene){Release();restoreAfterSave=true;}}
    void SceneSaved(Scene scene){if(restoreAfterSave){restoreAfterSave=false;Repaint();}}
    void PlayState(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingEditMode)Release();}
    void Tick(){
        var now=EditorApplication.timeSinceStartup;float dt=Mathf.Min(.1f,(float)(now-lastTick));lastTick=now;
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)return;
        var scene=SceneManager.GetActiveScene();
        if(game && game.gameObject.scene!=scene)Release();
        if(!game){
            foreach(var root in scene.GetRootGameObjects())if(root.TryGetComponent(out game))break;
            if(!game)return;
            roadSeed=game.routeSeed;scenerySeed=game.scenerySeed;game.OpenObservation();sceneryStart=now;FocusCourse();refresh=true;
        }
        if(moving){Observer.Seek(Observer.Distance+dt*18/game.Layout.MetresPerUnit);moving=Observer.Distance<Observer.Length;refresh=true;}
        else if(Observer.TickObstacle(dt))refresh=true;
        if(game.HasWindmills && now-lastSceneryFrame>=1.0/30){
            game.SetSceneryTime(now-sceneryStart);
            lastSceneryFrame=now;refresh=true;
        }
        if(!refresh)return;
        if(!preview)preview=new RenderTexture(1920,1080,24){hideFlags=HideFlags.HideAndDontSave};
        var cam=Observer.Spectator;
        cam.targetTexture=preview;
        try{cam.Render();}finally{cam.targetTexture=null;}
        refresh=false;SceneView.RepaintAll();Repaint();
    }
    void FocusCourse(){
        var sv=SceneView.lastActiveSceneView;
        if(!sv || Observer==null)return;
        var f=game.Layout.route.Sample(Observer.Distance);
        var ray=(-f.right*1.5f+f.tangent*.55f-Vector3.up*.68f).normalized;
        sv.LookAt(f.position+Vector3.up*2,Quaternion.LookRotation(ray),56,false);
    }
    void DrawLens(SceneView sv){
        if(Observer==null || EditorApplication.isPlayingOrWillChangePlaymode)return;
        var cam=Observer.Spectator;var p=cam.transform.position;
        var corners=new Vector3[4];
        cam.CalculateFrustumCorners(new Rect(0,0,1,1),5,Camera.MonoOrStereoscopicEye.Mono,corners);
        using(new Handles.DrawingScope(new Color(1,.54f,.15f))){
            for(int i=0;i<4;i++){
                var a=cam.transform.TransformPoint(corners[i]);
                Handles.DrawLine(p,a);Handles.DrawLine(a,cam.transform.TransformPoint(corners[(i+1)%4]));
            }
            Handles.Label(p+Vector3.up,"观赛镜头");
        }
    }
    void OnGUI(){
        if(EditorApplication.isPlayingOrWillChangePlaymode){GUILayout.Label("退出 Play 模式后可在 Scene 窗口观察整条赛道。");return;}
        if(Observer==null){GUILayout.Label("请打开一张空岛赛道场景，例如 SeasonRelayTest。");return;}
        GUILayout.Label(game.gameObject.scene.name+"   ·   "+game.Layout.CourseMetres.ToString("N0")+" m");
        if(game.configurablePreview){
            showSettings=EditorGUILayout.Foldout(showSettings,"生成设置与路段",true);
            if(showSettings){
                GUILayout.BeginHorizontal();
                roadSeed=EditorGUILayout.IntField("路线种子",roadSeed);
                if(GUILayout.Button("随机",GUILayout.Width(46)))roadSeed=Guid.NewGuid().GetHashCode();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();scenerySeed=EditorGUILayout.IntField("布景种子",scenerySeed);
                if(GUILayout.Button("随机",GUILayout.Width(46)))scenerySeed=Guid.NewGuid().GetHashCode();
                GUILayout.EndHorizontal();
                game.DrawPreviewSettings(true,()=>{
                    game.routeSeed=roadSeed;game.scenerySeed=scenerySeed;game.OpenObservation();
                    sceneryStart=EditorApplication.timeSinceStartup;moving=false;refresh=true;
                },s=>{Observer.Seek(s);moving=false;refresh=true;FocusCourse();});
            }
        }
        int mode=GUILayout.Toolbar(Observer.Mode,new[]{"后方跟随","左侧","右侧俯视"});
        if(mode!=Observer.Mode){Observer.SetMode(mode);refresh=true;}
        EditorGUI.BeginChangeCheck();
        float pos=EditorGUILayout.Slider("观赛镜头里程 (m)",Observer.Distance*game.Layout.MetresPerUnit,0,game.Layout.CourseMetres)/game.Layout.MetresPerUnit;
        if(EditorGUI.EndChangeCheck()){moving=false;Observer.Seek(pos);refresh=true;}
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(game.ObstaclesEnabled?"障碍已开":"障碍已关")){
            moving=false;game.ToggleObstacles();refresh=true;
        }
        using(new EditorGUI.DisabledScope(Observer.ObstacleCount==0)){
            if(GUILayout.Button("上个障碍"))JumpObstacle(true);
            if(GUILayout.Button("下个障碍"))JumpObstacle(false);
        }
        using(new EditorGUI.DisabledScope(!Observer.CanReplay)){
            if(GUILayout.Button("重播机关")){moving=false;Observer.ReplayObstacle();refresh=true;}
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if(GUILayout.Button(moving?"暂停":"沿路移动")){
            if(!moving && Observer.Distance>=Observer.Length)Observer.Seek(0);
            moving=!moving;refresh=true;
        }
        if(GUILayout.Button("定位到此路段"))FocusCourse();
        if(GUILayout.Button("俯瞰全程") && SceneView.lastActiveSceneView){
            var route=game.Layout.route;var bounds=new Bounds(route.Sample(0).position,Vector3.zero);
            foreach(var point in route.Definition.points)bounds.Encapsulate(point);
            bounds.Expand(new Vector3(125,50,125));
            var sv=SceneView.lastActiveSceneView;
            sv.LookAt(bounds.center,Quaternion.Euler(70,0,0),bounds.extents.magnitude,false);
        }
        GUILayout.EndHorizontal();
        if(preview){
            var rect=GUILayoutUtility.GetAspectRect(16f/9);
            GUI.DrawTexture(rect,preview,ScaleMode.ScaleToFit,false);
        }
        EditorGUILayout.HelpBox("Scene 窗口是独立的自由视角。拖动里程可从外部观察橙色镜头和小岛上浮。",MessageType.None);
    }
    void JumpObstacle(bool previous){
        moving=false;
        Observer.VisitObstacle(previous);
        refresh=true;
        FocusCourse();
    }
}
