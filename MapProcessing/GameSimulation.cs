using System.Diagnostics;

namespace MapProcessing
{
    /// <summary>
    /// Abstract base class for game simulations. Orchestrates the execution of processors
    /// in a specific order for each simulation epoch.
    /// </summary>
    public abstract class GameSimulation
    {
        public static long plantsElapsed = 0;
        public static long grazersElapsed = 0;
        public static long totalElapsed = 0;

        public static long locationElapsed = 0;
        public static long clearElapsed = 0;
        public static long grazingElapsed = 0;
        public static long fillElapsed = 0;
        public static Dictionary<string, long> moveElapsedValues = new Dictionary<string, long>();
        protected readonly BreedProcessor breedProcessor;
        protected readonly InitialPopulationProcessor initialPopulationProcessor = new();
        protected readonly PlantSpawnerProcessor plantSpawner = new();
        protected readonly MoveProcessor moveProcessor;
        protected readonly CleanupProcessor cleanupProcessor = new();
        protected readonly AgingProcessor agingProcessor = new();
        private long plantSpawnerElapsed;
        private Dictionary<string, long> elapsed = new Dictionary<string, long>() { { "PlantSpawner", 0 }, { "MoveProcessor", 0 }, { "BreedProcessor", 0 }, { "CleanupProcessor", 0 }, { "AgingProcessor", 0 } };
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
            plantsElapsed = 0;
            grazersElapsed = 0;
            GameSimulation.totalElapsed = 0;
            locationElapsed = 0;
            grazingElapsed = 0;
            moveElapsedValues["getLocation"] = 0;
            moveElapsedValues["getPosNearParent"] = 0;
            moveElapsedValues["getRandomPosition"] = 0;
            moveElapsedValues["grazing"] = 0;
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
            
            var totalElapsed = Stopwatch.GetTimestamp() - time;
            var head = $"\n{DateTime.Now}, Size:{map.Height}, Steps: {term}";
            var elapsedDataRowrow = $"PlantSpawner: {(long)(elapsed["PlantSpawner"] * 1_000_000.0 / Stopwatch.Frequency)}; " +
                                   $"MoveProcessor: {(long)(elapsed["MoveProcessor"] * 1_000_000.0 / Stopwatch.Frequency)}; " +
                                   $"BreedProcessor: {(long)(elapsed["BreedProcessor"] * 1_000_000.0 / Stopwatch.Frequency)}; " +
                                   $"CleanupProcessor: {(long)(elapsed["CleanupProcessor"] * 1_000_000.0 / Stopwatch.Frequency)}; " +
                                   $"AgingProcessor: {(long)(elapsed["AgingProcessor"] * 1_000_000.0 / Stopwatch.Frequency)}; " +
                                   $"Total: {(long)(totalElapsed * 1_000_000.0 / Stopwatch.Frequency)};";
            var filename = $"elapsed.txt";
            var fileInfo = new FileInfo(filename);
            File.AppendAllText(fileInfo.FullName, head + "\n" + elapsedDataRowrow);
            head = $"\n{DateTime.Now}, Size:{map.Height}";
            var body = $"TotalElapsed: {(long)GameSimulation.totalElapsed * 1_000_000.0 / Stopwatch.Frequency}; PlantsElapsed: {(long)GameSimulation.plantsElapsed * 1_000_000.0 / Stopwatch.Frequency}; GrazersElapsed: {(long)GameSimulation.grazersElapsed * 1_000_000.0 / Stopwatch.Frequency}";
            filename = $"elapsedAging.txt";
            fileInfo = new FileInfo(filename);
            File.AppendAllText(fileInfo.FullName, head + "\n" + body);

            head = $"\n{DateTime.Now}, Size:{map.Height}";
            body = moveElapsedValues.Aggregate("", (acc, kvp) => acc + $"{kvp.Key}: {(long)(kvp.Value * 1_000_000.0 / Stopwatch.Frequency)}; ");
            filename = $"elapsedMoveProcessor.txt";
            fileInfo = new FileInfo(filename);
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
            long time = Stopwatch.GetTimestamp();
            plantSpawner.Execute(map);
            elapsed["PlantSpawner"] += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            moveProcessor.Execute(map);
            elapsed["MoveProcessor"] += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            breedProcessor.Execute(map);
            elapsed["BreedProcessor"] += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            cleanupProcessor.Execute(map);
            elapsed["CleanupProcessor"] += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            agingProcessor.Execute(map);
            elapsed["AgingProcessor"] += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            cleanupProcessor.Execute(map);
            elapsed["CleanupProcessor"] += (Stopwatch.GetTimestamp() - time);
        }
    }
}
