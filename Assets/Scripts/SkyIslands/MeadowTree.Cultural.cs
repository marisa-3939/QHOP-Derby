using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class MeadowTree
    {
        void Bamboo(bool baseOnly)
        {
            // Independent sub-seeds keep the ground print identical when canopy work is omitted.
            int seed=random.Next();
            for(int stalk=0;stalk<6;stalk++){
                var rng=new System.Random(unchecked(seed+stalk*397));
                float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
                var radial=Direction(stalk*2.4f+R(-.3f,.3f));
                var foot=radial*R(.12f,.83f)-Vector3.up*.12f;
                float height=R(6.2f,10.4f), radius=R(.085f,.16f);
                var axis=Vector3.up+radial*R(.02f,.20f);
                var green=SkyMesh.Paint(stalk%3==0?"769c43":"3d784f");
                mesh.Beam(foot,foot+axis*height,radius,green);
                if(baseOnly)continue;
                // A tapered growing tip instead of a row of flat-cut culms.
                var apex=foot+axis*height;
                for(int leaf=0;leaf<5;leaf++){
                    var outDir=Direction(leaf*2.4f+stalk);
                    var end=apex+outDir*(leaf==0?.35f:.94f)+Vector3.up*(leaf==0?.92f:.37f);
                    var crease=Vector3.Lerp(apex,end,.46f)+Vector3.up*.26f;
                    var fold=Vector3.Cross(outDir,Vector3.up)*.16f;
                    mesh.Quad(apex-Vector3.up*.14f,crease+fold,end,crease-fold,SkyMesh.Paint(leaf%2==0?"91b85a":"639345"));
                }
                for(int joint=1;joint<=8;joint++){
                    var a=foot+axis*(height*joint/9);
                    mesh.Beam(a,a+axis*.077f,radius*1.22f,SkyMesh.Paint("a9ac66"));
                    if(joint<4)continue;
                    var dir=Direction(R(0,6.28f));
                    var tip=a+dir*R(.85f,1.55f)+Vector3.up*R(.42f,.9f);
                    mesh.Beam(a,tip,.043f,green);
                    // A folded fan carries the canopy silhouette at racing distance.
                    var fan=Vector3.Cross(dir,Vector3.up)*.45f;
                    var outer=tip+dir*.93f-Vector3.up*.15f;
                    mesh.Tri(tip-fan,tip+Vector3.up*.24f,outer,SkyMesh.Paint("629550"));
                    mesh.Tri(tip+Vector3.up*.24f,tip+fan,outer,SkyMesh.Paint("498549"));
                    for(int j=0;j<6;j++){
                        var stem=Vector3.Lerp(a,tip,.42f+j*.11f);
                        var outDir=Quaternion.AngleAxis((j%2==0?1:-1)*R(25,68),Vector3.up)*dir;
                        var end=stem+outDir*R(.58f,1.18f)-Vector3.up*R(.12f,.5f);
                        var mid=Vector3.Lerp(stem,end,.42f)+Vector3.up*.12f;
                        var across=Vector3.Cross(outDir,Vector3.up)*.13f;
                        mesh.Quad(stem,mid+across,end,mid-across,SkyMesh.Paint(j%3==0?"89b65b":"43865b"));
                    }
                }
            }
        }

        void Cherry(bool baseOnly)
        {
            float h=Range(3.7f,5.2f);
            var fork=new Vector3(.22f,h*.32f,.10f);
            Stem(new[]{Vector3.down*.16f,fork*.52f,fork},new[]{.42f,.33f,.25f},7);
            if(baseOnly)return;
            moss=SkyMesh.Paint("cb86a3");
            for(int i=0;i<6;i++){
                var d=Direction(i*2.4f+Range(-.22f,.22f));
                var elbow=fork+d*Range(.6f,1.22f)+Vector3.up*Range(.35f,.8f);
                var tip=elbow+d*Range(.65f,1.65f)+Vector3.up*Range(.65f,1.55f);
                Stem(new[]{fork,elbow,tip},new[]{.22f,.15f,.045f},6);
                Crown(tip,new Vector3(1.38f,.76f,1.22f)*Range(.85f,1.25f),SkyMesh.Paint(i%2==0?"ffdee5":"ffaac5"));
                var bud=Vector3.Lerp(elbow,tip,.53f)+Vector3.up*.62f;
                Crown(bud,new Vector3(.81f,.61f,.85f),SkyMesh.Paint("ffccdc"));
            }
        }

        void Cedar(bool baseOnly)
        {
            float h=Range(6,8.5f);
            Stem(new[]{Vector3.down*.12f,Vector3.up*h*.36f,Vector3.up*h},new[]{.34f,.23f,.03f},7);
            if(baseOnly)return;
            moss=SkyMesh.Paint("1e5747");
            for(int j=0;j<5;j++){
                float width=(1-j*.17f)*1.65f;
                Crown(Vector3.up*h*(.40f+.132f*j),new Vector3(width,h*.14f,width),SkyMesh.Paint(j%2==0?"387658":"52835b"));
            }
        }
    }
}
