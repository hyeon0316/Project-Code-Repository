using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public abstract class Actor : MonoBehaviour, TownContents.IInteractable
{
    public ActorSO Data => m_Data;

    [SerializeField] protected string m_ActorID;
    [SerializeField] protected Renderer m_Renderer;

    protected ActorSO m_Data;
    protected ActorHUD m_HUD;
    protected Animator m_Animator;

    private TalkActorStep m_CurTalkStep;
    private Vector3? m_OverHeadOffset;

    protected virtual void Awake()
    {
        m_Animator = this.GetComponent<Animator>();
        if (!string.IsNullOrEmpty(m_ActorID))
            Init(m_ActorID);
    }

    public void Init(string actorID)
    {
        m_ActorID = actorID;
        m_Data = SODatabase.GetActor(actorID);
        if (m_Data.Animator != null)
        {
            m_Animator.runtimeAnimatorController = m_Data.Animator;
        }
    }

    public void SetAppearance(Sprite sprite, RuntimeAnimatorController animator)
    {
        if (m_Renderer is SpriteRenderer spriteRenderer)
            spriteRenderer.sprite = sprite;
        m_Animator.runtimeAnimatorController = animator;
        m_OverHeadOffset = null;
    }

    private void OnEnable()
    {
        ContentsManager.Instance.Get<QuestContents>().OnQuestStateChanged += UpdateQuestIcon;
        ContentsManager.Instance.Get<QuestContents>().OnQuestStateChanged += UpdateGuideTarget;
    }

    protected virtual void Start()
    {
        m_HUD = AddressableBundleManager.Instance
            .AssetInstantiate<ActorHUD>(ActorHUD.AssetID, UIManager.Instance.HudLayer);
        m_HUD.Init(m_Data.Name, GetOverHeadPos);
        UpdateQuestIcon();
        UpdateGuideTarget();
    }

    private void OnDisable()
    {
        ContentsManager.Instance.Get<QuestContents>().OnQuestStateChanged -= UpdateQuestIcon;
        ContentsManager.Instance.Get<QuestContents>().OnQuestStateChanged -= UpdateGuideTarget;
        QuestGuide.Apply(false, GetOverHeadPos);
    }

    private void OnDestroy()
    {
        if (m_HUD != null)
        {
            Destroy(m_HUD.gameObject);
            m_HUD = null;
        }
    }

    public Vector3 GetOverHeadPos()
    {
        if (m_Renderer is SpriteRenderer spriteRenderer && spriteRenderer.sprite != null)
        {
            if (m_OverHeadOffset == null)
                m_OverHeadOffset = CharacterPositionUtil.GetOverHeadOffset(spriteRenderer);
            return CharacterPositionUtil.ToOverHeadPos(spriteRenderer, m_OverHeadOffset.Value);
        }
        return CharacterPositionUtil.GetOverHeadPos(m_Renderer);
    }

    public virtual void SetDialogue()
    {
        m_CurTalkStep = ContentsManager.Instance.Get<QuestContents>().GetTalkStep(m_Data.ID);
        m_HUD.SetHidden(true);
        ContentsManager.Instance.Get<TownContents>().
            Send(new TownContentsPararm(TownContentsPararm.EType.StartDialogue, this.transform));
        CheckCanStartQuest();
    }

    public virtual void ClearDialgoue()
    {
        CheckTalkStep();
        ContentsManager.Instance.Get<TownContents>().
            Send(new TownContentsPararm(TownContentsPararm.EType.FinishDialogue));
        m_HUD.SetHidden(false);
        UpdateQuestIcon();
    }

    private void UpdateQuestIcon()
    {
        var contents = ContentsManager.Instance.Get<QuestContents>();

        // InProgress > CanStart 순으로 체크 (Hidden 제외)
        var step = contents.GetTalkStep(m_Data.ID);
        if (step != null)
        {
            var quest = step.GetQuest();
            if (quest.Info.Type != EQuestType.Hidden)
            {
                m_HUD.UpdateQuestIcon(quest.Info.Type, quest.State);
                return;
            }
        }

        var canStart = contents.GetCanStartQuests(m_Data.ID);
        foreach (var q in canStart)
        {
            if (q.Info.Type == EQuestType.Hidden)
                continue;
            m_HUD.UpdateQuestIcon(q.Info.Type, q.State);
            return;
        }

        m_HUD.HideQuestIcon();
    }

    private void UpdateGuideTarget()
    {
        var target = QuestGuide.Resolve();
        QuestGuide.Apply(target.Type == QuestGuide.ETargetType.Actor && target.ID == m_ActorID, GetOverHeadPos);
    }

    public DialogueGraph GetDialogue()
    {
        return m_CurTalkStep != null ? m_CurTalkStep.GetDialogue() : m_Data.DefaultDialogue;
    }

    public void SetHighlight(bool highlight)
    {
        if (m_HUD != null)
            m_HUD.SetNameFocus(highlight);
    }

    private void CheckCanStartQuest()
    {
        var contents = ContentsManager.Instance.Get<QuestContents>();
        if (contents.GetCurProgressTalkSteps(m_Data.ID).Count != 0)
            return;

        var quests = ContentsManager.Instance.Get<QuestContents>().GetCanStartQuests(m_Data.ID);
        var dynamicOptions = new List<DialogueNodeOption>();
        foreach (var quest in quests)
        {
            var id = quest.Info.ID;
            var acceptDialogue = quest.Info.AcceptInfo.Dialogue;

            dynamicOptions.Add(new DialogueNodeOption(quest.Info.TitleName,
                () =>
                {
                    ContentsManager.Instance.Get<QuestContents>().StartQuest(id);
                    DialogueManager.Instance.SetGraph(acceptDialogue);
                    DialogueManager.Instance.ContinueDialogue();
                },
                EDialogueOptionType.Quest));
        }
        DialogueManager.Instance.RegisterDynamicOptions(dynamicOptions);

    }

    private void CheckTalkStep()
    {
        if (m_CurTalkStep == null)
            return;

        GameEventReporter.Report(EGameEventType.TalkQuestStep, m_CurTalkStep.StepID);
        m_CurTalkStep = null;
    }


    public void Interact()
    {
        SetDialogue();
        DialogueManager.Instance.AddFinishedEvent(() => ClearDialgoue());
        DialogueManager.Instance.StartDialogue(this).Forget();
    }
}
