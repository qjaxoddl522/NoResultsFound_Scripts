#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

internal static class ChatSingleConversationPrefabMigration
{
    private const string ChatPrefabPath = "Assets/Prefabs/Program/ProgramChat.prefab";

    [InitializeOnLoadMethod]
    private static void QueueMigration()
    {
        EditorApplication.update += Migrate;
    }

    private static void Migrate()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        EditorApplication.update -= Migrate;

        GameObject root = PrefabUtility.LoadPrefabContents(ChatPrefabPath);
        if (root == null)
            return;

        bool changed = false;
        try
        {
            Transform chatList = FindDescendant(root.transform, "ChatList");
            if (chatList != null)
            {
                Object.DestroyImmediate(chatList.gameObject);
                changed = true;
            }

            ChatAddFriendPanelController addFriendPanel =
                root.GetComponentInChildren<ChatAddFriendPanelController>(true);
            if (addFriendPanel != null)
            {
                Object.DestroyImmediate(addFriendPanel.gameObject);
                changed = true;
            }

            Transform backButton = FindDescendant(root.transform, "BackButton");
            if (backButton != null)
            {
                Object.DestroyImmediate(backButton.gameObject);
                changed = true;
            }

            Transform chatIn = FindDescendant(root.transform, "ChatIn");
            if (chatIn != null && !chatIn.gameObject.activeSelf)
            {
                chatIn.gameObject.SetActive(true);
                changed = true;
            }

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, ChatPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindDescendant(root.GetChild(i), objectName);
            if (result != null)
                return result;
        }

        return null;
    }
}
#endif
