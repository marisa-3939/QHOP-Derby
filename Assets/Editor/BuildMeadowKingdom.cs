using System.Collections.Generic;
using QHop.Sky;
using UnityEditor;
using UnityEngine;

public static class BuildMeadowKingdom
{
    const string Folder="Assets/Art/MeadowKingdom/";
    static Material Material(string name,string shader,string hex)
    {
        var path=Folder+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(mat,path);}
        if(mat.HasProperty("_BaseColor")){
            ColorUtility.TryParseHtmlString("#"+hex,out var c);mat.SetColor("_BaseColor",c);mat.SetFloat("_Smoothness",.10f);
        }
        EditorUtility.SetDirty(mat);return mat;
    }
    public static void Install()
    {
        var names=new[]{"Walnut","Moss","Canopy","Sunleaf","Plaster","Clay","Recess","Ochre","Freestone","Dove","Linen","CloudPearl"};
        var colors=new[]{"865d3c","528a37","80ab38","b5cd43","ffe7bc","bb5138","46556a","d3a14d","cdbba7","a79e99","fff1d5","f3f5ff"};
        var mats=new Dictionary<string,Material>();for(int i=0;i<names.Length;i++)mats[names[i]]=Material(names[i],"Universal Render Pipeline/Lit",colors[i]);
        mats["CloudPearl"]=Material("PearlSkyLight","QHop/MeadowCloud","ffffff");
        GameObject Model(string name){
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".fbx");
            var root=(GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>()){
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)slots[i]=mats[slots[i].name];
                renderer.sharedMaterials=slots;
            }
            var asset=PrefabUtility.SaveAsPrefabAsset(root,Folder+name+".prefab");Object.DestroyImmediate(root);return asset;
        }
        var kit=AssetDatabase.LoadAssetAtPath<MeadowKingdom>(Folder+"Kit.asset");
        if(!kit){kit=ScriptableObject.CreateInstance<MeadowKingdom>();AssetDatabase.CreateAsset(kit,Folder+"Kit.asset");}
        kit.trees=new[]{Model("CrookedOak"),Model("WindOak"),Model("SilverPoplar"),Model("OrchardPear")};
        kit.stones=new[]{Model("SplitLedge"),Model("WeatheredBoulder"),Model("PebbleFan")};
        kit.daisies=Model("DaisyBank");kit.mill=Model("MillOfAlder");kit.castle=Model("CrownGate");kit.bridge=Model("OldAqueduct");kit.cloud=Model("Cumulus");
        kit.rock=Material("MeadowRock","QHop/MeadowStone","ffffff");kit.water=Material("SpringWater","QHop/MeadowWater","ffffff");
        var meadow=AssetDatabase.LoadAssetAtPath<SkyBiome>("Assets/Art/SkyKit/Meadow.asset");meadow.kingdom=kit;meadow.buildings=new[]{kit.mill,kit.castle};
        ColorUtility.TryParseHtmlString("#acca4f",out meadow.turf);
        foreach(var season in new[]{"Autumn","Snowfield"}){
            var biome=AssetDatabase.LoadAssetAtPath<SkyBiome>("Assets/Art/SkyKit/"+season+".asset");
            biome.openingMeadow=meadow;
            biome.season=season=="Autumn"?SkyBiome.Climate.Autumn:SkyBiome.Climate.Winter;
            if(season=="Autumn"){biome.autumnMill=kit.mill;biome.windmillRpm=5;biome.buildings=new[]{kit.mill};}
            else BuildWinterHousing.Install();
            biome.outletCloud=kit.cloud;
            biome.cliffMaterial=kit.rock;biome.waterMaterial=kit.water;EditorUtility.SetDirty(biome);
        }
        EditorUtility.SetDirty(kit);EditorUtility.SetDirty(meadow);AssetDatabase.SaveAssets();
    }
    [MenuItem("QHOP/Sky Islands/Rebuild meadow preview")]
    public static void Build(){Install();BuildSkyDerby.Player();}
}
