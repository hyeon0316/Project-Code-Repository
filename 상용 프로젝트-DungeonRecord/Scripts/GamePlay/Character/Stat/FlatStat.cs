using System;
using System.Collections.Generic;
using UnityEngine;

public class FlatStat : Stat
{
    /// <summary>
    /// CaculateOrder 오름차순을 유지하는 위치에 삽입한다.
    /// 같은 order끼리는 추가된 순서를 지켜야 FixedPercent 곱 순서가 흔들리지 않는다.
    /// </summary>
    protected override void InsertModifier(StatModifier mod)
    {
        int index = m_StatModifiers.Count;
        while (index > 0 && m_StatModifiers[index - 1].CaculateOrder > mod.CaculateOrder)
            index--;

        m_StatModifiers.Insert(index, mod);
    }

    protected override float CaculateValue()
    {
        return Mathf.RoundToInt(Caculate(null));
    }

    protected override float CaculateValueRaw()
    {
        return Caculate(null);
    }

    protected override float CaculateValueWithout(Predicate<StatModifier> exclude)
    {
        return Caculate(exclude);
    }

    private float Caculate(Predicate<StatModifier> exclude)
    {
        float resultValue = m_BaseValue;
        float percentAddSum = 0;

        for (int i = 0; i < m_StatModifiers.Count; i++)
        {
            var mod = m_StatModifiers[i];
            if (exclude != null && exclude(mod))
                continue;

            //연속된 Percent는 합산해 두었다가 구간이 끝날 때 한 번에 곱한다.
            if (mod.Type == EStatValueType.Percent)
            {
                percentAddSum += mod.Value;
                continue;
            }

            if (percentAddSum != 0)
            {
                resultValue *= (1 + percentAddSum);
                percentAddSum = 0;
            }

            if (mod.Type == EStatValueType.Flat || mod.Type == EStatValueType.FixedFlat)
            {
                resultValue += mod.Value;
            }
            else if (mod.Type == EStatValueType.FixedPercent)
            {
                resultValue *= mod.Value;
            }
        }

        if (percentAddSum != 0)
            resultValue *= (1 + percentAddSum);

        return resultValue;
    }
}
