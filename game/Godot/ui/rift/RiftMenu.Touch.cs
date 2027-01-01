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


	/// The way back, the same on every screen (user 2026-12-26: they had different sizes, shapes and places): one round button in the
	/// lacquer and gold of the DUEL buttons, always at BackAt, the screen's title beside it. The title takes you back too.
	protected static float BackD => TouchInput.Phone ? CH : 60;
	protected static Vector2 BackAt => TouchInput.Phone ? new(M, 14) : new(40, 52);
	/// Where a title, or tabs in its place, start.
	protected static float HeadX => BackAt.X + BackD + (TouchInput.Phone ? 22 : 18);

	/// `edge`: a pale edge round the title, where it stands on a busy painting.
	protected void TopBack(Control host, string title = "", Color? edge = null)
	{
		if (theatre) { BackPennant(host); return; }
		if (champions) { BackSeal(host); return; }
		if (clockwork) { BackDial(host, title); return; }
		bool ph = TouchInput.Phone; float d = BackD; const float pad = 24;   // the pill shader's own margin
		int fs = ph ? 44 : 40; float wide = title == "" ? 0 : HeadX - BackAt.X - d + Title.GetStringSize(Lang.Tr(title), HorizontalAlignment.Left, -1, fs).X;
		var root = new Control { Name = "Back", Position = BackAt, Size = new Vector2(d + wide, d) };
		host.AddChild(root);
		var size = new Vector2(d + 2 * pad, d + 2 * pad);
		var mat = new ShaderMaterial { Shader = S(ref pillShader, PillCode) }.P("size", size).P("gold", 0f);
		root.AddChild(new ColorRect { Position = new Vector2(-pad, -pad), Size = size, Material = mat, MouseFilter = MouseFilterEnum.Ignore });
		bool hov = false;
		var arrow = new Control { Size = new Vector2(d, d), MouseFilter = MouseFilterEnum.Ignore };
		arrow.Draw += () =>
		{
			var c = new Vector2(d / 2 - (hov ? d * 0.05f : 0), d / 2); float a = d * 0.17f;
			arrow.DrawPolyline(new[] { c + new Vector2(a * 0.45f, -a), c + new Vector2(-a * 0.55f, 0), c + new Vector2(a * 0.45f, a) }, hov ? Ink : GoldLight, d * 0.065f, true);
		};
		root.AddChild(arrow);
		if (title != "")
		{
			var l = Put(root, title, Title, fs, Ink, new Vector2(HeadX - BackAt.X, 0), new Vector2(0, d));
			l.VerticalAlignment = VerticalAlignment.Center;
			if (l.Size.Y > d) l.Position -= new Vector2(0, (l.Size.Y - d) / 2);   // Arabic lines are taller
			if (edge is { } e) Edged(l, e);
			if (!ph) Hair(root, new Vector2(HeadX - BackAt.X + 2, d - 2), 140, GoldC);
		}
		Click(root, OnBack, on => { if (on) UiSound(false); hov = on; mat.P("gold", on ? 1f : 0f); arrow.QueueRedraw(); });
		// on top of whatever the screen adds after it: a full-size layer over it (the Deck Builder's drop area) swallowed its clicks (playtest 2026-11-12)
		if (host == this) Callable.From(() => { if (IsInstanceValid(root) && root.GetParent() == this) MoveChild(root, -1); }).CallDeferred();
	}

	/// A segmented switch: equal segments in one rounded track, the chosen one solid. Text shrinks to fit (Spanish).
	/// `rich`: for a painted background, a dark track with a gold rim and the chosen one shaded like Solid()'s gold.
	protected void Seg(Control host, Rect2 r, PRow row, bool light, bool rich = false)
	{
		var opts = row.Ch!;
		var root = new Control { Position = r.Position, Size = r.Size };
		host.AddChild(root);
		float sw = r.Size.X / opts.Length;
		int fs = 20;
		var f = Title;
		while (fs > 15 && opts.Max(o => f.GetStringSize(Lang.Tr(o), HorizontalAlignment.Left, -1, Z(fs)).X) > sw - 28) fs--;
		if (opts.Sum(o => f.GetStringSize(Lang.Tr(o), HorizontalAlignment.Left, -1, Z(fs)).X) > r.Size.X - 24 * opts.Length)   // Title's letters are spaced wide: the narrower font (a tablet)
		{
			f = BodyBold; fs = 19;
			while (fs > 13 && opts.Max(o => f.GetStringSize(Lang.Tr(o), HorizontalAlignment.Left, -1, Z(fs)).X) > sw - 24) fs--;
		}
		// a choice still too long for an equal share (INDONESIA among four languages): every segment its text + the same air
		var tx = opts.Select(o => f.GetStringSize(Lang.Tr(o), HorizontalAlignment.Left, -1, Z(fs)).X).ToArray();
		float air = (r.Size.X - tx.Sum()) / opts.Length;
		var ws = tx.Select(t => tx.Max() > sw - 40 && air > 24 ? t + air : sw).ToArray();
		float X(int n) => ws.Take(n).Sum();
		var labels = new Label[opts.Length];
		var knob = rich ? new ColorRect { Material = new ShaderMaterial { Shader = S(ref pillShader, PillCode) }.P("gold", 1f), ShowBehindParent = false, MouseFilter = MouseFilterEnum.Ignore } : null;
		if (knob != null) root.AddChild(knob);
		void Paint()
		{
			root.QueueRedraw();
			int on = row.Get!();
			if (knob != null)
			{
				knob.Visible = on >= 0;
				var k = new Rect2(X(Math.Max(on, 0)) + 6, 6, ws[Math.Max(on, 0)] - 12, r.Size.Y - 12).Grow(24);   // the pill shader's own margin
				knob.Position = k.Position; knob.Size = k.Size; knob.Mat().P("size", k.Size);
			}
			for (int i = 0; i < labels.Length; i++)
				labels[i].AddThemeColorOverride("font_color", i == on ? (light ? GoldLight : Ink) : (light ? Ink : Silver) * new Color(1, 1, 1, 0.72f));
		}
		root.Draw += () =>
		{
			if (rich) { root.DrawStyleBox(Box(new Color(0.07f, 0.047f, 0.11f), new Color(0.85f, 0.643f, 0.255f), 2, (int)(r.Size.Y / 2)), new Rect2(Vector2.Zero, r.Size)); return; }
			root.DrawStyleBox(Box(light ? new Color(1, 1, 1, 0.7f) : new Color(0, 0, 0, 0.45f), (light ? Ink : Silver) with { A = 0.22f }, 1.5f, (int)(r.Size.Y / 2)), new Rect2(Vector2.Zero, r.Size));
			int on = row.Get!();
			if (on >= 0) root.DrawStyleBox(Box(light ? Ink : GoldC, default, 0, (int)(r.Size.Y / 2) - 6, 8, new Color(0, 0, 0, 0.3f), new Vector2(0, 3)), new Rect2(X(on) + 6, 6, ws[on] - 12, r.Size.Y - 12));
		};
		for (int i = 0; i < opts.Length; i++)
		{
			int k = i;
			var l = Put(root, opts[i], f, fs, Silver, new Vector2(X(i), Z(fs) * 0.12f), new Vector2(ws[i], r.Size.Y), HorizontalAlignment.Center);
			l.VerticalAlignment = VerticalAlignment.Center;
			labels[i] = l;
			var hit = new Control { Position = new Vector2(X(i), 0), Size = new Vector2(ws[i], r.Size.Y) };
			root.AddChild(hit);
			Click(hit, () =>
			{
				UiSound(true);
				row.Set!(k); Paint(); TouchChanged?.Invoke();
			});
		}
		Paint();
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
		var f = Title;
		float Wide() => f.GetStringSize(Lang.Tr(s), HorizontalAlignment.Left, -1, Z(fs)).X;
		while (fs > 15 && Wide() > r.Size.X - 32) fs--;
		if (Wide() > r.Size.X - 16) { f = BodyBold; fs = 20; while (fs > 13 && Wide() > r.Size.X - 24) fs--; }   // Title's letters are spaced wide (UNDO SWAPS in Indonesian on a tablet)
		var l = Put(root, s, f, fs, main ? (light ? GoldLight : Ink) : light ? Ink : Silver, new Vector2(0, Z(fs) * 0.12f), r.Size, HorizontalAlignment.Center);
		l.VerticalAlignment = VerticalAlignment.Center;
		Click(root, () => { UiSound(true); act(); }, on => { hov = on; root.QueueRedraw(); });
		return root;
	}

	/// A vertical list you swipe (no scroll bar, no pages): returns the content control to put rows in; set its
	/// CustomMinimumSize to the list's full height. `keep`: what the list shows, for screens that rebuild on every tap:
	/// built again for the same thing it stays where it was (2026-12-24: a picked card back threw it to the top).
	protected Control TouchScroll(Control host, Rect2 r, out ScrollContainer scroll, object? keep = null)
	{
		scroll = new ScrollContainer { Position = r.Position, Size = r.Size, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever };
		scroll.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());   // no theme panel behind the list
		host.AddChild(scroll);
		var content = new Control { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(r.Size.X, 0) };
		scroll.AddChild(content);
		if (keep != null)
		{
			scroll.SetDeferred("scroll_vertical", kept.GetValueOrDefault(keep));   // the rows' height lands first
			scroll.GetVScrollBar().ValueChanged += v => kept[keep] = (int)v;
		}
		return content;
	}
	protected readonly Dictionary<object, int> kept = new();

	/// The open bottom sheet's close (Back closes it before leaving the screen); null when none is open.
	protected Action? CloseSheet;

	/// What a sheet is made of: the dark glass of most screens, or the Deck Builder's stone by day or by night.
	protected enum Stuff { Plain, Day, Night }

	/// A bottom sheet (Touch Kit #10): the screen dims, a dark panel rises from the bottom with a grab handle, a title
	/// and an 84 u ✕. Tap outside, ✕ or Back closes it. Returns the panel to fill (content starts at y = 110).
	protected Control BottomSheet(string title, float h, Action? closed = null, Stuff look = Stuff.Plain)
	{
		CloseSheet?.Invoke();
		var root = new Control { Name = "Sheet", Size = new Vector2(W, H), ZIndex = 15 };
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
		bool stone = look != Stuff.Plain;
		if (look == Stuff.Day) StonePlate(panel, new Rect2(Vector2.Zero, panel.Size + new Vector2(0, 40)), 1.8f);
		else if (stone) Tablet(panel, new Rect2(Vector2.Zero, panel.Size + new Vector2(0, 40)), true, 0.8f);
		else panel.Draw += () => panel.DrawStyleBox(Box(new Color(0.06f, 0.06f, 0.08f, 0.98f), Silver with { A = 0.2f }, 1.5f, 30, 24, new Color(0, 0, 0, 0.5f)), new Rect2(Vector2.Zero, panel.Size));
		if (!stone) Hair(panel, new Vector2(pw / 2 - 36, 14), 72, Silver with { A = 0.35f }, 5);
		Fit(panel, title, Title, 32, 22, look == Stuff.Day ? StoneGold : stone ? NightGold : Silver, new Rect2(40, 32, pw - CH - 80, 50)).HorizontalAlignment = HorizontalAlignment.Left;
		var x = new Control { Position = new Vector2(pw - CH - 20, 18), Size = new Vector2(CH, CH) };
		panel.AddChild(x);
		x.Draw += () => { var c = new Vector2(CH / 2, CH / 2); var ink = theatre ? Wine : Silver; if (stone) { x.DrawCircle(c, CH / 2 - 8, theatre ? ClothEdge : GoldC); x.DrawCircle(c, CH / 2 - 10, theatre ? Ivory1 : new Color(0.09f, 0.082f, 0.11f)); } else x.DrawCircle(c, CH / 2 - 8, new Color(1, 1, 1, 0.08f)); x.DrawLine(c - new Vector2(11, 11), c + new Vector2(11, 11), ink, theatre ? 4 : 3, true); x.DrawLine(c + new Vector2(-11, 11), c + new Vector2(11, -11), ink, theatre ? 4 : 3, true); };
		Click(x, Close);
		return panel;
	}
}
