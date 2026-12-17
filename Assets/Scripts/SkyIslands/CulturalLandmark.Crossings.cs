using UnityEngine;
using Climate=QHop.Sky.SkyBiome.Climate;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        // The diagonal line is also the hoof-test centreline. Leave negative space
        // around it, so it reads as a crossing instead of a second painted finish line.
        static void Crossing(Climate climate,SkyMesh m,SkyMesh ground)
        {
            Vector3 At(float x,float y,float z)=>V(x,y,SkyObstacle.Skew*x+z);
            var rng=new System.Random(27159+(int)climate);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int i=0;i<23;i++){
                float x=R(-4.68f,4.68f);
                var p=At(x,.035f,R(.58f,1.12f)*(i%2==0?1:-1));
                switch(climate){
                    case Climate.Bamboo:
                        Sprig(ground,p,p+V(R(-.38f,.38f),.04f,R(-.21f,.45f)),.11f,
                            i%2==0?cane:bambooKnot);
                        break;
                    case Climate.Winter:
                        ground.Shard(p,R(.08f,.2f),frost,rng);
                        break;
                    case Climate.Shrine:
                        ground.Shard(p,R(.06f,.21f),i%3==0?moss:stone,rng);
                        break;
                    case Climate.Osaka:
                        Sprig(ground,p,p+V(.27f,.045f,.09f),.13f,i%2==0?paper:Ink("ffa3bd"));
                        break;
                }
            }

            switch(climate){
                case Climate.Winter:
                    for(int i=-8;i<=8;i++){
                        var p=At(i*.53f,.015f,R(-.17f,.17f));
                        ground.Beam(p+V(-.34f,0,-.07f),p+V(.32f,0,.13f),.049f,ice);
                        ground.Beam(p,p+V(.14f,.009f,R(-.66f,.56f)),.026f,frost);
                        Boulder(m,p,.52f,R(.29f,.49f),.57f,ice,frost);
                        Spar(m,p,p+V(.23f,R(.36f,.58f),R(-.41f,.41f)),.21f,.012f,ice,frost,5);
                    }
                    break;
                case Climate.Bamboo:
                    for(int j=-1;j<=1;j++){
                        float x=4.61f-.26f*Mathf.Abs(j);
                        BambooStem(m,At(-x,.15f,.39f*j),At(x,.15f,.36f*j),.17f,8);
                    }
                    foreach(float x in new[]{-3f,2.47f})
                        for(int j=-1;j<=1;j++)m.Beam(At(x+j*.143f,.31f,-.62f),At(x+j*.143f,.31f,.62f),.072f,rope);
                    break;
                case Climate.Shrine:
                    for(int i=-3;i<=3;i++){
                        float x=i*1.31f;
                        var p=At(x,.016f,R(-.09f,.09f));
                        float height=R(.254f,.354f);
                        Box(ground,p,1.31f,.009f,1.26f,Ink("886557"));
                        Box(m,p,1.23f,height,1.24f,Ink("655768"),true);
                        Box(m,p+up*height,1.18f,.079f,1.14f,Ink("e3d5b5"));
                        m.Beam(p+V(-.56f,height+.083f,.31f),p+V(.57f,height+.083f,.31f),.04f,lacquer);
                        if(i%2==0)Boulder(m,p+V(.28f,height+.071f,-.42f),.31f,.09f,.19f,moss,moss);
                        else m.Beam(p+V(-.49f,height+.083f,-.53f),p+V(.14f,height+.083f,.06f),.022f,granite);
                    }
                    break;
                case Climate.Osaka:
                    // Bronze canal grates lift together. Each cover carries a plum-blossom medallion.
                    for(int i=-2;i<=2;i++){
                        var p=At(1.84f*i,.018f,0);
                        Box(ground,p,1.79f,.01f,1.24f,bronze);
                        Box(m,p,1.76f,.24f,1.24f,tile,true);
                        Box(m,p+up*.235f,1.72f,.064f,1.19f,glass);
                        for(int j=-3;j<=3;j++)
                            Box(m,p+V(j*.247f,.24f,0),.125f,.09f,1.17f,steel);
                        for(int j=-1;j<=1;j+=2)Box(m,p+V(0,.24f,.56f*j),1.74f,.125f,.13f,gold);
                        Drum(m,p+up*.31f,.47f,.44f,.062f,bronze,10);
                        for(int j=0;j<5;j++){
                            float t=j*2*Mathf.PI/5f;
                            Drum(m,p+V(.22f*Mathf.Sin(t),.375f,.22f*Mathf.Cos(t)),.169f,.14f,.036f,paper,7);
                        }
                        Drum(m,p+up*.38f,.14f,.112f,.052f,red,8);
                    }
                    break;
            }
        }
    }
}
