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
        public static Dictionary<string, long> elapsedValues = new Dictionary<string, long>();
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
        public IEnumerable<AreaData> GenerateFrames(Map map, int term) =>
            GenerateFrames(map, term, TimeProvider.System);

        internal IEnumerable<AreaData> GenerateFrames(Map map, int term, TimeProvider timeProvider)
        {
            elapsedValues["loop"] = 0;
            elapsedValues["epoch"] = 0;
            //elapsedValues["plant"] = 0;
            //elapsedValues["move"] = 0;
            //elapsedValues["breed"] = 0;
            //elapsedValues["clean"] = 0;
            //elapsedValues["aging"] = 0;
            //elapsedValues["clean2"] = 0;
            const int spawnThreshold = 1;
            var time = Stopwatch.GetTimestamp();
            var calculationElapsed = TimeSpan.Zero;
            var calculationStart = timeProvider.GetTimestamp();
            for (int i = 0; i < term && (i <= spawnThreshold || map.HasGrazers()); i++)
            {
                var start = Stopwatch.GetTimestamp();
                if (i == spawnThreshold)
                    initialPopulationProcessor.Execute(map);
                var start2 = Stopwatch.GetTimestamp();
                ExecuteEpoch(map);
                //GameSimulation.elapsedValues["epoch"] += Stopwatch.GetTimestamp() - start2;

                var frame = map.SnapShotArea(IncludeGrazerCountsBySaturation, GrazerSaturationLevelCount);
                calculationElapsed += timeProvider.GetElapsedTime(calculationStart);
                frame.SimulationCalculationMilliseconds = calculationElapsed.TotalMilliseconds;
                yield return frame;

                // Resume timing only after the consumer finishes processing the yielded frame.
                calculationStart = timeProvider.GetTimestamp();
                map.IncrementEpoch();
                //GameSimulation.elapsedValues["loop"] += Stopwatch.GetTimestamp() - start;
            }/*
            var totalElapsed = Stopwatch.GetTimestamp() - time;
            var header = $"title; date; units; total; {elapsedValues.Aggregate("", (acc, kvp) => acc + $"{kvp.Key}; ")}";
            var body = $"\nScoreDenominator; {DateTime.Now.ToString("HH:mm:ss")}; {map.Height * map.Width * term}; {(totalElapsed * 1_000_000_000.0 / Stopwatch.Frequency / 1_000_000.0).ToString("F2", CultureInfo.InvariantCulture)}; {elapsedValues.Aggregate("", (acc, kvp) => FormatElpsedTimeEntry(acc, kvp))}";
            var filename = $"ElapsedTime.csv";
            var fileInfo = new FileInfo(filename);
            if (!fileInfo.Exists && fileInfo.Directory.Exists)
                File.Create(fileInfo.FullName).Dispose();
            fileInfo.Refresh();
            var directory = fileInfo.Directory;
            if (directory != null && directory.Exists)
            {
                directory.Create();


                if (fileInfo.Length == 0)
                    File.AppendAllText(fileInfo.FullName, header + "\n");

                File.AppendAllText(fileInfo.FullName, body);
            }*/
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
            plantSpawner.Execute(map);

            moveProcessor.Execute(map);

            breedProcessor.Execute(map);

            cleanupProcessor.Execute(map);

            agingProcessor.Execute(map);

            cleanupProcessor.Execute(map);
        }
    }
}
