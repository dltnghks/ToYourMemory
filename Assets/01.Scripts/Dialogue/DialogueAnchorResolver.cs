using System.Collections.Generic;

public static class DialogueAnchorResolver
{
    private static readonly List<DialogueAnchor> anchors = new List<DialogueAnchor>();

    public static void Register(DialogueAnchor anchor)
    {
        if (anchor != null && !anchors.Contains(anchor))
        {
            anchors.Add(anchor);
        }
    }

    public static void Unregister(DialogueAnchor anchor)
    {
        anchors.Remove(anchor);
    }

    public static DialogueAnchor Resolve(DialogueAnchorDefinition definition)
    {
        if (definition == null || string.IsNullOrWhiteSpace(definition.OwnerId))
        {
            return null;
        }

        for (int i = anchors.Count - 1; i >= 0; i--)
        {
            DialogueAnchor anchor = anchors[i];
            if (anchor == null)
            {
                anchors.RemoveAt(i);
                continue;
            }

            if (anchor.IsAvailable && anchor.OwnerId == definition.OwnerId && anchor.OwnerType == definition.OwnerType)
            {
                return anchor;
            }
        }

        return null;
    }
}

