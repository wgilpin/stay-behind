using Godot;
using StayBehind.Core;

namespace StayBehind.PlayerInput;

public partial class CommandController
{
    public static GrenadeCursorState ResolveGrenadeCursorState(
        bool isGrenadeTargetingMode,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasHoverTarget,
        Vec3 hoverPoint)
    {
        return ResolveOrdnanceCursorState(
            OrdnanceTargetKind.Frag,
            isGrenadeTargetingMode,
            snapshot,
            selectedSoldierId,
            hasHoverTarget,
            hoverPoint);
    }

    public static GrenadeCursorState ResolveOrdnanceCursorState(
        OrdnanceTargetKind kind,
        bool isGrenadeTargetingMode,
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        bool hasHoverTarget,
        Vec3 hoverPoint)
    {
        if (!isGrenadeTargetingMode || !HasAvailableOrdnance(kind, snapshot, selectedSoldierId))
        {
            return GrenadeCursorState.Default;
        }

        return hasHoverTarget && TryResolveOrdnanceThrowCommand(kind, snapshot, selectedSoldierId, hoverPoint, out _)
            ? GrenadeCursorState.InRange
            : GrenadeCursorState.OutOfRange;
    }

    public static byte[] BuildGrenadeCursorRgba32(bool outOfRange, out int size)
    {
        size = GrenadeCursorSize;
        var rgba = new byte[size * size * 4];

        void SetPixel(int x, int y, byte r, byte g, byte b, byte a)
        {
            if ((uint)x >= (uint)GrenadeCursorSize || (uint)y >= (uint)GrenadeCursorSize)
            {
                return;
            }

            int idx = (y * GrenadeCursorSize + x) * 4;
            rgba[idx] = r;
            rgba[idx + 1] = g;
            rgba[idx + 2] = b;
            rgba[idx + 3] = a;
        }

        // Crisp 32x32 pineapple frag grenade silhouette centered around (15, 17).
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 15.0f) / 6.2f;
                float dy = (y - 17.5f) / 7.8f;
                float bodyDistSq = dx * dx + dy * dy;

                bool isBody = bodyDistSq <= 1.0f;
                bool isNeck = x >= 13 && x <= 17 && y >= 7 && y <= 10;
                bool isLever = x >= 17 && x <= 22 && y >= 7 && y <= 13 && (x - 17) <= (y - 6);
                bool isRing = (x - 12) * (x - 12) + (y - 6) * (y - 6) <= 9 &&
                              (x - 12) * (x - 12) + (y - 6) * (y - 6) >= 3;

                if (isBody || isNeck || isLever || isRing)
                {
                    bool isRim = (isBody && bodyDistSq > 0.72f) ||
                                 (isNeck && (x == 13 || x == 17 || y == 7)) ||
                                 isLever || isRing;
                    if (isRing)
                    {
                        SetPixel(x, y, 210, 214, 216, 255);
                    }
                    else if (isLever)
                    {
                        SetPixel(x, y, 64, 72, 56, 255);
                    }
                    else if (isNeck)
                    {
                        SetPixel(x, y, 92, 98, 76, 255);
                    }
                    else if (isRim)
                    {
                        SetPixel(x, y, 36, 46, 26, 255);
                    }
                    else
                    {
                        bool gridLine = (x % 3 == 0) || (y % 3 == 0);
                        bool highlight = dx < -0.15f && dy < -0.1f;
                        if (gridLine)
                        {
                            SetPixel(x, y, 52, 68, 36, 255);
                        }
                        else if (highlight)
                        {
                            SetPixel(x, y, 126, 152, 84, 255);
                        }
                        else
                        {
                            SetPixel(x, y, 86, 110, 56, 255);
                        }
                    }
                }
            }
        }

        if (outOfRange)
        {
            // Bold diagonal slash from (4, 4) to (27, 27) with dark contrast border.
            for (int y = 3; y <= 28; y++)
            {
                for (int x = 3; x <= 28; x++)
                {
                    int diff = System.Math.Abs(x - y);
                    if (diff <= 1)
                    {
                        SetPixel(x, y, 232, 48, 42, 255);
                    }
                    else if (diff == 2)
                    {
                        SetPixel(x, y, 40, 10, 10, 255);
                    }
                }
            }
        }

        return rgba;
    }

    private void ResetGrenadeCursor()
    {
        if (_appliedGrenadeCursorState == GrenadeCursorState.Default)
        {
            return;
        }

        _appliedGrenadeCursorState = GrenadeCursorState.Default;
        Input.SetCustomMouseCursor(null, Input.CursorShape.Arrow);
    }

    private ImageTexture GetOrCreateGrenadeCursorTexture(bool outOfRange)
    {
        ref ImageTexture slot = ref (outOfRange ? ref _grenadeOutOfRangeCursorTexture : ref _grenadeCursorTexture);
        if (slot != null)
        {
            return slot;
        }

        byte[] rgba = BuildGrenadeCursorRgba32(outOfRange, out int size);
        var image = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgba8, rgba);
        slot = ImageTexture.CreateFromImage(image);
        return slot;
    }
}
