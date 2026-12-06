using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "SO/Character/Skill/PassiveGroup")]
public class PassiveSkillGroupSO : ScriptableObject
{
    public const string ICON_KEY = "Skill_Passive";

    public string ID;
    public string Name;
    public PassiveSkillSO[] Skills;

    private void OnValidate()
    {
        if (!string.IsNullOrEmpty(ID))
            return;

        ID = this.name;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

}
