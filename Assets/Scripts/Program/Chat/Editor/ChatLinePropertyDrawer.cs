#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomPropertyDrawer(typeof(ChatLine))]
public class ChatLinePropertyDrawer : PropertyDrawer
{
    public override VisualElement CreatePropertyGUI(SerializedProperty property)
    {
        var root = new VisualElement();

        SerializedProperty messageKind = property.FindPropertyRelative("messageKind");
        SerializedProperty speaker = property.FindPropertyRelative("speaker");
        SerializedProperty text = property.FindPropertyRelative("text");
        SerializedProperty picture = property.FindPropertyRelative("picture");
        SerializedProperty delayMode = property.FindPropertyRelative("delayMode");
        SerializedProperty manualDelay = property.FindPropertyRelative("manualDelay");
        SerializedProperty attachmentFileNode = property.FindPropertyRelative("attachmentFileNode");
        SerializedProperty attachmentProgram = property.FindPropertyRelative("attachmentProgram");

        var messageKindField = new PropertyField(messageKind, "Message Kind");
        var speakerField = new PropertyField(speaker, "Speaker");
        var textField = new PropertyField(text, "Text");
        var pictureField = new PropertyField(picture, "Picture");
        var delayModeField = new PropertyField(delayMode, "Delay");
        var autoDelayHelpBox = new HelpBox(string.Empty, HelpBoxMessageType.None);
        var manualDelayField = new PropertyField(manualDelay, "Manual Delay");
        var attachmentFileNodeField = new PropertyField(attachmentFileNode, "Attachment File Node");
        var attachmentProgramField = new PropertyField(attachmentProgram, "Legacy Attachment Program");

        root.Add(messageKindField);
        root.Add(speakerField);
        root.Add(textField);
        root.Add(pictureField);
        root.Add(delayModeField);
        root.Add(autoDelayHelpBox);
        root.Add(manualDelayField);
        root.Add(attachmentFileNodeField);
        root.Add(attachmentProgramField);

        void RefreshDelayUi()
        {
            if (UsesManualDelayOnly(ReadMessageKind()))
            {
                delayModeField.style.display = DisplayStyle.None;
                autoDelayHelpBox.style.display = DisplayStyle.None;
                manualDelayField.style.display = DisplayStyle.Flex;
                return;
            }

            ChatLineDelayMode mode = delayMode != null
                ? (ChatLineDelayMode)delayMode.enumValueIndex
                : ChatLineDelayMode.Auto;

            delayModeField.style.display = DisplayStyle.Flex;
            float calculatedDelay = ChatLine.CalculateAutoDelay(
                text != null ? text.stringValue : string.Empty,
                string.Empty,
                ReadMessageKind(),
                HasAssignedPicture() ? 1 : 0);

            autoDelayHelpBox.style.display = mode == ChatLineDelayMode.Auto ? DisplayStyle.Flex : DisplayStyle.None;
            manualDelayField.style.display = mode == ChatLineDelayMode.Manual ? DisplayStyle.Flex : DisplayStyle.None;
            autoDelayHelpBox.text = calculatedDelay > 0f
                ? $"자동 지연: {calculatedDelay:0.##}초 (텍스트 길이 비례)"
                : "자동 지연: 0초";
        }

        void RefreshAttachmentUi()
        {
            bool isFileMessage = ReadMessageKind() == ChatMessageKind.File;

            attachmentFileNodeField.style.display = isFileMessage
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            attachmentProgramField.style.display = isFileMessage
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        ChatMessageKind ReadMessageKind()
        {
            return messageKind != null
                ? (ChatMessageKind)messageKind.enumValueIndex
                : ChatMessageKind.Text;
        }

        bool HasAssignedPicture()
        {
            return picture != null && picture.objectReferenceValue != null;
        }

        static bool UsesManualDelayOnly(ChatMessageKind kind)
        {
            return kind == ChatMessageKind.Photo || kind == ChatMessageKind.File;
        }

        void RefreshUi()
        {
            ChatMessageKind kind = ReadMessageKind();
            bool isPhotoMessage = kind == ChatMessageKind.Photo;
            bool isFileMessage = kind == ChatMessageKind.File;

            textField.style.display = isPhotoMessage || isFileMessage ? DisplayStyle.None : DisplayStyle.Flex;
            pictureField.style.display = isPhotoMessage ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshDelayUi();
            RefreshAttachmentUi();
        }

        root.RegisterCallback<SerializedPropertyChangeEvent>(_ => RefreshUi());
        root.schedule.Execute(RefreshUi).ExecuteLater(0);
        return root;
    }
}
#endif
