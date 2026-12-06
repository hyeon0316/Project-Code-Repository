public class StunHandler : IStatusEffectHandler
{
    public void OnApply(EffectInstance instance)
    {
        instance.Context.Target.ApplyStun();
    }
    public void OnRemove(EffectInstance instance)
    {
        instance.Context.Target.RemoveStun();
        instance.Context.Target.ApplyStunResistBuff();
    }
}
