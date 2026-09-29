using System.Drawing;

namespace MapProcessing
{
    /// <summary>
    /// Processor responsible for spawning plants on the map.
    /// </summary>
    public class PlantSpawnerProcessor : IProcessor
    {
        public void Execute(Map map)
        {
            var amplifier = 0.05;
            var grazers = map.GetGrazers();
            var plants = map.GetPlants();

            // Avoid Math.Pow for small integer constants
            var grazerSize = Grazer.DefaultSize * Grazer.DefaultSize;
            var plantSize = Plant.DefaultSize * Plant.DefaultSize;
            var fertility = (int)(amplifier * (map.Width * map.Height - grazers.Count * grazerSize - plants.Where(p => p != null).Count() * plantSize));

            for (int i = 0; i < fertility; i++)
            {
                if (!map.TryGetRandomFreePlantCellIndex(out var freeCellIndex))
                {
                    break;
                }

                var x = freeCellIndex % map.Width;
                var y = freeCellIndex / map.Width;
                var plant = new Plant(new Point(x, y), Guid.NewGuid());
                map.AddPlant(freeCellIndex, plant);
                MapAreaHelper.FillArea(map, plant);
            }
        }

    }
}
