using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class MeadowTree
    {
        void GrowGiantMaple(RootSite site,bool baseOnly=false)
        {
            float h=Range(12.4f,15.5f), girth=h*Range(.105f,.14f);
            float trunkHeight=h*.50f,spread=h*1.30f;
            var lean=Direction(Range(0,2*Mathf.PI))*h*Range(.11f,.19f);
            var twist=Vector3.Cross(Vector3.up,lean)*Range(-.33f,.33f);
            var knee=lean*.12f+Vector3.up*trunkHeight*.16f;
            var waist=lean*.52f+twist+Vector3.up*trunkHeight*.31f;
            var fork=lean+Vector3.up*trunkHeight*.52f;
            Stem(new[]{Vector3.down*.48f,knee,waist,fork, fork+Vector3.up*trunkHeight*.15f},
                new[]{1.52f*girth,1.03f*girth,.85f*girth,.92f*girth,.45f*girth},11);
            // Sweeping buttresses support the lean. Each toe sinks into the
            // actual slope and its horizontal reach participates in planting.
            int ribs=random.Next(5,8);float phase=Range(0,6.283f);
            for(int i=0;i<ribs;i++){
                var dir=Direction(phase+(i+Range(-.17f,.17f))*6.283f/ribs);
                var toe=dir*girth*(Range(1.45f,2.05f)+.65f*Mathf.Max(0,-Vector3.Dot(dir,lean.normalized)));
                var mid=toe*.66f; if(site!=null){toe=site.Surface(toe);mid=site.Surface(mid);}
                Stem(new[]{knee+dir*girth*.48f,mid+Vector3.up*girth*.38f,toe-Vector3.up*.22f},
                    new[]{girth*.67f,girth*.38f,girth*.12f},7);
            }
            if(baseOnly)return;
            if(brackets)CulturalLandmark.Brackets(mesh,knee,girth,lean.normalized);
            moss=SkyMesh.Paint("93432e");
            var scarlet=SkyMesh.Paint("ce5533");var amber=SkyMesh.Paint("f1a13e");
            void LeafCluster(Vector3 center,Color tint){
                var radii=new Vector3(Range(.22f,.31f),Range(.12f,.17f),Range(.21f,.29f))*h;
                Crown(center,radii,tint);
            }

            int limbs=random.Next(5,8);
            for(int i=0;i<limbs;i++){
                var dir=Direction(phase+6.283f*(i+Range(-.2f,.2f))/limbs);
                var side=Vector3.Cross(Vector3.up,dir);
                if(i%2==1)side=-side;
                var start=Vector3.Lerp(waist,fork,Range(.28f,1));
                var elbow=start+dir*spread*Range(.12f,.20f)+Vector3.up*h*.12f;
                var joint=fork+dir*spread*Range(.24f,.34f)+Vector3.up*h*Range(.08f,.19f);
                // Three distinct tips carry the outer fan and a higher, inner leaf cluster.
                var tip=joint+dir*spread*Range(.16f,.23f)+side*h*Range(.08f,.17f)+Vector3.up*h*Range(.02f,.10f);
                var lateral=joint+dir*spread*Range(.06f,.15f)-side*h*Range(.18f,.27f)+Vector3.up*h*Range(.05f,.17f);
                var upper=Vector3.Lerp(elbow,joint,.66f)+side*h*Range(.06f,.16f)+Vector3.up*h*Range(.17f,.28f);
                float arm=girth*Range(.41f,.63f);
                Stem(new[]{start,elbow,joint,tip},new[]{arm,arm*.83f,arm*.52f,arm*.14f},8);
                Stem(new[]{joint,lateral},new[]{arm*.46f,arm*.12f},6);
                Stem(new[]{elbow,upper},new[]{arm*.49f,arm*.11f},6);
                var color=Color.Lerp(scarlet,amber,Range(.08f,.82f));
                LeafCluster(tip,color);
                LeafCluster(lateral,Color.Lerp(color,scarlet,Range(.18f,.48f)));
                LeafCluster(upper,Color.Lerp(color,amber,Range(.23f,.55f)));
            }
            var leader=fork+Vector3.up*h*.36f+lean*.16f;
            Stem(new[]{fork,(fork+leader)*.5f,leader},new[]{girth*.65f,girth*.43f,girth*.13f},8);
            LeafCluster(leader,Color.Lerp(scarlet,amber,Range(.30f,.70f)));
        }
    }
}
