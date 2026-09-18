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
        private long plantsElapsed;
        private long grazersElapsed;
        

        public void Execute(Map map)
        {
            var grazers = map.GetGrazers();
            var deadCreatures = map.GetDeadCreatures();
            var timeTotal = Stopwatch.GetTimestamp();
            var time = Stopwatch.GetTimestamp();
            ProcessPlantEvents(map, deadCreatures);
            GameSimulation.plantsElapsed += (Stopwatch.GetTimestamp() - time);

            time = Stopwatch.GetTimestamp();
            foreach (var grazer in grazers.Values)
            {
                OldCreatureWithoutSaturation(map, grazer, deadCreatures);
            }
            GameSimulation.grazersElapsed += (Stopwatch.GetTimestamp() - time);
            GameSimulation.totalElapsed += Stopwatch.GetTimestamp() - timeTotal;
        }

        private static void ProcessPlantEvents(Map map, List<Creature> deadCreatures)
        {
            for (var age = 10; age <= Plant.AgeThresholdForSaturation; age += 10)
            {
                var birthEpoch = map.Epoche - age + 1;
                if (!map.TryGetPlantsBornAt(birthEpoch, out var plants))
                {
                    continue;
                }

                var saturation = (byte)(Plant.DefaultNutritionValue + age / 10);
                foreach (var plant in plants)
                {
                    var index = plant.Location.Y * map.Width + plant.Location.X;
                    map.SetSaturation(index, saturation);
                }
            }

            var expiredBirthEpoch = map.Epoche - Plant.DefaultLifeSpan;
            if (!map.TryGetPlantsBornAt(expiredBirthEpoch, out var expiredPlants))
            {
                return;
            }

            foreach (var plant in expiredPlants)
            {
                deadCreatures.Add(plant);
            }

            map.RemovePlantBirthCohort(expiredBirthEpoch);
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
