using System;
using System.Collections.Generic;
using Pathfinding;
using UnityEngine;

namespace Game.Performance
{
    // 从玩家所在格反向展开一次，记录每格沿可通行边走向目标的下一格。
    internal sealed class SharedEnemyPaths
    {
        private static readonly int[] ReverseDirection = { 2, 3, 0, 1, 6, 7, 4, 5 };
        private readonly GridGraph grid;
        private readonly int[] next;
        private readonly int[] queue;
        private readonly List<Vector3> waypoints = new(32);
        private readonly List<GraphNode> endpoints = new(2);

        private int goal = -1;
        private float nextBuildAt;
        public int Version { get; private set; }

        public SharedEnemyPaths(GridGraph grid)
        {
            this.grid = grid;
            next = new int[grid.nodes.Length];
            queue = new int[next.Length];
        }

        public bool Refresh(Vector2 playerPosition, out double seconds)
        {
            seconds = 0;
            if (Time.time < nextBuildAt)
                return false;

            var node = AstarPath.active.GetNearest(playerPosition, NNConstraint.Default).node as GridNode;
            if (node == null || node.NodeInGridIndex == goal)
                return false;

            double started = Time.realtimeSinceStartupAsDouble;
            goal = node.NodeInGridIndex;
            Array.Fill(next, -1);
            next[goal] = goal;
            queue[0] = goal;
            int end = 1;

            // Arena 是静态 GridGraph。沿插件的连接遍历，沿用禁切墙角设置。
            for (int i = 0; i < end; i++)
            {
                int current = queue[i];
                GridNode currentNode = grid.nodes[current];
                for (int dir = 0; dir < ReverseDirection.Length; dir++)
                {
                    var neighbor = currentNode.GetNeighbourAlongDirection(dir) as GridNode;
                    if (neighbor == null || !neighbor.HasConnectionInDirection(ReverseDirection[dir]))
                        continue;

                    int index = neighbor.NodeInGridIndex;
                    if (next[index] != -1)
                        continue;

                    next[index] = current;
                    queue[end++] = index;
                }
            }

            Version++;
            nextBuildAt = Time.time + 0.35f;
            seconds = Time.realtimeSinceStartupAsDouble - started;
            return true;
        }

        public ABPath Trace(Vector2 enemyPosition)
        {
            var start = AstarPath.active.GetNearest(enemyPosition, NNConstraint.Default).node as GridNode;
            if (start == null || goal < 0 || next[start.NodeInGridIndex] < 0)
                return null;

            waypoints.Clear();
            endpoints.Clear();
            int current = start.NodeInGridIndex;
            int previousOffset = 0;
            waypoints.Add(enemyPosition);
            waypoints.Add((Vector3)start.position);

            // 直线段只保留末端，交给原 AIPath 处理转向、移动和刚体。
            while (current != goal)
            {
                int following = next[current];
                int offset = following - current;
                if (previousOffset != 0 && offset != previousOffset)
                    waypoints.Add((Vector3)grid.nodes[current].position);

                previousOffset = offset;
                current = following;
            }

            if (current != start.NodeInGridIndex)
                waypoints.Add((Vector3)grid.nodes[current].position);

            endpoints.Add(start);
            endpoints.Add(grid.nodes[goal]);
            return ABPath.FakePath(waypoints, endpoints);
        }
    }
}
