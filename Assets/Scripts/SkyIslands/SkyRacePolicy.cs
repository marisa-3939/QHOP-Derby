using System;
using Unity.InferenceEngine;

namespace QHop.Sky
{
    // One inference batch, one recurrent state and scan clock per entrant.
    internal sealed class SkyRacePolicy : IDisposable
    {
        const int MemorySize = 128;
        readonly Worker worker;
        readonly Tensor<float> input, previousMemory, newScan;
        readonly float[] observations, scanFlags;
        readonly int[] scans;
        float[] memory, output;

        public SkyRacePolicy(ModelAsset asset, int count)
        {
            worker = new Worker(ModelLoader.Load(asset), BackendType.CPU);
            input = new Tensor<float>(new TensorShape(count,HorseRaceObservation.Size));
            previousMemory = new Tensor<float>(new TensorShape(count,MemorySize));
            newScan = new Tensor<float>(new TensorShape(count,1));
            observations = new float[input.count];
            memory = new float[previousMemory.count];
            scanFlags = new float[count];
            scans = new int[count];
            Array.Fill(scans,-1);
        }

        public void Reset(int id)
        {
            scans[id] = -1;
            scanFlags[id] = 0f;
            Array.Clear(memory,id*MemorySize,MemorySize);
        }

        public void Queue(int id,float[] observation)
        {
            Array.Copy(observation,0,observations,id*HorseRaceObservation.Size,observation.Length);
            int scan = (int)observation[observation.Length-1];
            if (scan < scans[id]) Reset(id);
            scanFlags[id] = scans[id] == scan ? 0f : 1f;
            scans[id] = scan;
        }

        public void Decide()
        {
            input.Upload(observations);
            previousMemory.Upload(memory);
            newScan.Upload(scanFlags);
            worker.SetInput("observation",input);
            worker.SetInput("memory",previousMemory);
            worker.SetInput("new_scan",newScan);
            worker.Schedule();
            using var actions = ((Tensor<float>)worker.PeekOutput("action")).ReadbackAndClone();
            using var state = ((Tensor<float>)worker.PeekOutput("next_memory")).ReadbackAndClone();
            output = actions.DownloadToArray();
            memory = state.DownloadToArray();
            Array.Clear(scanFlags,0,scanFlags.Length);
        }

        public HorseAction Action(int id)
        {
            var action = new HorseAction();
            Array.Copy(output,id*HorseAction.Size,action.values,0,HorseAction.Size);
            return action;
        }

        public void Dispose()
        {
            worker.Dispose();
            input.Dispose();
            previousMemory.Dispose();
            newScan.Dispose();
        }
    }
}
