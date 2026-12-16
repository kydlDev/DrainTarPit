// UiKit.Roles.cs - The text size of a role, in px at the 1080p reference

using UnityEngine;

namespace KydlCore.Ui;

public static partial class UiKit
{
    /// <summary>The text size of a role, in px at the 1080p reference.</summary>
    public static int SizeOf(TextRole role)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.SizeOf(role={UiLog.Shown(role)})");
        }

        int size = SizeOfRole(role);
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(size)}");
        }

        return size;
    }

    private static int SizeOfRole(TextRole role)
    {
        int size = FontSize;
        if (role == TextRole.Section || role == TextRole.SectionMuted)
        {
            size = SectionSize;
        }
        else if (role == TextRole.Name)
        {
            size = NameSize;
        }
        else if (role == TextRole.Button)
        {
            size = ButtonSize;
        }
        else if (role == TextRole.Small || role == TextRole.SmallNote)
        {
            size = SmallSize;
        }
        else if (role == TextRole.Chip)
        {
            size = ChipSize;
        }
        else
        {
            // every other role uses the normal size
        }

        UiLog.Verbose($"UiKit.SizeOfRole({role}): returns {size}");
        return size;
    }

    /// <summary>The text colour of a role.</summary>
    public static Color ColorOf(TextRole role)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.ColorOf(role={UiLog.Shown(role)})");
        }

        Color color = ColorOfRole(role);
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(color)}");
        }

        return color;
    }

    private static Color ColorOfRole(TextRole role)
    {
        Color color = Text;
        if (role == TextRole.Name)
        {
            color = NameColor;
        }
        else if (role == TextRole.Value || role == TextRole.Section)
        {
            color = ValueColor;
        }
        else if (role == TextRole.Note || role == TextRole.SmallNote || role == TextRole.SectionMuted)
        {
            color = TextDim;
        }
        else if (role == TextRole.Good)
        {
            color = Good;
        }
        else if (role == TextRole.Bad)
        {
            color = Bad;
        }
        else
        {
            // every other role uses the normal colour
        }

        UiLog.Verbose($"UiKit.ColorOfRole({role}): returns {color}");
        return color;
    }
}
