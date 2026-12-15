namespace Sapper.Presentation;

/// <summary>One thing the user asked for, already decoded from terminal bytes.</summary>
public abstract record InputEvent;

/// <summary>Arrow keys, hjkl and WASD: move the cursor by one cell.</summary>
public sealed record MoveCursorEvent(int Dx, int Dy) : InputEvent;

/// <summary>Enter/Space: reveal the cell under the cursor, or chord it if it is a revealed number.</summary>
public sealed record RevealEvent : InputEvent;

/// <summary>F: toggle the "suspected mine" mark on the cell under the cursor.</summary>
public sealed record FlagEvent : InputEvent;

/// <summary>R: abandon this board and start a fresh one with the same setup.</summary>
public sealed record RestartEvent : InputEvent;

/// <summary>Mouse report. Coordinates are 1-based terminal cells.</summary>
public sealed record PointerEvent(int Column, int Row, PointerAction Action) : InputEvent;

/// <summary>Q or Escape.</summary>
public sealed record QuitEvent : InputEvent;

public enum PointerAction
{
    /// <summary>The mouse moved (or dragged); just move the cursor there.</summary>
    Hover,

    /// <summary>Left button pressed: reveal the cell, or chord it if it is a revealed number.</summary>
    Reveal,

    /// <summary>Right button pressed.</summary>
    Flag,
}
