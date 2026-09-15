using System.Diagnostics;

namespace MapProcessing
{
    /// <summary>
    /// Abstract base class for game simulations. Orchestrates the execution of processors
    /// in a specific order for each simulation epoch.
    /// </summary>
    public abstract class GameSimulation
    {
        protected readonly BreedProcessor breedProcessor;
        protected readonly InitialPopulationProcessor initialPopulationProcessor = new();
        protected readonly PlantSpawnerProcessor plantSpawner = new();
        protected readonly MoveProcessor moveProcessor;
        protected readonly CleanupProcessor cleanupProcessor = new();
        protected readonly AgingProcessor agingProcessor = new();

        protected GameSimulation(BreedProcessor breedProcessor, MoveProcessor moveProcessor)
        {
            this.breedProcessor = breedProcessor;
            this.moveProcessor = moveProcessor;
        }

        protected virtual bool IncludeGrazerCountsBySaturation => true;
        protected virtual int GrazerSaturationLevelCount => 8;

        /// <summary>
        /// Generate simulation frames over the specified number of epochs.
        /// </summary>
        public IEnumerable<AreaData> GenerateFrames(Map map, int term)
        {
            const int spawnThreshold = 1;

            for (int i = 0; i < term && (i <= spawnThreshold || map.HasGrazers()); i++)
            {
                if (i == spawnThreshold)
                    initialPopulationProcessor.Execute(map);
                Debug.WriteLine($"Epoch: {i}");
                ExecuteEpoch(map);
                yield return map.SnapShotArea(IncludeGrazerCountsBySaturation, GrazerSaturationLevelCount);
                map.IncrementEpoch();
            }
        }

        /// <summary>
        /// Execute a single simulation epoch in the correct order:
        /// 1. Spawn plants
        /// 2. Move grazers (and starve)
        /// 3. Breeding
        /// 4. Cleanup
        /// 5. Age creatures
        /// 6. Cleanup again
        /// </summary>
        private void ExecuteEpoch(Map map)
        {
            var epochStopwatch = Stopwatch.StartNew();
            var stepStopwatch = Stopwatch.StartNew();

            plantSpawner.Execute(map);
            long plantSpawnerNs = GetElapsedNanoseconds(stepStopwatch);

            stepStopwatch.Restart();
            moveProcessor.Execute(map);
            long moveProcessorNs = GetElapsedNanoseconds(stepStopwatch);

            stepStopwatch.Restart();
            breedProcessor.Execute(map);
            long breedProcessorNs = GetElapsedNanoseconds(stepStopwatch);

            stepStopwatch.Restart();
            cleanupProcessor.Execute(map);
            long cleanupPostBreedingNs = GetElapsedNanoseconds(stepStopwatch);

            stepStopwatch.Restart();
            agingProcessor.Execute(map);
            long agingProcessorNs = GetElapsedNanoseconds(stepStopwatch);

            stepStopwatch.Restart();
            cleanupProcessor.Execute(map);
            long cleanupPostAgingNs = GetElapsedNanoseconds(stepStopwatch);

            long epochNs = GetElapsedNanoseconds(epochStopwatch);

            Debug.WriteLine($"ExecuteEpoch: PlantSpawnerProcessor took {plantSpawnerNs}ns ({GetPercentage(plantSpawnerNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: MoveProcessor took {moveProcessorNs}ns ({GetPercentage(moveProcessorNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: BreedProcessor took {breedProcessorNs}ns ({GetPercentage(breedProcessorNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: CleanupProcessor (post-breeding) took {cleanupPostBreedingNs}ns ({GetPercentage(cleanupPostBreedingNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: AgingProcessor took {agingProcessorNs}ns ({GetPercentage(agingProcessorNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: CleanupProcessor (post-aging) took {cleanupPostAgingNs}ns ({GetPercentage(cleanupPostAgingNs, epochNs):F2}% of epoch)");
            Debug.WriteLine($"ExecuteEpoch: Total epoch took {epochNs}ns");
        }

        private static long GetElapsedNanoseconds(Stopwatch stopwatch)
        {
            return stopwatch.ElapsedTicks * 1_000_000_000L / Stopwatch.Frequency;
        }

        private static double GetPercentage(long part, long whole)
        {
            return whole == 0 ? 0 : (double)part / whole * 100;
        }
    }
}
