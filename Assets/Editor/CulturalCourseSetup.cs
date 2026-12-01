using System.Linq;
using QHop.Sky;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CulturalCourseSetup
{
    public static void Configure(SkyDerby game,bool preview){
        const string kit="Assets/Art/SkyKit/";
        SkyBiome Load(string name)=>AssetDatabase.LoadAssetAtPath<SkyBiome>(kit+name+".asset");
        var autumn=Load("Autumn");
        SkyBiome Make(string name,SkyBiome.Climate climate,string grass,string edge){
            var biome=Load(name);
            if(!biome){
                biome=ScriptableObject.CreateInstance<SkyBiome>();
                AssetDatabase.CreateAsset(biome,kit+name+".asset");
            }
            biome.title=name;biome.season=climate;biome.openingMeadow=Load("Meadow");
            biome.tree=autumn.tree;biome.detail=biome.rocks=autumn.rocks;
            biome.cliffMaterial=autumn.cliffMaterial;biome.waterMaterial=autumn.waterMaterial;
            biome.outletCloud=autumn.outletCloud;
            ColorUtility.TryParseHtmlString(grass,out biome.turf);ColorUtility.TryParseHtmlString(edge,out biome.verge);
            EditorUtility.SetDirty(biome);return biome;
        }
        game.themes=new[]{Load("Meadow"),autumn,Load("Snowfield"),
            Make("Bamboo",SkyBiome.Climate.Bamboo,"#789c65","#a5aa75"),
            Make("Shrine",SkyBiome.Climate.Shrine,"#779258","#a69173"),
            Make("Osaka",SkyBiome.Climate.Osaka,"#a7ba79","#beaa8c")};
        game.orderedSectionMetres=0;game.configurablePreview=preview;
        EditorUtility.SetDirty(game);
    }

    public static void BuildPlayers(){
        BuildSkyDerby.SeasonRelayPlayer();
        BuildSkyDerby.Player();
    }

    public static void Install(){
        foreach(var path in new[]{BuildSkyDerby.Scene,"Assets/Scenes/SeasonRelayTest.unity"}){
            var scene=EditorSceneManager.OpenScene(path);
            var game=scene.GetRootGameObjects().Select(g=>g.GetComponent<SkyDerby>()).First(g=>g);
            Configure(game,path!=BuildSkyDerby.Scene);
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();Debug.Log("CULTURAL_COURSE_INSTALLED");
    }
}
