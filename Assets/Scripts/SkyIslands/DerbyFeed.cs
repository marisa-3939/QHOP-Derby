using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace QHop.Sky
{
    // A slot owns the policy runner. Saddle number and gate are race-local.
    internal sealed class DerbyFeed : MonoBehaviour
    {
        public static readonly bool Enabled = HorseExperimentSettings.Text("show")=="1";
        public static DerbyFeed One;
        public static int Number(int i) => Enabled ? One.numbers[i] : i+1;
        public static int Colour(int i) => Enabled ? One.colours[i] : i;
        public int[] numbers = Enumerable.Range(1,8).ToArray();
        public int[] gates = Enumerable.Range(0,8).ToArray();
        public int[] colours = Enumerable.Range(0,8).ToArray();
        public DerbyRoster roster;
        public int round=1;
        public SkyPhysicalRace current;
        readonly ConcurrentQueue<(byte[] rgb,byte[] json,byte[] sound)> frames=new();
        readonly ConcurrentQueue<string> controls=new();
        readonly ConcurrentQueue<byte[]> samples=new();
        volatile bool running, audible;
        public volatile bool linked;
        int inFlight, port, sent;
        readonly ConcurrentQueue<byte[]> pool=new();
        uint width,height;
        RenderTexture output;
        Camera source;
        int rate;
        public static void Install(Camera camera)
        {
            var listener=FindFirstObjectByType<AudioListener>();
            One=(listener ? listener.gameObject : camera.gameObject).AddComponent<DerbyFeed>();
            if(!int.TryParse(HorseExperimentSettings.Text("roster-seed"),out int seed))
                seed=Guid.NewGuid().GetHashCode() & int.MaxValue;
            One.roster=new DerbyRoster(seed);
            Application.runInBackground=true;
        }
        void Start()
        {
            source=FindFirstObjectByType<SkyDerby>().view;
            source.enabled=false;
            if(!int.TryParse(HorseExperimentSettings.Text("show-port"),out port))port=9482;
            output=new RenderTexture(Screen.width,Screen.height,24);
            source.targetTexture=output;
            width=(uint)output.width;height=(uint)output.height;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=60;
            rate=AudioSettings.outputSampleRate;
            running=true;
            new Thread(Pump){IsBackground=true}.Start();
            StartCoroutine(Capture());
        }
        void OnDestroy(){running=false;if(output)Destroy(output);}
        void Pump()
        {
            while(running)try{
                using var socket=new TcpClient("127.0.0.1",port){NoDelay=true,SendTimeout=1000};
                var stream=socket.GetStream();
                using var data=new MemoryStream(256*1024);
                using var w=new BinaryWriter(data);
                linked=true;
                while(running){
                    if(socket.Available>0){
                        int c=stream.ReadByte();
                        if(c<0)break;
                        controls.Enqueue(((char)c).ToString());
                    }else if(socket.Client.Poll(0,SelectMode.SelectRead))break;
                    if(frames.TryDequeue(out var frame)){
                        var jpg=ImageConversion.EncodeArrayToJPG(frame.rgb,GraphicsFormat.R8G8B8A8_UNorm,width,height,0,78);
                        pool.Enqueue(frame.rgb);
                        data.SetLength(0);
                        w.Write(8+frame.json.Length+jpg.Length+frame.sound.Length);
                        w.Write(frame.json.Length);w.Write(jpg.Length);
                        w.Write(frame.json);w.Write(jpg);w.Write(frame.sound);
                        stream.Write(data.GetBuffer(),0,(int)data.Length);
                        Interlocked.Increment(ref sent);
                    }
                    else Thread.Sleep(2);
                }
                linked=false;
            }catch(Exception){linked=false;Thread.Sleep(400);}
        }
        public string Command()=>controls.TryDequeue(out var c)?c:"";
        void OnAudioFilterRead(float[] data,int channels)
        {
            if(audible && samples.Count<30){
                var pcm=new byte[data.Length/channels*2];
                for(int i=0,k=0;i<data.Length;i+=channels){
                    float v=0;for(int j=0;j<channels;j++)v+=data[i+j];
                    short s=(short)Math.Max(-32767,Math.Min(32767,v*32767/channels));
                    pcm[k++]=(byte)s;pcm[k++]=(byte)(s>>8);
                }
                samples.Enqueue(pcm);
            }
            Array.Clear(data,0,data.Length);
        }
        IEnumerator Capture()
        {
            var end=new WaitForEndOfFrame();
            double next=0,last=0;int count=0,prev=0;
            while(running){
                yield return end;
                var race=current;
                audible=race!=null && race.Live && linked;
                double now=Time.realtimeSinceStartupAsDouble;
                count++;
                if(now-last>=5){
                    int n=Volatile.Read(ref sent);
                    Debug.Log($"SHOW_RATE live={audible} unity={count/(now-last):F1} sent={(n-prev)/(now-last):F1} queue={frames.Count} pending={inFlight}");
                    last=now;count=0;prev=n;
                }
                if(!linked || race==null || frames.Count>=3 || (!race.Live && now<next))continue;
                next=race.Live?0:now+.14;
                if(inFlight>=3)continue;
                source.Render();
                var json=System.Text.Encoding.UTF8.GetBytes(race.Snapshot(rate));
                using var data=new MemoryStream();
                while(samples.TryDequeue(out var pcm))data.Write(pcm,0,pcm.Length);
                var sound=data.ToArray();
                int generation=round;
                inFlight++;
                AsyncGPUReadback.Request(output,0,TextureFormat.RGBA32,request=>{
                    inFlight--;
                    if(!request.hasError && running && generation==round)
                        {
                        var pixels=request.GetData<byte>();
                        if(!pool.TryDequeue(out var rgb))rgb=new byte[pixels.Length];
                        pixels.CopyTo(rgb);
                        frames.Enqueue((rgb,json,sound));
                    }
                });
            }
        }
        public void Advance(bool[] keep)
        {
            var random=new System.Random(Guid.NewGuid().GetHashCode());
            int[] Shuffle(int[] old){
                int[] a;
                do{a=old.OrderBy(_=>random.Next()).ToArray();}
                while(a.Where((n,i)=>keep[i]&&old[i]==n).Any());
                return a;
            }
            numbers=Shuffle(numbers);
            gates=Shuffle(gates);
            var free=colours.Where((c,i)=>!keep[i]).OrderBy(_=>random.Next()).ToArray();
            for(int i=0,j=0;i<8;i++)if(!keep[i]){
                colours[i]=free[j++];
            }
            roster.Refill(keep);
            round++;current=null;samples.Clear();frames.Clear();
        }
    }

    internal sealed partial class SkyPhysicalRace
    {
        [Serializable] class ShowEntry {
            public int id,n,gate,rank;
            public string name,colour,family,state;
            public int shape,weight,power,capacity,recharge;
            public float massKg,coatBulk;
            public float s,energy;
            public bool visible,dnf;
        }
        [Serializable] class ShowFrame {
            public string phase,profile;
            public int round,rate,road,rosterSeed;
            public HorseConfig[] bodies;
            public float t,length;
            public ShowEntry[] horses=new ShowEntry[8];
        }
        public string Snapshot(int rate)
        {
            var f=DerbyFeed.One;
            var frame=new ShowFrame{round=f.round,rate=rate,road=game.routeSeed,rosterSeed=f.roster.Seed,t=race.Elapsed,
                length=race.Distance,profile=StrongHoldId,phase=settled?"end":!started?"grid":paused?"pause":"run"};
            if(!started || settled)frame.bodies=horses.Select(h=>h.Config).ToArray();
            for(int i=0;i<8;i++){
                var r=race.Results[i];var h=horses[i];
                var p=game.view.WorldToViewportPoint(h.Torso.position);
                bool inside=p.z>0 && p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1;
                if(inside)foreach(var o in game.Landscape.Obstacles.items)
                    if(Mathf.Abs(o.station-r.routeS)<9 && o.Covers(game.view.transform.position,h.Torso.position)){inside=false;break;}
                var entry=f.roster.Horses[i];
                frame.horses[i]=new ShowEntry{id=entry.id,name=entry.name,n=f.numbers[i],gate=StartOrder[f.gates[i]]+1,
                    shape=entry.shape,weight=entry.weight,power=entry.power,massKg=h.Config.massKg,coatBulk=entry.coatBulk,
                    capacity=entry.SprintSeconds,recharge=entry.RechargeSeconds,
                    colour=ColorUtility.ToHtmlStringRGB(game.silks[f.colours[i]].color),family=Family(i),
                    state=h.Condition.ToString(),s=r.routeS,rank=r.rank,dnf=r.dnf,visible=inside,energy=(float)stamina[i].RemainingSeconds};
            }
            return JsonUtility.ToJson(frame);
        }
        void ShowUpdate()
        {
            var feed=DerbyFeed.One;
            var c=feed.Command();
            if(c=="S" && !started)Start();
            if(Live && (!feed.linked || c=="P"))TogglePause();
            else if(paused && c=="R" && feed.linked)TogglePause();
            if(settled && c=="N"){
                feed.Advance(race.Results.Select(r=>r.finished&&!r.dnf&&r.rank>=1&&r.rank<=3).ToArray());
                game.routeSeed=Guid.NewGuid().GetHashCode()&0x7fffffff;
                game.scenerySeed=Guid.NewGuid().GetHashCode()&0x7fffffff;
                game.QueuePhysicalRestart();
            }
            CountFrame();
        }
    }
}
