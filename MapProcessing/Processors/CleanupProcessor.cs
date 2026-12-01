namespace MapProcessing
{
    /// <summary>
    /// Processor responsible for cleaning up dead creatures from the map.
    /// </summary>
    public class CleanupProcessor : IProcessor
    {
        public void Execute(Map map)
        {
            var deadPlants = map.GetDeadPlants();
            var deadGrazers = map.GetDeadGrazers();
            var eatenCreatures = map.GetEatenCreatures();

            foreach (var dp in deadPlants)
            {
                map.RemovePlant(dp.Location.Y * map.Width + dp.Location.X);
                MapAreaHelper.ClearArea(map, dp);
            }
            foreach (var dg in deadGrazers)
            {
                map.RemoveGrazer(dg.Guid);
                MapAreaHelper.ClearArea(map, dg);
            }

            deadPlants.Clear();
            deadGrazers.Clear();

            foreach (var ec in eatenCreatures)
            {
                map.RemovePlant(ec.Location.Y * map.Width + ec.Location.X);
            }
            eatenCreatures.Clear();
        }

    }
}
