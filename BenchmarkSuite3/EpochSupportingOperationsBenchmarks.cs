using System;
using System.Drawing;
using BenchmarkDotNet.Attributes;
using MapProcessing;
using Microsoft.VSDiagnostics;

namespace MapProcessing.Benchmarks;
[CPUUsageDiagnoser]
public class CleanupProcessorBenchmarks
{
    private readonly CleanupProcessor _processor = new();
    private Map _map = null!;
    [Params(128)]
    public int MapSize { get; set; }

    [Params(100)]
    public int ItemsPerCategory { get; set; }

    [IterationSetup]
    public void IterationSetup()
    {
        _map = new Map(MapSize, MapSize);
        for (var i = 0; i < ItemsPerCategory; i++)
        {
            var deadPlant = BenchmarkMapFactory.AddPlant(_map, i, 0);
            _map.GetDeadCreatures().Add(deadPlant);
            var eatenPlant = BenchmarkMapFactory.AddPlant(_map, i, 1);
            _map.GetEatenCreatures().Add(eatenPlant);
            var x = i * Grazer.DefaultSize % MapSize;
            var y = 2 + i * Grazer.DefaultSize / MapSize * Grazer.DefaultSize;
            var deadGrazer = BenchmarkMapFactory.AddGrazer(_map, x, y, 0);
            _map.GetDeadCreatures().Add(deadGrazer);
        }
    }

    [Benchmark]
    public int Execute()
    {
        _processor.Execute(_map);
        return _map.GetDeadCreatures().Count + _map.GetEatenCreatures().Count;
    }
}

[CPUUsageDiagnoser]
public class InitialPopulationProcessorBenchmarks
{
    private readonly InitialPopulationProcessor _processor = new();
    private Map _map = null!;
    [Params(128)]
    public int MapSize { get; set; }

    [Params(200)]
    public int InitialGrazers { get; set; }

    [Params(600)]
    public int InitialPlants { get; set; }

    [IterationSetup]
    public void IterationSetup()
    {
        _map = BenchmarkMapFactory.CreateSeededMap(MapSize, InitialPlants, InitialGrazers);
    }

    [Benchmark]
    public int Execute()
    {
        _processor.Execute(_map);
        return _map.GetGrazers().Count;
    }
}

[CPUUsageDiagnoser]
public class MapSnapshotBenchmarks
{
    private Map _map = null!;
    [Params(128)]
    public int MapSize { get; set; }

    [Params(200)]
    public int InitialGrazers { get; set; }

    [Params(600)]
    public int InitialPlants { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        _map = BenchmarkMapFactory.CreateSeededMap(MapSize, InitialPlants, InitialGrazers);
    }

    [Benchmark]
    public AreaData SnapShotArea()
    {
        return _map.SnapShotArea();
    }
}

[CPUUsageDiagnoser]
public class MapIncrementEpochBenchmarks
{
    private readonly Map _map = new(128, 128);
    [Benchmark]
    public int IncrementEpoch()
    {
        _map.IncrementEpoch();
        return _map.Epoche;
    }
}

internal static class BenchmarkMapFactory
{
    public static Map CreateSeededMap(int mapSize, int plantCount, int grazerCount)
    {
        var map = new Map(mapSize, mapSize);
        for (var i = 0; i < plantCount; i++)
        {
            AddPlant(map, i % mapSize, i / mapSize);
        }

        var placed = 0;
        for (var y = 6; y <= mapSize - Grazer.DefaultSize && placed < grazerCount; y += Grazer.DefaultSize)
        {
            for (var x = 0; x <= mapSize - Grazer.DefaultSize && placed < grazerCount; x += Grazer.DefaultSize)
            {
                AddGrazer(map, x, y, (byte)(placed % 8));
                placed++;
            }
        }

        return map;
    }

    public static Plant AddPlant(Map map, int x, int y)
    {
        var index = y * map.Width + x;
        var plant = new Plant(new Point(x, y), Guid.NewGuid());
        map.AddPlant(index, plant);
        map.SetCellType(index, CellType.Plant);
        map.SetSaturation(index, (byte)Math.Min(plant.NutritionValue, 8));
        return plant;
    }

    public static Grazer AddGrazer(Map map, int x, int y, byte saturation)
    {
        var grazer = new Grazer(new Point(x, y), Guid.NewGuid(), saturation);
        map.AddGrazer(grazer.Id, grazer);
        for (var offsetY = 0; offsetY < grazer.Size; offsetY++)
        {
            for (var offsetX = 0; offsetX < grazer.Size; offsetX++)
            {
                var index = (y + offsetY) * map.Width + x + offsetX;
                map.SetCellType(index, CellType.Grazer);
                map.SetSaturation(index, saturation);
            }
        }

        return grazer;
    }
}