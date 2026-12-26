using ITF.BehaviourTree.Vabriants;
using ITF.Entity;
using ITF.World;
using MBT;
using UnityEngine;

namespace ITF.BehaviourTree.Nodes
{
    [AddComponentMenu("")]
    [MBTNode(name = "Conditions/DetectWorkerCondition")]

    public class DetectWorkerCondition : Condition, IMonoBehaviourTreeTickListener
    {
        public float detectionInterval = .2f;
        public bool invert = false;
        public GameObjectReference host;
        public CharacterReference detectionTarget;
        Character character;
        float detectionTimer = 0;
        bool detected = false;

        public override void OnEnter()
        {
            if(character == null) character = host.Value.GetComponent<Character>();
        }

        public override bool Check()
        {
            OnBehaviourTreeTick();
            return invert ? !detected : detected;
        }

        public void OnBehaviourTreeTick()
        {
            if (detectionTimer <= Time.time - detectionInterval)
            {
                detectionTimer = Time.time;
                var target = Detect();
                if(target != null)
                {
                    detectionTarget.Value = target;
                    detected = true;
                }
                else
                {
                    detected = false;
                }
            }
        }

        Character Detect()
        {
            var characters = WorldManager.GetSubareaObjectWithin<Character>(character.transform.position, character.CurrentState.GetState(CharacterStateType.DetectionRange));
            foreach(var character in characters)
            {
                if (character != null && character is not Enemy && character.gameObject.activeSelf)
                {
                    return (Character)character;
                }
            }
            return null;
        }

        void OnDrawGizmos()
        {
            if (character != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(character.transform.position, character.CurrentState.GetState(CharacterStateType.DetectionRange));
            }
        }
    }
}
