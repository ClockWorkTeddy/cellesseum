using System.Diagnostics;
using System.Globalization;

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
            moveElapsedValues["loop"] = 0;
            moveElapsedValues["epoch"] = 0;
            moveElapsedValues["plant"] = 0;
            moveElapsedValues["move"] = 0;
            moveElapsedValues["breed"] = 0;
            moveElapsedValues["clean"] = 0;
            moveElapsedValues["aging"] = 0;
            moveElapsedValues["clean2"] = 0;
            const int spawnThreshold = 1;
            var time = Stopwatch.GetTimestamp();
            for (int i = 0; i < term && (i <= spawnThreshold || map.HasGrazers()); i++)
            {
                var start = Stopwatch.GetTimestamp();
                if (i == spawnThreshold)
                    initialPopulationProcessor.Execute(map);
                var start2 = Stopwatch.GetTimestamp();
                ExecuteEpoch(map);
                GameSimulation.moveElapsedValues["epoch"] += Stopwatch.GetTimestamp() - start2;

                yield return map.SnapShotArea(IncludeGrazerCountsBySaturation, GrazerSaturationLevelCount);

                map.IncrementEpoch();
                GameSimulation.moveElapsedValues["loop"] += Stopwatch.GetTimestamp() - start;
            }
            var totalElapsed = Stopwatch.GetTimestamp() - time;
            var header = $"title; date; units; total; {moveElapsedValues.Aggregate("", (acc, kvp) => acc + $"{kvp.Key}; ")}";
            var body = $"\nBackToPlantsArray; {DateTime.Now.ToLocalTime()}; {map.Height * map.Width * term}; {(totalElapsed * 1_000_000_000.0 / Stopwatch.Frequency / 1_000_000.0).ToString("F2", CultureInfo.InvariantCulture)}; {moveElapsedValues.Aggregate("", (acc, kvp) => FormatElpsedTimeEntry(acc, kvp))}";
            var filename = $"elapsedMoveProcessor.csv";
            var fileInfo = new FileInfo(filename);
            var directory = fileInfo.Directory;
            if (directory != null && directory.Exists)
            {
                directory.Create();
                if (fileInfo.Length == 0)
                    File.AppendAllText(fileInfo.FullName, header + "\n");
                File.AppendAllText(fileInfo.FullName, body);
            }
        }

        private string FormatElpsedTimeEntry(string acc, KeyValuePair<string, long> kvp)
        {
            return kvp.Value > 0
                ? acc + $"{(kvp.Value * 1_000_000_000.0 / Stopwatch.Frequency / 1_000_000.0).ToString("F2", CultureInfo.InvariantCulture)}; "
                : acc;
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
            var start = Stopwatch.GetTimestamp();
            plantSpawner.Execute(map);
            GameSimulation.moveElapsedValues["plant"] += Stopwatch.GetTimestamp() - start;

            start = Stopwatch.GetTimestamp();
            moveProcessor.Execute(map);
            GameSimulation.moveElapsedValues["move"] += Stopwatch.GetTimestamp() - start;

            start = Stopwatch.GetTimestamp();
            breedProcessor.Execute(map);
            GameSimulation.moveElapsedValues["breed"] += Stopwatch.GetTimestamp() - start;

            start = Stopwatch.GetTimestamp();
            cleanupProcessor.Execute(map);
            GameSimulation.moveElapsedValues["clean"] += Stopwatch.GetTimestamp() - start;

            start = Stopwatch.GetTimestamp();
            agingProcessor.Execute(map);
            GameSimulation.moveElapsedValues["aging"] += Stopwatch.GetTimestamp() - start;

            start = Stopwatch.GetTimestamp();
            cleanupProcessor.Execute(map);
            GameSimulation.moveElapsedValues["clean2"] += Stopwatch.GetTimestamp() - start;
        }
    }
}
