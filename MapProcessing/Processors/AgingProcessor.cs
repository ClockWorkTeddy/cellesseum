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
        public void Execute(Map map)
        {
            var grazers = map.GetGrazers();
            var deadPlants = map.GetDeadPlants();
            var deadGrazers = map.GetDeadGrazers();
            ProcessPlantEvents(map, deadPlants);

            foreach (var grazer in grazers.Values)
            {
                OldCreatureWithoutSaturation(map, grazer, deadGrazers);
            }
        }

        private static void ProcessPlantEvents(Map map, List<Plant> deadPlants)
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
                deadPlants.Add(plant);
            }

            map.RemovePlantBirthCohort(expiredBirthEpoch);
        }

        private static void OldCreatureWithoutSaturation(Map map, Grazer grazer, List<Grazer> deadGrazers)
        {
            grazer.Age++;

            var baseIndex = grazer.Location.Y * map.Width + grazer.Location.X;
            for (int y = 0; y < grazer.Size; y++)
            {
                var rowBase = baseIndex + y * map.Width;
                for (int x = 0; x < grazer.Size; x++)
                {
                    map.SetSaturationFast(rowBase + x, grazer.Saturation);
                }
            }

            if (grazer.Dead)
            {
                deadGrazers.Add(grazer);
            }
        }
    }
}
