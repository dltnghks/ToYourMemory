using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Dialogue Event", fileName = "DialogueEvent")]
public sealed class DialogueEventDefinition : ScriptableObject
{
    [SerializeField] private string eventId;
    [SerializeField] private DialogueEventType eventType;
    [SerializeField] private ItemDefinition itemDefinition;
    [SerializeField] private TutorialDefinition tutorialDefinition;
    [SerializeField] private string parameter;
    [TextArea, SerializeField] private string description;
    [TextArea, SerializeField] private string note;

    public string EventId => eventId;
    public DialogueEventType EventType => eventType;
    public ItemDefinition ItemDefinition => itemDefinition;
    public TutorialDefinition TutorialDefinition => tutorialDefinition;
    public string Parameter => parameter;
    public string Description => description;
    public string Note => note;

    public void ReplaceData(
        string id,
        DialogueEventType type,
        ItemDefinition item,
        TutorialDefinition tutorial,
        string eventParameter,
        string eventDescription,
        string eventNote)
    {
        eventId = id;
        eventType = type;
        itemDefinition = item;
        tutorialDefinition = tutorial;
        parameter = eventParameter;
        description = eventDescription;
        note = eventNote;
    }
}
