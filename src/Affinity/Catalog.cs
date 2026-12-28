namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;

    /// <param name="Id">The name in Resources/affinity.js. Saved in users' profiles, so never rename one.</param>
    public sealed record AffinityAction(String Id, String Name, String Group);

    /// <summary>Everything the plugin can do through scripting. Each entry has a function in Resources/affinity.js.</summary>
    public static class Catalog
    {
        public static readonly IReadOnlyList<AffinityAction> Dials =
        [
            new("opacity", "Layer Opacity", "Layer Dials"),
            new("blendMode", "Blend Mode", "Layer Dials"),
            new("selectLayer", "Select Layer", "Layer Dials"),
            new("strokeWidth", "Stroke Width", "Layer Dials"),
            new("moveX", "Move Horizontally", "Transform Dials"),
            new("moveY", "Move Vertically", "Transform Dials"),
            new("rotate", "Rotate", "Transform Dials"),
            new("scale", "Scale", "Transform Dials"),
            new("exposure", "Exposure", "Adjustment Dials"),
            new("brightness", "Brightness", "Adjustment Dials"),
            new("contrast", "Contrast", "Adjustment Dials"),
            new("shadows", "Shadows", "Adjustment Dials"),
            new("highlights", "Highlights", "Adjustment Dials"),
            new("temperature", "Temperature", "Adjustment Dials"),
            new("tint", "Tint", "Adjustment Dials"),
            new("vibrance", "Vibrance", "Adjustment Dials"),
            new("saturation", "Saturation", "Adjustment Dials"),
            new("hue", "Hue", "Adjustment Dials"),
            new("levelsBlack", "Levels: Black Point", "Adjustment Dials"),
            new("levelsWhite", "Levels: White Point", "Adjustment Dials"),
            new("levelsGamma", "Levels: Gamma", "Adjustment Dials"),
            new("history", "Undo / Redo", "Edit Dials"),
        ];

        /// <summary>Dials whose press does nothing, because there is no neutral value to go back to.</summary>
        public static readonly IReadOnlySet<String> DialsWithoutReset = new HashSet<String> { "selectLayer", "moveX", "moveY", "rotate", "scale", "history" };

        public static readonly IReadOnlyList<AffinityAction> Commands =
        [
            new("undo", "Undo", "Edit"),
            new("redo", "Redo", "Edit"),
            new("snapshot", "Add Snapshot", "Edit"),
            new("duplicate", "Duplicate", "Layer"),
            new("group", "Group", "Layer"),
            new("ungroup", "Ungroup", "Layer"),
            new("toggleVisible", "Show / Hide", "Layer"),
            new("toggleLock", "Lock / Unlock", "Layer"),
            new("bringForward", "Bring Forward", "Layer"),
            new("sendBackward", "Send Backward", "Layer"),
            new("mask", "Mask from Selection", "Layer"),
            new("emptyMask", "Empty Mask", "Layer"),
            new("mergeVisible", "Merge Visible", "Layer"),
            new("mergeDown", "Merge Down", "Layer"),
            new("flipHorizontal", "Flip Horizontal", "Transform"),
            new("flipVertical", "Flip Vertical", "Transform"),
            new("rotateLeft", "Rotate Left 90°", "Transform"),
            new("rotateRight", "Rotate Right 90°", "Transform"),
            new("alignLeft", "Align Left", "Align"),
            new("alignCentre", "Align Centre", "Align"),
            new("alignRight", "Align Right", "Align"),
            new("alignTop", "Align Top", "Align"),
            new("alignMiddle", "Align Middle", "Align"),
            new("alignBottom", "Align Bottom", "Align"),
            new("union", "Add Shapes", "Geometry"),
            new("subtract", "Subtract Shapes", "Geometry"),
            new("intersect", "Intersect Shapes", "Geometry"),
            new("xor", "Xor Shapes", "Geometry"),
            new("divide", "Divide Shapes", "Geometry"),
            new("convertToCurves", "Convert to Curves", "Geometry"),
            new("autoLevels", "Auto Levels", "Auto Corrections"),
            new("autoContrast", "Auto Contrast", "Auto Corrections"),
            new("autoColours", "Auto Colours", "Auto Corrections"),
            new("autoWhiteBalance", "Auto White Balance", "Auto Corrections"),
        ];
    }
}
