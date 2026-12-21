using ITF.BehaviourTree.Vabriants;
using ITF.Entity;
using ITF.Utilities;
using ITF.World;
using ITF.WorldObjects;
using MBT;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "ITF/Engage Combat")]
    public class EngageCombat : Leaf
    {
        [SerializeField] private GameObjectReference host;
        [SerializeField] private CharacterReference enemy;

        CombatGroup group;
        public override NodeResult Execute()
        {
            return NodeResult.success;
        }
    }

}