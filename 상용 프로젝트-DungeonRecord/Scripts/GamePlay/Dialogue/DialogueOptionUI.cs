using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DialogueOptionUI : ItemBehaviour
{
    public static AssetID AssetID = new("Prefabs/UI/DialogueOption");
    [SerializeField] private Image m_IconImage;
    [SerializeField] private Text m_Text;

    private Action m_Callback;

    public void Set(Action callback, string sentence, EDialogueOptionType type)
    {
        m_Callback = callback;
        m_Text.text = sentence;
        m_IconImage.sprite = SpriteAtlasLoader.GetDefaultIcon($"Dialogue{type}");
    }

    public void OnClickEvent_Callback()
    {
        m_Callback?.Invoke();
    }
}
