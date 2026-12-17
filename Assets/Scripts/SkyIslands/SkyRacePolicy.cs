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
        readonly int observationSize, actionSize;
        float[] memory;
        internal float[] Output { get; private set; }

        public SkyRacePolicy(ModelAsset asset, int count)
            : this(ModelLoader.Load(asset), count, HorseRaceObservation.Size, HorseAction.Size) { }

        public SkyRacePolicy(Model model, int count, int observationSize, int actionSize)
        {
            this.observationSize = observationSize;
            this.actionSize = actionSize;
            worker = new Worker(model, BackendType.CPU);
            input = new Tensor<float>(new TensorShape(count,observationSize));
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
            if (observation.Length != observationSize)
                throw new ArgumentException("Incorrect observation size.", nameof(observation));
            Array.Copy(observation,0,observations,id*observationSize,observationSize);
            // The sprint head appends two features after the shared scan counter.
            int scan = (int)observation[HorseRaceObservation.Size-1];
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
            Output = actions.DownloadToArray();
            if (Output.Length != scans.Length*actionSize)
                throw new InvalidOperationException("Unexpected action batch shape.");
            memory = state.DownloadToArray();
            Array.Clear(scanFlags,0,scanFlags.Length);
        }

        public HorseAction Action(int id)
        {
            var action = new HorseAction();
            Array.Copy(Output,id*actionSize,action.values,0,HorseAction.Size);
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
