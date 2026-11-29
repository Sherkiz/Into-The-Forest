using ITF.Entity;
using ITF.World;
using ITF.WorldObjects;
using MBT;
using ITF.Utilities;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "ITF/FindSpawner")]
    public class FindSpawner : Leaf
    {
        public GameObjectReference host;
        [SerializeField] private float searchTime;
        public Vector2Reference targetCell;

        CombatGroup group;
        SpawnerMapObject[] spawners;
        private SpawnerMapObject spawner;
        private float remainingSearchTime;
        private float lastSearchTime;
        private float searchTimeInterval = 0.2f;
        public override void OnEnter()
        {
            if (group == null) group = host.Value.GetComponent<CombatGroup>();
            spawners = WorldManager.Map.GetMapObjects<SpawnerMapObject>();
            remainingSearchTime = searchTime;
            lastSearchTime = 0f;
        }
        public override NodeResult Execute()
        {
            if (spawners.Length == 0) return NodeResult.failure;
            remainingSearchTime -= Time.deltaTime;
            if (remainingSearchTime < 0f) 
            {
                return NodeResult.failure;
            }
            if ((Time.time - lastSearchTime) > searchTimeInterval)
            {
                spawners = WorldManager.Map.GetMapObjects<SpawnerMapObject>();
                // Use a path instead ?
                spawner = spawners.MinBy(sp => (sp.EntrancePosition - group.GetCurrentCell()).magnitude);
                targetCell.Value = spawner.EntrancePosition;
            }
            return NodeResult.running;
        }
    }

}