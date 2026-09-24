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
        public MoveProcessor(bool smartGrazer = false)
        {
            this.smartGrazer = smartGrazer;
        }

        public void Execute(Map map)
        {
            foreach (var grazer in map.GetGrazerValues())
            {
                grazer.Starve();
                MoveCreature(map, grazer);
            }
        }

        private void MoveCreature(Map map, Grazer grazer)
        {
            var start = Stopwatch.GetTimestamp();
            var oldLocation = grazer.Location;
            var newLocation = GetNewPositionNearParent(map, grazer);
            GameSimulation.moveElapsedValues["getLocation"] += Stopwatch.GetTimestamp() - start;
            grazer.PreviousLocation = oldLocation;
            
            if (newLocation == oldLocation)
            {
                return;
            }

            // Only clear the old area
            MapAreaHelper.ClearArea(map, grazer);

            // Update location and fill new area
            grazer.Location = newLocation;
            start = Stopwatch.GetTimestamp();
            Grazing(map, grazer);
            GameSimulation.moveElapsedValues["grazing"] += Stopwatch.GetTimestamp() - start;

            MapAreaHelper.FillArea(map, grazer);
        }

        private void Grazing(Map map, Grazer grazer)
        {
            var size = grazer.Size;
            var X = grazer.Location.X;
            var Y = grazer.Location.Y;
            byte plantType = 1;

            for (int y = 0; y < size; y++)
            {
                var rowBase = (Y + y) * map.Width + X;
                for (int x = 0; x < size; x++)
                {
                    var cellIndex = rowBase + x;
                    if (map.GetCellTypeByte(cellIndex) == plantType)
                    {
                        var eatenPlant = map.GetPlantAt(cellIndex);
                        if (eatenPlant != null)
                        {
                            map.GetEatenCreatures().Add(eatenPlant);
                            grazer.Eat(eatenPlant.GetNutritionValueAtEpoch(map.Epoche));
                        }
                    }
                }
            }
        }


        private Point GetNewPositionNearParent(Map map, Creature creature)
        {
            var start = Stopwatch.GetTimestamp();

            var mask = GetValidNeighborPositions(map, creature);
            GameSimulation.moveElapsedValues["getPosNearParent"] += Stopwatch.GetTimestamp() - start;
            if (mask == 0)
            {
                return creature.Location;
            }

            return smartGrazer
                ? GetBestPlantSeekingPosition(map, creature, mask)
                : GetRandomPosition(map, creature, mask);
        }

        protected virtual bool ShouldUseSmartMovement(Creature creature)
        {
            return smartGrazer;
        }

        private static byte GetValidNeighborPositions(Map map, Creature creature)
        {
            var maxX = map.Width - creature.Size;
            var maxY = map.Height - creature.Size;
            var location = creature.Location;
            var previousLocation = creature.PreviousLocation;
            var speed = creature.Speed;
            var directionIndex = 0;
            byte mask = 0;
            for (int directionY = -1; directionY <= 1; directionY++)
            {
                for (int directionX = -1; directionX <= 1; directionX++)
                {
                    if (directionX == 0 && directionY == 0)
                    {
                        continue;
                    }

                    var currentDirectionIndex = directionIndex++;
                    var newX = location.X + directionX * speed;
                    var newY = location.Y + directionY * speed;

                    if ((uint)newX > (uint)maxX || (uint)newY > (uint)maxY)
                    {
                        continue;
                    }

                    if (newX == previousLocation.X && newY == previousLocation.Y)
                    {
                        continue;
                    }

                    if (map.GetCellTypeByte(newY * map.Width + newX) == 2) // CellType.Grazer
                    {
                        continue;
                    }

                    mask |= (byte)(1 << currentDirectionIndex);
                }
            }

            return mask;
        }

        private static Point GetRandomPosition(Map map, Creature creature, byte validDirections)
        {
            var start = Stopwatch.GetTimestamp();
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

            GameSimulation.moveElapsedValues["getRandomPosition"] += Stopwatch.GetTimestamp() - start;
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
