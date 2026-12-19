namespace ZHAtlas.App;

sealed partial class Studio
{
    async Task ValidateDetailTransitions()
    {
        var scene = new Map { Width = 900, Height = 700 };
        var at = new Pt(440, 350);
        scene.Layers[0].Items.Add(new Item { Kind = Kind.Paint, Points = [at], Color = "#FF0000", Secret = true, Size = 140, Softness = 0 });
        Start(scene);
        SetTool(Tool.Hand);
        await FrameReady();
        ZoomAt(4 / zoom);
        CenterOn(at);
        await DetailReady();
        bool Red()
        {
            if (detailSurface == null || detailImage.Source == null) throw new InvalidDataException("Missing sharp layer");
            var sample = new byte[4];
            var rect = new Int32Rect((int)(at.X * detailGrid.Scale + detailGrid.PhaseX) - detailBounds.Left,
                (int)(at.Y * detailGrid.Scale + detailGrid.PhaseY) - detailBounds.Top, 1, 1);
            detailSurface.CopyPixels(rect, sample, 4, 0);
            return sample[2] > 248 && sample[1] < 8 && sample[0] < 8;
        }
        if (!Red() || ColorAt(at) != "#FF0000") throw new InvalidDataException("Missing GM detail");
        ZoomAt(1.5);
        SwitchPlayer(true);
        if (detailImage.Source != null || detailSurface != null)
            throw new InvalidDataException("GM detail retained during player transition");
        await DetailReady();
        if (Red()) throw new InvalidDataException("Private detail in player view");
        SwitchPlayer(false);
        for (int i = 0; i < 6; i++)
        {
            CenterOn(new(at.X + 10 * i, at.Y));
            ZoomAt(i % 2 == 0 ? 1.25 : .8);
        }
        CenterOn(at);
        vm.Edit(() => Map.Layers[0].Items[0] = Map.Layers[0].Items[0] with { Color = "#0011FF" });
        await DetailReady();
        if (Red()) throw new InvalidDataException("Stale zoom patch after edit");
        vm.Undo();
        await DetailReady();
        if (!Red()) throw new InvalidDataException("Stale zoom patch after undo");
        settings.DetailedZoom = false;
        RequestDetail();
        if (detailImage.Source != null) throw new InvalidDataException("Overview fallback");
        settings.DetailedZoom = true;
        vm.Dirty = false;
    }
}
