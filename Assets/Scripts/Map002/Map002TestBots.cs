using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;

namespace PressurePump.MapTwo
{
    internal sealed class Map002TestBots
    {
        private sealed class Agent
        {
            public Vector3 feet, next, previousGoal;
            public string motion="idle";
            public float yaw, rethink, pauseUntil, hopAt=-10, nextHop;
        }

        private readonly Map002Stage stage;
        private readonly Vector3[] patrol;
        private readonly System.Random random;
        private readonly Dictionary<string,Agent> agents=new Dictionary<string,Agent>();
        private RoomBotMove[] current=Array.Empty<RoomBotMove>();

        public Map002TestBots(Map002Stage stage,int seed)
        {
            this.stage=stage;
            patrol=stage.PatrolCells().Select(stage.Point).ToArray();
            random=new System.Random(seed^8173);
        }

        public RoomBotMove[] Snapshot()=>current;

        public void Tick(RoomState state)
        {
            var moves=new List<RoomBotMove>(3);
            foreach(var bot in state.players ?? Array.Empty<RoomMember>())
            {
                if(bot?.bot!=true||!Map002Rules.Active(bot)||bot.down||bot.p==null) continue;
                if(string.IsNullOrEmpty(bot.id)) continue;
                Vector3 serverFeet=stage.OnFloor(Map002Rules.Vec(bot.p));
                if(!agents.TryGetValue(bot.id,out var agent)||(agent.feet-serverFeet).sqrMagnitude>25)
                {
                    Vector3 feet=serverFeet;
                    agent=new Agent{feet=feet,next=feet,yaw=bot.yaw,nextHop=Time.time+2+(float)random.NextDouble()*3};
                    agents[bot.id]=agent;
                }

                float now=Time.time;
                Step(agent,now);
                float hop=Mathf.Clamp01((now-agent.hopAt)/.48f);
                Vector3 point=agent.feet+stage.transform.up*(4*hop*(1-hop)*.65f);
                moves.Add(new RoomBotMove
                {
                    id=bot.id,p=Map002Rules.Vec(point),yaw=agent.yaw,
                    motion=hop>0&&hop<1?"jump_air":agent.motion
                });
            }
            current=moves.ToArray();
        }

        private void Step(Agent agent,float now)
        {
            if (now < agent.pauseUntil) { agent.motion = "idle"; return; }
            if (now >= agent.rethink)
            {
                var goal = RandomWaypoint(agent.feet, agent.previousGoal);
                agent.next = agent.previousGoal = goal;
                agent.rethink = now + 3.5f + (float)random.NextDouble() * 3.5f;
                agent.motion = random.Next(3) == 0 ? "run" : "walk";
            }

            Vector3 delta = agent.next - agent.feet;
            if (delta.sqrMagnitude < .04f)
            {
                agent.motion = "idle";
                agent.pauseUntil = agent.rethink = now + .2f + (float)random.NextDouble() * .65f;
                return;
            }

            float direction = Quaternion.LookRotation(delta, stage.transform.up).eulerAngles.y;
            agent.yaw = Mathf.MoveTowardsAngle(agent.yaw, direction, 420f * Time.deltaTime);
            float speed = agent.motion == "run" ? 5.1f : 3.1f;
            Vector3 target = Vector3.MoveTowards(agent.feet, agent.next, speed * Time.deltaTime);
            if (!stage.Traverse(agent.feet, target, .38f))
            {
                agent.motion = "idle";
                agent.pauseUntil = agent.rethink = now + .25f;
                return;
            }
            agent.feet = target;
            if (now >= agent.nextHop && delta.sqrMagnitude > 4f)
            {
                agent.hopAt = now;
                agent.nextHop = now + 3.5f + (float)random.NextDouble() * 4f;
            }
        }

        private Vector3 RandomWaypoint(Vector3 from, Vector3 previousGoal)
        {
            var candidates=patrol.Where(p=>(p-from).sqrMagnitude is > 4 and < 625 &&
                (p-previousGoal).sqrMagnitude > 1f).ToArray();
            int start=candidates.Length>0?random.Next(candidates.Length):0;
            for(int i=0;i<candidates.Length;i++)
            {
                Vector3 goal=candidates[(start+i)%candidates.Length];
                if(stage.Traverse(from,goal,.38f)) return goal;
            }
            int heading=random.Next(12);
            for(int i=0;i<12;i++)
            {
                Vector3 dir=Quaternion.AngleAxis((heading+i)*30,stage.transform.up)*stage.transform.forward;
                Vector3 goal=stage.OnFloor(from+dir*2.5f);
                if((goal-from).sqrMagnitude>1&&stage.Traverse(from,goal,.38f)) return goal;
            }
            return from;
        }
    }
}
