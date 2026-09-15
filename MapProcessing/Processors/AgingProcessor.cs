using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;

namespace MapProcessing
{
    /// <summary>
    /// Processor responsible for aging creatures and removing nutrition over time.
    /// </summary>
    public class AgingProcessor : IProcessor
    {
        // Threshold for when parallel processing becomes beneficial (based on cell count)
        private const int ParallelThreshold = 100000; // ~316x316 map
        private const byte maxSaturation = 8;

        public void Execute(Map map)
        {
            var stopwatch = Stopwatch.StartNew();
            double plantsMicroseconds = 0;
            double grazersMicroseconds = 0;

            var plants = map.GetPlants();
            var grazers = map.GetGrazers();
            var deadCreatures = map.GetDeadCreatures();
            var cellCount = map.Width * map.Height;

            // Use parallel processing for large maps where it provides benefit
            if (cellCount >= ParallelThreshold)
            {
                var localDead = new ConcurrentBag<Creature>();

                var step = Stopwatch.StartNew();
                Parallel.ForEach(plants.Values, plant =>
                    OldCreature(map, plant, localDead));
                plantsMicroseconds = step.Elapsed.TotalMicroseconds;

                step.Restart();
                Parallel.ForEach(grazers.Values, grazer =>
                    OldCreatureWithoutSaturation(map, grazer, localDead));
                grazersMicroseconds = step.Elapsed.TotalMicroseconds;

                foreach (var dead in localDead)
                    deadCreatures.Add(dead);
            }
            else
            {
                // Sequential processing for small maps is faster than parallel overhead
                var step = Stopwatch.StartNew();
                foreach (var plant in plants.Values)
                    OldCreature(map, plant, deadCreatures);
                plantsMicroseconds = step.Elapsed.TotalMicroseconds;

                step.Restart();
                foreach (var grazer in grazers.Values)
                    OldCreatureWithoutSaturation(map, grazer, deadCreatures);
                grazersMicroseconds = step.Elapsed.TotalMicroseconds;
            }

            double totalMicroseconds = stopwatch.Elapsed.TotalMicroseconds;
            if (false)
            {
                Debug.WriteLine($"AgingProcessor: Plants took {plantsMicroseconds:F2}µs ({(totalMicroseconds == 0 ? 0 : plantsMicroseconds / totalMicroseconds * 100):F2}% of aging)");
                Debug.WriteLine($"AgingProcessor: Grazers took {grazersMicroseconds:F2}µs ({(totalMicroseconds == 0 ? 0 : grazersMicroseconds / totalMicroseconds * 100):F2}% of aging)");
                Debug.WriteLine($"AgingProcessor: Total aging took {totalMicroseconds:F2}µs");
            }
        }

        private static void OldCreature(Map map, Creature creature, IProducerConsumerCollection<Creature> deadCreatures)
        {
            creature.Age++;


            if (creature.Age % 10 == 0)
            {
                var baseIndex = creature.Location.Y * map.Width + creature.Location.X;
                map.SetSaturation(baseIndex, (byte)Math.Min(creature.NutritionValue, 8));
            }

            if (creature.Dead)
            {
                deadCreatures.TryAdd(creature);
            }
        }

        private static void OldCreature(Map map, Creature creature, List<Creature> deadCreatures)
        {
            creature.Age++;
            var nutritionValue = creature.NutritionValue;
            if (creature.Age % 10 == 0 && nutritionValue < 8)
            {
                var baseIndex = creature.Location.Y * map.Width + creature.Location.X;
                map.SetSaturation(baseIndex, (byte)Math.Min(creature.NutritionValue, 8));
            }
            if (creature.Dead)
            {
                deadCreatures.Add(creature);
            }
        }

        private static void OldCreatureWithoutSaturation(Map map, Creature creature, IProducerConsumerCollection<Creature> deadCreatures)
        {
            creature.Age++;

            var baseIndex = creature.Location.Y * map.Width + creature.Location.X;
            if (creature is Grazer grazer)
            {
                for (int y = 0; y < creature.Size; y++)
                {
                    var rowBase = baseIndex + y * map.Width;
                    for (int x = 0; x < creature.Size; x++)
                    {
                        map.SetSaturationFast(rowBase + x, grazer.Saturation);
                    }
                }
            }

            if (creature.Dead)
            {
                deadCreatures.TryAdd(creature);
            }
        }

        private static void OldCreatureWithoutSaturation(Map map, Creature creature, List<Creature> deadCreatures)
        {
            creature.Age++;

            var baseIndex = creature.Location.Y * map.Width + creature.Location.X;
            if (creature is Grazer grazer)
            {
                for (int y = 0; y < creature.Size; y++)
                {
                    var rowBase = baseIndex + y * map.Width;
                    for (int x = 0; x < creature.Size; x++)
                    {
                        map.SetSaturationFast(rowBase + x, grazer.Saturation);
                    }
                }
            }

            if (creature.Dead)
            {
                deadCreatures.Add(creature);
            }
        }
    }
}
