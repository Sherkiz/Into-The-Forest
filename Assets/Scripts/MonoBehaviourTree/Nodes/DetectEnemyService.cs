using ITF.BehaviourTree.Vabriants;
using ITF.Entity;
using ITF.World;
using MBT;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "Services/DetectEnemyService")]

    public class DetectEnemyService : Service
    {
        public bool invert = false;
        [SerializeField] private GameObjectReference host;
        [SerializeField] private CharacterReference detectionTarget;
        Character character;
        [SerializeField] private BoolReference detected;

        public override void OnEnter()
        {
            if(character == null) character = host.Value.GetComponent<Character>();
        }

        public override void Task()
        {
            var target = Detect();
            detected.Value = target != null;
            detectionTarget.Value = detected.Value ? target : null;
        }
        

        private Enemy Detect()
        {
            var enemies = WorldManager.GetSubareaObjectWithin<Enemy>(character.transform.position, character.CurrentState.GetState(CharacterStateType.DetectionRange));
            foreach(var en in enemies)
            {
                if(en != null && en.gameObject.activeSelf)
                {
                    return (Enemy) en;
                }
            }
            return null;
        }
    }
}
