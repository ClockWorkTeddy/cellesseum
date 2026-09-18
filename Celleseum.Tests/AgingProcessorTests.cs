using System.Drawing;
using MapProcessing;

namespace Celleseum.Tests;

public class AgingProcessorTests
{
    [Fact]
    public void PlantNutritionIsDerivedFromBirthEpoch()
    {
        var map = new Map(4, 4);
        var plant = AddPlant(map, new Point(0, 0));

        for (var i = 0; i < 25; i++)
        {
            map.IncrementEpoch();
        }

        Assert.Equal(25, plant.GetAgeAtEpoch(map.Epoche));
        Assert.Equal(4, plant.GetNutritionValueAtEpoch(map.Epoche));
    }

    [Fact]
    public void SaturationUpdatesOnlyForScheduledAgesThroughSixty()
    {
        var map = new Map(4, 4);
        AddPlant(map, new Point(0, 0));
        var processor = new AgingProcessor();

        ExecuteEpochs(map, processor, 9);
        Assert.Equal(2, map.SnapShotArea().Saturations[0]);

        ExecuteEpochs(map, processor, 1);
        Assert.Equal(3, map.SnapShotArea().Saturations[0]);

        ExecuteEpochs(map, processor, 50);
        Assert.Equal(8, map.SnapShotArea().Saturations[0]);

        ExecuteEpochs(map, processor, 10);
        Assert.Equal(8, map.SnapShotArea().Saturations[0]);
    }

    [Fact]
    public void PlantExpiresAfterItsLifeSpan()
    {
        var map = new Map(4, 4);
        var plant = AddPlant(map, new Point(0, 0));
        var processor = new AgingProcessor();

        ExecuteEpochs(map, processor, Plant.DefaultLifeSpan);
        Assert.Empty(map.GetDeadCreatures());

        processor.Execute(map);

        Assert.Same(plant, Assert.Single(map.GetDeadCreatures()));
    }

    [Fact]
    public void RemovedPlantHasNoScheduledSaturationEvent()
    {
        var map = new Map(4, 4);
        AddPlant(map, new Point(0, 0));
        map.RemovePlant(0);
        map.SetSaturation(0, 0);

        ExecuteEpochs(map, new AgingProcessor(), 10);

        Assert.Equal(0, map.SnapShotArea().Saturations[0]);
    }

    private static Plant AddPlant(Map map, Point location)
    {
        var index = location.Y * map.Width + location.X;
        var plant = new Plant(location, Guid.NewGuid());
        map.AddPlant(index, plant);
        map.SetCellType(index, CellType.Plant);
        map.SetSaturation(index, (byte)plant.NutritionValue);
        return plant;
    }

    private static void ExecuteEpochs(Map map, AgingProcessor processor, int count)
    {
        for (var i = 0; i < count; i++)
        {
            processor.Execute(map);
            map.IncrementEpoch();
        }
    }
}
