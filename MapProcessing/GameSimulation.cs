using System.Diagnostics;

namespace MapProcessing
{
    /// <summary>
    /// Abstract base class for game simulations. Orchestrates the execution of processors
    /// in a specific order for each simulation epoch.
    /// </summary>
    public abstract class GameSimulation
    {
        public static Dictionary<string, long> moveElapsedValues = new Dictionary<string, long>();
        public static Dictionary<string, long> hitCounter = new Dictionary<string, long>();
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
            moveElapsedValues["grazing"] = 0;
            hitCounter["grazing"] = 0;
            moveElapsedValues["moving"] = 0;
            hitCounter["moving"] = 0;
            const int spawnThreshold = 1;
            var time = Stopwatch.GetTimestamp();
            for (int i = 0; i < term && (i <= spawnThreshold || map.HasGrazers()); i++)
            {
                if (i == spawnThreshold)
                    initialPopulationProcessor.Execute(map);

                ExecuteEpoch(map);

                yield return map.SnapShotArea(IncludeGrazerCountsBySaturation, GrazerSaturationLevelCount);

                map.IncrementEpoch();
            }
            
            var head = $"\n{DateTime.Now}, Size:{map.Height}";
            var body = moveElapsedValues.Aggregate("", (acc, kvp) => acc + $"{kvp.Key}: {(long)(kvp.Value * 1_000_000.0 / Stopwatch.Frequency)}; Hits: {GameSimulation.hitCounter[kvp.Key]}; AverageTime: {(long)(kvp.Value * 1_000_000.0 / Stopwatch.Frequency) / (double)GameSimulation.hitCounter[kvp.Key]}; ");
            var filename = $"elapsedMoveProcessor.txt";
            var fileInfo = new FileInfo(filename);
            File.AppendAllText(fileInfo.FullName, head + "\n" + body);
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
            plantSpawner.Execute(map);

            moveProcessor.Execute(map);

            breedProcessor.Execute(map);

            cleanupProcessor.Execute(map);

            agingProcessor.Execute(map);

            cleanupProcessor.Execute(map);
        }
    }
}
