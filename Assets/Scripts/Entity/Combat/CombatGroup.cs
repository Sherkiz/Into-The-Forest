using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using MBT;
using ITF.BehaviourTree;
using ITF.Utilities;
using System.Collections;
using ITF.World;

namespace ITF.Entity
{
    public class CombatGroup : MonoBehaviour
    {
        public int GroupID { get; private set; }
        [SerializeField] private CombatGroupProfileSO combatGroupProfileSO;
        public int GroupPriority { get => combatGroupProfileSO.priority; }
        public string Name { get => combatGroupProfileSO.groupName; }
        Dictionary<Character, CombatRoleSO> unitRoles = new Dictionary<Character, CombatRoleSO>();
        public List<Character> UnitsInGroup { get => unitRoles.Keys.ToList(); } 
        public List<Character> NewUnitsInGroup { get; private set; }
        public int CurrentNumberOfUnits { get => UnitsInGroup.Count; }
        public int TargetNumberOfUnits { get => combatGroupProfileSO.NumberOfUnits; }
        public bool IsComplete
        {
            get
            {
                MissingUnits ??= combatGroupProfileSO.neededRoles;
                return MissingUnits.Values.Sum() == 0;
            }
        }
        public bool AreAllUnitsReady
        {
            get
            {
                return CurrentNumberOfUnits >= TargetNumberOfUnits;
            }
        }
        public Dictionary<CombatRoleSO, int> MissingUnits;

        private Vector2Int centerCell;
        public Vector2Int CenterCell { get => centerCell; }
        [SerializeField] private MonoBehaviourTree behaviourTree;

        private void Awake()
        {
            MissingUnits = new Dictionary<CombatRoleSO, int>(combatGroupProfileSO.neededRoles);
            NewUnitsInGroup = new List<Character>();
            WorldManager.Map.onBuilt += OnMapBuilt;
        }
        private void OnMapBuilt(Map map)
        {
            Vector2Int candidateCell = combatGroupProfileSO.rallyRange.min + new Vector2Int(Random.Range(0, combatGroupProfileSO.rallyRange.width), Random.Range(0, combatGroupProfileSO.rallyRange.height));
            map.GetNearestEmptyCell(candidateCell, out centerCell);
        }
        public CombatRoleSO GetMissingRoleForUnitClass(UnitClass unitClass, out int count)
        {
            CombatRoleSO missingRole = null;
            count = 0;
            foreach(var role in MissingUnits.Keys)
            {
                if (role.unitClassesInRole.Contains(unitClass))
                {
                    missingRole = role;
                    count += MissingUnits[role];
                }
            }
            return missingRole;
        }
        public void SaveSlotForRole(CombatRoleSO combatRole, Character unit)
        {
            MissingUnits[combatRole] = MissingUnits[combatRole] - 1;
            unit.OnDeinited.AddListener(OnUnitDeinited);
            if (IsComplete)
            {
                Debug.Log(Name + " is complete !");
            }
        }
        public void CancelSlotSave(CombatRoleSO combatRole, Character unit)
        {
            MissingUnits[combatRole] = MissingUnits[combatRole] + 1;
            unit.OnDeinited.RemoveListener(OnUnitDeinited);
        }
        private void AddUnitToGroup(Character unit)
        {
            CombatRoleSO role = GetMissingRoleForUnitClass(unit.UnitClass, out int count);
            AddUnitToGroup(unit, role);
        }
        public void AddUnitToGroup(Character unit, CombatRoleSO combatRole)
        {
            if (!behaviourTree.gameObject.activeSelf) behaviourTree.gameObject.SetActive(true);
            unitRoles.Add(unit, combatRole);
            unit.transform.SetParent(transform, true);
            NewUnitsInGroup.Add(unit);
            //SetRallyPoint(centerCell, unit); Deprecated : now done in MBT !
        }
        private IEnumerator ResetNewUnitsAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            ResetNewUnits();
        }
        public void ResetNewUnits()
        {
            NewUnitsInGroup.Clear();
        }
        private void SetRallyPoint(Vector2Int centerCell, Character unit)
        {
            unit.SetTargetCell(centerCell, placeholder:true);
        }

        private void RemoveUnitFromGroup(Character unit) 
        {
            if (unitRoles.TryGetValue(unit, out var role))
            {
                unitRoles.Remove(unit);
                MissingUnits[role] = MissingUnits[role] + 1;
            }
            unit.OnDeinited.RemoveListener(OnUnitDeinited);
            unit.transform.SetParent(null);
            if (unitRoles.Count == 0)
            {
                behaviourTree.gameObject.SetActive(false);
            }
        }
        public Vector2Int GetCurrentCell()
        {
            //Needs to be updated
            return centerCell;
        }
        void OnUnitDeinited(Character unit)
        {
            RemoveUnitFromGroup(unit);
        }
    }
}
