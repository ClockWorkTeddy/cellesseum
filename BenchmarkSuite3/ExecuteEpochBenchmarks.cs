using System;
using BenchmarkDotNet.Attributes;
using MapProcessing;
using MapProcessing.Simulations;
using Microsoft.VSDiagnostics;

namespace MapProcessing.Benchmarks;
[CPUUsageDiagnoser]
public class ExecuteEpochBenchmarks
{
    private const int EpochsPerInvocation = 1000;
    [Params(100)]
    public int MapSize { get; set; }

    [Params(4000)]
    public int InitialGrazers { get; set; }

    [Params(300)]
    public int InitialPlants { get; set; }

    private readonly SimpleGameSimulation _simulation = new(smartGrazer: true);
    private readonly PlantSpawnerProcessor _plantSpawnerProcessor = new();
    private readonly MoveProcessor _moveProcessor = new(smartGrazer: true);
    private readonly BreedProcessor _breedProcessor = new SimpleBreedProcessor();
    private readonly AgingProcessor _agingProcessor = new();
    private Map _epochMap = null!;
    private Map _moveMap = null!;
    private Map _breedMap = null!;
    private Map _agingMap = null!;
    private Map _spawnMap = null!;
    [IterationSetup]
    public void IterationSetup()
    {
        _epochMap = CreateSeededMap();
        _moveMap = CreateSeededMap();
        _breedMap = CreateSeededMap();
        _agingMap = CreateSeededMap();
        _spawnMap = CreateSeededMap();
    }

    [Benchmark(Baseline = true)]
    public int ExecuteEpochChain_ViaGenerateFrames()
    {
        var lastScore = 0;
        foreach (var frame in _simulation.GenerateFrames(_epochMap, EpochsPerInvocation))
        {
            lastScore = frame.NormalizedScore;
        }

        return lastScore;
    }

    [Benchmark]
    public int PlantSpawner_Execute()
    {
        _plantSpawnerProcessor.Execute(_spawnMap);
        return _spawnMap.GetPlants().Count;
    }

    [Benchmark]
    public int MoveProcessor_Execute()
    {
        _moveProcessor.Execute(_moveMap);
        return _moveMap.GetGrazers().Count;
    }

    [Benchmark]
    public int BreedProcessor_Execute()
    {
        _breedProcessor.Execute(_breedMap);
        return _breedMap.GetGrazers().Count;
    }

    [Benchmark]
    public int AgingProcessor_Execute()
    {
        _agingProcessor.Execute(_agingMap);
        return _agingMap.GetDeadCreatures().Count;
    }

    private Map CreateSeededMap()
    {
        var map = new Map(MapSize, MapSize);
        SeedPlants(map, InitialPlants);
        SeedGrazers(map, InitialGrazers);
        return map;
    }

    private static void SeedPlants(Map map, int count)
    {
        var placed = 0;
        var width = map.Width;
        var height = map.Height;
        for (var y = 0; y < height && placed < count; y++)
        {
            for (var x = 0; x < width && placed < count; x++)
            {
                var index = y * width + x;
                if (map.GetCellType(index) != CellType.Empty)
                {
                    continue;
                }

                var plant = new Plant(new System.Drawing.Point(x, y), Guid.NewGuid());
                map.AddPlant(index, plant);
                map.SetCellType(index, CellType.Plant);
                map.SetSaturation(index, (byte)Math.Min(plant.NutritionValue, 8));
                placed++;
            }
        }
    }

    private static void SeedGrazers(Map map, int count)
    {
        var placed = 0;
        var width = map.Width;
        var height = map.Height;
        var size = Grazer.DefaultSize;
        for (var y = 0; y <= height - size && placed < count; y += size)
        {
            for (var x = 0; x <= width - size && placed < count; x += size)
            {
                if (!CanPlaceGrazer(map, x, y, size))
                {
                    continue;
                }

                var id = Guid.NewGuid();
                var saturation = (byte)(placed % 8);
                var grazer = new Grazer(new System.Drawing.Point(x, y), id, saturation);
                map.AddGrazer(id, grazer);
                FillGrazerArea(map, grazer, saturation);
                placed++;
            }
        }
    }

    private static bool CanPlaceGrazer(Map map, int x, int y, int size)
    {
        for (var offsetY = 0; offsetY < size; offsetY++)
        {
            var rowBase = (y + offsetY) * map.Width + x;
            for (var offsetX = 0; offsetX < size; offsetX++)
            {
                var index = rowBase + offsetX;
                if (map.GetCellType(index) != CellType.Empty)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void FillGrazerArea(Map map, Grazer grazer, byte saturation)
    {
        var baseIndex = grazer.Location.Y * map.Width + grazer.Location.X;
        for (var y = 0; y < grazer.Size; y++)
        {
            var rowBase = baseIndex + y * map.Width;
            for (var x = 0; x < grazer.Size; x++)
            {
                var index = rowBase + x;
                map.SetCellType(index, CellType.Grazer);
                map.SetSaturation(index, saturation);
            }
        }
    }
}