using Godot;
using Homeform;
using System;
using System.Linq;

public partial class Main
{
    // Share of a lamp's light that a white surface sends back into the room.
    private const float BounceShare = .22f;
    private const float BounceRange = 4.5f, BounceStandOff = .45f, BounceClearance = .7f;

    private bool? _highQualityOverride;

    // Real bounced light is part of the lights-only study, and needs the closed room that only walk mode
    // draws (the 3D view leaves the ceiling off to look inside). Walking with daylight looks the same in
    // both qualities; the 3D view keeps the fills.
    private bool RealBounceActive => (_highQualityOverride ?? HighQualityActive) && _walkMode && _project.LightsOnly;

    // Fills live beside the items, so a lamp's own node holds only its real light sources.
    private Node3D? _bounceRoot;

    private void ClearBounceLights()
    {
        if (_bounceRoot == null) { _bounceRoot = new Node3D { Name = "BounceLights" }; _itemRoot.GetParent().AddChild(_bounceRoot); }
        foreach (Node child in _bounceRoot.GetChildren()) { _bounceRoot.RemoveChild(child); child.QueueFree(); }
        ApplyLightingEnvironment();
    }

    private readonly record struct BounceSurface(float Distance, Vector3 Normal, Color Color);

    // The standard renderer has no global illumination. Each lamp gets a few soft fill lights where
    // its beam meets a wall, ceiling or floor, tinted by that surface. High quality bounces light for real when walking in lights-only mode.
    private void AddBounceLights(Node3D root, ItemData item)
    {
        if (RealBounceActive || _bounceRoot == null || !IsLightFixture(item)) return;
        var sources = root.FindChildren("*", "Light3D", true, false).OfType<Light3D>()
            .Where(light => light.Visible && light.LightEnergy > 0).ToArray();
        if (sources.Length == 0) return;
        // A long strip shares a few fills so a room stays within the renderer's light budget.
        int groups = Math.Min(sources.Length, Math.Clamp((int)Math.Ceiling(item.Width / 1.2f), 1, 4)), added = 0;
        for (int group = 0; group < groups; group++)
        {
            var chunk = sources[(group * sources.Length / groups)..((group + 1) * sources.Length / groups)];
            var source = chunk[chunk.Length / 2];
            float energy = chunk.Sum(light => light.LightEnergy);
            void Bounce(Vector3 direction, float range, float share)
            {
                if (FindBounceSurface(source.GlobalPosition, direction, range, item) is not { } surface) return;
                var tint = source.LightColor;
                var fill = new OmniLight3D
                {
                    Name = $"BounceLight_{item.Id}_{added++}", OmniRange = BounceRange, LightSpecular = 0,
                    LightColor = new Color(tint.R * surface.Color.R, tint.G * surface.Color.G, tint.B * surface.Color.B),
                    LightEnergy = energy * share * BounceShare * (1 - .5f * surface.Distance / range),
                    // Only the lights-only mode pays for shadows, where light through a solid wall would show.
                    ShadowEnabled = _project.LightsOnly, ShadowBias = .05f, ShadowNormalBias = .5f
                };
                _bounceRoot.AddChild(fill);
                var position = source.GlobalPosition + direction * surface.Distance + surface.Normal * BounceStandOff;
                // A fill close to a second surface would paint a hot spot on it, so it moves out into the room.
                foreach (var side in new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back, Vector3.Up, Vector3.Down })
                    if (FindBounceSurface(position, side, BounceClearance, item) is { } near) position -= side * (BounceClearance - near.Distance);
                fill.GlobalPosition = position;
            }
            if (source is SpotLight3D spot) Bounce(-spot.GlobalBasis.Z.Normalized(), spot.SpotRange, 1);
            else if (source is OmniLight3D omni)
            {
                Bounce(Vector3.Down, omni.OmniRange, .5f);
                // A lamp right under the ceiling already lights it; only lower lamps bounce off it.
                if (FindBounceSurface(source.GlobalPosition, Vector3.Up, omni.OmniRange, item) is { Distance: > .5f })
                    Bounce(Vector3.Up, omni.OmniRange, .5f);
            }
        }
    }

    // Nearest floor, ceiling, room wall or wall segment along a beam.
    private BounceSurface? FindBounceSurface(Vector3 origin, Vector3 direction, float range, ItemData owner)
    {
        var room = _project.Room;
        BounceSurface? best = null;
        void Offer(float distance, Vector3 normal, string color)
        {
            if (distance > .02f && distance <= range && (best == null || distance < best.Value.Distance))
                best = new(distance, normal, new Color(color));
        }
        if (direction.Y < -.001f)
        {
            float distance = -origin.Y / direction.Y;
            var point = origin + direction * distance;
            var zone = _project.Items.Where(item => item.Kind == "floorzone").FirstOrDefault(floor =>
            {
                var local = new Vector2(point.X - floor.X, point.Z - floor.Z).Rotated(floor.Rotation);
                return Math.Abs(local.X) <= floor.Width / 2 && Math.Abs(local.Y) <= floor.Depth / 2;
            });
            Offer(distance, Vector3.Up, zone?.Color ?? room.FloorColor);
        }
        if (direction.Y > .001f) Offer((room.Height - origin.Y) / direction.Y, Vector3.Down, room.CeilingColor);
        if (room.UseDefaultShell)
        {
            if (Math.Abs(direction.X) > .001f)
            {
                float side = Math.Sign(direction.X);
                Offer((room.CenterX + side * room.Width / 2 - origin.X) / direction.X, new Vector3(-side, 0, 0), room.WallColor);
            }
            if (Math.Abs(direction.Z) > .001f)
            {
                float side = Math.Sign(direction.Z);
                Offer((room.CenterZ + side * room.Depth / 2 - origin.Z) / direction.Z, new Vector3(0, 0, -side), room.WallColor);
            }
        }
        foreach (var item in _project.Items)
        {
            if (item == owner || item.Kind is not ("wall" or "doorway" or "slidingdoor" or "windowwall" or "ceilingpanel")) continue;
            var half = new Vector3(item.Width, item.Height, item.Depth) / 2;
            var center = new Vector3(item.X, item.Kind == "ceilingpanel" ? item.Y : item.Y + half.Y, item.Z);
            var start = (origin - center).Rotated(Vector3.Up, -item.Rotation);
            var along = direction.Rotated(Vector3.Up, -item.Rotation);
            float enter = float.NegativeInfinity, exit = float.PositiveInfinity;
            int face = -1;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Math.Abs(along[axis]) < 1e-6f)
                {
                    if (Math.Abs(start[axis]) > half[axis]) { exit = float.NegativeInfinity; break; }
                    continue;
                }
                float near = (-Math.Sign(along[axis]) * half[axis] - start[axis]) / along[axis];
                float far = (Math.Sign(along[axis]) * half[axis] - start[axis]) / along[axis];
                if (near > enter) { enter = near; face = axis; }
                exit = Math.Min(exit, far);
            }
            if (face < 0 || enter > exit) continue;
            var normal = Vector3.Zero; normal[face] = -Math.Sign(along[face]);
            Offer(enter, normal.Rotated(Vector3.Up, item.Rotation), item.Color);
        }
        return best;
    }
}
