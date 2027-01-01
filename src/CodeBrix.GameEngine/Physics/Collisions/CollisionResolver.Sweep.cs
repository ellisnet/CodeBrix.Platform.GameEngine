using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using CodeBrix.GameEngine.Drawing.Sprites;

namespace CodeBrix.GameEngine.Physics.Collisions;

// The opt-in resolution of movers that must not pass through walls. Such a mover is pushed back out of the side it
// came in by. One that moved more than half its own size since the last step is taken back to where it was and moved
// again in short steps, and each axis stops at the first solid it meets.
internal sealed partial class CollisionResolver
{
    /// <summary>The most short steps one move is divided into.</summary>
    internal const int MaxSweepSubsteps = 64;

    // What is left of an overlap after the additions of a sweep is not a contact.
    private const float TouchTolerance = 1f / 64f;

    private readonly List<(ICollider Mover, ICollisionMovableEntity Owner)> _swept = [];
    private readonly List<(ColliderInstance Instance, float Depth, int Order)> _solids = [];
    private readonly HashSet<CollisionManager.ColliderPair> _reported = [];

    private bool IsSwept(ICollider mover) =>
        (mover.Owner as Sprite)?.SweepFastMovement ?? _world.SceneLayer?.SweepFastMovers ?? false;

    private void ResolveSwept(ICollider mover, ICollisionMovableEntity owner)
    {
        Rectangle area = owner.CollisionArea;

        if (area.Width <= 0 || area.Height <= 0)
        {
            _world.ForgetMotion(mover);
            return;
        }

        _swept.Add((mover, owner));

        if (mover.ResponseType == CollisionResponseType.Trigger)
            return;

        var landed = Aabb.FromRectangle(area);
        Vector2 motion = _world.GetMotion(mover, landed);
        int substeps = GetSubsteps(motion, landed);
        Aabb current = landed;
        bool hitX = false, hitY = false;

        if (substeps == 1)
        {
            PushOut(mover, motion, ref current, ref hitX, ref hitY);
        }
        else
        {
            Vector2 part = motion / substeps;
            current = Move(landed, -motion);

            for (int i = 0; i < substeps; i++)
            {
                var step = new Vector2(hitX ? 0f : part.X, hitY ? 0f : part.Y);
                if (step == Vector2.Zero)
                    break;

                current = Move(current, step);
                PushOut(mover, step, ref current, ref hitX, ref hitY);
            }
        }

        int dx = (int)MathF.Round(current.MinX - landed.MinX);
        int dy = (int)MathF.Round(current.MinY - landed.MinY);

        if (dx != 0 || dy != 0)
            owner.TranslateWorldPx(dx, dy);

        if (hitX || hitY)
            owner.CancelVelocityComponent(hitX, hitY);
    }

    /// <summary>
    /// Reports the triggers the swept movers touched on their way, and keeps where they ended for the next step.
    /// </summary>
    private void FinishSwept()
    {
        foreach (var (mover, owner) in _swept)
        {
            if (!_world.IsDynamicMember(mover))
                continue;

            var end = Aabb.FromRectangle(owner.CollisionArea);
            Vector2 path = _world.GetMotion(mover, end);
            int samples = GetSubsteps(path, end);

            for (int i = 1; i <= samples; i++)
                ReportTriggers(mover, Move(end, -path * ((samples - i) / (float)samples)));
        }

        foreach (var (mover, owner) in _swept)
        {
            // what follows a push-out may have removed the mover
            if (_world.IsDynamicMember(mover))
                _world.RememberBounds(mover, Aabb.FromRectangle(owner.CollisionArea));
        }

        _swept.Clear();
        _reported.Clear();
    }

    private void ReportTriggers(ICollider mover, in Aabb at)
    {
        _world.QueryInstances(at, mover.CollisionGroup, mover.CollidesWith, _queryResults, ignore: mover);

        foreach (var (other, bounds) in _queryResults)
        {
            if (mover.ResponseType != CollisionResponseType.Trigger && other.ResponseType != CollisionResponseType.Trigger)
                continue;

            if (!_reported.Add(new(mover, other)))
                continue;

            TriggerOverlap?.Invoke(mover, other, Overlap(at, bounds));
            Report(mover, other, ContactKind.Trigger, Vector2.Zero);
        }
    }

    // Pushes the mover out of every solid it overlaps, the deepest first, so that a body that slides over a row of
    // tiles does not catch on their edges.
    private void PushOut(ICollider mover, Vector2 motion, ref Aabb current, ref bool hitX, ref bool hitY)
    {
        _world.QueryInstances(current, mover.CollisionGroup, mover.CollidesWith, _queryResults, ignore: mover);
        _solids.Clear();

        foreach (var instance in _queryResults)
        {
            if (instance.Collider.ResponseType != CollisionResponseType.Solid)
                continue;

            Vector2 overlap = OverlapSize(current, instance.BoundsWorldPx);
            _solids.Add((instance, overlap.X * overlap.Y, _solids.Count));
        }

        _solids.Sort(static (a, b) => a.Depth == b.Depth ? a.Order.CompareTo(b.Order) : b.Depth.CompareTo(a.Depth));

        foreach (var (instance, _, _) in _solids)
        {
            Aabb before = current;
            if (GetPush(current, instance.BoundsWorldPx, motion) is not { } push)
                continue;

            current = Move(current, push);
            hitX |= push.X != 0f;
            hitY |= push.Y != 0f;

            if (!_reported.Add(new(mover, instance.Collider)))
                continue;

            SolidOverlap?.Invoke(mover, instance.Collider, Overlap(before, instance.BoundsWorldPx));
            Report(mover, instance.Collider, ContactKind.Solid, push);
        }
    }

    // Takes the mover back out of the side it came in by; when it came in over a corner, out of the side it crossed
    // last. Without a motion, or when it was inside before, out of the side with the smallest overlap.
    private static Vector2? GetPush(in Aabb mover, in Aabb other, Vector2 motion)
    {
        Vector2 overlap = OverlapSize(mover, other);
        if (overlap.X <= TouchTolerance || overlap.Y <= TouchTolerance)
            return null;

        if (motion != Vector2.Zero)
        {
            Aabb before = Move(mover, -motion);
            bool clearX = before.MaxX <= other.MinX + TouchTolerance || before.MinX >= other.MaxX - TouchTolerance;
            bool clearY = before.MaxY <= other.MinY + TouchTolerance || before.MinY >= other.MaxY - TouchTolerance;

            if (clearX && clearY)
            {
                float timeX = EntryTime(other.MinX - before.MaxX, before.MinX - other.MaxX, motion.X);
                float timeY = EntryTime(other.MinY - before.MaxY, before.MinY - other.MaxY, motion.Y);
                clearX = timeX >= timeY;
                clearY = !clearX;
            }

            if (clearX)
                return new(before.MaxX <= other.MinX + TouchTolerance ? other.MinX - mover.MaxX : other.MaxX - mover.MinX, 0f);

            if (clearY)
                return new(0f, before.MaxY <= other.MinY + TouchTolerance ? other.MinY - mover.MaxY : other.MaxY - mover.MinY);
        }

        return overlap.X < overlap.Y
            ? new(mover.Center.X > other.Center.X ? overlap.X : -overlap.X, 0f)
            : new(0f, mover.Center.Y > other.Center.Y ? overlap.Y : -overlap.Y);
    }

    private static float EntryTime(float gapBefore, float gapAfter, float motion) => motion switch
    {
        > 0f => gapBefore / motion,
        < 0f => gapAfter / -motion,
        _ => float.NegativeInfinity
    };

    private static int GetSubsteps(Vector2 motion, in Aabb bounds)
    {
        float ratio = MathF.Max(
            MathF.Abs(motion.X) / MathF.Max(bounds.Width * 0.5f, 0.5f),
            MathF.Abs(motion.Y) / MathF.Max(bounds.Height * 0.5f, 0.5f));

        return ratio > 1f ? (int)Math.Clamp(MathF.Ceiling(ratio), 2f, MaxSweepSubsteps) : 1;
    }

    private static Aabb Move(in Aabb bounds, Vector2 by)
    {
        float x = bounds.MinX + by.X, y = bounds.MinY + by.Y;
        return new(x, y, x + bounds.Width, y + bounds.Height);
    }

    private static Vector2 OverlapSize(in Aabb a, in Aabb b) => new(
        MathF.Min(a.MaxX, b.MaxX) - MathF.Max(a.MinX, b.MinX),
        MathF.Min(a.MaxY, b.MaxY) - MathF.Max(a.MinY, b.MinY));

    private static Rectangle Overlap(in Aabb a, in Aabb b) => Rectangle.FromLTRB(
        (int)MathF.Floor(MathF.Max(a.MinX, b.MinX)),
        (int)MathF.Floor(MathF.Max(a.MinY, b.MinY)),
        (int)MathF.Ceiling(MathF.Min(a.MaxX, b.MaxX)),
        (int)MathF.Ceiling(MathF.Min(a.MaxY, b.MaxY)));
}
