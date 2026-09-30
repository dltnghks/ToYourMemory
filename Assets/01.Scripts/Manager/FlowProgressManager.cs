using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlowProgressManager : MonoBehaviour
{
    private readonly Dictionary<FlowDefinition, HashSet<string>> executedRules =
        new Dictionary<FlowDefinition, HashSet<string>>();
    private readonly Dictionary<FlowDefinition, Dictionary<FlowFlagKey, bool>> flags =
        new Dictionary<FlowDefinition, Dictionary<FlowFlagKey, bool>>();

    public bool WasExecuted(FlowDefinition definition, string ruleId)
    {
        return definition != null && !string.IsNullOrWhiteSpace(ruleId) &&
            executedRules.TryGetValue(definition, out HashSet<string> ruleIds) &&
            ruleIds.Contains(ruleId);
    }

    public void MarkExecuted(FlowDefinition definition, string ruleId)
    {
        if (definition == null || string.IsNullOrWhiteSpace(ruleId))
        {
            return;
        }

        if (!executedRules.TryGetValue(definition, out HashSet<string> ruleIds))
        {
            ruleIds = new HashSet<string>();
            executedRules.Add(definition, ruleIds);
        }

        ruleIds.Add(ruleId);
    }

    public bool GetFlag(FlowDefinition definition, FlowFlagKey flagKey)
    {
        return definition != null && flagKey != null &&
            flags.TryGetValue(definition, out Dictionary<FlowFlagKey, bool> values) &&
            values.TryGetValue(flagKey, out bool value) && value;
    }

    public void SetFlag(FlowDefinition definition, FlowFlagKey flagKey, bool value)
    {
        if (definition == null || flagKey == null)
        {
            return;
        }

        if (!flags.TryGetValue(definition, out Dictionary<FlowFlagKey, bool> values))
        {
            values = new Dictionary<FlowFlagKey, bool>();
            flags.Add(definition, values);
        }

        values[flagKey] = value;
    }

    public void ClearAll()
    {
        executedRules.Clear();
        flags.Clear();
    }
}
