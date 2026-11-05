using System;
using System.Drawing;
using Microsoft.Ink;

namespace gInk
{
    public enum ClassroomSurface { Desktop, Dark, White, Legacy }

    public static class ClassroomPalette
    {
        private static readonly Guid ColorSlot = new Guid("febd09c3-541f-4149-8ef0-b4e0b0398cac");
        private static readonly Color[] OnDark =
        {
            Color.FromArgb(245, 248, 255), Color.FromArgb(131, 206, 255),
            Color.FromArgb(255, 162, 162), Color.FromArgb(134, 223, 187), Color.FromArgb(251, 216, 128)
        };
        private static readonly Color[] OnWhite =
        {
            Color.FromArgb(24, 38, 59), Color.FromArgb(0, 93, 159),
            Color.FromArgb(160, 47, 69), Color.FromArgb(23, 99, 69), Color.FromArgb(120, 84, 0)
        };
        private static readonly Color[] OnDesktop =
        {
            Color.Black, Color.FromArgb(30, 144, 255),
            Color.FromArgb(223, 43, 71), Color.FromArgb(21, 176, 119), Color.FromArgb(244, 174, 29)
        };

        private static readonly Color PreviousDesktopDefault = Color.FromArgb(255, 80, 100);

        private static readonly Color[] HighlightOnLight =
        {
            Color.FromArgb(255, 213, 55), Color.FromArgb(74, 187, 255),
            Color.FromArgb(255, 107, 140), Color.FromArgb(60, 208, 144), Color.FromArgb(244, 170, 40)
        };

        internal const byte HighlightTransparency = 145;

        public static Color Background(ClassroomSurface mode)
        {
            switch (mode)
            {
                case ClassroomSurface.Dark: return Color.FromArgb(20, 29, 41);
                case ClassroomSurface.White: return Color.FromArgb(250, 252, 255);
                default: return Color.Transparent;
            }
        }

        public static Color InkColor(ClassroomSurface mode, int slot, bool highlighter = false)
        {
            if (mode == ClassroomSurface.Dark)
                return OnDark[slot];
            if (highlighter)
                return HighlightOnLight[slot];
            return mode == ClassroomSurface.White ? OnWhite[slot] : OnDesktop[slot];
        }

        internal static void SetColor(DrawingAttributes attributes, ClassroomSurface mode, int slot, bool highlighter)
        {
            SetCustomColor(attributes, InkColor(mode, slot, highlighter));
            attributes.ExtendedProperties.Add(ColorSlot, slot);
        }

        internal static void SetCustomColor(DrawingAttributes attributes, Color color)
        {
            if (attributes.ExtendedProperties.Contains(ColorSlot))
                attributes.ExtendedProperties.Remove(ColorSlot);
            attributes.Color = color;
        }

        internal static void RefreshColor(DrawingAttributes attributes, ClassroomSurface mode)
        {
            if (TryGetSlot(attributes.ExtendedProperties, out int slot))
                attributes.Color = InkColor(mode, slot, attributes.Transparency == HighlightTransparency);
        }

        public static void MarkStroke(Stroke stroke) => MarkStrokeWithAttributes(stroke, stroke.DrawingAttributes);

        internal static void MarkStrokeWithAttributes(Stroke stroke, DrawingAttributes attributes)
        {
            if (!stroke.ExtendedProperties.Contains(ColorSlot) &&
                TryGetSlot(attributes.ExtendedProperties, out int slot))
                stroke.ExtendedProperties.Add(ColorSlot, slot);
        }

        public static Color DisplayColor(Stroke stroke, ClassroomSurface mode)
        {
            var attributes = stroke.DrawingAttributes;
            if (mode == ClassroomSurface.Legacy || !TryGetSlot(stroke.ExtendedProperties, out int slot))
                return attributes.Color;

            int stored = attributes.Color.ToArgb();
            if (slot == 0 && stored == PreviousDesktopDefault.ToArgb())
                return mode == ClassroomSurface.Desktop ? attributes.Color : InkColor(mode, slot);
            if (stored != OnDark[slot].ToArgb() && stored != OnWhite[slot].ToArgb() &&
                stored != OnDesktop[slot].ToArgb() && stored != HighlightOnLight[slot].ToArgb())
                return attributes.Color;

            return InkColor(mode, slot, attributes.Transparency == HighlightTransparency);
        }

        private static bool TryGetSlot(ExtendedProperties properties, out int slot)
        {
            slot = -1;
            if (properties.Contains(ColorSlot) && properties[ColorSlot].Data is int value)
                slot = value;
            return slot >= 0 && slot < OnDark.Length;
        }
    }
}
