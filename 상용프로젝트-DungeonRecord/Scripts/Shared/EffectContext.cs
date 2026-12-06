public readonly struct EffectContext
{
    public readonly ISkillTarget Caster;
    public readonly ISkillTarget Target;
    public readonly float ScalingValue;
    /// <summary>효과를 건 스킬·패시브·세트의 키. 같은 출처의 같은 효과는 중첩되지 않고 갱신된다.</summary>
    public readonly string Source;

    public EffectContext(ISkillTarget caster, ISkillTarget target, float scalingValue = 1, string source = "")
    {
        Caster = caster;
        Target = target;
        ScalingValue = scalingValue;
        Source = source;
    }
}
