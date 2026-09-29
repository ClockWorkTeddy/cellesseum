using System.Diagnostics;
using System.Drawing;
using System.Numerics;

namespace MapProcessing
{
    /// <summary>
    /// Processor responsible for moving grazers around the map.
    /// </summary>
    public class MoveProcessor : IProcessor
    {
        protected readonly bool smartGrazer;
        private List<Creature> eatenCreatures;

        private byte[] types;
        public MoveProcessor(bool smartGrazer = false)
        {
            this.smartGrazer = smartGrazer;
        }

        public void Execute(Map map)
        {
            types = map.GetCellTypes();
            this.eatenCreatures = map.GetEatenCreatures();
            foreach (var grazer in map.GetGrazerValues())
            {
                grazer.Starve();
                MoveCreature(map, grazer);
            }
        }

        private void MoveCreature(Map map, Grazer grazer)
        {
            var oldLocation = grazer.Location;
            var newLocation = GetNewPositionNearParent(map, grazer);
            
            if (newLocation == oldLocation)
            {
                return;
            }

            // Only clear the old area
            MapAreaHelper.ClearArea(map, grazer);

            // Update location and fill new area
            grazer.Location = newLocation;
            Grazing(map, grazer);

            MapAreaHelper.FillArea(map, grazer);
        }

        private void Grazing(Map map, Grazer grazer)
        {
            var start = Stopwatch.GetTimestamp();

            var X = grazer.Location.X;
            var Y = grazer.Location.Y;
            var plants = map.PlantHash;
            var epoche = map.Epoche;
            var baseIndex = Y * map.Width;
            var cellIndex00 = baseIndex + X;

            if (plants.TryGetValue(cellIndex00, out var eatenPlant))
            {
                eatenCreatures.Add(eatenPlant);
                grazer.Eat(eatenPlant.GetNutritionValueAtEpoch(epoche));
            }

            var cellIdex01 = cellIndex00 + 1;
            if (plants.TryGetValue(cellIdex01, out eatenPlant))
            {
                eatenCreatures.Add(eatenPlant);
                grazer.Eat(eatenPlant.GetNutritionValueAtEpoch(epoche));
            }

            var cellIndex10 = cellIndex00 + map.Width;
            if (plants.TryGetValue(cellIndex10, out eatenPlant))
            {
                eatenCreatures.Add(eatenPlant);
                grazer.Eat(eatenPlant.GetNutritionValueAtEpoch(epoche));
            }

            var cellIndex11 = cellIndex10 + 1;
            if (plants.TryGetValue(cellIndex11, out eatenPlant))
            {
                eatenCreatures.Add(eatenPlant);
                grazer.Eat(eatenPlant.GetNutritionValueAtEpoch(epoche));
            }
            GameSimulation.moveElapsedValues["grazing"] += Stopwatch.GetTimestamp() - start;
            GameSimulation.hitCounter["grazing"]++;
        }

        private Point GetNewPositionNearParent(Map map, Creature creature)
        {
            var start = Stopwatch.GetTimestamp();

            var mask = GetValidNeighborPositions(map, creature);
            if (mask == 0)
            {
                return creature.Location;
            }

            var point = smartGrazer
                ? GetBestPlantSeekingPosition(map, creature, mask)
                : GetRandomPosition(map, creature, mask);
            
            GameSimulation.moveElapsedValues["moving"] += Stopwatch.GetTimestamp() - start;
            GameSimulation.hitCounter["moving"]++;
            return point;

        }

        protected virtual bool ShouldUseSmartMovement(Creature creature)
        {
            return smartGrazer;
        }

        private static byte GetValidNeighborPositions(Map map, Creature creature)
        {
            var types = map.GetCellTypes();
            var width = map.Width;
            var maxX = width - creature.Size;
            var maxY = map.Height - creature.Size;
            var location = creature.Location;
            var speed = creature.Speed;

            var left = location.X - speed;
            var centerX = location.X;
            var right = location.X + speed;
            var top = location.Y - speed;
            var centerY = location.Y;
            var bottom = location.Y + speed;

            var leftValid = left >= 0;
            var rightValid = right <= maxX;

            var topValid = top >= 0;
            var bottomValid = bottom <= maxY;

            var topRow = top * width;
            var centerRow = centerY * width;
            var bottomRow = bottom * width;
            byte mask = 0;

            if (leftValid && topValid
                && types[topRow + left] != 2)
            {
                mask |= 1;
            }
            if (topValid 
                && types[topRow + centerX] != 2)
            {
                mask |= 2;
            }
            if (rightValid && topValid 
                && types[topRow + right] != 2)
            {
                mask |= 4;
            }
            if (leftValid 
                && types[centerRow + left] != 2)
            {
                mask |= 8;
            }
            if (rightValid 
                && types[centerRow + right] != 2)
            {
                mask |= 16;
            }
            if (leftValid && bottomValid 
                && types[bottomRow + left] != 2)
            {
                mask |= 32;
            }
            if (bottomValid 
                && types[bottomRow + centerX] != 2)
            {
                mask |= 64;
            }
            if (rightValid && bottomValid 
                && types[bottomRow + right] != 2)
            {
                mask |= 128;
            }

            return mask;
        }

        private static Point GetRandomPosition(Map map, Creature creature, byte validDirections)
        {
            var random = map.GetRandom();
            var rank = random.Next(BitOperations.PopCount((uint)validDirections));
            var remaining = (uint)validDirections;

            while (rank-- > 0)
            {
                remaining &= remaining - 1;
            }
            var directionIndex = BitOperations.TrailingZeroCount(remaining);

            var gridIndex = directionIndex < 4
                ? directionIndex
                : directionIndex + 1;

            var directionX = gridIndex % 3 - 1;
            var directionY = gridIndex / 3 - 1;

            var candidate = new Point(
                creature.Location.X + directionX * creature.Speed,
                creature.Location.Y + directionY * creature.Speed);

            return candidate;
        }

        private static Point GetBestPlantSeekingPosition(Map map, Creature creature, byte validDirections)
        {
            var random = map.GetRandom();
            var chosen = creature.Location;
            var bestScore = -1;
            var bestCount = 0;
            var remaining = (uint)validDirections;

            while (remaining != 0)
            {
                var directionIndex = BitOperations.TrailingZeroCount(remaining);
                remaining &= remaining - 1;

                var gridIndex = directionIndex < 4
                    ? directionIndex
                    : directionIndex + 1;

                var directionX = gridIndex % 3 - 1;
                var directionY = gridIndex / 3 - 1;

                var candidate = new Point(
                    creature.Location.X + directionX * creature.Speed,
                    creature.Location.Y + directionY * creature.Speed);

                var score = ScorePosition(map, creature, candidate.X, candidate.Y);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCount = 1;
                    chosen = candidate;
                }
                else if (score == bestScore)
                {
                    bestCount++;

                    if (random.Next(bestCount) == 0)
                    {
                        chosen = candidate;
                    }
                }
            }

            return chosen;
        }
        private static int ScorePosition(Map map, Creature creature, int newX, int newY)
        {
            var score = 0;
            var width = map.Width;
            var cellCount = width * map.Height;
            var size = creature.Size;
            var epoch = map.Epoche;

            for (int y = 0; y < size; y++)
            {
                var rowBase = (newY + y) * width + newX;
                for (int x = 0; x < size; x++)
                {
                    var cellIndex = rowBase + x;
                    if ((uint)cellIndex < (uint)cellCount)
                    {
                        var plant = map.GetPlantAt(cellIndex);
                        if (plant != null)
                        {
                            score += plant.GetNutritionValueAtEpoch(epoch);
                        }
                    }
                }
            }

            return score;
        }

    }
}
