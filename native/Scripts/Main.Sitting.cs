using Godot;
using System;
using System.Linq;
using Homeform;

public partial class Main
{
	private const float SitReach = 2.5f;

	private static bool IsSeat(ItemData item) => item.Kind is "chair" or "sofa" or "catalogsofa" or "bed";

	// Height of the surface a person sits on, measured from the seat item's own origin.
	private static float SeatTop(ItemData seat) => seat.Kind switch
	{
		"chair" => seat.Height * .55f + .035f,
		"sofa" => seat.Height * .59f,
		"catalogsofa" => seat.Height * .564f,
		_ => .47f
	};

	// Where the back of the hips rests, along the seat's forward (+Z) axis from its centre.
	private static float SeatBack(ItemData seat) => seat.Kind switch
	{
		"chair" => -seat.Depth / 2 + .08f,
		"sofa" => -seat.Depth * .275f,
		"catalogsofa" => -seat.Depth * .23f,
		_ => seat.Depth / 2 - .45f
	};

	// Deep seats such as sofas: sit far enough forward that the shins hang in front of the seat instead of inside it.
	private static float HipLine(ItemData seat, float scale)
	{
		float front = seat.Kind == "sofa" ? seat.Depth * .46f : seat.Depth / 2;
		return Math.Max(SeatBack(seat), front - .47f * scale);
	}

	private ItemData? SeatOf(ItemData person)
		=> string.IsNullOrEmpty(person.SeatId) ? null : _project.Items.FirstOrDefault(i => i.Id == person.SeatId && IsSeat(i));

	// Keeps seated people on their seat when it moves, and stands them up if it is gone.
	private void SyncSeatedPeople()
	{
		foreach (var person in _project.Items.Where(i => i.Kind == "person" && !string.IsNullOrEmpty(i.SeatId)))
		{
			var seat = SeatOf(person);
			if (seat == null) { person.SeatId = ""; person.Y = 0; continue; }
			float scale = person.Height / 1.70f;
			float side = seat.Kind == "chair" ? 0 : Math.Clamp(person.SeatOffset, -Math.Max(0, seat.Width / 2 - .32f), Math.Max(0, seat.Width / 2 - .32f));
			var local = new Vector3(side, 0, HipLine(seat, scale) + PersonModel.HipsBack * scale).Rotated(Vector3.Up, seat.Rotation);
			person.X = seat.X + local.X; person.Z = seat.Z + local.Z; person.Y = seat.Y; person.Rotation = seat.Rotation;
		}
	}

	private Node3D BuildPerson(ItemData person)
		=> SeatOf(person) is { } seat ? PersonModel.CreateSeated(person, SeatTop(seat)) : PersonModel.Create(person);

	private void SitOnNearestSeat(ItemData person)
	{
		var here = new Vector2(person.X, person.Z);
		var seat = _project.Items.Where(IsSeat).OrderBy(i => here.DistanceTo(new Vector2(i.X, i.Z))).FirstOrDefault();
		if (seat == null || here.DistanceTo(new Vector2(seat.X, seat.Z)) > SitReach + Math.Max(seat.Width, seat.Depth) / 2)
		{
			_status.Text = "附近沒有可以坐的椅子、沙發或床，請先把人物移到座位旁邊。";
			return;
		}
		BreakUndoMerge();
		person.SeatId = seat.Id;
		// Sit on the part of a sofa or bed the person is standing nearest to.
		person.SeatOffset = (new Vector3(person.X - seat.X, 0, person.Z - seat.Z)).Rotated(Vector3.Up, -seat.Rotation).X;
		RebuildItems(); ShowInspector(); MarkDirty();
		_status.Text = $"「{person.Name}」已坐在「{seat.Name}」上，座面高度 {SeatTop(seat):0.00} m";
	}

	private void StandUp(ItemData person, bool refresh = true)
	{
		if (SeatOf(person) is { } seat)
		{
			var front = new Vector3(Math.Clamp(person.SeatOffset, -seat.Width / 2, seat.Width / 2), 0, seat.Depth / 2 + .35f).Rotated(Vector3.Up, seat.Rotation);
			person.X = seat.X + front.X; person.Z = seat.Z + front.Z;
		}
		person.SeatId = ""; person.Y = 0;
		if (!refresh) return;
		BreakUndoMerge();
		RebuildItems(); ShowInspector(); MarkDirty();
		_status.Text = $"「{person.Name}」已站起來";
	}
}
