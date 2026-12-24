using ITF.BehaviourTree.Vabriants;
using MBT;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "Tasks/Set Character")]

    public class SetCharacter : Leaf
    {
        public CharacterReference sourceCharacter;
        public CharacterReference targetCharacter;

        public override NodeResult Execute()
        {
            targetCharacter.Value = sourceCharacter.Value;
            return NodeResult.success;
        }
    }
}
