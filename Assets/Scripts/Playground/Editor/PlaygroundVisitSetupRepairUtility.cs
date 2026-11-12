#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PlaygroundVisitSetupRepairUtility
{
    private const string MenuPath = "Tools/Darkweb/Playground/Repair Visit Setup";
    private const string ManagerObjectName = "PlaygroundRuntimeManagers";
    private const string VisitorActorSpawnRootName = "VisitorActorSpawnRoot";

    [MenuItem(MenuPath)]
    public static void RepairVisitSetup()
    {
        int changedCount = 0;

        DeliveryFrontDoorInteractable frontDoor = Object.FindFirstObjectByType<DeliveryFrontDoorInteractable>(FindObjectsInactive.Include);
        DeliveryBoxInteractable deliveryBox = Object.FindFirstObjectByType<DeliveryBoxInteractable>(FindObjectsInactive.Include);
        DeliveryPickupItemInteractable pickupPoint = Object.FindFirstObjectByType<DeliveryPickupItemInteractable>(FindObjectsInactive.Include);
        StoryReactionManager reactionManager = Object.FindFirstObjectByType<StoryReactionManager>(FindObjectsInactive.Include);
        StoryDeliveryBridge deliveryBridge = Object.FindFirstObjectByType<StoryDeliveryBridge>(FindObjectsInactive.Include);

        GameObject managerRoot = ResolveManagerRoot(reactionManager, deliveryBridge);
        DeliveryController deliveryController = Object.FindFirstObjectByType<DeliveryController>(FindObjectsInactive.Include);
        VisitorController visitorController = Object.FindFirstObjectByType<VisitorController>(FindObjectsInactive.Include);

        if (deliveryController == null)
        {
            deliveryController = Undo.AddComponent<DeliveryController>(managerRoot);
            changedCount++;
            Debug.Log($"Created {nameof(DeliveryController)} on {managerRoot.name}.", managerRoot);
        }

        if (visitorController == null)
        {
            visitorController = Undo.AddComponent<VisitorController>(managerRoot);
            changedCount++;
            Debug.Log($"Created {nameof(VisitorController)} on {managerRoot.name}.", managerRoot);
        }

        changedCount += SetObjectReferenceIfEmpty(deliveryController, "frontDoor", frontDoor);
        changedCount += SetObjectReferenceIfEmpty(deliveryController, "deliveryBox", deliveryBox);
        changedCount += SetObjectReferenceIfEmpty(deliveryController, "pickupPoint", pickupPoint);

        changedCount += SetObjectReferenceIfEmpty(visitorController, "frontDoor", frontDoor);
        changedCount += SetVisitorActorSpawnRootIfEmpty(visitorController, managerRoot, frontDoor);

        changedCount += SetObjectReferenceIfEmpty(frontDoor, "deliveryController", deliveryController);
        changedCount += SetObjectReferenceIfEmpty(frontDoor, "visitorController", visitorController);
        changedCount += SetObjectReferenceIfEmpty(deliveryBox, "deliveryController", deliveryController);
        changedCount += SetObjectReferenceIfEmpty(pickupPoint, "deliveryController", deliveryController);

        changedCount += SetObjectReferenceIfEmpty(deliveryBridge, "deliveryController", deliveryController);

        if (changedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"Repair Visit Setup completed. Applied {changedCount} change(s).");
            return;
        }

        Debug.Log("Repair Visit Setup completed. No missing references found.");
    }

    private static GameObject ResolveManagerRoot(
        StoryReactionManager reactionManager,
        StoryDeliveryBridge deliveryBridge)
    {
        if (reactionManager != null)
            return reactionManager.gameObject;

        if (deliveryBridge != null)
            return deliveryBridge.gameObject;

        GameObject existingRoot = GameObject.Find(ManagerObjectName);
        if (existingRoot != null)
            return existingRoot;

        GameObject createdRoot = new GameObject(ManagerObjectName);
        Undo.RegisterCreatedObjectUndo(createdRoot, "Create Playground Runtime Managers");
        Debug.Log($"Created {ManagerObjectName}.", createdRoot);
        return createdRoot;
    }

    private static Transform ResolveVisitorActorSpawnRoot(
        GameObject managerRoot,
        VisitorController visitorController,
        DeliveryFrontDoorInteractable frontDoor)
    {
        GameObject existing = GameObject.Find(VisitorActorSpawnRootName);
        if (existing != null)
            return existing.transform;

        Transform parent = frontDoor != null && frontDoor.transform.parent != null
            ? frontDoor.transform.parent
            : visitorController != null && visitorController.transform.parent != null
                ? visitorController.transform.parent
                : managerRoot != null ? managerRoot.transform : null;

        GameObject created = new GameObject(VisitorActorSpawnRootName);
        Undo.RegisterCreatedObjectUndo(created, "Create Visitor Actor Spawn Root");
        if (parent != null)
            created.transform.SetParent(parent, false);

        Debug.Log($"Created {VisitorActorSpawnRootName}. Move this transform to the preferred visitor spawn position.", created);
        return created.transform;
    }

    private static int SetVisitorActorSpawnRootIfEmpty(
        VisitorController visitorController,
        GameObject managerRoot,
        DeliveryFrontDoorInteractable frontDoor)
    {
        if (visitorController == null)
            return 0;

        SerializedObject serializedObject = new SerializedObject(visitorController);
        SerializedProperty property = serializedObject.FindProperty("actorSpawnRoot");
        if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            return 0;

        if (property.objectReferenceValue != null)
            return 0;

        Transform spawnRoot = ResolveVisitorActorSpawnRoot(managerRoot, visitorController, frontDoor);
        return SetObjectReferenceIfEmpty(visitorController, "actorSpawnRoot", spawnRoot);
    }

    private static int SetObjectReferenceIfEmpty(Object owner, string propertyName, Object value)
    {
        if (owner == null || value == null)
            return 0;

        SerializedObject serializedObject = new SerializedObject(owner);
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            return 0;

        if (property.objectReferenceValue != null)
            return 0;

        Undo.RecordObject(owner, $"Repair {owner.GetType().Name}");
        property.objectReferenceValue = value;
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(owner);
        PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        Debug.Log($"Assigned {propertyName} on {owner.name} -> {value.name}.", owner);
        return 1;
    }
}
#endif
