public interface ISkillTarget
{
    public int TransformIndex { get; set; }
    public void TakeDamage(float value, bool ignoreDFS = true, ISkillTarget attacker = null, bool isCritical = false);
    public void ApplyEffect(EffectContext context, EffectEntry effect);
    public void ApplyStun();
    public void RemoveStun();
    public void ApplyStunResistBuff();
    public float GetAttack();
    public bool RollCritical();
    public float GetMaxHp();
    public void AddStatValue(EBonusStatType statType, float value, object source);
    public void RemoveStatValue(EBonusStatType statType, object source);
    public void Heal(float value);
    public void RestoreMpPercent(float percent);
    public void LoseHpPercent(float percent);
    public void PlayHit();
}