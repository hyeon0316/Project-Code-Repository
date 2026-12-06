public class DamageHandler : ITargetEffectHandler
{
    public void Execute(EffectEntry effect, EffectContext context)
    {
        float damage = context.Caster.GetAttack() * context.ScalingValue;
        bool isCritical = context.Caster.RollCritical();
        if (isCritical)
            damage *= GlobalVariable.CRIT_DAMAGE_MULTIPLIER;
        context.Target.TakeDamage(damage, false, context.Caster, isCritical);
    }
}
