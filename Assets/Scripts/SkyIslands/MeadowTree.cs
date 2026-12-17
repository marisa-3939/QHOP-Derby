using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace QHop.Sky
{
    internal enum TreeHabit { Oak, WindOak, Poplar, Pear, ElderOak, Maple, Fir, Apple, GiantMaple, BareOak, Bamboo, Cherry, Cedar }

    internal sealed partial class MeadowTree
    {
        readonly Random random;
        bool bankRoots,brackets;
        readonly SkyMesh mesh = new SkyMesh();
        static readonly Color bark = SkyMesh.Paint("845a3e");
        Color moss = SkyMesh.Paint("548b39");
        Color canopy = SkyMesh.Paint("87b43f");
        Color sunleaf = SkyMesh.Paint("b0cb46");
        static readonly Vector3[] sphere;
        static readonly int[] faces;

        // Subdivide one icosahedron once. Shared corners deform together and each
        // closed crown keeps the same broad facets as the Blender foliage.
        static MeadowTree()
        {
            var vertices = new List<Vector3> { Vector3.up, Vector3.down };
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < 5; i++)
            {
                float angle = (i + .5f * row) * 2 * Mathf.PI / 5;
                vertices.Add(new Vector3(2 * Mathf.Cos(angle), 1 - 2 * row, 2 * Mathf.Sin(angle)).normalized);
            }
            var triangles = new List<int>(240);
            var midpoints = new Dictionary<(int, int), int>();
            int Middle(int a, int b)
            {
                var edge = a < b ? (a, b) : (b, a);
                if (midpoints.TryGetValue(edge, out int index)) return index;
                index = vertices.Count;
                vertices.Add((vertices[a] + vertices[b]).normalized);
                midpoints.Add(edge, index);
                return index;
            }
            void Face(int a, int b, int c)
            {
                if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), vertices[a]) < 0)
                    (b, c) = (c, b);
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                triangles.AddRange(new[] {a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca});
            }
            for (int i = 0; i < 5; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % 5;
                Face(0, a, b); Face(a, a + 5, b);
                Face(b, a + 5, b + 5); Face(1, b + 5, a + 5);
            }
            sphere = vertices.ToArray();
            faces = triangles.ToArray();
        }

        MeadowTree(int seed) { random = new Random(seed); }
        float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
        static Vector3 Direction(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));

        internal static MeadowFootprint GroundPrint(TreeHabit habit,int seed,float yaw,float scale,bool bank=false){
            var tree=new MeadowTree(seed){bankRoots=bank};
            if(habit==TreeHabit.ElderOak)tree.GrowElder(null,!bank);
            else if(habit==TreeHabit.GiantMaple)tree.GrowGiantMaple(null,true);
            else tree.Grow(habit,true);
            var basePoints=new List<Vector3>();
            foreach(var v in tree.mesh.Points)if(v.y<=.65f)basePoints.Add(v);
            return new MeadowFootprint(basePoints).Transform(yaw,scale);
        }
        public static GameObject Plant(Transform parent, Vector3 foot, float size, float yaw,
                                     TreeHabit habit, int seed, Material material, RootSite site = null,bool bank=false)
        {
            var tree = new MeadowTree(seed);
            tree.bankRoots=bank;
            bool autumn=habit==TreeHabit.Maple || habit==TreeHabit.Apple || habit==TreeHabit.GiantMaple;
            tree.brackets=autumn && new Random(seed^0x37f2a9).Next(10)==0;
            if (habit == TreeHabit.ElderOak) tree.GrowElder(site);
            else if(habit==TreeHabit.GiantMaple)tree.GrowGiantMaple(site);
            else tree.Grow(habit,site:site);
            var go = tree.mesh.Build("Meadow tree " + habit+(tree.brackets?" brackets":""), parent, material);
            go.transform.localPosition = foot;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = Vector3.one * size;
            return go;
        }

        void Grow(TreeHabit habit,bool baseOnly=false,RootSite site=null)
        {
            if(habit==TreeHabit.Bamboo){Bamboo(baseOnly);return;}
            if(habit==TreeHabit.Cherry){Cherry(baseOnly);return;}
            if(habit==TreeHabit.Cedar){Cedar(baseOnly);return;}
            if(habit==TreeHabit.Fir){GrowFir(baseOnly);return;}
            if(habit==TreeHabit.Apple){
                int tint=random.Next(100);
                moss=SkyMesh.Paint(tint<80?"9b722b":tint<92?"a36228":"839036");
                canopy=SkyMesh.Paint(tint<80?"edb938":tint<92?"eb9634":"bcc54a");
                sunleaf=SkyMesh.Paint(tint<80?"ffe475":tint<92?"ffc463":"e1da69");
            }
            if(habit==TreeHabit.Maple){
                moss=SkyMesh.Paint("93442d");canopy=Color.Lerp(SkyMesh.Paint("c34b2c"),SkyMesh.Paint("e99935"),Range(0,1));
                sunleaf=SkyMesh.Paint("f7ac49");
            }
            bool tall = habit == TreeHabit.Poplar, orchard = habit == TreeHabit.Pear || habit==TreeHabit.Apple;
            bool windswept = habit == TreeHabit.WindOak;
            float height = Range(.89f, 1.13f) * (tall ? 5.9f : orchard ? 3.45f : 4.5f);
            float girth = height * (tall ? .046f : orchard ? .071f : .086f);
            float reach = height * (tall ? .19f : orchard ? .39f : .46f);
            var wind = Direction(Range(0, 2 * Mathf.PI));
            var lean = wind * height * (windswept ? Range(.30f, .49f) : Range(.035f, .16f));
            var basePoint = Vector3.down * .085f;
            var knee = Vector3.up * height * Range(.20f, .31f) + lean * .15f;
            var fork = Vector3.up * height * Range(.39f, .52f) + lean * .53f + Direction(Range(0, 6.28f)) * girth;
            var leader = Vector3.up * height + lean;
            Stem(new[] {basePoint, knee, fork, leader},
                 new[] {girth * 1.36f, girth, girth * .77f, girth * (habit==TreeHabit.BareOak?.045f:.24f)}, 8);
            int roots = random.Next(3, 6);
            float bearing = Range(0, 6.28f);
            for (int i = 0; i < roots; i++)
            {
                var dir = Direction(bearing + (i + Range(-.17f, .17f)) * 2 * Mathf.PI / roots);
                var toe = dir * girth * Range(1.7f, 2.9f);
                Stem(new[] {Vector3.Lerp(basePoint, knee, .55f), toe * .47f + Vector3.up * girth * .29f, toe + Vector3.down * .09f},
                     new[] {girth * .60f, girth * .44f, girth * .09f}, 5, !bankRoots);
            }
            if(bankRoots)RootFlare(site,girth*1.36f);

            if(baseOnly)return;
            if(brackets)CulturalLandmark.Brackets(mesh,knee,girth,wind);
            bool bare=habit==TreeHabit.BareOak;
            float volume = height * (tall ? .24f : orchard ? .36f : .41f);
            var crownSize = new Vector3(volume * Range(.97f, 1.16f), volume * (tall ? 1.48f : .90f), volume * Range(.89f, 1.04f));
            bool maple=habit==TreeHabit.Maple;
            if(maple)crownSize=Vector3.Scale(crownSize,new Vector3(1.13f,.72f,1.06f));
            bool single = habit!=TreeHabit.Apple && !maple && !windswept && random.Next(4) == 0;
            int arms = maple ? random.Next(4,7) : tall ? random.Next(2, 4) : random.Next(2, 5);
            Color leaf = Color.Lerp(canopy, sunleaf, Range(.03f, .36f));
            if(!bare)Crown(leader, single ? crownSize * 1.18f : crownSize, leaf);
            if(maple)reach*=1.30f;
            float phase = Range(0, 6.28f);
            for (int i = 0; i < arms; i++)
            {
                float u = (i + Range(.12f, .82f)) / arms;
                var dir = Direction(phase + (i + Range(-.18f, .18f)) * 2 * Mathf.PI / arms);
                var joint = Vector3.Lerp(knee, fork, Range(.30f, .98f));
                var tip = single
                    ? leader + dir * volume * .68f - Vector3.up * crownSize.y * Range(.28f, .50f)
                    : fork + dir * reach * Range(.72f, 1.16f) + lean * (windswept ? .95f : .42f)
                           + Vector3.up * height * (tall ? .05f + .42f * u : Range(.20f, .48f));
                var elbow = Vector3.Lerp(joint, tip, Range(.41f, .66f)) + dir * girth * 1.1f - Vector3.up * girth;
                float radius = girth * Range(.43f, .67f);
                if(bare)radius*=.76f;
                Stem(new[] {joint, elbow, tip}, new[] {radius, radius * .70f, radius * .18f}, 6);
                var size = crownSize * Range(.52f, .84f);
                var twig = tip + Vector3.Cross(Vector3.up, dir) * size.x * .46f - Vector3.up * size.y * .16f;
                if (single) twig = Vector3.Lerp(tip, leader, .4f);
                Stem(new[] {elbow, Vector3.Lerp(elbow, twig, .54f) + dir * radius, twig},
                     new[] {radius * .56f, radius * .34f, radius * .10f}, 5);
                if(bare){
                    var side=Vector3.Cross(Vector3.up,dir)*(i%2==0?1:-1);
                    var end=tip+(dir*.16f+side*Range(-.10f,.10f)+Vector3.up*Range(.16f,.27f))*reach;
                    Stem(new[]{tip,end},new[]{radius*.19f,.008f},5);
                    var shoot=Vector3.Lerp(elbow,tip,.77f);
                    Stem(new[]{shoot,shoot+(side*.17f+Vector3.up*.14f)*reach},new[]{radius*.17f,.008f},4);
                }
                if (!single && !bare)
                    Crown(tip, size, Color.Lerp(moss, leaf, Range(.16f, .96f)));
                if(habit==TreeHabit.Apple){
                    int fruit=random.Next(4,8);
                    for(int j=0;j<fruit;j++){
                        var radial=Direction(phase+6.283f*(j+Range(-.18f,.18f))/fruit);
                        var attach=tip+Vector3.Scale(radial,size)*Range(.66f,.91f)-Vector3.up*size.y*Range(.28f,.48f);
                        Apple(attach,Range(.13f,.19f));
                    }
                }
            }
        }

        void Apple(Vector3 attach,float r){
            var c=attach-Vector3.up*(r+.09f);
            mesh.Beam(c+Vector3.up*(r*.63f),attach,.018f,bark);
            var red=Color.Lerp(SkyMesh.Paint("aa2924"),SkyMesh.Paint("f16a39"),Range(.05f,.84f));
            var shoulder=new Vector3[7];var belly=new Vector3[7];float phase=Range(0,6.28f);
            for(int i=0;i<7;i++){
                var dir=Direction(phase+6.283f*i/7);
                shoulder[i]=c+r*(dir+Vector3.up*.43f);belly[i]=c+r*(dir*.81f-Vector3.up*.49f);
            }
            for(int i=0;i<7;i++){
                int k=(i+1)%7;
                mesh.Tri(c+Vector3.up*r*.79f,shoulder[k],shoulder[i],red*1.13f);
                mesh.Quad(shoulder[i],shoulder[k],belly[k],belly[i],red);
                mesh.Tri(belly[i],belly[k],c-Vector3.up*r*.84f,red*.84f);
            }
        }

        void GrowFir(bool baseOnly){
            float h=Range(4.9f,7.7f),r=h*Range(.208f,.315f);
            var lean=Direction(Range(0,6.28f))*h*Range(.02f,.10f);
            Stem(new[]{Vector3.down*.12f,Vector3.up*h*.36f+lean*.3f,Vector3.up*h+lean},
                 new[]{h*.056f,h*.036f,.025f},7);
            if(baseOnly)return;
            int tiers=random.Next(4,7);
            for(int t=0;t<tiers;t++){
                float u=t/(float)tiers, level=.19f+.73f*u;
                var basePos=Vector3.up*h*level+lean*level;
                var apex=basePos+Vector3.up*h*(.26f-.08f*u)+lean*.12f;
                int n=random.Next(7,11);var ring=new Vector3[n];float phase=Range(0,6.28f);
                for(int j=0;j<n;j++)ring[j]=basePos+Direction(phase+6.283f*(j+Range(-.16f,.16f))/n)*r*(1-u)*Range(.81f,1.14f)+Vector3.down*h*Range(.01f,.09f);
                for(int j=0;j<n;j++){
                    var a=ring[j];var b=ring[(j+1)%n];
                    // Keep the snowline welded across neighbouring facets.
                    var B=Vector3.Lerp(b,apex,.32f+.12f*Mathf.Sin((j+1)%n+phase));
                    var A=Vector3.Lerp(a,apex,.32f+.12f*Mathf.Sin(j+phase));
                    mesh.Quad(a,A,B,b,SkyMesh.Paint("376459")*Range(.78f,1.05f));
                    mesh.Tri(A,apex,B,SkyMesh.Paint("dcecf2")*Range(.82f,1.04f));
                    mesh.Tri(basePos,a,b,SkyMesh.Paint("34554e"));
                }
            }
        }
        void Stem(Vector3[] path, float[] radii, int sides, bool emit=true)
        {
            float twist = Range(0, 6.28f);
            var previous = new Vector3[sides];
            var ridge = new float[sides];
            for (int k = 0; k < sides; k++) ridge[k] = Range(.89f, 1.10f);
            // Keep the orchard canopy and fruit seeded identically when replacing the toes.
            if(!emit)return;
            var normal = Vector3.right;
            for (int i = 0; i < path.Length; i++)
            {
                var axis = (path[Mathf.Min(path.Length - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                normal = Vector3.ProjectOnPlane(normal, axis);
                if (normal.sqrMagnitude < .001f) normal = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.forward);
                normal.Normalize();
                var tangent = Vector3.Cross(axis, normal);
                var ring = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float angle = twist + k * 2 * Mathf.PI / sides;
                    ring[k] = path[i] + (normal * Mathf.Cos(angle) + tangent * Mathf.Sin(angle)) * radii[i] * ridge[k];
                }
                if (i > 0)
                    for (int k = 0; k < sides; k++)
                    {
                        int next = (k + 1) % sides;
                        mesh.Quad(previous[k], previous[next], ring[next], ring[k], bark * (.83f + .26f * ridge[k]));
                    }
                previous = ring;
            }
        }

        void Crown(Vector3 center, Vector3 size, Color green)
        {
            var points = new Vector3[sphere.Length];
            var turn = Quaternion.Euler(Range(-12, 12), Range(0, 360), Range(-14, 14));
            for (int i = 0; i < points.Length; i++)
            {
                var v = turn * sphere[i] * Range(.90f, 1.09f);
                points[i] = center + Vector3.Scale(v, size);
            }
            for (int i = 0; i < faces.Length; i += 3)
            {
                var a = points[faces[i]]; var b = points[faces[i + 1]]; var c = points[faces[i + 2]];
                float up = ((a.y + b.y + c.y) / 3f - center.y) / size.y;
                var shade = Color.Lerp(moss, green, Mathf.SmoothStep(.23f, 1f, (up + 1) * .5f));
                mesh.Tri(a, b, c, shade * Range(.95f, 1.055f));
            }
        }
    }
}
