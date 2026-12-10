using Godot;
using System;
using System.Linq;
using Homeform;

public partial class Main
{
	private const float SitReach = 1.0f;

	private static bool IsSeat(ItemData item) => item.Kind is "chair" or "sofa" or "catalogsofa" or "bed"
		|| (item.Kind == "model" && item.Properties?.CanSit == true);

	// Height of the surface a person sits on, measured from the seat item's own origin.
	private static float SeatTop(ItemData seat) => seat.Kind == "model" && seat.Properties is { CanSit: true } properties
		? seat.Height * properties.SeatHeightRatio : seat.Kind switch
	{
		"chair" => seat.Height * .55f + .035f,
		"sofa" => seat.Height * .59f,
		"catalogsofa" => seat.Height * .564f,
		_ => .47f
	};

	// Where the back of the hips rests, along the seat's forward (+Z) axis from its centre.
	private static float SeatBack(ItemData seat) => seat.Kind == "model" && seat.Properties is { CanSit: true } properties
		? seat.Depth * properties.SeatBackRatio : seat.Kind switch
	{
		"chair" => -seat.Depth / 2 + .08f,
		"sofa" => -seat.Depth * .275f,
		"catalogsofa" => -seat.Depth * .23f,
		_ => seat.Depth / 2 - .45f
	};

	// Deep seats such as sofas: sit far enough forward that the shins hang in front of the seat instead of inside it.
	private static float HipLine(ItemData seat, float scale)
	{
		return Math.Max(SeatBack(seat), SeatFront(seat) - .47f * scale * Mathf.Cos(SeatTilt(seat)));
	}

	private static float SeatFront(ItemData seat) => seat.Kind == "model" && seat.Properties is { } properties
		? Math.Min(seat.Depth / 2, SeatBack(seat) + seat.Depth * properties.SeatDepthRatio)
		: seat.Kind == "sofa" ? seat.Depth * .46f : seat.Depth / 2;

	private static float SeatTilt(ItemData seat)
	{
		if (seat.Kind != "model" || seat.Properties is not { } properties) return 0;
		float slope = Mathf.Tan(Mathf.DegToRad(properties.SeatTiltDegrees));
		if (properties.SeatReferenceHeightDepthRatio > 0)
			slope *= seat.Height / seat.Depth / properties.SeatReferenceHeightDepthRatio;
		return Mathf.Atan(slope);
	}

	private static float HipSurfaceHeight(ItemData seat, float personScale)
		=> SeatTop(seat) + (HipLine(seat, personScale) - SeatFront(seat)) * Mathf.Tan(SeatTilt(seat));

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
			float limit = seat.Kind == "model" && seat.Properties is { } properties
				? Math.Max(0, seat.Width * properties.SeatWidthRatio / 2 - .16f * scale)
				: Math.Max(0, seat.Width / 2 - .32f);
			float side = seat.Kind == "chair" || seat.Properties?.Type == "chair" ? 0 : Math.Clamp(person.SeatOffset, -limit, limit);
			var local = new Vector3(side, 0, HipLine(seat, scale) + PersonModel.HipsBack * scale).Rotated(Vector3.Up, seat.Rotation);
			person.X = seat.X + local.X; person.Z = seat.Z + local.Z; person.Y = seat.Y; person.Rotation = seat.Rotation;
		}
	}

	private Node3D BuildPerson(ItemData person)
		=> SeatOf(person) is { } seat
			? PersonModel.CreateSeated(person, HipSurfaceHeight(seat, person.Height / 1.70f), SeatTilt(seat))
			: PersonModel.Create(person);

	private void SitOnNearestSeat(ItemData person)
	{
		foreach (var item in _project.Items) FurnitureProperties.RestoreMissing(item);
		var here = new Vector2(person.X, person.Z);
		float EdgeDistance(ItemData item)
		{
			var local = new Vector3(person.X - item.X, 0, person.Z - item.Z).Rotated(Vector3.Up, -item.Rotation);
			var point = new Vector2(local.X, local.Z);
			var half = new Vector2(item.Width, item.Depth) / 2;
			return point.DistanceTo(point.Clamp(-half, half));
		}
		var candidates = _project.Items.Where(IsSeat).Select(item => new { Item = item, Distance = EdgeDistance(item) })
			.Where(candidate => candidate.Distance <= SitReach).OrderBy(candidate => candidate.Distance).ToArray();
		var forward = new Vector2(-Mathf.Sin(_walkYaw), -Mathf.Cos(_walkYaw));
		var facing = _walkMode && ActivePerson?.Id == person.Id
			? candidates.Where(candidate => candidate.Distance < .001f
				|| forward.Dot((new Vector2(candidate.Item.X, candidate.Item.Z) - here).Normalized()) > .25f).ToArray()
			: candidates;
		var seat = (facing.Length > 0 ? facing : candidates).FirstOrDefault()?.Item;
		if (seat == null)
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
		person.SeatId = ""; person.Y = Navigation().SurfaceHeight(new Vector2(person.X, person.Z));
		if (!refresh) return;
		BreakUndoMerge();
		RebuildItems(); ShowInspector(); MarkDirty();
		_status.Text = $"「{person.Name}」已站起來";
	}
}
