using System;
using System.Collections.Generic;

/// <summary>A drag-out room as saved: its rectangle (walls included), what was paid and the pieces that belong to it.</summary>
[Serializable]
public class RoomRecord
{
    [Serializable]
    public class Piece
    {
        public int id, x, y, rot;
        /// <summary>Bought on top of what the room comes with: goes to the store, not away, when taken out.</summary>
        public bool extra;
        public Piece() { }
        public Piece(int id, int x, int y, int rot, bool extra = false) { this.id = id; this.x = x; this.y = y; this.rot = rot; this.extra = extra; }
        public UnityEngine.Vector2Int Cell => new(x, y);
    }

    public string id;
    public int type;
    /// <summary>0 = ground floor, 1 = second floor.</summary>
    public int level;
    public int x, y, w, h;
    public int paid;
    public List<Piece> pieces = new();
    /// <summary>Straight building walls this room turned into a T or cross: straightened again when it goes.</summary>
    public List<UnityEngine.Vector2Int> joined = new();

    /// <summary>Building walls this room's door stands in place of: put back when it goes.</summary>
    public List<Piece> replaced = new();

    public UnityEngine.RectInt Rect => new(x, y, w, h);
}
