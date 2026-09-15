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
            double plantSpawnerMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            stepStopwatch.Restart();
            moveProcessor.Execute(map);
            double moveProcessorMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            stepStopwatch.Restart();
            breedProcessor.Execute(map);
            double breedProcessorMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            stepStopwatch.Restart();
            cleanupProcessor.Execute(map);
            double cleanupPostBreedingMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            stepStopwatch.Restart();
            agingProcessor.Execute(map);
            double agingProcessorMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            stepStopwatch.Restart();
            cleanupProcessor.Execute(map);
            double cleanupPostAgingMicroseconds = GetElapsedMicroseconds(stepStopwatch);

            double epochMicroseconds = GetElapsedMicroseconds(epochStopwatch);

            if (false)
            {
                Debug.WriteLine($"ExecuteEpoch: PlantSpawnerProcessor took {plantSpawnerMicroseconds:F2}탎 ({GetPercentage(plantSpawnerMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: MoveProcessor took {moveProcessorMicroseconds:F2}탎 ({GetPercentage(moveProcessorMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: BreedProcessor took {breedProcessorMicroseconds:F2}탎 ({GetPercentage(breedProcessorMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: CleanupProcessor (post-breeding) took {cleanupPostBreedingMicroseconds:F2}탎 ({GetPercentage(cleanupPostBreedingMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: AgingProcessor took {agingProcessorMicroseconds:F2}탎 ({GetPercentage(agingProcessorMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: CleanupProcessor (post-aging) took {cleanupPostAgingMicroseconds:F2}탎 ({GetPercentage(cleanupPostAgingMicroseconds, epochMicroseconds):F2}% of epoch)");
                Debug.WriteLine($"ExecuteEpoch: Total epoch took {epochMicroseconds:F2}탎");
            }
        }

        private static double GetElapsedMicroseconds(Stopwatch stopwatch)
        {
            return stopwatch.Elapsed.TotalMicroseconds;
        }

        private static double GetPercentage(double part, double whole)
        {
            return whole == 0 ? 0 : part / whole * 100;
        }
    }
}
