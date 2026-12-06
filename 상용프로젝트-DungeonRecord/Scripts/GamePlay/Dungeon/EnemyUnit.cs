using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;


public class EnemyUnit : DungeonUnit
{
    public static AssetID AssetID = new("Assets/Prefabs/Character/Enemy.prefab");

    public override bool IsAlly { get { return false; } }

    public int ExecuteSkillIndex { get; private set; }
    public EEnemyType Type { get; private set; }
    protected override string TypeKey { get { return Type.ToString(); } }

    private int m_LastSkillIndex = -1;

    public void Init(string id, DungeonCharacterRecord record = null)
    {
        ResetState();
        m_LastSkillIndex = -1;
        SetHighLight(false);
        ID = id;
        string typeStr = id.Substring(0, id.Length - 1);
        var type = Enum.Parse<EEnemyType>(typeStr);
        var baseInfo = SODatabase.GetEnemyBaseInfo(type);
        var progress = ContentsManager.Instance.Get<DungeonContents>().DungeonProgress;
        State = new Enemy(type, progress.ScalingID, progress.ScaleMultiplier);
        Name = baseInfo.Name;
        InitPassiveSkill(baseInfo.PassiveSkillGroup);
        ApplyAlwaysPassive();
        CurHp = Mathf.RoundToInt(State.MaxHp.ResultValue);
        SetFacingRight(false);
        Animator.SetController(baseInfo.DungeonAnimator);
        InitActiveSkill(baseInfo.ActiveSkills);
        if (record != null)
        {
            CurHp = record.Hp;
            TransformIndex = record.TransformIndex;
        }
        Type = type;
    }

    /// <summary>
    /// 현재 자리에서 쓸 수 있는 스킬 중 직전에 쓴 스킬을 제외하고 고른다.
    /// 쓸 수 있는 스킬이 없으면 첫 스킬 기준으로 자리를 옮긴다.
    /// </summary>
    public virtual (List<DungeonUnit> targets, int newPosIndex) GetPatternInfo()
    {
        var skillStates = ContentsManager.Instance.Get<DungeonContents>().CurSkillTargetStates;
        var results = new List<DungeonUnit>();
        int swapIndex = -1;

        int pickedIndex = PickSkillAtCurrentPos(skillStates);
        if (pickedIndex != -1)
        {
            ExecuteSkillIndex = pickedIndex;
            m_LastSkillIndex = pickedIndex;
            foreach (var t in skillStates[pickedIndex].TargetsByPosDic[TransformIndex])
                results.Add((DungeonUnit)t);
            return (results, swapIndex);
        }

        for (int i = 0; i < skillStates.Count; i++)
        {
            if (skillStates[i].TargetsByPosDic.Count == 0) //이 스킬은 타겟이 없으면 패스
                continue;

            ExecuteSkillIndex = i;
            m_LastSkillIndex = i;
            var targetsDic = skillStates[i].TargetsByPosDic;
            var validKeys = new List<int>();
            foreach (var pair in targetsDic)
            {
                if (pair.Value.Count != 0)
                    validKeys.Add(pair.Key);
            }
            if (validKeys.Count != 0)
            {
                swapIndex = validKeys[RandomSource.Range(0, validKeys.Count)];
                foreach (var t in targetsDic[swapIndex])
                    results.Add((DungeonUnit)t);
            }
            break;
        }

        return (results, swapIndex);
    }

    private int PickSkillAtCurrentPos(List<ActiveSkillState> skillStates)
    {
        var usable = new List<int>();
        for (int i = 0; i < skillStates.Count; i++)
        {
            if (skillStates[i].TargetsByPosDic.TryGetValue(TransformIndex, out var targets) && targets.Count != 0)
                usable.Add(i);
        }

        if (usable.Count == 0)
            return -1;

        if (usable.Count > 1)
            usable.Remove(m_LastSkillIndex);

        return usable[RandomSource.Range(0, usable.Count)];
    }

    public async UniTask ExecutePattern(List<DungeonUnit> targets, ISkillCamera camera)
    {
        var skill = m_ActiveSkills[ExecuteSkillIndex].Data;
        var context = new SkillMotionContext(this, targets.Cast<ISkillVisual>().ToList(), camera);
        await skill.PlayMotion(context);
        foreach (var effectID in skill.EffectIDs)
        {
            var effect = BDatabase.GetEffect(effectID);
            if (effect == null) continue;
            foreach (var target in targets)
                EffectExecutor.Execute(effect, new EffectContext(this, target, source: skill.ID));
        }
    }

    public override void Dead()
    {
        GameEventReporter.Report(EGameEventType.KillEnemy, Type.ToString());
        base.Dead();
    }
}
