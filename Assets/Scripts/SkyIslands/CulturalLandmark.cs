using UnityEngine;

namespace QHop.Sky
{
    internal static class CulturalLandmark
    {
        static readonly Color vermilion=SkyMesh.Paint("ce492e"), black=SkyMesh.Paint("39333c"),
            tile=SkyMesh.Paint("46575d"), wood=SkyMesh.Paint("8c5139"), steel=SkyMesh.Paint("94a7a3"),
            light=SkyMesh.Paint("d5d7bd"), glass=SkyMesh.Paint("44777d");
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

        // Ring courses serve the mountain terraces, roof eaves and polygonal tower decks.
        static void Ring(SkyMesh m,Vector3 origin,Vector2 lower,Vector2 upper,float y,float top,int sides,Color color){
            Vector3 Point(int i,Vector2 span,float h){
                float a=(i+.5f)*2*Mathf.PI/sides;
                var offset=V(Mathf.Cos(a),0,Mathf.Sin(a));
                if(sides==8){
                    offset.x=Mathf.Sign(offset.x)*(Mathf.Abs(offset.x)>.7f?1:.70f);
                    offset.z=Mathf.Sign(offset.z)*(Mathf.Abs(offset.z)>.7f?1:.70f);
                }
                return origin+V(offset.x*span.x,h,offset.z*span.y);
            }
            for(int i=0;i<sides;i++){
                var a=Point(i,upper,top);var b=Point(i+1,upper,top);
                m.Quad(Point(i,lower,y),a,b,Point(i+1,lower,y),color);
                m.Tri(origin+Vector3.up*top,b,a,color);
            }
        }

        static void Gate(SkyMesh m,Vector3 origin,Vector3 right,float half,float h){
            Vector3 P(float x,float y)=>origin+right*x+Vector3.up*y;
            float r=h*.042f;
            for(int sign=-1;sign<=1;sign+=2){
                m.Beam(P(sign*half,-1.9f),P(sign*half*.96f,h),r,vermilion);
                m.Beam(P(sign*half,-1.9f),P(sign*half*.994f,h*.11f),r*1.13f,black);
            }
            m.Beam(P(-half*1.14f,h*.79f),P(half*1.14f,h*.79f),r*.84f,vermilion);
            m.Beam(P(0,h*.79f),P(0,h),r*.87f,vermilion);
            m.Beam(P(-half,h),P(half,h),r*1.32f,vermilion);
            for(int sign=-1;sign<=1;sign+=2){
                var e=P(sign*half,h);var tip=P(sign*half*1.24f,h*1.04f);
                m.Beam(e,tip,r*1.3f,vermilion);
                m.Beam(e+Vector3.up*r*1.5f,tip+Vector3.up*r*1.5f,r,black);
            }
            m.Beam(P(-half,h+r*1.5f),P(half,h+r*1.5f),r,black);
        }

        public static void RaceGates(Transform root,HorseRoute route,SkyLayout.Zone zone,Material mat){
            var mesh=new SkyMesh();float mid=(zone.start+zone.end)*.5f;
            for(int i=-3;i<=3;i++){
                var f=route.Sample(mid+i*12);
                Gate(mesh,f.position,f.right,13.65f,i==-3?14f:12.8f);
            }
            mesh.Build("Shrine race torii",root,mat);
        }

        static void Hall(SkyMesh mesh,Vector3 origin,bool shrine){
            float s=shrine?2.1f:1.4f;
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                var p=origin+V(i*2.3f,0,j*1.9f)*s;
                mesh.Beam(p,p+Vector3.up*3.8f*s,.18f*s,shrine?vermilion:wood);
            }
            if(shrine){
                Vector3 P(float x,float y,float z)=>origin+V(x,y,z)*s;
                var plaster=SkyMesh.Paint("eddcbf");
                for(int end=-1;end<=1;end+=2){
                    float z=end*1.9f;
                    mesh.Quad(P(-2.3f,.6f,z),P(2.3f,.6f,z),P(2.3f,3.6f,z),P(-2.3f,3.6f,z),plaster);
                    for(int post=-2;post<=2;post++)mesh.Beam(P(post,.55f,z),P(post,3.6f,z),.1f*s,vermilion);
                    float x=2.3f*end;
                    mesh.Quad(P(x,.6f,z),P(x,3.6f,z),P(x,3.6f,-z),P(x,.6f,-z),plaster);
                    mesh.Beam(P(x*1.02f,1.45f,z),P(x*1.02f,1.45f,-z),.13f*s,vermilion);
                    mesh.Beam(P(x*1.02f,.55f,0),P(x*1.02f,3.6f,0),.13f*s,vermilion);
                    mesh.Tri(P(-2.8f,3.6f,z),P(0,5.55f,z),P(2.8f,3.6f,z),plaster);
                }
                mesh.Beam(P(0,5.7f,-3.4f),P(0,5.7f,3.4f),.14f*s,black);
                for(int side=-1;side<=1;side+=2){
                    Vector3 At(float x,float y,float z)=>P(x*side,y+.14f*z*z/9,z);
                    for(int j=-3;j<3;j++){
                        mesh.Quad(At(0,5.68f,j),At(0,5.68f,j+1),At(2.35f,3.98f,j+1),At(2.35f,3.98f,j),tile);
                        mesh.Quad(At(2.35f,3.98f,j),At(2.35f,3.98f,j+1),At(3.9f,3.65f,j+1),At(3.9f,3.65f,j),tile);
                        mesh.Beam(At(3.9f,3.65f,j),At(3.9f,3.65f,j+1),.13f*s,black);
                    }
                }
                return;
            }
            Ring(mesh,origin,new Vector2(5.2f,4.5f)*s,new Vector2(2.8f,2.3f)*s,3.5f*s,4.5f*s,4,tile);
            for(int sign=-1;sign<=1;sign+=2){
                for(int side=-1;side<=1;side+=2){
                    var beam=origin+V(sign*2.4f,3.72f,side*2.0f)*s;
                    mesh.Beam(beam,beam+V(sign*.9f,.32f,side*.76f)*s,.14f*s,tile);
                }
            }
            Ring(mesh,origin,new Vector2(3.1f,2.6f)*s,new Vector2(1.5f,.16f)*s,4.48f*s,6*s,4,black);
        }

        static void Tower(SkyMesh m){
            // Four splayed legs join a narrow waist. Silver lattice remains open against the sky.
            float[] heights={0,7,14,21,27,33},widths={7.6f,4.8f,3.2f,2.65f,2.85f,4.8f};
            Vector3 Corner(int i,int level)=>V((i==0||i==3?-1:1)*widths[level],heights[level],(i<2?-1:1)*widths[level]);
            for(int k=0;k<heights.Length-1;k++)for(int i=0;i<4;i++){
                int j=(i+1)%4;var a=Corner(i,k);var b=Corner(j,k);var c=Corner(i,k+1);var d=Corner(j,k+1);
                m.Beam(a,c,.32f,steel);m.Beam(c,d,.23f,light);
                m.Beam(a,d,.16f,steel);m.Beam(b,c,.16f,steel);
            }
            // Broad trusses project below the octagonal observation galleries.
            for(int i=0;i<4;i++){
                var dir=Quaternion.Euler(0,90*i,0)*Vector3.forward;
                var cross=Vector3.Cross(Vector3.up,dir);
                for(int j=-1;j<=1;j+=2){
                    var at=dir*3.1f+cross*j*2.6f;
                    var end=dir*6.0f+cross*j*3.65f;
                    m.Beam(at+Vector3.up*25,end+Vector3.up*32.6f,.32f,steel);
                    m.Beam(at+Vector3.up*29,end+Vector3.up*32.6f,.21f,light);
                }
                // Tall light-coloured panels interrupt the open lattice of the mid-shaft.
                var facade=dir*3.42f;
                m.Quad(facade-cross*1.46f+Vector3.up*13,facade+cross*1.46f+Vector3.up*13,
                    facade+cross*1.46f+Vector3.up*26,facade-cross*1.46f+Vector3.up*26,light);
                // Three upright kanji on each face of the shaft, read from the upper end.
                string[][] glyphs={
                    new[]{"1001110","0100010","0000100","1011111","0010101","1011111","1010101","1011111","0100001","0011111"},
                    new[]{"0111110","0001000","0001000","1111111","0001000","0010100","0010100","0100010","1000001"},
                    new[]{"1110111","1010101","1110111","1000001","1011101","1001001","1010101","1011101","1010101","1011111"}
                };
                for(int g=0;g<3;g++)for(int row=0;row<glyphs[g].Length;row++)
                    for(int col=0;col<7;col++)if(glyphs[g][row][col]=='1'){
                        var block=facade+dir*.025f+cross*((col-3)*.32f)+Vector3.up*(25-g*4.2f-row*.34f);
                        m.Quad(block-cross*.165f,block+cross*.165f,block+cross*.165f+Vector3.up*.35f,
                            block-cross*.165f+Vector3.up*.35f,black);
                    }
            }
            var o=Vector3.zero;
            for(int k=0;k<4;k++){
                var foot=Corner(k,0);Ring(m,foot,Vector2.one*1.8f,Vector2.one*1.45f,-.26f,1,4,light);
            }
            Ring(m,o,Vector2.one*4.2f,Vector2.one*6.3f,31.5f,33.7f,8,light);
            Ring(m,o,Vector2.one*6.1f,Vector2.one*6.1f,33.7f,36,8,glass);
            Ring(m,o,Vector2.one*6.4f,Vector2.one*6.4f,35.8f,36.35f,8,light);
            Ring(m,o,Vector2.one*5.8f,Vector2.one*5.5f,36.35f,38.4f,8,glass);
            Ring(m,o,Vector2.one*6.2f,Vector2.one*4.5f,38.4f,39.6f,8,light);
            Ring(m,o,Vector2.one*3,Vector2.one*1.8f,39.6f,42.5f,8,steel);
            m.Beam(V(0,42,0),V(0,47,0),.22f,light);
        }

        internal static void Build(Transform root,MeadowIslands.Plan island,Vector3[] rim){
            var terrain=new SkyMesh();var decor=new SkyMesh();var biome=island.biome;
            for(int i=0;i<rim.Length;i++){
                var a=rim[i];var b=rim[(i+1)%rim.Length];
                var innerA=V(a.x*.78f,0,a.z*.78f);var innerB=V(b.x*.78f,0,b.z*.78f);
                terrain.Quad(a,innerA,innerB,b,biome.turf.linear);
                terrain.Tri(Vector3.zero,innerB,innerA,biome.turf.linear);
            }
            var rng=new System.Random(island.seed);
            for(int i=0;i<26;i++){
                float angle=i*2.4f;float radius=.40f+.20f*(float)rng.NextDouble();
                var p=V(Mathf.Cos(angle)*island.size.x*radius,0,Mathf.Sin(angle)*island.size.y*radius);
                if(biome.season==SkyBiome.Climate.Shrine && (p.x<6 || p.z>6))continue;
                MeadowTree.Plant(root,p,.88f+.3f*(float)rng.NextDouble(),i*137,biome.Tree(i,i),rng.Next(),biome.Rock);
            }
            string name;
            if(biome.season==SkyBiome.Climate.Osaka){Tower(decor);name="Tsutenkaku";}
            else if(biome.season==SkyBiome.Climate.Shrine){
                var along=V(.62f,0,.79f).normalized;
                var across=Vector3.Cross(Vector3.up,along);
                var stone=SkyMesh.Paint("b6b3a0");
                for(int i=0;i<17;i++){
                    var step=V(-16,.08f+i*.16f,-17)+along*(i*2.5f);
                    var front=step-along*1.25f;var back=step+along*1.25f;
                    var edge=across*(i>=13?5.5f:3.05f);
                    decor.Quad(front-edge,back-edge,back+edge,front+edge,stone);
                    foreach(int sign in new[]{-1,1}){
                        var a=front+sign*edge;var b=back+sign*edge;
                        decor.Quad(a,b,V(b.x,-.4f,b.z),V(a.x,-.4f,a.z),stone*.76f);
                    }
                    decor.Quad(front-edge,front+edge,front+edge-Vector3.up*.18f,front-edge-Vector3.up*.18f,stone*.8f);
                    if(i<12)Gate(decor,step,across,2.65f,5.35f);
                    if(i==15)Hall(decor,step,true);
                    if(i<13 && i%3==0){
                        var lantern=step-across*3.5f;
                        decor.Beam(lantern-Vector3.up*2,lantern+Vector3.up*1.65f,.25f,light);
                        Ring(decor,lantern,Vector2.one*.54f,Vector2.one*.54f,1.45f,2.05f,4,wood);
                        Ring(decor,lantern,Vector2.one*.83f,Vector2.one*.12f,2.05f,2.65f,4,tile);
                    }
                }name="Inari forest shrine";
            }else{
                var jade=SkyMesh.Paint("547d75");
                for(int i=-1;i<=1;i++){
                    var o=V(i*13,0,i*3);float h=i==0?27:i==1?19:14;
                    var toe=new Vector3[9];var ledge=new Vector3[9];var crest=new Vector3[9];
                    for(int j=0;j<9;j++){
                        float a=j*2*Mathf.PI/9+.13f*i;
                        var radial=V(Mathf.Cos(a),0,Mathf.Sin(a)*.78f);
                        toe[j]=o+radial*(13+(float)rng.NextDouble()*4);
                        ledge[j]=o+radial*(6+(float)rng.NextDouble()*4)+V(2,h*(.45f+.24f*(float)rng.NextDouble()),1);
                        crest[j]=o+radial*(4.4f+(float)rng.NextDouble()*1.4f)+Vector3.up*h;
                    }
                    for(int j=0;j<9;j++){
                        int k=(j+1)%9;terrain.Quad(toe[j],ledge[j],ledge[k],toe[k],jade);
                        terrain.Quad(ledge[j],crest[j],crest[k],ledge[k],SkyMesh.Paint("719581"));
                        terrain.Tri(o+Vector3.up*h,crest[k],crest[j],biome.turf.linear);
                    }
                }
                Hall(decor,V(0,27,0),false);name="Jade ridge pavilion";
            }
            terrain.Build("Landmark terrace",root,biome.Rock);
            decor.Build(name,root,biome.Rock);
        }
    }
}
