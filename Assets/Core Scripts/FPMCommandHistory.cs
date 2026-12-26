// FPMCommandHistory.cs  v1.1
// Undo/Redo stack for the Floorplan Maker.
// Implements a simple Command Pattern with a capped history.
// NEW: FPMSplitEraseCommand — erases a wall by splitting it around the erase circle,
//      keeping the surviving left / right segments. Fully undo/redo-able.

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Interface all undoable Floorplan Maker actions must implement.
/// </summary>
public interface IFPMCommand
{
    void Execute();
    void Undo();
}

/// <summary>
/// Manages a linear undo/redo history of IFPMCommand objects.
/// Max capacity: 50 steps (oldest are dropped).
/// </summary>
public class FPMCommandHistory
{
    private const int MAX_HISTORY = 50;

    private List<IFPMCommand> _history = new List<IFPMCommand>();
    private int _cursor = -1;

    public void Execute(IFPMCommand cmd)
    {
        if (_cursor < _history.Count - 1)
            _history.RemoveRange(_cursor + 1, _history.Count - _cursor - 1);

        if (_history.Count >= MAX_HISTORY)
        {
            _history.RemoveAt(0);
            _cursor = Mathf.Max(_cursor - 1, -1);
        }

        cmd.Execute();
        _history.Add(cmd);
        _cursor = _history.Count - 1;
    }

    public void Undo()
    {
        if (_cursor < 0) { Debug.Log("[FPMCommandHistory] Nothing to undo."); return; }
        _history[_cursor].Undo();
        _cursor--;
    }

    public void Redo()
    {
        if (_cursor >= _history.Count - 1) { Debug.Log("[FPMCommandHistory] Nothing to redo."); return; }
        _cursor++;
        _history[_cursor].Execute();
    }

    public bool CanUndo => _cursor >= 0;
    public bool CanRedo => _cursor < _history.Count - 1;
    public void Clear() { _history.Clear(); _cursor = -1; }
}

// ── Command: Draw a wall ──────────────────────────────────────────────────────
public class FPMDrawWallCommand : IFPMCommand
{
    private FloorplanMakerManager _mgr;
    private FPMWallElement        _wall;
    private Vector2               _p1, _p2;
    private string                _wallType;

    public FPMDrawWallCommand(FloorplanMakerManager mgr, FPMWallElement wall, Vector2 p1, Vector2 p2, string wallType)
    {
        _mgr = mgr; _wall = wall; _p1 = p1; _p2 = p2; _wallType = wallType;
    }

    public void Execute()
    {
        if (_wall != null) return; // first call: wall already spawned by FPMLineDrawer
        if (_mgr.lineContainer == null) return;
        var go = new GameObject("FPMWall_" + _wallType);
        go.transform.SetParent(_mgr.lineContainer, false);
        _wall = go.AddComponent<FPMWallElement>();
        _wall.Init(_p1, _p2, _wallType, _mgr);
        _mgr.RegisterWall(_wall);
    }

    public void Undo()
    {
        if (_wall != null) _mgr.RemoveWall(_wall);
        _wall = null;
    }
}

// ── Command: Erase a whole wall (used by the Delete button in info panel) ─────
public class FPMEraseWallCommand : IFPMCommand
{
    private FloorplanMakerManager _mgr;
    private FPMWallElement        _wall;
    private Vector2               _p1, _p2;
    private string                _wallType;

    public FPMEraseWallCommand(FloorplanMakerManager mgr, FPMWallElement wall)
    {
        _mgr = mgr; _wall = wall;
        _p1 = wall.P1; _p2 = wall.P2; _wallType = wall.WallType;
    }

    public void Execute()
    {
        if (_wall != null) _mgr.RemoveWall(_wall);
        _wall = null;
    }

    public void Undo()
    {
        if (_mgr.lineContainer == null) return;
        var go = new GameObject("FPMWall_" + _wallType);
        go.transform.SetParent(_mgr.lineContainer, false);
        _wall = go.AddComponent<FPMWallElement>();
        _wall.Init(_p1, _p2, _wallType, _mgr);
        _mgr.RegisterWall(_wall);
    }
}

// ── Command: Split-erase — removes the portion of a wall inside the erase   ──
//            circle and keeps the surviving left / right pieces.              ──
//            Matches the behaviour of LineDrawer's EraseAtPoint.              ──
public class FPMSplitEraseCommand : IFPMCommand
{
    private FloorplanMakerManager          _mgr;

    // Original wall data (always kept so we can undo)
    private FPMWallElement                 _originalWall; // null after Execute, valid after Undo
    private readonly Vector2               _origP1, _origP2;
    private readonly string                _origType;

    // Surviving segments — (p1, p2) are fixed; wall ref set after Execute, cleared after Undo
    private readonly List<(Vector2 p1, Vector2 p2)>  _segData;
    private readonly List<FPMWallElement>             _spawnedWalls = new List<FPMWallElement>();

    /// <param name="wall">The wall being erased — must still exist at construction time.</param>
    /// <param name="survivingSegments">0-2 segments (p1,p2) that survive the erase circle.</param>
    public FPMSplitEraseCommand(FloorplanMakerManager mgr, FPMWallElement wall,
                                List<(Vector2 p1, Vector2 p2)> survivingSegments)
    {
        _mgr          = mgr;
        _originalWall = wall;
        _origP1       = wall.P1;
        _origP2       = wall.P2;
        _origType     = wall.WallType;
        _segData      = survivingSegments;
    }

    // Execute / Redo: remove original, spawn survivors
    public void Execute()
    {
        // Remove original (may be null on Redo if it came from Undo's re-spawn;
        // in that case _originalWall is the freshly re-spawned version)
        if (_originalWall != null)
            _mgr.RemoveWall(_originalWall);
        _originalWall = null;

        _spawnedWalls.Clear();
        foreach (var (p1, p2) in _segData)
        {
            if (Vector2.Distance(p1, p2) < 8f) continue; // skip tiny stubs
            var go = new GameObject("FPMWall_" + _origType);
            go.transform.SetParent(_mgr.lineContainer, false);
            var w = go.AddComponent<FPMWallElement>();
            w.Init(p1, p2, _origType, _mgr);
            _mgr.RegisterWall(w);
            _spawnedWalls.Add(w);
        }
    }

    // Undo: remove survivors, re-spawn original
    public void Undo()
    {
        foreach (var w in _spawnedWalls)
            if (w) _mgr.RemoveWall(w);
        _spawnedWalls.Clear();

        if (_mgr.lineContainer == null) return;
        var go = new GameObject("FPMWall_" + _origType);
        go.transform.SetParent(_mgr.lineContainer, false);
        _originalWall = go.AddComponent<FPMWallElement>();
        _originalWall.Init(_origP1, _origP2, _origType, _mgr);
        _mgr.RegisterWall(_originalWall);
    }
}