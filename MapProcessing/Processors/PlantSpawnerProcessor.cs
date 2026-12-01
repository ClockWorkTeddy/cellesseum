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
            var random = map.GetRandom();
            var amplifier = 0.05;
            var grazers = map.GetGrazers();

            // Avoid Math.Pow for small integer constants
            var grazerSize = Grazer.DefaultSize * Grazer.DefaultSize;
            var plantSize = Plant.DefaultSize * Plant.DefaultSize;
            var fertility = (int)(amplifier * (map.Width * map.Height - grazers.Count * grazerSize - map.PlantsCount * plantSize));

            for (int i = 0; i < fertility; i++)
            {
                var x = 0;
                var y = 0;
                do
                {
                    x = random.Next(0, map.Width);
                    y = random.Next(0, map.Height);

                } while (!MapAreaHelper.IsCellFreeFor(map, y * map.Width + x, CellType.Plant));

                var x = freeCellIndex % map.Width;
                var y = freeCellIndex / map.Width;
                var plant = new Plant(new Point(x, y));
                map.AddPlant(freeCellIndex, plant);
                MapAreaHelper.FillArea(map, plant);
            }
        }

    }
}
