using System;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal sealed class AutumnWheat
    {
        const float Tile=3.6f,Gap=.38f, FenceMargin=.32f;
        readonly int seed,columns,rows,mask;
        readonly Quaternion rotation;
        readonly float halfX,halfZ;
        internal readonly MeadowFootprint footprint;
        internal AutumnWheat(int seed,float yaw,int shape){
            this.seed=seed;var random=new Random(seed);
            columns=shape==2?2:1;rows=shape==0?1:2;
            rotation=Quaternion.Euler(0,yaw,0);
            halfX=(Tile*columns+Gap*(columns-1))*.5f;halfZ=(Tile*rows+Gap*(rows-1))*.5f;
            mask=random.Next(16); // Each bit independently enables one open corner.
            var points=new Vector3[4];int k=0;
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                points[k++]=rotation*new Vector3(x*(halfX+FenceMargin+.09f),0,z*(halfZ+FenceMargin+.09f));
            footprint=new MeadowFootprint(points);
        }

        internal void Plant(Transform owner,Vector3 site,MeadowGround land,Material mat){
            var mesh=new SkyMesh();var rng=new Random(seed^71477);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            Vector3 At(float x,float z){
                var p=site+rotation*new Vector3(x,0,z);p.y=land.Height(p);return p;
            }
            var straw=SkyMesh.Paint("c58e38");var ripe=SkyMesh.Paint("f1c653");var light=SkyMesh.Paint("ffdd86");
            var timber=SkyMesh.Paint("805538");
            for(int x=0;x<columns;x++)for(int z=0;z<rows;z++){
                float left=-halfX+x*(Tile+Gap),bottom=-halfZ+z*(Tile+Gap);
                var patch=new[]{At(left,bottom),At(left+Tile,bottom),At(left+Tile,bottom+Tile),At(left,bottom+Tile)};
                land.Patch(mesh,patch,SkyMesh.Paint("b48843"));
                float wave=R(0,6.28f);
                for(int i=0;i<13;i++)for(int j=0;j<13;j++){
                    var foot=At(left+(i+R(.19f,.81f))*Tile/13,bottom+(j+R(.17f,.83f))*Tile/13);
                    var axis=rotation*(Vector3.right*R(.075f,.15f)+Vector3.forward*R(-.04f,.07f));
                    var head=foot+Vector3.up*(R(.52f,.71f)+.061f*Mathf.Sin(wave+i*.61f))+axis;
                    var side=rotation*Vector3.forward*.027f;
                    mesh.Quad(foot-side,foot+side,head+side*.52f,head-side*.52f,straw);
                    mesh.Tri(foot+Vector3.up*.19f,foot+Vector3.up*.37f+side*1.6f,head+axis*.92f-Vector3.up*.13f,ripe);
                    var tint=Color.Lerp(ripe,light,R(.12f,.91f));var top=head+axis*.65f+Vector3.up*R(.19f,.28f);
                    var fat=Vector3.Lerp(head,top,.47f);var width=R(.068f,.091f);
                    for(int n=0;n<4;n++){
                        var a=fat+Quaternion.Euler(0,n*90,0)*Vector3.right*width;
                        var b=fat+Quaternion.Euler(0,(n+1)*90,0)*Vector3.right*width;
                        mesh.Tri(head,a,b,tint*.86f);mesh.Tri(a,top,b,tint);
                    }
                    // Paired grains tilt away from the rachis; their pale awns
                    // catch the light along the rows even from the road.
                    for(int k=0;k<3;k++){
                        var joint=Vector3.Lerp(head,top,.21f+.24f*k);
                        for(int sign=-1;sign<=1;sign+=2){
                            var tip=joint+side*(sign*(3.1f-.48f*k))+Vector3.up*.072f;
                            mesh.Tri(joint-side*.63f,joint+Vector3.up*.072f,tip,light);
                            mesh.Tri(joint-side*.63f,tip,joint+axis*.24f,ripe);
                        }
                    }
                    mesh.Tri(top-side*.5f,top+side*.5f,top+axis*.48f+Vector3.up*.11f,light);
                }
            }
            int corner=0;
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2,corner++){
                if((mask&(1<<corner))==0)continue;
                float cx=x*(halfX+FenceMargin),cz=z*(halfZ+FenceMargin);
                var a=At(cx,cz);
                void Post(Vector3 p)=>mesh.Beam(p,p+Vector3.up*.76f,.07f,timber);
                void Rail(Vector3 b){
                    Post(b);
                    foreach(float y in new[]{.28f,.59f})mesh.Beam(a+Vector3.up*y,b+Vector3.up*y,.047f,timber);
                }
                Post(a);Rail(At(cx-x*halfX*R(.36f,.73f),cz));Rail(At(cx,cz-z*halfZ*R(.36f,.73f)));
            }
            mesh.Build($"Wheat {columns}x{rows} corners {mask}",owner,mat);
        }
    }
}
