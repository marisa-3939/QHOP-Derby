using UnityEngine;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        // Individual ashlar blocks. Narrow shadowed joints keep the courses legible
        // at the broadcast distance without drawing outlines on the stone.
        static readonly Color[] masonry={
            Ink("8c949e"),Ink("9da4ac"),Ink("858e99"),Ink("969ea6"),
            Ink("919ca9"),Ink("a0a7ae"),Ink("8b959e"),Ink("959ba1")
        };

        static void Ashlar(SkyMesh m,Vector3 center,Vector3 size,int seed,float angle=0,float tone=1){
            var rot=Quaternion.AngleAxis(angle,forward);
            var p=size*.5f;
            var face=masonry[(seed*13+seed/5)&7]*tone;
            face.a=1;
            var arris=Color.Lerp(face,Ink("c6cdd0"),.43f);
            var shadow=Color.Lerp(face,Ink("363f50"),.58f);
            float bevel=Mathf.Min(.057f,p.y*.24f);
            Vector3 Vertex(int i,int row){
                int k=i/2;
                float sx=k==0||k==3?-1:1,sz=k<2?-1:1;
                float chip=.037f+.013f*((seed*5+k*3)%7);
                if((seed+k*3)%9==0 && row>=2)chip+=.073f;
                float trim=row==0||row==3?bevel:0;
                float x=p.x-trim-((i+3)%4<2?chip:0);
                float z=p.z-trim-((i+3)%4>=2?chip:0);
                float y=row==0?-p.y:row==1?-p.y+bevel:row==2?p.y-bevel:p.y;
                float wear=.014f*Mathf.Sin(seed*13+i*7+row);
                return center+rot*V(sx*x+wear,y+wear,sz*z-wear);
            }
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                var a=Vertex(i,0);var b=Vertex(j,0);
                var c=Vertex(i,1);var d=Vertex(j,1);
                var e=Vertex(i,2);var f=Vertex(j,2);
                var g=Vertex(i,3);var h=Vertex(j,3);
                m.Quad(a,c,d,b,shadow);
                if(i%2==0)m.Quad(c,e,f,d,Color.Lerp(face,shadow,.27f));
                else{
                    // Uneven dressing facets, with an occasional flaked corner.
                    var mid=Vector3.Lerp(Vector3.Lerp(c,d,.31f+.23f*Mathf.Sin(seed+i)),Vector3.Lerp(e,f,.58f),.55f);
                    var normal=Vector3.Cross(e-c,d-c).normalized;
                    mid+=normal*(.013f+.012f*Mathf.Cos(seed+i));
                    m.Tri(c,e,mid,face);m.Tri(e,f,mid,Color.Lerp(face,arris,.13f));
                    m.Tri(f,d,mid,Color.Lerp(face,shadow,.07f));
                    m.Tri(d,c,mid,Color.Lerp(face,shadow,.13f));
                    if((seed+i)%3==0){
                        var mark=Vector3.Lerp(c,mid,.49f)+normal*.005f;
                        m.Tri(mark,mark+(e-c)*.14f,mark+(mid-c)*.29f,Color.Lerp(face,shadow,.35f));
                    }
                }
                m.Quad(e,g,h,f,arris);
                m.Tri(center+rot*up*p.y,h,g,face);
                m.Tri(center-rot*up*p.y,a,b,shadow);
            }
        }

        // Follow the grain: a strip of dark outer timber, pale torn fibres and
        // uneven points. The larger pieces split lengthwise into two tongues.
        internal static void SplitWood(SkyMesh m,Vector3 size,int index,bool chip){
            var outer=Fence(SkyBiome.Climate.Temperate);
            var heart=Ink(index%2==0?"cf935e":"ba7343");
            var cut=Ink("edbf83");
            float half=size.z*.5f;
            float grain=.5f+.5f*Mathf.Sin(index*7.41f);
            float width=size.x*(chip?.52f:.38f+.1f*grain);
            float thick=size.y*(chip?.5f:.32f+.1f*grain);
            float start=-half*(chip?1:.75f+.25f*grain);
            float end=half*(chip?1:.94f-.19f*grain);
            Vector3 Point(float x,float y,float z)=>V(x*width,y*thick,z);
            var a=Point(-1,-1,start);
            var b=Point(1,-.72f,start+half*.53f);
            var c=Point(.95f,.75f,start+half*.85f);
            var d=Point(-1,1,start+half*.34f);
            var e=Point(-.78f,-1,end-half*.5f);
            var f=Point(.76f,-.64f,end);
            var g=Point(.68f,.63f,end-half*.36f);
            var h=Point(-.96f,.8f,end-half*.71f);
            m.Quad(a,d,c,b,cut);
            m.Quad(a,b,f,e,outer);
            m.Quad(b,c,g,f,heart);
            m.Quad(c,d,h,g,chip?cut:outer);
            m.Quad(d,a,e,h,chip?outer:heart);
            m.Quad(e,f,g,h,cut);
            if(chip)return;
            var tip=Point(-1.24f,1.18f,end+half*.13f);
            var basePoint=Point(-.76f,.15f,0);
            m.Tri(h,e,tip,cut);
            m.Tri(e,basePoint,tip,heart);
            m.Tri(basePoint,h,tip,outer);
            m.Tri(basePoint,e,h,heart);
        }

        // Neighbouring stones meet on radial planes through the centre of the arch.
        // Recess the visible seam only, leaving a continuous stone bed behind it.
        static float ArchHalfWidth(float radius,float y,float pitch)=>(radius+y)*Mathf.Tan(pitch*.5f);
        static void Voussoir(SkyMesh m,Vector3 center,Quaternion rotation,float radius,float pitch,
                             float height,float depth,int index){
            var face=masonry[(index*5+3)%8];
            var dark=Color.Lerp(face,Ink("394150"),.56f);
            float bevel=height*.038f;
            Vector3 Corner(int k,int side,bool inset){
                float edge=inset?bevel:0;
                float y=(k<2?-1:1)*(height*.5f-edge);
                float x=(k==0||k==3?-1:1)*(ArchHalfWidth(radius,y,pitch)+.003f-edge);
                return center+rotation*V(x,y,side*(depth*.5f-bevel+edge));
            }
            for(int k=0;k<4;k++){
                int j=(k+1)%4;
                m.Quad(Corner(k,-1,false),Corner(j,-1,false),Corner(j,1,false),Corner(k,1,false),k%2==0?face:dark);
                for(int side=-1;side<=1;side+=2){
                    var a=Corner(k,side,false);var b=Corner(j,side,false);
                    var c=Corner(k,side,true);var d=Corner(j,side,true);
                    var mid=center+rotation*V(.016f*Mathf.Sin(index),.018f*Mathf.Cos(index),side*(depth*.5f+.009f));
                    var trim=k==2?Color.Lerp(face,Ink("c7cdd4"),.45f):dark;
                    if(side>0){m.Quad(a,b,d,c,trim);m.Tri(c,d,mid,face);}
                    else{m.Quad(b,a,c,d,trim);m.Tri(d,c,mid,face);}
                }
            }
        }

        internal static void RuinBlock(SkyMesh m,Vector3 size,int index,int[] sources,bool autumn){
            if(autumn && index>=10 && index<21){
                Voussoir(m,Vector3.zero,Quaternion.identity,1.38f,Mathf.PI/11,size.y,size.z,index);
                return;
            }
            if(!autumn && index<7){
                Voussoir(m,Vector3.zero,Quaternion.identity,4.6f,.21f,size.y,size.z,index);
                return;
            }
            if(index>=21){
                // Matching tilted fracture planes in the source stone's local frame.
                int group=index<23?0:index<25?1:2;
                int source=sources[group];
                int piece=index-(21+group*2);
                int total=group==2?3:2;
                var half=size*.5f;
                Vector3 Point(int corner,int side){
                    float x=(corner==0||corner==3?-1:1)*half.x;
                    float y=(corner<2?-1:1)*half.y;
                    if(autumn)x=Mathf.Sign(x)*ArchHalfWidth(1.38f,y,Mathf.PI/11);
                    int seam=piece+side;
                    float skew=seam==0||seam==total?0:(seam==1?.29f:-.16f)*x+y*.14f;
                    return V(x,y,half.z*(side*2-1)+skew);
                }
                for(int i=0;i<4;i++){
                    int j=(i+1)%4;
                    var a=Point(i,0);var b=Point(j,0);var c=Point(i,1);var d=Point(j,1);
                    var tint=masonry[(source+piece)%8];
                    m.Quad(a,b,d,c,tint);
                    m.Tri(a,forward*(-half.z+.044f),b,piece==0?tint:masonry[(i+1)%8]);
                    m.Tri(c,d,forward*(half.z-.044f),piece==total-1?tint:masonry[(i+4)%8]);
                }
                return;
            }
            // A fallen physics chunk can carry two courses of bonded masonry.
            int rows=index<7?1:Mathf.CeilToInt(size.y/.84f);
            for(int row=0;row<rows;row++){
                float height=size.y/rows;
                var pos=up*((row+.5f)*height-size.y*.5f);
                float depth=size.z-.015f+.024f*Mathf.Sin(index*9+row);
                Ashlar(m,pos,V(size.x-.008f,height-.012f,depth),index+row*41,0,index<7?1.08f:1);
            }
        }

        // Same footprint and spring line as the two-span OldAqueduct prefab.
        internal static GameObject OldAqueduct(Transform parent,Material material){
            var m=new SkyMesh();
            int seed=100;
            for(int j=-1;j<=1;j++)for(int k=0;k<5;k++){
                float w=k==0||k==4?1.08f:.88f;
                Ashlar(m,V(4*j,.24f+.48f*k,0),V(w,.47f,1.56f),seed++);
            }
            foreach(float x in new[]{-2f,2f})
                for(int j=0;j<11;j++){
                    float angle=(j-5)*Mathf.PI/11;
                    Voussoir(m,V(x+1.61f*Mathf.Sin(angle),2.35f+1.61f*Mathf.Cos(angle),0),
                        Quaternion.AngleAxis(-angle*Mathf.Rad2Deg,forward),1.61f,Mathf.PI/11,.73f,1.57f,seed++);
                }
            for(int j=0;j<9;j++)Ashlar(m,V(j-4,4.52f,0),V(.989f,.46f,1.81f),seed++);
            for(int sign=-1;sign<=1;sign+=2)for(int j=0;j<8;j++)
                Ashlar(m,V((j-3.5f)*1.12f,4.94f,.78f*sign),V(1.11f,.38f,.27f),seed++);
            return m.Build("OldAqueduct",parent,material);
        }

        static void AqueductPier(SkyMesh m,float z){
            // Alternate headers and stretchers on all four faces of the pier.
            int id=37;
            void Course(float x,float y,float width,float height,float depth,int row,float tone=1){
                int count=width>2.85f?3:2;
                int layers=depth>1.95f?2:1;
                for(int layer=0;layer<layers;layer++){
                    float start=x-width*.5f;
                    for(int j=0;j<count;j++){
                        float seam=((row+layer)%2==0?-.19f:.19f)+.059f*Mathf.Sin(id*1.8f);
                        float end=j==count-1?x+width*.5f:x-width*.5f+(j+1)*width/count+seam;
                        float dz=depth/layers;
                        var pos=V((start+end)*.5f,y+height*.5f,z+(layer+.5f)*dz-depth*.5f);
                        Ashlar(m,pos,V(end-start-.019f,height-.017f,dz-.012f+.036f*Mathf.Sin(id)),id++,0,tone);
                        start=end;
                    }
                }
            }
            for(int j=0;j<3;j++)Course(-7.35f,-1.32f+j*.56f,3.14f,.56f,2.76f,j,.83f);
            Course(-7.35f,.36f,3.38f,.35f,2.88f,3,1.09f);
            for(int j=0;j<5;j++)Course(-7.35f,.71f+j*.58f,2.52f,.58f,2.17f,j);
            Course(-7.35f,3.61f,3.04f,.41f,2.64f,5,1.1f);
            for(int j=0;j<6;j++)Course(-7.35f,4.02f+j*.58f,2.32f,.58f,1.79f,j);
            // Continue the radius and pitch of the seven loose voussoirs.
            for(int i=4;i<=7;i++){
                float a=i*.21f;
                var center=V(-1.8f-4.6f*Mathf.Sin(a),3.65f+4.6f*Mathf.Cos(a),z);
                Voussoir(m,center,Quaternion.AngleAxis(a*Mathf.Rad2Deg,forward),4.6f,.21f,1.04f,1.58f,id++);
            }
            Ashlar(m,V(-5.76f,7.17f,z),V(1.11f,.64f,1.35f),id++);
            for(int j=0;j<3;j++)
                Course(-7.025f,7.50f+j*.71f,4.06f,.71f,1.41f,j);
            Course(-7.025f,9.63f,4.06f,.43f,1.78f,3,1.1f);
            for(int i=0;i<2;i++)for(int j=0;j<3-i;j++)
                Ashlar(m,V(-8.51f+j*1.1f,10.24f,z+(i*2-1)*.71f),V(1.08f,.355f,.34f),id++);
            for(int j=0;j<6;j++){
                var p=V(-8.7f+.47f*j,10.05f,z+.91f);
                Spar(m,p,p-up*(.42f+.27f*(j%4)),.16f,.05f,moss,moss,5);
            }
        }
        internal static void MeadowObstacle(SkyObstacle h,SkyMesh m,SkyMesh foot){
            switch(h.kind){
                case MeadowKind.Hay: HayStack(m,false);return;
                case MeadowKind.Boulder:
                    Boulder(m,V(-.98f,-.29f,.06f),3.67f,5.74f,3.18f,Ink("777e89"),Ink("95b555"));
                    Boulder(m,V(.81f,-.22f,1.42f),1.76f,2.36f,1.45f,Ink("929499"),Ink("adb864"));
                    Boulder(m,V(1.43f,-.13f,-1.28f),1.08f,1.4f,1.27f,Ink("838885"),Ink("b4bc73"));
                    for(int i=0;i<12;i++){
                        var p=V(2.41f+.24f*Mathf.Sin(3*i),0,-1.7f+.3f*i);
                        Sprig(m,p,p+V(.32f,.39f+.24f*Mathf.Sin(i),.12f),.14f,Ink("80a434"));
                    }
                    return;
                case MeadowKind.Lake:return;
                case MeadowKind.Aqueduct:
                    AqueductPier(m,h.impact==0?-1.8f:h.impact==1?0:1.2f);
                    return;
            }
        }

        internal static void LakeStrip(SkyMesh grassMesh,SkyMesh water,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,Color turf){
            Vector3[] Edge(Vector3 inner,Vector3 rim,int n){
                float w=Mathf.Sqrt(Mathf.Max(0,1-n*n/16f));
                var middle=Vector3.Lerp(inner,rim,.47f);
                var l=Vector3.Lerp(middle,inner+ (rim-inner).normalized*.93f,w);
                var r=Vector3.Lerp(middle,rim+(inner-rim).normalized*.74f,w);
                // Close both tips on the original boundary without a step.
                float y=Mathf.Abs(n)==4?middle.y:-.34f;
                l.y=y;r.y=y;
                var lip=Vector3.Lerp(inner,l,.65f);var far=Vector3.Lerp(rim,r,.72f);
                lip.y=Mathf.Lerp(lip.y,.06f,w);far.y=Mathf.Lerp(far.y,.05f,w);
                return new[]{inner,lip,l,r,far,rim};
            }
            var u=Edge(a,b,k-1);var v=Edge(c,d,k);
            for(int i=0;i<5;i++){
                if(i!=2){
                    grassMesh.Quad(u[i+1],u[i],v[i],v[i+1],i==0||i==4?turf:Ink("d8c998"));
                    continue;
                }
                var deep=MeadowBasin.WaterColor;
                var edge=Ink("8dd7c0");edge.a=deep.a;
                Color Shade(int row,int band)=>Color.Lerp(deep,edge,Mathf.Clamp01(
                    Mathf.Pow(row*.25f,2)+Mathf.Pow((band-3)/3f,4)));
                for(int band=0;band<6;band++){
                    var a0=Vector3.Lerp(u[3],u[2],band/6f);
                    var a1=Vector3.Lerp(u[3],u[2],(band+1)/6f);
                    var b0=Vector3.Lerp(v[3],v[2],band/6f);
                    var b1=Vector3.Lerp(v[3],v[2],(band+1)/6f);
                    water.Tri(a0,a1,b1,Shade(k-1,band),Shade(k-1,band+1),Shade(k,band+1));
                    water.Tri(a0,b1,b0,Shade(k-1,band),Shade(k,band+1),Shade(k,band));
                }
            }
            if(Mathf.Abs(k)<=2){
                var p=Vector3.Lerp(v[3],v[4],.63f);
                for(int j=-1;j<=1;j++)Sprig(grassMesh,p,p+V(.12f,.6f+.12f*j,j*.42f),.14f,moss);
            }
        }
    }
}
