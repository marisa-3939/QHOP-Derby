using System.IO;
using UnityEngine;

namespace QHop.Sky
{
    // Bake coordinates use a six-metre bay. Only the rail endpoints need to
    // stretch to the local bay length. Playback is absolute and reversible.
    internal sealed class MeadowRuin
    {
        internal readonly float CenterZ;
        readonly Transform[] pieces;
        readonly BoxCollider[] stoneColliders;
        bool solid;
        internal void SetSolid(bool value){
            if(solid==value)return;
            solid=value;
            foreach(var stone in stoneColliders)stone.enabled=value;
        }
        readonly Pose[,] poses;
        readonly int rate,frames,hit;
        readonly int[] sources;
        readonly GameObject intact,broken;
        internal MeadowRuin(Transform frame, Material mat,int variant,float step,bool autumn){
            var asset=Resources.Load<TextAsset>(autumn?"AutumnRuin":"MeadowRuin");
            using var r=new BinaryReader(new MemoryStream(asset.bytes));
            rate=r.ReadInt32(); frames=r.ReadInt32();
            long clipBytes=(r.BaseStream.Length-r.BaseStream.Position)/3;
            r.BaseStream.Position+=variant*clipBytes;
            int stones=r.ReadInt32(),count=r.ReadInt32(),primary=r.ReadInt32();
            hit=r.ReadInt32();
            if(stones!=28)throw new InvalidDataException("Rebuild the split arch with MeadowRuinBake.Run");
            float rail=r.ReadSingle();
            CenterZ=r.ReadSingle()*step/3;
            sources=new[]{r.ReadInt32(),r.ReadInt32(),r.ReadInt32()};
            broken=new GameObject("Split oak rails");
            broken.transform.SetParent(frame,false);
            broken.SetActive(false);
            var rails=new SkyMesh();
            var paint=CulturalLandmark.Fence(SkyBiome.Climate.Temperate);
            foreach(float y in new[]{.48f,.90f})
                rails.Beam(new Vector3(rail,y,-step),new Vector3(rail,y,step),.072f,paint);
            intact=rails.Build("Intact rails",frame,mat);
            stoneColliders=new BoxCollider[stones];
            pieces=new Transform[count];poses=new Pose[frames,count];
            Vector3 Read()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<count;i++){
                var size=Read();
                var m=new SkyMesh();
                if(i<stones)CulturalLandmark.RuinBlock(m,size,i,sources,autumn);
                else CulturalLandmark.SplitWood(m,size,i,i>=primary);
                pieces[i]=m.Build(i<stones?"Arch stone":"Rail splinter",i<stones?frame:broken.transform,mat).transform;
                if(i<stones){
                    var box=pieces[i].gameObject.AddComponent<BoxCollider>();
                    box.size=size;
                    box.enabled=false;
                    stoneColliders[i]=box;
                }
                else pieces[i].localScale=new Vector3(1,1,step/3);
            }
            for(int f=0;f<frames;f++)for(int i=0;i<count;i++){
                var p=Read();
                p.z*=step/3;
                poses[f,i]=new Pose(p,new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
            }
        }
        float last=-1;
        internal void Sample(float seconds){
            float t=Mathf.Clamp((seconds-.35f)*rate,0,frames-1);
            if(t==last)return;
            bool cracked=t>=hit;
            if(broken.activeSelf!=cracked){
                intact.SetActive(!cracked);
                broken.SetActive(cracked);
            }
            if(last<0 || (last>=hit)!=cracked){
                foreach(int source in sources)pieces[source].gameObject.SetActive(!cracked);
                for(int i=21;i<stoneColliders.Length;i++)pieces[i].gameObject.SetActive(cracked);
            }
            last=t;
            int a=(int)t,b=Mathf.Min(a+1,frames-1);
            for(int i=0;i<(cracked?pieces.Length:stoneColliders.Length);i++){
                var p=poses[a,i];var q=poses[b,i];
                pieces[i].SetLocalPositionAndRotation(Vector3.Lerp(p.position,q.position,t-a),Quaternion.Slerp(p.rotation,q.rotation,t-a));
            }
        }
    }
}
