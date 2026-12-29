using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

/// <summary>
/// One story line as one row: the speaker (empty for narration) and the text, both editable in place, so a
/// whole chapter can be read and written without opening each line.
/// </summary>
[CustomPropertyDrawer(typeof(StoryLineEntry))]
public sealed class StoryLineEntryDrawer : PropertyDrawer
{
    public override VisualElement CreatePropertyGUI(SerializedProperty property)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.marginBottom = 2;

        var speaker = new TextField { bindingPath = "speaker", tooltip = "話す人（空ならナレーション）" };
        speaker.textEdition.placeholder = "ナレーション";
        speaker.style.width = 90;
        speaker.style.flexShrink = 0;
        var text = new TextField { bindingPath = "text", multiline = true, tooltip = "文章" };
        text.style.flexGrow = 1;
        text.style.flexShrink = 1;
        text.style.whiteSpace = WhiteSpace.Normal;

        row.Add(speaker);
        row.Add(text);
        return row;
    }
}
