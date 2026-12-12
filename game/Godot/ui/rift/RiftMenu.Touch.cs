using Godot;

namespace PoC.Game.UI;

/// The Touch Kit (PLAN_ANDROID_SCREENS §2.4), shared by every phone layout: an 84 u back button with the screen title,
/// segmented switches, sliders whose whole row is the thumb, pill buttons. 84 u = 48 dp, Android's smallest tap target.
public abstract partial class RiftMenu
{
	protected const float M = 40, CH = 84;   // phone edge margin (22 u + camera hole / rounded corners), control height
	/// Numbers and dates kept left-to-right inside an Arabic line (else "16 / 21" shows as "21 / 16"): a bidi isolate.
	protected static string Ltr(string s) => (char)0x2066 + s + (char)0x2069;
	/// Called after a switch or slider changes (a screen redraws what depends on it).
	protected Action? TouchChanged;

	/// One setting: choices (Ch) or a 0..1 slider (GetF / SetF). A Get that returns -1 = an action row (separate buttons).
	protected sealed record PRow(string Name, string[]? Ch = null, Func<int>? Get = null, Action<int>? Set = null, Func<float>? GetF = null, Action<float>? SetF = null);


	/// The back button (84 u circle with a chevron) and the screen's title beside it; tap = back.
	protected void BackChip(Control host, Vector2 at, string title, bool light)
	{
		var ink = light ? Ink : Silver;
		var root = new Control { Position = at, Size = new Vector2(CH + 24 + Title.GetStringSize(Lang.Tr(title), HorizontalAlignment.Left, -1, 44).X, CH) };
		host.AddChild(root);
		bool hov = false;
		root.Draw += () =>
		{
			var c = new Vector2(CH / 2, CH / 2);
			root.DrawCircle(c, CH / 2 - 2, hov ? GoldC with { A = 0.25f } : light ? new Color(1, 1, 1, 0.7f) : new Color(0, 0, 0, 0.45f));
			root.DrawArc(c, CH / 2 - 2, 0, Mathf.Tau, 48, ink with { A = 0.25f }, 1.5f, true);
			root.DrawPolyline(new[] { c + new Vector2(6, -13), c + new Vector2(-7, 0), c + new Vector2(6, 13) }, ink, 3f, true);
		};
		Put(root, title, Title, 44, ink, new Vector2(CH + 22, CH / 2 - 30));
		Click(root, OnBack, on => { hov = on; root.QueueRedraw(); });
	}

	/// A segmented switch: equal segments in one rounded track, the chosen one solid. Text shrinks to fit (Spanish).
	protected void Seg(Control host, Rect2 r, PRow row, bool light)
	{
		var opts = row.Ch!;
		var root = new Control { Position = r.Position, Size = r.Size };
		host.AddChild(root);
		float sw = r.Size.X / opts.Length;
		int fs = 20;
		while (fs > 15 && opts.Max(o => Title.GetStringSize(Lang.Tr(o), HorizontalAlignment.Left, -1, Z(fs)).X) > sw - 28) fs--;
		var labels = new Label[opts.Length];
		void Paint()
		{
			root.QueueRedraw();
			int on = row.Get!();
			for (int i = 0; i < labels.Length; i++)
				labels[i].AddThemeColorOverride("font_color", i == on ? (light ? GoldLight : Ink) : (light ? Ink : Silver) * new Color(1, 1, 1, 0.72f));
		}
		root.Draw += () =>
		{
			root.DrawStyleBox(Box(light ? new Color(1, 1, 1, 0.7f) : new Color(0, 0, 0, 0.45f), (light ? Ink : Silver) with { A = 0.22f }, 1.5f, (int)(r.Size.Y / 2)), new Rect2(Vector2.Zero, r.Size));
			int on = row.Get!();
			if (on >= 0) root.DrawStyleBox(Box(light ? Ink : GoldC, default, 0, (int)(r.Size.Y / 2) - 6, 8, new Color(0, 0, 0, 0.3f), new Vector2(0, 3)), new Rect2(on * sw + 6, 6, sw - 12, r.Size.Y - 12));
		};
		for (int i = 0; i < opts.Length; i++)
		{
			int k = i;
			var l = Put(root, opts[i], Title, fs, Silver, new Vector2(i * sw, Z(fs) * 0.12f), new Vector2(sw, r.Size.Y), HorizontalAlignment.Center);
			l.VerticalAlignment = VerticalAlignment.Center;
			labels[i] = l;
			var hit = new Control { Position = new Vector2(i * sw, 0), Size = new Vector2(sw, r.Size.Y) };
			root.AddChild(hit);
			Click(hit, () =>
			{
				UiSound(true);
				row.Set!(k); Paint(); TouchChanged?.Invoke();
			});
		}
		Paint();
	}

	/// A slider whose whole 84 u row is the thumb's hit area; the value on the right.
	protected void PSlider(Control host, Rect2 r, PRow row, bool light)
	{
		var root = new Control { Position = r.Position, Size = r.Size, MouseFilter = MouseFilterEnum.Stop };
		host.AddChild(root);
		float x0 = 24, x1 = r.Size.X - 96, cy = r.Size.Y / 2;
		var val = Put(root, "", Title, 26, light ? Ink : Silver, new Vector2(x1 + 30, cy - 20), new Vector2(66, 40), HorizontalAlignment.Right);
		root.Draw += () =>
		{
			float v = row.GetF!(), x = Mathf.Lerp(x0, x1, v);
			root.DrawStyleBox(Box((light ? Ink : Silver) with { A = 0.2f }, default, 0, 4), new Rect2(x0, cy - 4, x1 - x0, 8));
			root.DrawStyleBox(Box(GoldC, default, 0, 4), new Rect2(x0, cy - 4, x - x0, 8));
			root.DrawCircle(new Vector2(x, cy + 2), 22, new Color(0, 0, 0, 0.25f));
			root.DrawCircle(new Vector2(x, cy), 22, light ? Ink : GoldLight);
			root.DrawCircle(new Vector2(x, cy), 8, light ? GoldLight : Ink);
			val.Text = $"{(int)(v * 100)}";
		};
		void At(float px) { row.SetF!(Mathf.Clamp((px - x0) / (x1 - x0), 0, 1)); root.QueueRedraw(); TouchChanged?.Invoke(); }
		root.GuiInput += e =>
		{
			if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb) At(mb.Position.X);
			else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } mm) At(mm.Position.X);
		};
	}

	protected void RowCtl(Control host, Rect2 r, PRow row, bool light)
	{
		if (row.Ch == null) { PSlider(host, r, row, light); return; }
		if (row.Get!() >= 0) { Seg(host, r, row, light); return; }
		// an action row (EXPORT / IMPORT): separate buttons, not a switch
		float bw = (r.Size.X - 14 * (row.Ch.Length - 1)) / row.Ch.Length;
		for (int i = 0; i < row.Ch.Length; i++) { int k = i; PButton(host, new Rect2(r.Position.X + i * (bw + 14), r.Position.Y, bw, r.Size.Y), row.Ch[i], light, () => row.Set!(k)); }
	}

	/// An 84 u pill button.
	/// `main`: the screen's main action, solid (ink with gold text in the light, gold with ink text in the dark).
	protected Control PButton(Control host, Rect2 r, string s, bool light, Action act, bool main = false)
	{
		var root = new Control { Position = r.Position, Size = r.Size };
		host.AddChild(root);
		bool hov = false;
		Color Fill() => main ? (light ? (hov ? Graphite : Ink) : hov ? GoldLight : GoldC) : hov ? GoldC with { A = 0.25f } : light ? new Color(1, 1, 1, 0.7f) : new Color(0, 0, 0, 0.45f);
		root.Draw += () => root.DrawStyleBox(Box(Fill(), main ? default : (light ? Ink : Silver) with { A = 0.28f }, main ? 0 : 1.5f, (int)(r.Size.Y / 2), main ? 8 : 0, new Color(0, 0, 0, 0.3f), new Vector2(0, 3)), new Rect2(Vector2.Zero, r.Size));
		int fs = 20;
		while (fs > 15 && Title.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(fs)).X > r.Size.X - 32) fs--;
		var l = Put(root, s, Title, fs, main ? (light ? GoldLight : Ink) : light ? Ink : Silver, new Vector2(0, Z(fs) * 0.12f), r.Size, HorizontalAlignment.Center);
		l.VerticalAlignment = VerticalAlignment.Center;
		Click(root, () => { UiSound(true); act(); }, on => { hov = on; root.QueueRedraw(); });
		return root;
	}

	/// A vertical list you swipe (no scroll bar, no pages): returns the content control to put rows in; set its
	/// CustomMinimumSize to the list's full height.
	protected Control TouchScroll(Control host, Rect2 r, out ScrollContainer scroll)
	{
		scroll = new ScrollContainer { Position = r.Position, Size = r.Size, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever };
		scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());   // no theme panel behind the list
		host.AddChild(scroll);
		var content = new Control { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(r.Size.X, 0) };
		scroll.AddChild(content);
		return content;
	}

	/// The open bottom sheet's close (Back closes it before leaving the screen); null when none is open.
	protected Action? CloseSheet;

	/// A bottom sheet (Touch Kit #10): the screen dims, a dark panel rises from the bottom with a grab handle, a title
	/// and an 84 u ✕. Tap outside, ✕ or Back closes it. Returns the panel to fill (content starts at y = 110).
	protected Control BottomSheet(string title, float h, Action? closed = null)
	{
		CloseSheet?.Invoke();
		var root = new Control { Size = new Vector2(W, H), ZIndex = 15 };
		root.SetMeta("dark", true);
		AddChild(root);
		var dim = new ColorRect { Size = root.Size, Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Stop };
		root.AddChild(dim);
		void Close() { if (!IsInstanceValid(root)) return; root.QueueFree(); CloseSheet = null; closed?.Invoke(); }
		CloseSheet = Close;
		Click(dim, Close);
		h = Math.Min(h, H - 40);
		float pw = Math.Min(W - 2 * M, 1100);
		var panel = new Control { Position = new Vector2((W - pw) / 2, H - h), Size = new Vector2(pw, h + 30), MouseFilter = MouseFilterEnum.Stop };
		root.AddChild(panel);
		panel.Draw += () => panel.DrawStyleBox(Box(new Color(0.06f, 0.06f, 0.08f, 0.98f), Silver with { A = 0.2f }, 1.5f, 30, 24, new Color(0, 0, 0, 0.5f)), new Rect2(Vector2.Zero, panel.Size));
		Hair(panel, new Vector2(pw / 2 - 36, 14), 72, Silver with { A = 0.35f }, 5);
		Put(panel, title, Title, 32, Silver, new Vector2(40, 36), new Vector2(pw - CH - 80, 50)).ClipText = true;
		var x = new Control { Position = new Vector2(pw - CH - 20, 18), Size = new Vector2(CH, CH) };
		panel.AddChild(x);
		x.Draw += () => { var c = new Vector2(CH / 2, CH / 2); x.DrawCircle(c, CH / 2 - 8, new Color(1, 1, 1, 0.08f)); x.DrawLine(c - new Vector2(11, 11), c + new Vector2(11, 11), Silver, 3, true); x.DrawLine(c + new Vector2(-11, 11), c + new Vector2(11, -11), Silver, 3, true); };
		Click(x, Close);
		return panel;
	}

	/// The rows stacked under each other, name over control: returns the y under the last one.
	protected float Stack(Control host, PRow[] rows, Vector2 at, float w, bool light)
	{
		float y = at.Y;
		foreach (var r in rows)
		{
			Put(host, r.Name, Title, 20, (light ? Ink : Mist), new Vector2(at.X + 6, y));
			RowCtl(host, new Rect2(at.X, y + 36, w, CH), r, light);
			y += 36 + CH + 18;
		}
		return y;
	}

}
