using System.Drawing;
using System.Numerics;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Navigation;
using CodeBrix.Platform.GameEngine.Physics.Movement.Scripted;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Physics.Movement; //was previously: Gondwana.Physics.Movement;
public sealed partial class MovementController
{
    private PathFollowMovementScript? _path;

    /// <summary>
    /// Raised on arrival at every cell of a way after the first one, the destination included.
    /// </summary>
    public event Action<Point>? WaypointReached;

    /// <summary>
    /// Raised with the destination when the object has arrived there, after
    /// <see cref="WaypointReached"/> and <see cref="ScriptedMovementStopped"/>.
    /// </summary>
    public event Action<Point>? PathCompleted;

    /// <summary>
    /// Raised with the intended destination when the movement ends before it: there is no way, the next
    /// step has become impossible and there is no other way, or something else has moved the object, for
    /// example the resolution of a collision.
    /// </summary>
    public event Action<Point>? PathBlocked;

    /// <summary>
    /// Moves the object along a way that has been found before. The movement ends with
    /// <see cref="PathBlocked"/> when a step of it has become impossible.
    /// </summary>
    /// <param name="path">The way. It must begin at the cell nearest to the object.</param>
    /// <param name="speed">The speed in cells per second, greater than zero.</param>
    /// <returns>This controller, for method chaining.</returns>
    /// <remarks>
    /// This is a scripted movement: <see cref="IsScripted"/>, <see cref="CancelScript"/> and
    /// <see cref="OnComplete(Action)"/> work as for <c>MoveTo</c>. Use
    /// <see cref="NavigateTo(NavigationGrid, Point, float)"/> to look for another way when the first one
    /// is blocked.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// Thrown when the path begins elsewhere, was not found, or belongs to another layer.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="speed"/> is not greater than zero.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the object does not move in grid coordinates.</exception>
    public MovementController FollowPath(NavigationPath path, float speed)
    {
        ArgumentNullException.ThrowIfNull(path);
        var start = GetPathStart(path.Grid, speed);

        if (!path.Found || path.Waypoints[0] != start)
            throw new ArgumentException("The path must start at the mover's current cell.", nameof(path));

        return StartPath(path, path.Waypoints[^1], speed, replan: false);
    }

    /// <summary>
    /// Finds the cheapest way to a cell and moves the object along it, with the movement rules of the
    /// sprite's navigation profile if it has one. When the next step has become impossible, another way is
    /// looked for.
    /// </summary>
    /// <param name="navigation">The map to search.</param>
    /// <param name="destination">The cell to go to.</param>
    /// <param name="speed">The speed in cells per second, greater than zero.</param>
    /// <returns>This controller, for method chaining.</returns>
    /// <remarks>
    /// When there is no way, <see cref="PathBlocked"/> is raised at the next movement update, so handlers may
    /// be added after this call. Between two cells the object moves in a straight line; it goes on to the
    /// next cell within the same update when time is left, so the speed does not depend on the frame rate.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when the map belongs to another layer.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="speed"/> is not greater than zero.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the object does not move in grid coordinates.</exception>
    public MovementController NavigateTo(NavigationGrid navigation, Point destination, float speed) =>
        NavigateTo(navigation, destination, speed, (_mover as Sprite)?.NavigationProfile);

    /// <summary>
    /// Finds the cheapest way to a cell and moves the object along it, with the given movement rules instead
    /// of those of the sprite. When the next step has become impossible, another way is looked for with the
    /// same rules.
    /// </summary>
    /// <param name="navigation">The map to search.</param>
    /// <param name="destination">The cell to go to.</param>
    /// <param name="speed">The speed in cells per second, greater than zero.</param>
    /// <param name="profile">The movement rules, or <see langword="null"/> for those of the map alone.</param>
    /// <returns>This controller, for method chaining.</returns>
    /// <inheritdoc cref="NavigateTo(NavigationGrid, Point, float)" path="/remarks"/>
    public MovementController NavigateTo(
        NavigationGrid navigation,
        Point destination,
        float speed,
        NavigationProfile? profile)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        var start = GetPathStart(navigation, speed);
        var path = navigation.FindPath(start, destination, profile);
        return StartPath(path, destination, speed, replan: true);
    }

    private Point GetPathStart(NavigationGrid navigation, float speed)
    {
        if (speed <= 0 || !float.IsFinite(speed))
            throw new ArgumentOutOfRangeException(nameof(speed));

        if (_mover.PositionSpace != MovementSpace.Grid)
            throw new InvalidOperationException("A navigation path requires a grid-space mover.");

        if (navigation.Layer is { } layer && layer != _sceneLayer)
            throw new ArgumentException("The navigation grid belongs to a different scene layer.", nameof(navigation));

        var position = _mover.GetPosition();
        var nearest = new PointF(MathF.Round(position.X), MathF.Round(position.Y));

        // On a wrapped map a fractional start just past the last column can round to column zero.
        return Point.Round(navigation.Layer?.WrapGrid(nearest) ?? nearest);
    }

    private MovementController StartPath(
        NavigationPath path,
        Point destination,
        float speed,
        bool replan)
    {
        var script = new ScriptedMovement
        {
            Type = MovementScriptType.FollowPath,
            Origin = _mover.GetPosition(),
            Target = new Vector2(destination.X, destination.Y),
            SpeedPerSec = speed
        };

        var route = new PathFollowMovementScript(
            path,
            destination,
            script.Origin,
            replan);

        return StartScript(script, route);
    }

    private bool AdvancePath(PathFollowMovementScript route, float dt)
    {
        // One script owns the whole trip. If a frame crosses a corner, spend the
        // remaining distance along the next edge instead of cutting across it.
        float distanceLeft = _state.Script.SpeedPerSec * dt;

        if (!CanContinuePath(route))
            return true;

        while (distanceLeft > 0)
        {
            bool stepOpen = route.PrepareNextStep();

            if (!CanContinuePath(route, stepOpen))
                break;

            bool arrived = route.MoveTowardWaypoint(ref distanceLeft);

            if (_mover.GetPosition() != route.Position)
                _mover.SetPosition(route.Position);

            // SpriteMoved and WaypointReached may each move or remove the sprite,
            // even on the last step. Recheck before sending the next notification.
            if (!CanContinuePath(route) || !arrived)
                break;

            if (route.NextIndex > 0)
                WaypointReached?.Invoke(route.Waypoint);

            if (!CanContinuePath(route))
                break;

            if (route.AtLastWaypoint)
            {
                CompleteScript();

                if (_mover is not Sprite { _pendingDispose: true })
                    PathCompleted?.Invoke(route.Destination);

                break;
            }

            route.NextIndex++;
        }

        return true;
    }

    private bool CanContinuePath(PathFollowMovementScript route, bool stepOpen = true)
    {
        // A callback may already have started a different script. Leave it alone.
        if (_path != route)
            return false;

        // Public sprite removal is deferred until the end of the movement pass.
        bool removing = _mover is Sprite { _pendingDispose: true };

        if (!removing && stepOpen && _mover.GetPosition() == route.Position)
            return true;

        CancelScript();

        if (!removing)
            PathBlocked?.Invoke(route.Destination);

        return false;
    }
}
