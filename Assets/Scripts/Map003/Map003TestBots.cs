using PressurePump.Player;
using System;
using System.Collections.Generic;
using PressurePump.Rooms;
using UnityEngine;

internal sealed class Map003TestBots
{
    private sealed class Agent
    {
        internal CharacterController body;
        internal Vector3[] route = Array.Empty<Vector3>();
        internal int waypoint;
        internal Vector3? previousGoal;
        internal float rethinkAt, hopAt, verticalSpeed, blockedTime;
        internal bool running;
        internal RoomBotMove pose;
    }

    private static readonly HashSet<Collider> BotBodies = new HashSet<Collider>();
    private readonly Map003 map;
    private readonly Transform root;
    private readonly System.Random random;
    private readonly Dictionary<string, Agent> agents = new Dictionary<string, Agent>();
    private readonly HashSet<string> active = new HashSet<string>();
    private readonly List<string> remove = new List<string>();
    private readonly List<RoomBotMove> poses = new List<RoomBotMove>(3);

    internal Map003TestBots(Map003 map, Transform parent, int seed)
    {
        this.map = map;
        random = new System.Random(seed ^ 8173);
        root = new GameObject("Điều khiển bot Map003").transform;
        root.SetParent(parent, false);
    }

    internal void Tick(RoomState state)
    {
        poses.Clear();
        active.Clear();
        foreach (var player in state.players ?? Array.Empty<RoomMember>())
        {
            if (player?.bot != true || player.dead || player.exited || player.down || player.p == null || string.IsNullOrEmpty(player.id))
                continue;

            active.Add(player.id);
            if (!agents.TryGetValue(player.id, out var agent))
            {
                agent = CreateAgent(player);
                agents.Add(player.id, agent);
            }
            else if ((agent.body.transform.position - RoomFlow.Vec(player.p)).sqrMagnitude > 64f)
            {
                agent.body.enabled = false;
                agent.body.transform.SetPositionAndRotation(RoomFlow.Vec(player.p), Quaternion.Euler(0f, player.yaw, 0f));
                agent.body.enabled = true;
                agent.route = Array.Empty<Vector3>();
                agent.verticalSpeed = agent.blockedTime = agent.rethinkAt = 0f;
            }
            Step(agent, player.wounded);
            poses.Add(agent.pose);
        }

        remove.Clear();
        foreach (string id in agents.Keys)
            if (!active.Contains(id)) remove.Add(id);
        foreach (string id in remove)
        {
            var body = agents[id].body;
            BotBodies.Remove(body);
            body.enabled = false;
            UnityEngine.Object.Destroy(body.gameObject);
            agents.Remove(id);
        }
    }

    internal static bool IsBotBody(Collider collider) => BotBodies.Contains(collider);

    internal RoomBotMove Preview(string id) => active.Contains(id) ? agents[id].pose : null;

    internal RoomBotMove[] Snapshot()
    {
        var snapshot = new RoomBotMove[poses.Count];
        for (int i = 0; i < snapshot.Length; i++)
        {
            var pose = poses[i];
            snapshot[i] = new RoomBotMove { id = pose.id, p = pose.p, yaw = pose.yaw, motion = pose.motion };
        }
        return snapshot;
    }

    internal void Dispose()
    {
        foreach (var agent in agents.Values) BotBodies.Remove(agent.body);
        agents.Clear();
        if (root == null) return;
        root.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(root.gameObject);
    }

    private Agent CreateAgent(RoomMember player)
    {
        var node = new GameObject(player.name ?? "Bot Map003");
        node.transform.SetParent(root, false);
        node.transform.SetPositionAndRotation(RoomFlow.Vec(player.p), Quaternion.Euler(0, player.yaw, 0));
        var body = node.AddComponent<CharacterController>();
        body.height = Mathf.Max(.85f, PlayerMovementCharaters.Current.standHeight);
        body.center = Vector3.up * (body.height * .5f);
        body.radius = .33f;
        body.stepOffset = Mathf.Min(.4f, body.height * .45f);
        body.minMoveDistance = 0f;
        BotBodies.Add(body);
        return new Agent
        {
            body = body,
            hopAt = Time.time + NextDelay(2.5f, 6f),
            pose = new RoomBotMove { id = player.id }
        };
    }

    private void Step(Agent agent, bool wounded)
    {
        var body = agent.body;
        Transform node = body.transform;
        Vector3 feet = node.position;
        float now = Time.time;
        float deltaTime = Mathf.Min(Time.deltaTime, .1f);
        if (now >= agent.rethinkAt)
        {
            Vector3 destination = map.BotDestination(feet, random, agent.previousGoal);
            agent.route = map.FindMonsterRoute(feet, destination);
            agent.previousGoal = destination;
            agent.waypoint = 0;
            agent.running = random.Next(3) == 0;
            agent.rethinkAt = now + NextDelay(7f, 13f);
        }

        Vector3 horizontal = Vector3.zero;
        while (agent.waypoint < agent.route.Length)
        {
            Vector3 delta = agent.route[agent.waypoint] - feet;
            horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (horizontal.sqrMagnitude > .16f) break;
            agent.waypoint++;
        }
        if (agent.waypoint >= agent.route.Length && agent.rethinkAt > now + 1f)
            agent.rethinkAt = now + 1f;

        float injury = wounded ? Map003PlayerCondition.InjuryMultiplier : 1f;
        float gravity = Mathf.Max(1f, PlayerMovementCharaters.Current.gravity);
        float speed = Mathf.Clamp(agent.running ? PlayerMovementCharaters.Current.runSpeed : PlayerMovementCharaters.Current.walkSpeed, 0f, 8f) * injury;
        if (body.isGrounded && agent.verticalSpeed < 0f) agent.verticalSpeed = -2f;
        if (body.isGrounded && horizontal.sqrMagnitude > 4f && now >= agent.hopAt && !map.OnMonsterStairs(feet))
        {
            agent.verticalSpeed = Mathf.Sqrt(2f * gravity * Mathf.Max(0f, PlayerMovementCharaters.Current.jumpHeight * injury));
            agent.hopAt = now + NextDelay(4f, 8f);
        }
        agent.verticalSpeed -= gravity * deltaTime;
        Vector3 move = Vector3.ClampMagnitude(horizontal, speed * deltaTime);
        if (move.sqrMagnitude > .00001f)
            node.rotation = Quaternion.RotateTowards(node.rotation, Quaternion.LookRotation(move), 420f * deltaTime);
        CollisionFlags collisions = body.Move(move + Vector3.up * (agent.verticalSpeed * deltaTime));
        if ((collisions & CollisionFlags.Above) != 0 && agent.verticalSpeed > 0f) agent.verticalSpeed = 0f;

        Vector3 moved = Vector3.ProjectOnPlane(node.position - feet, Vector3.up);
        bool walking = moved.sqrMagnitude > .00001f;
        agent.blockedTime = !walking && move.sqrMagnitude > .00001f ? agent.blockedTime + deltaTime : 0f;
        if (agent.blockedTime > .6f)
        {
            agent.rethinkAt = now;
            agent.blockedTime = 0f;
        }

        agent.pose.p = RoomFlow.Vec(node.position);
        agent.pose.yaw = node.eulerAngles.y;
        agent.pose.motion = !body.isGrounded ? "jump_air" : walking ? (agent.running ? "run" : "walk") : "idle";
    }

    private float NextDelay(float minimum, float maximum) =>
        minimum + (float)random.NextDouble() * (maximum - minimum);
}

public partial class Map003
{
    internal Vector3 BotDestination(Vector3 from, System.Random random, Vector3? previousGoal = null)
    {
        chaseGrid ??= CreateFloorGrid();
        Vector3Int start = ChaseCell(from);
        var choices = new List<Vector3>();
        for (int x = start.x - 2; x <= start.x + 2; x++)
        for (int z = start.y - 2; z <= start.y + 2; z++)
        {
            if (x == start.x && z == start.y) continue;
            var cell = new Vector2Int(x, z);
            if (!HasFloor(chaseGrid, start.z, cell)) continue;
            Vector3 point = generatedRoot.TransformPoint(Point(start.z, cell));
            if (IsReservedItemPosition(point) ||
                previousGoal.HasValue && (point - previousGoal.Value).sqrMagnitude < 1f) continue;
            choices.Add(point);
        }
        return choices.Count > 0 ? choices[random.Next(choices.Count)] : from;
    }
}
