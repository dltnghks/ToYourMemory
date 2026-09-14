# Dialogue event execution

## Status

Implemented with scene-local `DialogueEffectBinding` components.

## Current behaviour

DialogueManager resolves a line's EventId through DialogueDatabase and publishes
DialogueEventTriggeredEvent. The imported DialogueEventDefinition.Parameter value remains metadata;
it is never interpreted as an object name, component name, or global command.

FlowSystem has no current scene or prefab placement, so it is not an active runtime target for
dialogue events yet.

## Implemented model: scene-local bindings

Add a DialogueEffectBinding to an object in the scene that owns the affected object.

~~~mermaid
classDiagram
    class DialogueManager {
        PublishEvent(line, timing)
    }
    class DialogueEventTriggeredEvent {
        EventId
        DialogueId
        Timing
        SessionId
        Group
    }
    class DialogueEffectBinding {
        eventId
        receivers
        sequence
        HandleDialogueEventTriggered()
    }
    class IDialogueEffectReceiver {
        Execute(context)
    }
    class DialogueUnityEventReceiver {
        onExecuted
    }
    class EventSequenceAsset

    DialogueManager --> DialogueEventTriggeredEvent
    DialogueEventTriggeredEvent --> DialogueEffectBinding
    DialogueEffectBinding --> IDialogueEffectReceiver
    DialogueEffectBinding --> EventSequenceAsset
    DialogueUnityEventReceiver ..|> IDialogueEffectReceiver
~~~

- eventId is only the stable lookup key imported from the dialogue sheet. It is not an instruction
  or a target name.
- receivers are serialized component references to the actual scene objects. Each receiver owns
  one concrete operation, such as playing an Animator state, enabling an interaction, or granting
  an item.
- sequence is optional and runs through the core SequenceRunner after the receivers execute.
- A binding requires one or more receivers, an optional sequence, or both. It never executes an
  untyped Parameter command.
- DialogueEffectContext includes the event's timing, dialogue group, dialogue line ID, and session
  ID so a receiver can distinguish before/after-line effects and ignore stale sessions if needed.
- Several bindings may use one Event Id when the authored event intentionally needs several scene
  effects. If more than one binding starts a sequence at the same time, SequenceRunner accepts the
  first and rejects the rest because it runs one sequence at a time.

## Why this is preferable now

Scene effects need scene references. A binding component serializes those references safely,
unsubscribes when its scene unloads, and remains discoverable in the Inspector. It also does not
require turning the currently inactive FlowSystem into a global service before a scene has a
FlowDefinition.

## Authoring workflow

1. Add DialogueEffectBinding to a scene object and assign the imported Event Id.
2. Assign one or more components that implement IDialogueEffectReceiver. For simple Inspector
   callbacks, add DialogueUnityEventReceiver and configure its UnityEvent.
3. Optionally assign an EventSequenceAsset for reusable choreography.
4. Use the Inspector warning or Validate Dialogue Effect Binding context action to find missing
   Event Ids and invalid receivers.
5. Create a concrete receiver only when content needs a reusable, strongly typed operation.

## Alternative: Flow-first

Activate one FlowSystem per scene, assign its FlowDefinition, and add DialogueEvent as a Flow
trigger. This is appropriate later for branching narrative rules, but it still needs a
scene-target registry for actions such as animations and interaction toggles. It should not use
the imported Parameter string as a target.
