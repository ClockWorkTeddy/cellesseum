using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MapProcessing
{
    public class Map
    {
        public int Width { get; init; }
        public int Height { get; init; }
        private readonly List<Plant> deadPlants = new List<Plant>();
        private readonly List<Grazer> deadGrazers = new List<Grazer>();
        private readonly List<Creature> eatenCreatures = new List<Creature>();
        private readonly Plant?[] plants = Array.Empty<Plant?>();
        private readonly Dictionary<int, HashSet<Plant>> plantBirthCohorts = new Dictionary<int, HashSet<Plant>>();
        private readonly Dictionary<Guid, Grazer> grazerHash = new Dictionary<Guid, Grazer>();
        private readonly Random _random = new Random();
        private readonly byte[] _types;
        private readonly byte[] _saturations;
        private readonly List<int> _freePlantCellIndexes;
        private readonly int[] _freePlantCellPositions;

        private int _scoreDenominator = 1;
        private readonly int[] _grazerCountsBySaturation = new int[256];

        private int _score;
        private int _overallPlantsCount;
        private int _overallGrazersCount;

        public Map(int width, int height)
        {
            Width = width;
            Height = height;
            plants = new Plant[width * height];
            var cellCount = width * height;
            _types = new byte[cellCount];
            _saturations = new byte[cellCount];
            _freePlantCellIndexes = new List<int>(cellCount);
            _freePlantCellPositions = new int[cellCount];
            _scoreDenominator = (int)(Width * Height * 0.0265);
            for (int index = 0; index < cellCount; index++)
            {
                _freePlantCellPositions[index] = index;
                _freePlantCellIndexes.Add(index);
            }
        }

        internal int PlantsCount { get; private set; }

        public int Epoche { get; private set; } = 0;

        public bool HasGrazers() => grazerHash.Any();

        /// <summary>
        /// Get the Random instance used for all randomization in the simulation.
        /// </summary>
        public Random GetRandom() => _random;

        public bool TryGetRandomFreePlantCellIndex(out int index)
        {
            if (_freePlantCellIndexes.Count == 0)
            {
                index = -1;
                return false;
            }

            index = _freePlantCellIndexes[_random.Next(_freePlantCellIndexes.Count)];
            return true;
        }

        /// <summary>
        /// Get the list of current dead plants (for inspection/cleanup).
        /// </summary>
        public List<Plant> GetDeadPlants() => deadPlants;

        public List<Grazer> GetDeadGrazers() => deadGrazers;

        /// <summary>
        /// Get the list of current eaten creatures (for inspection/cleanup).
        /// </summary>
        public List<Creature> GetEatenCreatures() => eatenCreatures;

        /// <summary>
        /// Get all plants currently on the map.
        /// </summary>
        public IReadOnlyList<Plant> GetPlants() => new ReadOnlyCollection<Plant>(plants);

        /// <summary>
        /// Get all grazers currently on the map.
        /// </summary>
        public IReadOnlyDictionary<Guid, Grazer> GetGrazers() => new ReadOnlyDictionary<Guid, Grazer>(grazerHash);

        internal Dictionary<Guid, Grazer>.ValueCollection GetGrazerValues() => grazerHash.Values;

        /// <summary>
        /// Get the cell type (Empty, Plant, or Grazer) at the given index.
        /// </summary>
        public CellType GetCellType(int index) => (CellType)_types[index];
        public byte GetCellTypeByte(int index) => _types[index];
        public byte[] GetCellTypes() => _types;
        /// <summary>
        /// Set the cell type at the given index.
        /// </summary>
        public void SetCellType(int index, CellType cellType)
        {
            var previousType = (CellType)_types[index];
            if (previousType == cellType)
            {
                return;
            }

            _types[index] = (byte)cellType;

            if (previousType == CellType.Empty)
            {
                RemoveFreePlantCell(index);
            }
            else if (cellType == CellType.Empty)
            {
                AddFreePlantCell(index);
            }
        }

        /// <summary>
        /// Set the saturation value at the given index.
        /// </summary>
        public void SetSaturation(int index, byte saturation) => _saturations[index] = saturation;

        /// <summary>
        /// Set the saturation value at the given index using low-level operations to avoid bounds checks.
        /// Callers must ensure the index is valid.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetSaturationFast(int index, byte saturation)
        {
            ref byte baseRef = ref MemoryMarshal.GetReference(_saturations.AsSpan());
            Unsafe.Add(ref baseRef, index) = saturation;
        }

        private void RemoveFreePlantCell(int index)
        {
            var position = _freePlantCellPositions[index];
            if (position < 0)
            {
                return;
            }

            var lastPosition = _freePlantCellIndexes.Count - 1;
            var lastIndex = _freePlantCellIndexes[lastPosition];
            _freePlantCellIndexes[position] = lastIndex;
            _freePlantCellPositions[lastIndex] = position;
            _freePlantCellIndexes.RemoveAt(lastPosition);
            _freePlantCellPositions[index] = -1;
        }

        private void AddFreePlantCell(int index)
        {
            if (_freePlantCellPositions[index] >= 0)
            {
                return;
            }

            _freePlantCellPositions[index] = _freePlantCellIndexes.Count;
            _freePlantCellIndexes.Add(index);
        }

        /// <summary>
        /// Add a plant to the map.
        /// </summary>
        public void AddPlant(int index, Plant plant)
        {
            plant.BirthEpoch = Epoche;
            plants[index] = plant;
            PlantsCount++;

            if (!plantBirthCohorts.TryGetValue(Epoche, out var cohort))
            {
                cohort = new HashSet<Plant>(this.Height);
                plantBirthCohorts.Add(Epoche, cohort);
            }

            cohort.Add(plant);
            _overallPlantsCount++;
            _score++;
        }

        /// <summary>
        /// Remove a plant from the map.
        /// </summary>
        public void RemovePlant(int index)
        {
            if (plants[index] == null)
            {
                return;
            }

            var plant = plants[index];
            plants[index] = null;

            if (plantBirthCohorts.TryGetValue(plant.BirthEpoch, out var cohort))
            {
                cohort.Remove(plant);
                if (cohort.Count == 0)
                {
                    plantBirthCohorts.Remove(plant.BirthEpoch);
                }
            }

            PlantsCount--;
        }

        internal bool TryGetPlantsBornAt(int birthEpoch, out HashSet<Plant> plants) =>
            plantBirthCohorts.TryGetValue(birthEpoch, out plants!);

        internal void RemovePlantBirthCohort(int birthEpoch) => plantBirthCohorts.Remove(birthEpoch);

        /// <summary>
        /// Get a plant at the given index, or null if none exists.
        /// </summary>
        public Plant? GetPlantAt(int index)
        {
            return plants[index];
        }

        /// <summary>
        /// Add a grazer to the map.
        /// </summary>
        public void AddGrazer(Guid id, Grazer grazer)
        {
            grazerHash[id] = grazer;
            _grazerCountsBySaturation[grazer.Saturation]++;
            _overallGrazersCount++;
            _score += 10 * (grazer.Saturation + 1);
        }

        /// <summary>
        /// Remove a grazer from the map.
        /// </summary>
        public void RemoveGrazer(Guid id)
        {
            if (grazerHash.Remove(id, out var grazer))
            {
                _grazerCountsBySaturation[grazer.Saturation]--;
            }
        }

        /// <summary>
        /// Increment the epoch counter (called after each frame is generated).
        /// </summary>
        public void IncrementEpoch()
        {
            Epoche++;
        }

        /// <summary>
        /// Get snapshot of current map state.
        /// </summary>
        public AreaData SnapShotArea(bool includeGrazerCountsBySaturation = true, int grazerSaturationLevelCount = 8)
        {
            return SnapShotAreaInternal(includeGrazerCountsBySaturation, grazerSaturationLevelCount);
        }

        private AreaData SnapShotAreaInternal(bool includeGrazerCountsBySaturation, int grazerSaturationLevelCount)
        {
            int[]? grazerCountsBySaturation = null;

            if (includeGrazerCountsBySaturation)
            {
                grazerCountsBySaturation =
                        new int[Math.Max(1, grazerSaturationLevelCount)];

                Array.Copy(
                    _grazerCountsBySaturation,
                    grazerCountsBySaturation,
                    Math.Min(
                        _grazerCountsBySaturation.Length,
                        grazerCountsBySaturation.Length));
            }

            return new AreaData
            {
                PlantCount = PlantsCount,
                GrazerCount = grazerHash.Count,
                NormalizedScore = _score / _scoreDenominator,
                OverallPlantsCount = _overallPlantsCount,
                OverallGrazersCount = _overallGrazersCount,
                GrazerCountsBySaturation = grazerCountsBySaturation,
                Types = _types,
                Saturations = _saturations
            };
        }
    }
}
