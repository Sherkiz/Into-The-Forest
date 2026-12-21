using ITF.Entity;
using ITF.Utilities;
using ITF.World;
using MBT;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "ITF/Assemble")]
    public class Assemble : Leaf
    {
        public GameObjectReference host;
        public Vector2Reference rallyCell;

        CombatGroup group;
        private Vector3 targetWorldPosition;
        public override void OnEnter()
        {
            if(group == null) group = host.Value.GetComponent<CombatGroup>();
            if (rallyCell.Value == Vector2.zero) rallyCell.Value = group.CenterCell;
            foreach (Character character in group.UnitsInGroup)
            {
                character.SetTargetCell(rallyCell.Value.ToVector2Int(), placeholder: true); 
                character.TryGetComponentInReferences<Blackboard>(GlobalConstants.BLACKBOARD, out var blackboard);
                blackboard.SetValue<BoolVariable, bool>(GlobalConstants.RESTING, false);
            }
            targetWorldPosition = WorldManager.Map.PathfindingTilemap.GetCellCenterWorld((Vector3Int)rallyCell.Value.ToVector2Int());
            Debug.Log(group.Name + ":" + targetWorldPosition.ToString());
        }

        public override NodeResult Execute()
        {
            foreach (Character character in group.NewUnitsInGroup)
            {
                character.SetTargetCell(rallyCell.Value.ToVector2Int(), placeholder: true);
                character.TryGetComponentInReferences<Blackboard>(GlobalConstants.BLACKBOARD, out var blackboard);
                blackboard.SetValue<BoolVariable, bool>(GlobalConstants.RESTING, false);
            }
            if (group.NewUnitsInGroup.Count > 0) group.ResetNewUnits(); // Should not be done here --> to update !!
            if (!group.AreAllUnitsReady) return NodeResult.From(Status.Running);
            foreach (Character character in group.UnitsInGroup)
            {
                if (Vector3.Distance(character.transform.position, targetWorldPosition) > 0.02f)
                {
                    Debug.Log(character.transform.position);
                    return NodeResult.From(Status.Running);
                }
            }
            return NodeResult.From(Status.Success);
        }
    }

}