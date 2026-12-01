using System;
using QHop.Sky;
using UnityEditor;
using UnityEngine;

public static class BuildWinterHousing
{
    const string Kit="Assets/Art/SkyKit/";

    public static void Install()
    {
        foreach(var entry in new[]{("HearthBrick","aa7260"),("RussetBrick","b78066"),("FiredBrick","976658"),("ChimneySmoke","d5d2d6")})
            AssetDatabase.SaveAssetIfDirty(BuildSkyDerby.Mat(entry.Item1,entry.Item2));
        var snow=AssetDatabase.LoadAssetAtPath<SkyBiome>(Kit+"Snowfield.asset");
        var cottage=House("WinterStoneCottage");
        var hall=House("WinterBrickHall");
        snow.landmark=cottage;
        snow.buildings=new[]{cottage,hall};
        EditorUtility.SetDirty(snow);
        AssetDatabase.SaveAssetIfDirty(snow);
    }

    static GameObject House(string name)
    {
        string path=Kit+name+".fbx";
        var importer=(ModelImporter)AssetImporter.GetAtPath(path);
        if(!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(model);
        try{
            PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>()){
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++){
                    string material=slots[i].name+".mat";
                    slots[i]=AssetDatabase.LoadAssetAtPath<Material>(Kit+material)
                        ??AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/MeadowKingdom/"+material);
                    if(!slots[i])throw new InvalidOperationException("Missing house material "+material);
                }
                renderer.sharedMaterials=slots;
            }
            return PrefabUtility.SaveAsPrefabAsset(go,Kit+name+".prefab");
        }finally{UnityEngine.Object.DestroyImmediate(go);}
    }
}
