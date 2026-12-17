using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    [CreateAssetMenu(menuName="QHOP/Sky biome")]
    public class SkyBiome : ScriptableObject
    {
        public string title;
        [Min(0)] public float weight=1;
        public Vector2 distance=new Vector2(180,320);
        [Min(0)] public float transition=25;
        public Color turf, verge;
        public GameObject tree, detail, landmark, rocks;
        public GameObject[] decor=System.Array.Empty<GameObject>();
        public bool scatterLeaves;
        public MeadowKingdom kingdom;
        public GameObject autumnMill, outletCloud;
        [Min(0)] public float windmillRpm=3;
        public GameObject[] buildings=System.Array.Empty<GameObject>();
        internal bool IsBuilding(GameObject model)=>model && System.Array.IndexOf(buildings,model)>=0;
        public enum Climate { Temperate, Autumn, Winter, Bamboo, Shrine, Osaka }
        public Climate season;
        public SkyBiome openingMeadow;
        public Material cliffMaterial, waterMaterial;
        internal bool Seasonal => season != Climate.Temperate;
        internal bool Cultural => season==Climate.Bamboo || season==Climate.Shrine || season==Climate.Osaka;
        internal bool Frozen => season == Climate.Winter;
        internal bool Procedural => kingdom || Seasonal;
        internal List<GameObject> LandmarkChoices(){
            if(kingdom)return new List<GameObject>{kingdom.mill,kingdom.castle,kingdom.bridge};
            if(Frozen && buildings.Length>0)return new List<GameObject>(buildings);
            return new List<GameObject>{landmark};
        }
        internal void PlaceProp(GameObject model,Transform parent,Vector3 position,float scale,float yaw)
        {
            bool stoneBridge=kingdom && model==kingdom.bridge;
            var placed=(stoneBridge?CulturalLandmark.OldAqueduct(parent,Rock):Instantiate(model,parent,false)).transform;
            placed.localPosition=position;
            placed.localRotation=Quaternion.Euler(0,yaw,0)*(stoneBridge?Quaternion.identity:model.transform.localRotation);
            placed.localScale*=scale;
            if(model==autumnMill || (kingdom && model==kingdom.mill))
                SkyWindmill.Attach(placed,windmillRpm);
        }
        internal Material Rock => kingdom ? kingdom.rock : cliffMaterial;
        internal Material Water => Frozen ? Rock : kingdom ? kingdom.water : waterMaterial;
        internal TreeHabit Tree(int variant,int seed){
            if(season==Climate.Bamboo)return TreeHabit.Bamboo;
            if(season==Climate.Shrine)return TreeHabit.Cedar;
            if(season==Climate.Osaka)return TreeHabit.Cherry;
            if(Frozen)return unchecked((uint)seed)%11==10?TreeHabit.BareOak:TreeHabit.Fir;
            return Seasonal?(variant%4==1?TreeHabit.Apple:TreeHabit.Maple):(TreeHabit)(variant%4);
        }
    }
}
