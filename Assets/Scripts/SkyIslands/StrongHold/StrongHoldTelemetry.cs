using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        StreamWriter track, returns;
        void OpenTelemetry()
        {
            int n = course.items.Count;
            using (var map = new StreamWriter(Path.Combine(checkFolder, "layout.csv"), false))
            {
                map.WriteLine("index,theme,kind,dynamic,station,x,radius,depth,skew,enabled,meshTop");
                for (int j = 0; j < n; j++)
                {
                    var h = course.items[j];
                    float rad = h.High ? h.Radius : h.CrossingRadius;
                    float depth = h.High ? SkyObstacle.HighDepth : h.CrossingDepth;
                    float skew = h.High ? 0 : SkyObstacle.Skew;
                    float top = h.MeshTop;
                    map.WriteLine(FormattableString.Invariant($"{j + 1},{h.climate},{(h.High ? "high" : "low")},{(h.Dynamic ? 1 : 0)},{h.station:F5},{h.x:F5},{rad:F4},{depth:F4},{skew:F3},{(!h.Dynamic ? 1 : 0)},{top:F5}"));
                }
            }

            using (var zones = new StreamWriter(Path.Combine(checkFolder, "zones.csv"), false))
            {
                zones.WriteLine("theme,start,end");
                foreach (var seg in game.Layout.zones)
                    zones.WriteLine(FormattableString.Invariant($"{seg.theme.season},{seg.start:F5},{seg.end:F5}"));
            }

            track = new StreamWriter(Path.Combine(checkFolder, "run.csv"));
            track.WriteLine("time,id,s,lateral,v,energy,sprint,state,avoid,target,home,aim,rate,foe,credit,gate,edge,watch,watchId,drive");
            returns = new StreamWriter(Path.Combine(checkFolder, "reentry.csv"));
            returns.WriteLine("time,id,fall,fromS,fromX,gate,rawOffset,finalOffset,back,side,block");
        }

        void LogMovement()
        {
            if (track == null)
                return;
            for (int i = 0; i < HorseCount; i++)
            {
                var r = race.Results[i];
                var h = horses[i];
                if (r.finished || r.dnf)
                    continue;
                float x = tick == 0 ? traffic.Home(i) : r.lateralError;
                track.WriteLine(FormattableString.Invariant($"{race.Elapsed:F3},{i + 1},{r.routeS:F4},{x:F4},{r.routeSpeed:F4},{stamina[i].RemainingSeconds:F3},{(stamina[i].Sprinting ? 1 : 0)},{h.Condition},{traffic.Offset(i):F3},{traffic.Target(i) + 1},{traffic.Home(i):F3},{h.GuidanceOffset:F4},{rate[i]:F4},{cue[i]:F4},{r.highWater:F4},{race.NextGateFor(i):F4},0.0000,{riskSignal[i]:F6},{riskTarget[i]},{riskDrive[i]:F5}"));
            }

            if (tick % 500 == 0)
            {
                track.Flush();
                events.Flush();
                returns.Flush();
            }
        }

        void CloseTelemetry()
        {
            track?.Dispose();
            track = null;
            returns?.Dispose();
            returns = null;
            trailWriter?.Dispose();
            trailWriter = null;
        }
    }
}
