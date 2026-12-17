using System.Collections.Generic;
using UnityEngine;

namespace AutoShepherd
{
    public static class AutoShepherdFenceGeometry
    {
        public static bool TryBuildWorldFootprint(Collider collider, List<Vector2> footprint)
        {
            if (footprint == null) return false;
            footprint.Clear();
            if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) return false;

            MeshCollider meshCollider = collider as MeshCollider;
            if (meshCollider != null && meshCollider.sharedMesh != null && meshCollider.sharedMesh.isReadable)
            {
                try
                {
                    Vector3[] vertices = meshCollider.sharedMesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 world = meshCollider.transform.TransformPoint(vertices[i]);
                        footprint.Add(new Vector2(world.x, world.z));
                    }
                }
                catch (UnityException)
                {
                    footprint.Clear();
                    AddBoundsCorners(collider.bounds, footprint);
                }
            }
            else if (meshCollider != null)
            {
                AddBoundsCorners(collider.bounds, footprint);
            }
            else if (collider is BoxCollider box)
            {
                AddBoxCorners(box, footprint);
            }
            else if (collider is SphereCollider sphere)
            {
                AddSphereRing(sphere, footprint);
            }
            else if (collider is CapsuleCollider capsule)
            {
                AddCapsuleRing(capsule, footprint);
            }
            else
            {
                AddBoundsCorners(collider.bounds, footprint);
            }

            BuildConvexHull(footprint);
            return footprint.Count >= 3;
        }

        private static void AddBoxCorners(BoxCollider box, List<Vector2> points)
        {
            Vector3 half = box.size * 0.5f;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 world = box.transform.TransformPoint(box.center + Vector3.Scale(half, new Vector3(x, y, z)));
                        points.Add(new Vector2(world.x, world.z));
                    }
                }
            }
        }

        private static void AddSphereRing(SphereCollider sphere, List<Vector2> points)
        {
            Vector3 scale = sphere.transform.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Vector3 center = sphere.transform.TransformPoint(sphere.center);
            AddCircle(center, radius, points);
        }

        private static void AddCapsuleRing(CapsuleCollider capsule, List<Vector2> points)
        {
            Transform capsuleTransform = capsule.transform;
            Vector3 scale = capsuleTransform.lossyScale;
            Vector3 axis;
            float axisScale;
            float radialScale;
            if (capsule.direction == 0)
            {
                axis = Vector3.right;
                axisScale = Mathf.Abs(scale.x);
                radialScale = Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            }
            else if (capsule.direction == 2)
            {
                axis = Vector3.forward;
                axisScale = Mathf.Abs(scale.z);
                radialScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            }
            else
            {
                axis = Vector3.up;
                axisScale = Mathf.Abs(scale.y);
                radialScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            }

            float radius = capsule.radius * radialScale;
            float segmentHalfLength = Mathf.Max(0f, capsule.height * axisScale * 0.5f - radius);
            Vector3 center = capsuleTransform.TransformPoint(capsule.center);
            Vector3 worldAxis = capsuleTransform.TransformDirection(axis).normalized * segmentHalfLength;
            AddCircle(center + worldAxis, radius, points);
            AddCircle(center - worldAxis, radius, points);
        }

        private static void AddCircle(Vector3 center, float radius, List<Vector2> points)
        {
            const int segments = 16;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points.Add(new Vector2(center.x + Mathf.Cos(angle) * radius, center.z + Mathf.Sin(angle) * radius));
            }
        }

        private static void AddBoundsCorners(Bounds bounds, List<Vector2> points)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            for (int x = 0; x <= 1; x++)
            {
                for (int y = 0; y <= 1; y++)
                {
                    for (int z = 0; z <= 1; z++)
                    {
                        Vector3 point = new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
                        points.Add(new Vector2(point.x, point.z));
                    }
                }
            }
        }

        private static void BuildConvexHull(List<Vector2> points)
        {
            points.Sort((left, right) => left.x == right.x ? left.y.CompareTo(right.y) : left.x.CompareTo(right.x));
            for (int i = points.Count - 1; i > 0; i--)
            {
                if ((points[i] - points[i - 1]).sqrMagnitude <= 0.0000001f) points.RemoveAt(i);
            }
            if (points.Count < 3) return;

            List<Vector2> hull = new List<Vector2>(points.Count * 2);
            for (int i = 0; i < points.Count; i++)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], points[i] - hull[hull.Count - 1]) <= 0f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(points[i]);
            }

            int lowerCount = hull.Count;
            for (int i = points.Count - 2; i >= 0; i--)
            {
                while (hull.Count > lowerCount && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], points[i] - hull[hull.Count - 1]) <= 0f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(points[i]);
            }
            hull.RemoveAt(hull.Count - 1);
            points.Clear();
            points.AddRange(hull);
        }

        private static float Cross(Vector2 first, Vector2 second)
        {
            return first.x * second.y - first.y * second.x;
        }
    }
}