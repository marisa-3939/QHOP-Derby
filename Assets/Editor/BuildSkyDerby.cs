using System;
using System.Collections.Generic;
using System.IO;
using QHop.Sky;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor.Build.Reporting;

public static class BuildSkyDerby
{
    const string Folder="Assets/Art/SkyKit";
    public const string Scene="Assets/Scenes/SkyIslandDerby.unity";
    internal static Material Mat(string name,string hex,string shader="Universal Render Pipeline/Lit")
    {
        string path=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(m,path);}
        ColorUtility.TryParseHtmlString("#"+hex,out var c);
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.12f);
        EditorUtility.SetDirty(m);return m;
    }
    [MenuItem("QHOP/Sky Islands/Build preview scene")]
    public static void Create()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        string[] names={"Cedar","Skin","Ivory","Boot","Silk","Slate","Snow","Leaf","Bud","Amber","Gold"};
        string[] colors={"84563c","dba77d","efe1b8","303b4b","31979c","828a88","eff9ff","559854","9ebf56","cf652f","f0a239"};
        var palette=new Dictionary<string,Material>();
        for(int i=0;i<names.Length;i++)palette[names[i]]=Mat(names[i],colors[i]);
        var kit=new Dictionary<string,GameObject>();
        foreach(var name in new[]{"Fir","Grove","Maple","Jockey","Lodge","Flowers","Crag","Windmill","StoneArch","BerryBush","IceSpire","HayBales","Barrels"})
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+name+".fbx");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var mr in go.GetComponentsInChildren<MeshRenderer>())
            {var mats=mr.sharedMaterials;for(int i=0;i<mats.Length;i++) if(mats[i]&&palette.TryGetValue(mats[i].name,out var m))mats[i]=m;mr.sharedMaterials=mats;}
            kit[name]=PrefabUtility.SaveAsPrefabAsset(go,Folder+"/"+name+".prefab");UnityEngine.Object.DestroyImmediate(go);
        }
        var ctrl=new GameObject("Sky Island Derby").AddComponent<SkyDerby>();
        ctrl.facets=Mat("IslandFacet","ffffff","QHop/SkyFacet");ctrl.skin=palette["Skin"];ctrl.lodge=kit["Lodge"];ctrl.jockey=kit["Jockey"];
        ctrl.horse=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/HorseGame.fbx");
        ctrl.silks=new Material[8];ctrl.coats=new Material[8];
        string[] silkColors={"be493b","26789c","dda12d","6e59a4","279278","d37798","4f65ba","ed7534"};
        string[] coatColors={"9b6145","d2ab7e","695b57","9c7669","c99470","877f76","91705a","b4a496"};
        for(int i=0;i<8;i++){ctrl.silks[i]=Mat("Silk"+(i+1),silkColors[i]);ctrl.coats[i]=Mat("Coat"+(i+1),coatColors[i]);}
        ctrl.themes=new SkyBiome[3];
        for(int i=0;i<3;i++){
            string name=new[]{"Meadow","Autumn","Snowfield"}[i];string path=Folder+"/"+name+".asset";
            var b=AssetDatabase.LoadAssetAtPath<SkyBiome>(path);
            if(!b){b=ScriptableObject.CreateInstance<SkyBiome>();AssetDatabase.CreateAsset(b,path);}
            b.title=name;b.tree=kit[new[]{"Grove","Maple","Fir"}[i]];b.detail=kit[i==0?"Flowers":"Crag"];
            b.rocks=kit["Crag"];
            b.landmark=kit[new[]{"Windmill","StoneArch","Lodge"}[i]];
            b.decor=i==0?new[]{kit["BerryBush"],kit["HayBales"],kit["Flowers"],kit["Crag"]}:
                i==1?new[]{kit["HayBales"],kit["Barrels"],kit["BerryBush"],kit["Flowers"]}:new[]{kit["IceSpire"],kit["Barrels"],kit["Crag"]};
            b.scatterLeaves=i==1;
            b.distance=new Vector2(500,800);
            ColorUtility.TryParseHtmlString(new[]{"#96bb55","#c79c54","#e5f3fa"}[i],out b.turf);
            ColorUtility.TryParseHtmlString(new[]{"#b29a66","#b07c46","#dfebed"}[i],out b.verge);
            ctrl.themes[i]=b;EditorUtility.SetDirty(b);
        }
        InstallAutumnBerries();
        BuildMeadowKingdom.Install();
        var camera=new GameObject("Race Camera",typeof(Camera),typeof(AudioListener));camera.tag="MainCamera";ctrl.view=camera.GetComponent<Camera>();ctrl.view.nearClipPlane=.15f;ctrl.view.fieldOfView=48;ctrl.view.clearFlags=CameraClearFlags.SolidColor;ctrl.view.backgroundColor=new Color(.56f,.79f,.94f);
        RenderSettings.skybox=Mat("SkyHorizon","ffffff","QHop/SkyHorizon");ctrl.view.clearFlags=CameraClearFlags.Skybox;
        var sun=new GameObject("Afternoon sun").AddComponent<Light>();sun.type=LightType.Directional;ApplyLighting(ctrl.view,sun);
        #if UNITY_EDITOR
        ctrl.gameObject.AddComponent<SkyPreviewProbe>();
        #endif
        CulturalCourseSetup.Configure(ctrl,false);
        EditorSceneManager.SaveScene(scene,Scene);AssetDatabase.SaveAssets();
        Debug.Log("SKY_SCENE_READY");
    }
    public static void InstallAutumnBerries()
    {
        var bush=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/BerryBush.prefab");
        var leaves=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Leaf.mat");
        var fruit=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Amber.mat");
        var gold=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Gold.mat");
        var plum=Mat("PlumFruit","4f245d");
        var go=(GameObject)PrefabUtility.InstantiatePrefab(bush);
        try{
            go.name="AutumnBerryBush";
            foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>()){
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++){
                    if(slots[i]==leaves)slots[i]=gold;
                    else if(slots[i]==fruit)slots[i]=plum;
                }
                renderer.sharedMaterials=slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            var variant=PrefabUtility.SaveAsPrefabAsset(go,Folder+"/AutumnBerryBush.prefab");
            var autumn=AssetDatabase.LoadAssetAtPath<SkyBiome>(Folder+"/Autumn.asset");
            for(int i=0;i<autumn.decor.Length;i++)if(autumn.decor[i]==bush)autumn.decor[i]=variant;
            EditorUtility.SetDirty(autumn);AssetDatabase.SaveAssets();
        }finally{UnityEngine.Object.DestroyImmediate(go);}
    }
    static void ApplyLighting(Camera camera, Light sun)
    {
        sun.transform.rotation=Quaternion.Euler(45,-38,0);
        sun.color=new Color(1f,.94f,.84f);
        sun.intensity=1.18f;
        sun.shadows=LightShadows.Soft;
        sun.shadowStrength=.85f;
        sun.GetUniversalAdditionalLightData().usePipelineSettings=false;
        sun.shadowBias=.72f;sun.shadowNormalBias=.65f;
        RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.85f,.91f,1f);
        RenderSettings.ambientEquatorColor=new Color(.74f,.77f,.84f);
        RenderSettings.ambientGroundColor=new Color(.59f,.55f,.57f);
        RenderSettings.fog=true;
        RenderSettings.fogColor=new Color(.76f,.84f,.93f);
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=108;
        RenderSettings.fogEndDistance=350;

        const string path=Folder+"/SkyDaylight.asset";
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if(!profile){
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile,path);
        }
        T Setting<T>() where T:VolumeComponent
        {
            if(profile.TryGet<T>(out var component))return component;
            component=profile.Add<T>();
            AssetDatabase.AddObjectToAsset(component,profile);
            return component;
        }
        // The PC pipeline has a photographic default grade and camera effects.
        // Keep the painted sky luminous and the camera clean in this course.
        var tone=Setting<Tonemapping>();tone.mode.Override(TonemappingMode.None);
        var vignette=Setting<Vignette>();vignette.intensity.Override(0f);
        var motion=Setting<MotionBlur>();motion.intensity.Override(0f);
        EditorUtility.SetDirty(tone);EditorUtility.SetDirty(vignette);EditorUtility.SetDirty(motion);
        var bloom=Setting<Bloom>();
        bloom.threshold.Override(.96f);
        bloom.intensity.Override(.32f);
        bloom.scatter.Override(.62f);
        bloom.tint.Override(new Color(1f,.97f,.92f));
        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(profile);
        var volume=sun.GetComponent<Volume>();
        if(!volume)volume=sun.gameObject.AddComponent<Volume>();
        volume.isGlobal=true;
        volume.priority=10;
        volume.sharedProfile=profile;
        camera.allowHDR=true;
        var cameraData=camera.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing=true;
        cameraData.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
    }

    public static void RefreshLightingPlayer()
    {
        var scene=EditorSceneManager.OpenScene(Scene);
        var controller=UnityEngine.Object.FindFirstObjectByType<SkyDerby>();
        ApplyLighting(controller.view,GameObject.Find("Afternoon sun").GetComponent<Light>());
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Player();
    }
    public static void RefreshPlayer(){Create();Player();}
    public static void Player()
    {
        BuildPlayer(Scene,"Builds/SkyDerby/SkyDerby.exe");
    }

    [MenuItem("QHOP/Sky Islands/Build eight-horse race")]
    public static void RacePlayer()
    {
        string folder = QHop.HorseExperimentSettings.Text("sky-race-build","Builds/SkyAudioRace");
        BuildPlayer(Scene,Path.Combine(folder,"SkyIslandRace.exe"));
        File.Copy("Assets/Resources/SkyRaceAudio/Credits.md",Path.Combine(folder,"Audio Credits.md"),true);
    }

    [MenuItem("QHOP/Sky Islands/Build configurable course preview player")]
    public static void SeasonRelayPlayer(){
        string folder = QHop.HorseExperimentSettings.Text("sky-preview-build","Builds/SeasonRelayTest");
        BuildPlayer("Assets/Scenes/SeasonRelayTest.unity",Path.Combine(folder,"SeasonRelayTest.exe"));
    }

    static void InstallCourseHaze()
    {
        const string materialPath=Folder+"/RouteHaze.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(!material){
            material=new Material(Shader.Find("QHop/Route Haze"));
            AssetDatabase.CreateAsset(material,materialPath);
        }
        foreach(string asset in new[]{"PC_Renderer","Mobile_Renderer"}){
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/"+asset+".asset");
            if(data.rendererFeatures.Exists(f=>f is SkyRouteHazeFeature))continue;
            var feature=ScriptableObject.CreateInstance<SkyRouteHazeFeature>();
            feature.name="Sky course lateral haze";
            feature.passMaterial=material;feature.fetchColorBuffer=false;
            feature.injectionPoint=FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.requirements=ScriptableRenderPassInput.Depth;
            AssetDatabase.AddObjectToAsset(feature,data);
            data.rendererFeatures.Add(feature);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature,out string _,out long id);
            var serialized=new SerializedObject(data);
            var map=serialized.FindProperty("m_RendererFeatureMap");
            map.arraySize=data.rendererFeatures.Count;
            map.GetArrayElementAtIndex(map.arraySize-1).longValue=id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
    }

    static void BuildPlayer(string scene,string executable)
    {
        InstallCourseHaze();
        var options=QHop.HorseExperimentSettings.Text("sky-release")=="1"?BuildOptions.None:BuildOptions.Development;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scene},locationPathName=executable,target=BuildTarget.StandaloneWindows64,options=options});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Sky player build failed");
    }
}
