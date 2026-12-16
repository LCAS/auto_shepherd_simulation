using System.Collections.Generic;
using UnityEngine;

namespace AutoShepherd
{
    public static class AutoShepherdPathPlanner
    {
        private static readonly Vector2Int[] Neighbours =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1),
            new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        private struct QueueEntry
        {
            public int index;
            public float priority;

            public QueueEntry(int nodeIndex, float nodePriority)
            {
                index = nodeIndex;
                priority = nodePriority;
            }
        }

        private readonly struct ClusterInfluence
        {
            public readonly Vector2 center;
            public readonly float radius;
            public readonly float density;

            public ClusterInfluence(Vector2 clusterCenter, float clusterRadius, float clusterDensity)
            {
                center = clusterCenter;
                radius = clusterRadius;
                density = clusterDensity;
            }
        }

        private sealed class MinHeap
        {
            private readonly List<QueueEntry> _entries = new List<QueueEntry>();

            public int Count => _entries.Count;

            public void Push(QueueEntry entry)
            {
                _entries.Add(entry);
                int index = _entries.Count - 1;
                while (index > 0)
                {
                    int parent = (index - 1) / 2;
                    if (_entries[parent].priority <= entry.priority) break;
                    _entries[index] = _entries[parent];
                    index = parent;
                }
                _entries[index] = entry;
            }

            public QueueEntry Pop()
            {
                QueueEntry result = _entries[0];
                QueueEntry last = _entries[_entries.Count - 1];
                _entries.RemoveAt(_entries.Count - 1);
                if (_entries.Count == 0) return result;

                int index = 0;
                while (true)
                {
                    int left = index * 2 + 1;
                    if (left >= _entries.Count) break;
                    int right = left + 1;
                    int child = right < _entries.Count && _entries[right].priority < _entries[left].priority ? right : left;
                    if (_entries[child].priority >= last.priority) break;
                    _entries[index] = _entries[child];
                    index = child;
                }
                _entries[index] = last;
                return result;
            }
        }

        public static bool TryPlan(
            IList<Vector3> boundary,
            Vector3 start,
            Vector3 goal,
            IList<List<Vector3>> clusters,
            float boundaryPadding,
            float cellSize,
            float sheepClearance,
            float clusterCostWeight,
            Vector3 intendedClusterCenter,
            bool allowApproachToIntendedCluster,
            int maximumExpandedNodes,
            out List<Vector3> path)
        {
            return TryPlan(boundary, null, 0f, start, goal, clusters, boundaryPadding, cellSize, sheepClearance,
                clusterCostWeight, intendedClusterCenter, allowApproachToIntendedCluster, maximumExpandedNodes, out path);
        }

        public static bool TryPlan(
            IList<Vector3> boundary,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance,
            Vector3 start,
            Vector3 goal,
            IList<List<Vector3>> clusters,
            float boundaryPadding,
            float cellSize,
            float sheepClearance,
            float clusterCostWeight,
            Vector3 intendedClusterCenter,
            bool allowApproachToIntendedCluster,
            int maximumExpandedNodes,
            out List<Vector3> path)
        {
            path = new List<Vector3>();
            if (boundary == null || boundary.Count < 3 || !IsNavigable(start, boundary, boundaryPadding, obstacleFootprints, obstacleClearance) ||
                !IsNavigable(goal, boundary, boundaryPadding, obstacleFootprints, obstacleClearance))
            {
                return false;
            }

            List<ClusterInfluence> clusterInfluences = BuildClusterInfluences(clusters);
            float spacing = Mathf.Max(0.25f, cellSize);
            Vector2 min = new Vector2(boundary[0].x, boundary[0].z);
            Vector2 max = min;
            for (int i = 1; i < boundary.Count; i++)
            {
                Vector2 point = new Vector2(boundary[i].x, boundary[i].z);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            int width;
            int height;
            do
            {
                width = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / spacing) + 1);
                height = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / spacing) + 1);
                if ((long)width * height <= 180000) break;
                spacing *= 1.25f;
            } while (spacing < Mathf.Max(max.x - min.x, max.y - min.y));

            int count = width * height;
            bool[] walkable = new bool[count];
            float[] penalties = new float[count];
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = z * width + x;
                    Vector2 point = GridPoint(x, z, min, spacing);
                    walkable[index] = IsNavigable(
                        new Vector3(point.x, start.y, point.y), boundary, boundaryPadding, obstacleFootprints, obstacleClearance);
                    if (walkable[index])
                    {
                        penalties[index] = ClusterPenalty(point, clusterInfluences, sheepClearance, clusterCostWeight, intendedClusterCenter, allowApproachToIntendedCluster);
                    }
                }
            }

            int startIndex = ToGridIndex(start, min, spacing, width, height);
            int goalIndex = ToGridIndex(goal, min, spacing, width, height);
            if (!walkable[startIndex]) startIndex = FindNearestWalkableIndex(start, min, spacing, width, height, walkable);
            if (!walkable[goalIndex]) goalIndex = FindNearestWalkableIndex(goal, min, spacing, width, height, walkable);
            if (startIndex < 0 || goalIndex < 0) return false;

            Vector2 snappedStartPoint = GridPoint(startIndex % width, startIndex / width, min, spacing);
            Vector2 snappedGoalPoint = GridPoint(goalIndex % width, goalIndex / width, min, spacing);
            Vector3 snappedStart = new Vector3(snappedStartPoint.x, start.y, snappedStartPoint.y);
            Vector3 snappedGoal = new Vector3(snappedGoalPoint.x, goal.y, snappedGoalPoint.y);
            if (!IsSegmentNavigable(start, snappedStart, boundary, boundaryPadding, obstacleFootprints, obstacleClearance) ||
                !IsSegmentNavigable(snappedGoal, goal, boundary, boundaryPadding, obstacleFootprints, obstacleClearance)) return false;

            float[] scores = new float[count];
            int[] parents = new int[count];
            bool[] closed = new bool[count];
            for (int i = 0; i < count; i++)
            {
                scores[i] = float.PositiveInfinity;
                parents[i] = -1;
            }

            MinHeap open = new MinHeap();
            scores[startIndex] = 0f;
            open.Push(new QueueEntry(startIndex, Heuristic(startIndex, goalIndex, width) * spacing));
            int expanded = 0;
            int limit = Mathf.Max(100, maximumExpandedNodes);
            while (open.Count > 0 && expanded < limit)
            {
                int current = open.Pop().index;
                if (closed[current]) continue;
                if (current == goalIndex)
                {
                    path = ReconstructPath(parents, current, width, min, spacing, start.y);
                    if (path.Count == 1)
                    {
                        path[0] = start;
                        if ((PlanarDistance(start, goal)) > 0.001f) path.Add(goal);
                    }
                    else
                    {
                        path[0] = start;
                    }
                    SimplifyPath(path, boundary, boundaryPadding, obstacleFootprints, obstacleClearance, penalties, min, spacing, width,
                        clusterInfluences, sheepClearance, clusterCostWeight, intendedClusterCenter, allowApproachToIntendedCluster);
                    path[path.Count - 1] = goal;
                    return ValidatePath(path, boundary, boundaryPadding, obstacleFootprints, obstacleClearance);
                }

                closed[current] = true;
                expanded++;
                int x = current % width;
                int z = current / width;
                for (int n = 0; n < Neighbours.Length; n++)
                {
                    Vector2Int offset = Neighbours[n];
                    int nx = x + offset.x;
                    int nz = z + offset.y;
                    if (nx < 0 || nx >= width || nz < 0 || nz >= height) continue;
                    int next = nz * width + nx;
                    if (!walkable[next] || closed[next]) continue;
                    Vector2 currentPoint = GridPoint(x, z, min, spacing);
                    Vector2 nextPoint = GridPoint(nx, nz, min, spacing);
                    if (!IsSegmentNavigable(
                        new Vector3(currentPoint.x, start.y, currentPoint.y),
                        new Vector3(nextPoint.x, start.y, nextPoint.y),
                        boundary, boundaryPadding, obstacleFootprints, obstacleClearance)) continue;
                    if (offset.x != 0 && offset.y != 0 &&
                        (!walkable[z * width + nx] || !walkable[nz * width + x])) continue;

                    float step = offset.x != 0 && offset.y != 0 ? 1.41421356f : 1f;
                    float tentative = scores[current] + spacing * step * (1f + penalties[next]);
                    if (tentative >= scores[next]) continue;
                    parents[next] = current;
                    scores[next] = tentative;
                    open.Push(new QueueEntry(next, tentative + Heuristic(next, goalIndex, width) * spacing));
                }
            }

            return false;
        }

        public static bool TryPlanWithFlockFallback(
            IList<Vector3> boundary,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance,
            Vector3 start,
            Vector3 goal,
            IList<List<Vector3>> clusters,
            float boundaryPadding,
            float cellSize,
            float sheepClearance,
            float normalTraversalCost,
            float reducedTraversalCost,
            float maximumAvoidanceDetour,
            Vector3 intendedClusterCenter,
            bool allowApproachToIntendedCluster,
            bool allowDirectTraversalFallback,
            int maximumExpandedNodes,
            out List<Vector3> path,
            out int avoidanceLevel)
        {
            path = null;
            avoidanceLevel = 0;
            float directDistance = Mathf.Max(1f, PlanarDistance(start, goal));
            float acceptableDistance = directDistance * Mathf.Max(1f, maximumAvoidanceDetour);
            List<Vector3> bestPath = null;
            float bestLength = float.PositiveInfinity;

            if (TryPlan(boundary, obstacleFootprints, obstacleClearance, start, goal, clusters, boundaryPadding,
                cellSize, sheepClearance, normalTraversalCost, intendedClusterCenter, allowApproachToIntendedCluster,
                maximumExpandedNodes, out List<Vector3> normalPath))
            {
                bestPath = normalPath;
                bestLength = GetPathLength(normalPath);
                if (bestLength <= acceptableDistance)
                {
                    path = normalPath;
                    return true;
                }
            }

            float reducedCost = Mathf.Min(Mathf.Max(0f, normalTraversalCost), Mathf.Max(0f, reducedTraversalCost));
            if (!Mathf.Approximately(reducedCost, Mathf.Max(0f, normalTraversalCost)) &&
                TryPlan(boundary, obstacleFootprints, obstacleClearance, start, goal, clusters, boundaryPadding,
                    cellSize, sheepClearance, reducedCost, intendedClusterCenter, allowApproachToIntendedCluster,
                    maximumExpandedNodes, out List<Vector3> reducedPath))
            {
                float reducedLength = GetPathLength(reducedPath);
                if (reducedLength < bestLength)
                {
                    bestPath = reducedPath;
                    bestLength = reducedLength;
                    avoidanceLevel = 1;
                }
                if (reducedLength <= acceptableDistance)
                {
                    path = reducedPath;
                    avoidanceLevel = 1;
                    return true;
                }
            }

            if (allowDirectTraversalFallback && clusters != null && clusters.Count > 0 &&
                TryPlan(boundary, obstacleFootprints, obstacleClearance, start, goal, clusters, boundaryPadding,
                    cellSize, sheepClearance, 0f, intendedClusterCenter, allowApproachToIntendedCluster,
                    maximumExpandedNodes, out List<Vector3> directPath))
            {
                path = directPath;
                avoidanceLevel = 2;
                return true;
            }

            if (bestPath == null) return false;
            path = bestPath;
            return true;
        }

        private static float GetPathLength(IList<Vector3> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                length += PlanarDistance(path[i - 1], path[i]);
            }
            return length;
        }

        public static bool ValidatePath(IList<Vector3> path, IList<Vector3> boundary, float boundaryPadding)
        {
            return ValidatePath(path, boundary, boundaryPadding, null, 0f);
        }

        public static bool ValidatePath(
            IList<Vector3> path,
            IList<Vector3> boundary,
            float boundaryPadding,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance)
        {
            if (path == null || path.Count == 0) return false;
            for (int i = 0; i < path.Count; i++)
            {
                if (!IsNavigable(path[i], boundary, boundaryPadding, obstacleFootprints, obstacleClearance)) return false;
                if (i > 0 && !IsSegmentNavigable(path[i - 1], path[i], boundary, boundaryPadding, obstacleFootprints, obstacleClearance)) return false;
            }
            return true;
        }

        public static bool IsNavigable(Vector3 point, IList<Vector3> boundary, float padding)
        {
            return IsNavigable(point, boundary, padding, null, 0f);
        }

        public static bool IsNavigable(
            Vector3 point,
            IList<Vector3> boundary,
            float padding,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance)
        {
            if (boundary == null || boundary.Count < 3) return false;
            Vector2 planar = new Vector2(point.x, point.z);
            if (!IsInside(planar, boundary)) return false;
            if (DistanceToBoundary(planar, boundary) + 0.0001f < Mathf.Max(0f, padding)) return false;
            return !IsInsideExpandedObstacle(planar, obstacleFootprints, obstacleClearance);
        }

        public static bool IsClearOfObstacles(Vector3 point, IList<List<Vector2>> obstacleFootprints, float obstacleClearance)
        {
            return !IsInsideExpandedObstacle(new Vector2(point.x, point.z), obstacleFootprints, obstacleClearance);
        }

        public static bool IsMonotonicObstacleEscape(
            Vector3 start,
            Vector3 end,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance)
        {
            if (obstacleFootprints == null || obstacleFootprints.Count == 0 ||
                IsClearOfObstacles(start, obstacleFootprints, obstacleClearance) ||
                !IsClearOfObstacles(end, obstacleFootprints, obstacleClearance)) return false;

            float distance = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / 0.2f));
            for (int obstacleIndex = 0; obstacleIndex < obstacleFootprints.Count; obstacleIndex++)
            {
                List<Vector2> footprint = obstacleFootprints[obstacleIndex];
                if (footprint == null || footprint.Count < 3) continue;
                float previous = SignedDistanceToFootprint(new Vector2(start.x, start.z), footprint);
                bool startsBlocked = previous < obstacleClearance;
                for (int sample = 1; sample <= samples; sample++)
                {
                    Vector3 point = Vector3.Lerp(start, end, sample / (float)samples);
                    float current = SignedDistanceToFootprint(new Vector2(point.x, point.z), footprint);
                    if (startsBlocked)
                    {
                        if (current + 0.0001f < previous) return false;
                    }
                    else if (current < obstacleClearance)
                    {
                        return false;
                    }
                    previous = current;
                }
            }
            return true;
        }

        public static bool TrySelectNearestValidSample(Vector3 desired, IList<Vector3> validSamples, out Vector3 corrected)
        {
            corrected = desired;
            if (validSamples == null || validSamples.Count == 0) return false;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < validSamples.Count; i++)
            {
                Vector3 sample = validSamples[i];
                float distance = PlanarDistanceSquared(sample, desired);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                corrected = sample;
            }
            corrected.y = desired.y;
            return !float.IsPositiveInfinity(bestDistance);
        }

        public static bool IsSegmentNavigable(Vector3 start, Vector3 end, IList<Vector3> boundary, float padding)
        {
            return IsSegmentNavigable(start, end, boundary, padding, null, 0f);
        }

        public static bool IsSegmentNavigable(
            Vector3 start,
            Vector3 end,
            IList<Vector3> boundary,
            float padding,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance)
        {
            float distance = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / 0.25f));
            for (int i = 0; i <= samples; i++)
            {
                if (!IsNavigable(Vector3.Lerp(start, end, i / (float)samples), boundary, padding, obstacleFootprints, obstacleClearance)) return false;
            }
            return true;
        }

        private static List<Vector3> ReconstructPath(int[] parents, int current, int width, Vector2 min, float spacing, float y)
        {
            List<Vector3> reversed = new List<Vector3>();
            while (current >= 0)
            {
                Vector2 point = GridPoint(current % width, current / width, min, spacing);
                reversed.Add(new Vector3(point.x, y, point.y));
                current = parents[current];
            }
            reversed.Reverse();
            return reversed;
        }

        private static void SimplifyPath(
            List<Vector3> path,
            IList<Vector3> boundary,
            float padding,
            IList<List<Vector2>> obstacleFootprints,
            float obstacleClearance,
            float[] penalties,
            Vector2 min,
            float spacing,
            int width,
            List<ClusterInfluence> clusterInfluences,
            float sheepClearance,
            float costWeight,
            Vector3 intendedClusterCenter,
            bool allowApproach)
        {
            if (path.Count < 3) return;
            List<Vector3> simplified = new List<Vector3> { path[0] };
            int anchor = 0;
            while (anchor < path.Count - 1)
            {
                int furthest = anchor + 1;
                for (int candidate = path.Count - 1; candidate > anchor + 1; candidate--)
                {
                    if (IsSegmentNavigable(path[anchor], path[candidate], boundary, padding, obstacleFootprints, obstacleClearance) &&
                        HasLowClusterCost(path[anchor], path[candidate], penalties, min, spacing, width, clusterInfluences, sheepClearance, costWeight, intendedClusterCenter, allowApproach))
                    {
                        furthest = candidate;
                        break;
                    }
                }
                simplified.Add(path[furthest]);
                anchor = furthest;
            }
            path.Clear();
            path.AddRange(simplified);
        }

        private static bool HasLowClusterCost(
            Vector3 start,
            Vector3 end,
            float[] penalties,
            Vector2 min,
            float spacing,
            int width,
            List<ClusterInfluence> clusterInfluences,
            float sheepClearance,
            float costWeight,
            Vector3 intendedClusterCenter,
            bool allowApproach)
        {
            float distance = Vector3.Distance(start, end);
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance / Mathf.Max(0.25f, spacing * 0.5f)));
            float threshold = allowApproach ? 2f : 1.25f;
            for (int i = 0; i <= samples; i++)
            {
                Vector3 point = Vector3.Lerp(start, end, i / (float)samples);
                float currentPenalty = ClusterPenalty(new Vector2(point.x, point.z), clusterInfluences, sheepClearance, costWeight, intendedClusterCenter, allowApproach);
                if (currentPenalty > threshold) return false;
                int x = Mathf.RoundToInt((point.x - min.x) / spacing);
                int z = Mathf.RoundToInt((point.z - min.y) / spacing);
                if (z >= 0 && z * width + x >= 0 && z * width + x < penalties.Length && penalties[z * width + x] > threshold) return false;
            }
            return true;
        }

        private static List<ClusterInfluence> BuildClusterInfluences(IList<List<Vector3>> clusters)
        {
            List<ClusterInfluence> influences = new List<ClusterInfluence>();
            if (clusters == null) return influences;
            for (int i = 0; i < clusters.Count; i++)
            {
                List<Vector3> cluster = clusters[i];
                if (cluster == null || cluster.Count == 0) continue;
                Vector2 center = Vector2.zero;
                for (int j = 0; j < cluster.Count; j++) center += new Vector2(cluster[j].x, cluster[j].z);
                center /= cluster.Count;
                float radius = 0f;
                for (int j = 0; j < cluster.Count; j++)
                {
                    radius = Mathf.Max(radius, Vector2.Distance(center, new Vector2(cluster[j].x, cluster[j].z)));
                }
                float density = Mathf.Min(2f, Mathf.Sqrt(cluster.Count) / 3f + 0.5f);
                influences.Add(new ClusterInfluence(center, radius, density));
            }
            return influences;
        }

        private static float ClusterPenalty(
            Vector2 point,
            List<ClusterInfluence> clusterInfluences,
            float sheepClearance,
            float costWeight,
            Vector3 intendedClusterCenter,
            bool allowApproach)
        {
            float total = 0f;
            for (int i = 0; i < clusterInfluences.Count; i++)
            {
                ClusterInfluence cluster = clusterInfluences[i];
                float distance = Vector2.Distance(point, cluster.center);
                float influence = cluster.radius + Mathf.Max(0f, sheepClearance) + 1f;
                if (distance >= influence) continue;
                float proximity = 1f - distance / Mathf.Max(0.1f, influence);
                bool approachingRelevantCluster = allowApproach &&
                    Vector2.Distance(cluster.center, new Vector2(intendedClusterCenter.x, intendedClusterCenter.z)) <= cluster.radius + 3f && distance >= cluster.radius;
                float reduction = approachingRelevantCluster ? 0.3f : 1f;
                total += Mathf.Min(20f, costWeight * cluster.density * proximity * proximity * reduction);
            }
            return Mathf.Min(30f, total);
        }

        private static bool IsInsideExpandedObstacle(Vector2 point, IList<List<Vector2>> obstacles, float clearance)
        {
            if (obstacles == null || obstacles.Count == 0) return false;
            float minimumDistance = Mathf.Max(0f, clearance);
            for (int i = 0; i < obstacles.Count; i++)
            {
                List<Vector2> footprint = obstacles[i];
                if (footprint == null || footprint.Count < 3) continue;
                bool inside = false;
                float nearest = float.PositiveInfinity;
                for (int j = 0, k = footprint.Count - 1; j < footprint.Count; k = j++)
                {
                    Vector2 a = footprint[j];
                    Vector2 b = footprint[k];
                    if ((a.y > point.y) != (b.y > point.y) &&
                        point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                    Vector2 edge = footprint[(j + 1) % footprint.Count] - a;
                    float denominator = edge.sqrMagnitude;
                    float t = denominator > 0.000001f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / denominator) : 0f;
                    nearest = Mathf.Min(nearest, Vector2.Distance(point, a + edge * t));
                }
                if (inside || nearest < minimumDistance) return true;
            }
            return false;
        }

        private static float SignedDistanceToFootprint(Vector2 point, IList<Vector2> footprint)
        {
            bool inside = false;
            float nearest = float.PositiveInfinity;
            for (int i = 0, j = footprint.Count - 1; i < footprint.Count; j = i++)
            {
                Vector2 a = footprint[i];
                Vector2 b = footprint[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                Vector2 edge = footprint[(i + 1) % footprint.Count] - a;
                float denominator = edge.sqrMagnitude;
                float t = denominator > 0.000001f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / denominator) : 0f;
                nearest = Mathf.Min(nearest, Vector2.Distance(point, a + edge * t));
            }
            return inside ? -nearest : nearest;
        }

        private static int ToGridIndex(Vector3 point, Vector2 min, float spacing, int width, int height)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt((point.x - min.x) / spacing), 0, width - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((point.z - min.y) / spacing), 0, height - 1);
            return z * width + x;
        }

        private static int FindNearestWalkableIndex(Vector3 point, Vector2 min, float spacing, int width, int height, bool[] walkable)
        {
            int nearest = -1;
            float bestDistance = float.PositiveInfinity;
            for (int index = 0; index < walkable.Length; index++)
            {
                if (!walkable[index]) continue;
                Vector2 gridPoint = GridPoint(index % width, index / width, min, spacing);
                float distance = (gridPoint - new Vector2(point.x, point.z)).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = index;
            }
            return nearest;
        }

        private static float PlanarDistance(Vector3 a, Vector3 b)
        {
            return Mathf.Sqrt(PlanarDistanceSquared(a, b));
        }

        private static float PlanarDistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return x * x + z * z;
        }

        private static Vector2 GridPoint(int x, int z, Vector2 min, float spacing)
        {
            return new Vector2(min.x + x * spacing, min.y + z * spacing);
        }

        private static float Heuristic(int from, int to, int width)
        {
            int dx = Mathf.Abs(from % width - to % width);
            int dz = Mathf.Abs(from / width - to / width);
            return Mathf.Max(dx, dz) + 0.41421356f * Mathf.Min(dx, dz);
        }

        private static bool IsInside(Vector2 point, IList<Vector3> boundary)
        {
            bool inside = false;
            for (int i = 0, j = boundary.Count - 1; i < boundary.Count; j = i++)
            {
                Vector2 a = new Vector2(boundary[i].x, boundary[i].z);
                Vector2 b = new Vector2(boundary[j].x, boundary[j].z);
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static float DistanceToBoundary(Vector2 point, IList<Vector3> boundary)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < boundary.Count; i++)
            {
                Vector2 a = new Vector2(boundary[i].x, boundary[i].z);
                Vector2 b = new Vector2(boundary[(i + 1) % boundary.Count].x, boundary[(i + 1) % boundary.Count].z);
                Vector2 edge = b - a;
                float denominator = edge.sqrMagnitude;
                float t = denominator > 0.000001f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / denominator) : 0f;
                best = Mathf.Min(best, Vector2.Distance(point, a + edge * t));
            }
            return best;
        }
    }
}