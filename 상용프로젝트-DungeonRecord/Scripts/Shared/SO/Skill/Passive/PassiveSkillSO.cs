using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "SO/Character/Skill/Passive")]
public class PassiveSkillSO : ScriptableObject
{
    public EffectTriggerType TriggerType;
    public string[] EffectIDs;
    [Range(0f, 1f)] public float Chance = 1f;
    /// <summary>전투당 발동 횟수 상한. 0이면 무제한.</summary>
    public int MaxTriggerCount;

    [SerializeField] private SkillTargetCalculator m_TargetCalculator;

    public void CalculateTargets(int casterIndex, List<ISkillTarget> characters,
        List<ISkillTarget> targets, Dictionary<int, List<ISkillTarget>> targetsByPosDic)
    {
        m_TargetCalculator.Calculate(casterIndex, characters, targets, targetsByPosDic);
    }

    public string GetTypeName()
    {
        return m_TargetCalculator.GetTypeName();
    }

}
