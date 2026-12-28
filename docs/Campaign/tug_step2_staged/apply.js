const fs=require('fs'),path=require('path');const DRY=process.argv[2]!=='go';const S='Assets/_Project/Scripts/';const out={};
function ed(f,pairs){let t=fs.readFileSync(f,'utf8');const crlf=t.includes('\r\n');t=t.replace(/\r\n/g,'\n');for(const [a,b] of pairs){const n=t.split(a).length-1;if(n!==1)throw new Error(f+' x'+n+': '+a.slice(0,90));t=t.replace(a,()=>b)}out[f]=crlf?t.replace(/\n/g,'\r\n'):t}
const find=(n,d=S)=>{for(const e of fs.readdirSync(d,{withFileTypes:true})){const p=path.join(d,e.name);if(e.isDirectory()){const r=find(n,p);if(r)return r}else if(e.name===n)return p}};
ed(find('PlacementSystem.cs'),[["        PlacedObjectRegistry.Register(po);\n\n        foreach (var o in offsets)","        PlacedObjectRegistry.Register(po);\n        TugLook.Dress(po);\n\n        foreach (var o in offsets)"],["        DockSlot.AssignDoorNumbers();\n","        DockSlot.AssignDoorNumbers();\n        TugLook.DressDoor();\n"]]);
ed(find('WallConnectivityManager.cs'),[["        if (newInstance == null) return;\n\n        if (money != null)","        if (newInstance == null) return;\n        TugLook.Inherit(oldInstance.GetComponent<PlacedObject>(), newInstance);   // Uncle Tug's old walls stay old\n\n        if (money != null)"]]);
ed(S+'Building/Roof/RoofService.cs',[["            gameObject.AddComponent<RoofShade>();\n","            gameObject.AddComponent<RoofShade>();\n            gameObject.AddComponent<TugRoof>();\n"],["                ch.mr.enabled = Visible;\n","                ch.mr.enabled = Visible && !TugRoof.Covers;\n"],["if (ch.mr != null) ch.mr.enabled = vis;","if (ch.mr != null) ch.mr.enabled = vis && !TugRoof.Covers;"],["        private void ApplyVisibility()\n","        /// <summary>Uncle Tug's old roof came or went.</summary>\n        public void Redraw() => ApplyVisibility();\n\n        private void ApplyVisibility()\n"],["        public float DeckWorldY =>","        public float WallTopWorldY => (_grid != null ? _grid.Origin.y : 0f) + _wallTopY;\n        public float DeckWorldY =>"]]);
ed(S+'Building/Roof/RoofDecor.cs',[["            bool show = roof.Visible;","            bool show = roof.Visible && !TugRoof.Covers;"],["            _shown = roof.Visible;","            _shown = roof.Visible && !TugRoof.Covers;"]]);
ed(S+'UI_UX/WallSeeThrough.cs',[["        CoolingService.SeeThroughWithRoof(_shouldGhost);\n","        CoolingService.SeeThroughWithRoof(_shouldGhost);\n        TugRoof.SeeThroughWithRoof(_shouldGhost);\n"]]);
ed(S+'Gameplay/Campaign/TugWarehouse.cs',[["            placed++;\n            return grid.GetObjectsInCell(root)?.LastOrDefault(e => e.data == data).instance;","            placed++;\n            var made = grid.GetObjectsInCell(root)?.LastOrDefault(e => e.data == data).instance;\n            if (made != null) TugLook.Mark(made.GetComponent<PlacedObject>());\n            return made;"],["All(TugWarehousePlan.Yard());\n","All(TugWarehousePlan.Yard()); All(TugWarehousePlan.Weeds());\n        TugLook.DressDoor();\n"],["        All(TugWarehousePlan.Inside()); All(TugWarehousePlan.Machines());\n","        All(TugWarehousePlan.Inside()); All(TugWarehousePlan.Machines());\n        GameCore.Building.Roof.RoofService.Instance?.RebuildInstant();\n        string no = RoofLadders.Problem(TugWarehousePlan.LadderWall, 0);\n        if (no == null) { RoofLadders.Add(RoofLadders.New(TugWarehousePlan.LadderWall, 0)); placed++; } else refused.Add(\"roof ladder: \" + no);\n"]]);
ed(S+'Gameplay/Campaign/TugWarehousePlan.cs',[["        yield return new Item(Steps, SideDoorX, Front - 1);\n    }\n",`        yield return new Item(Steps, SideDoorX, Front - 1);
        yield return new Item(Dumpster, 52, 63, 1);
    }

    /// <summary>The old roof ladder, on the right-hand wall.</summary>
    public static Vector2Int LadderWall => new(Right, 78);

    /// <summary>Weeds along the walls. Real pieces: whoever wants a tidy yard can delete them.</summary>
    public static IEnumerable<Item> Weeds()
    {
        const string left = "g.rg.s.gsg..rgg.s.g.rgs.g..gb", right = "s.gg.b.rg.g.s....gg.rs.g.gg.s", back = "g.sg.r.g.b.gs.g.r", front = "g............gs";
        for (int i = 0; i < left.Length; i++) if (Weed(left[i], Left - 1, Front + 1 + i, i, out var w)) yield return w;
        for (int i = 0; i < right.Length; i++) if (Weed(right[i], Right + 1, Front + 1 + i, i, out var w)) yield return w;
        for (int i = 0; i < back.Length; i++) if (Weed(back[i], Left + i, Back + 1, i, out var w)) yield return w;
        for (int i = 0; i < front.Length; i++) if (Weed(front[i], Left + i, Front - 1, i, out var w)) yield return w;
    }

    private static bool Weed(char c, int x, int y, int i, out Item item)
    {
        int id = c switch { 'g' => 72, 'r' => 71, 's' => 73, 'b' => 74, _ => 0 };
        item = new Item(id, x, y, i % 4);
        return id != 0;
    }

    /// <summary>Things that stand about in the yard and are not for sale (<see cref="TugYard"/>): where, in squares, and how they are turned.</summary>
    public static readonly (string name, float x, float y, float turn)[] Junk =
    {
        ("Pallets", 56.9f, 59.7f, 8), ("PalletLeaning", 58.3f, 60.15f, 4), ("BarrelRusty", 55.2f, 59.9f, 20), ("BarrelBlue", 55.7f, 59.5f, 80), ("Tyre", 54.7f, 59.2f, 0),
        ("Bollard", 59.2f, 59.7f, 0), ("Bollard", 66.1f, 59.7f, 0), ("Bollard", 71f, 59.7f, 0), ("BarrelRusty", 71.4f, 65f, 140), ("Tyre", 52.6f, 66.3f, 30),
    };

    /// <summary>Where Furgy sleeps, and what they patrol. Squares, all outside the building.</summary>
    public static readonly Vector2 DogBed = new(51.5f, 24.5f);
    public static readonly Vector2[] DogSpots =
    {
        new(57, 57.5f), new(52, 64), new(51.5f, 75), new(52, 88), new(62, 94), new(73, 90), new(73.5f, 76), new(73, 64), new(69, 57), new(76, 53), new(46, 57), new(44, 48), new(55, 42), new(51, 30), new(66, 40), new(38, 35),
    };
`],["ParkingRow = 950;","ParkingRow = 950, Dumpster = 29;"]]);
ed('Assets/_Project/Tests/EditMode/RoomLevelTests.cs',[["            SecondFloor.Deck.Add(new Vector2Int(7, 7));   // one corner is enough\n","            SecondFloor.Deck.Add(new Vector2Int(7, 7));   // a deck that only reaches the wall lowers that square, not the room\n            Assert.AreEqual(RoomWallHeight.Full, RoomService.WallHeightFor(down));\n            SecondFloor.Deck.Add(new Vector2Int(6, 6));   // one square over the room's own floor is enough\n"]]);
let r=fs.readFileSync(process.env.G+'/Scripts/Gameplay/Campaign/TugRoof.cs','utf8');if(!r.includes('SeeThroughWithRoof')){r=r.replace("    /// <summary>Still the building Tug left:",`    /// <summary>Fades and opens together with the flat roof below it.</summary>
    public static void SeeThroughWithRoof(HashSet<Renderer> ghosts)
    {
        if (!Covers || Instance._mr == null) return;
        foreach (var r in RoofService.Instance.ChunkRenderers) if (ghosts.Contains(r)) { ghosts.Add(Instance._mr); return; }
    }

    /// <summary>Still the building Tug left:`);fs.writeFileSync(process.env.G+'/Scripts/Gameplay/Campaign/TugRoof.cs',r)}
if(!DRY)for(const f in out)fs.writeFileSync(f,out[f]);console.log(Object.keys(out).length,'files',DRY?'dry':'written');
