using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using Campfire.Brix.Game.Play;

namespace Campfire.Brix.Game.Texts;

/// <summary>The words of the game that depend on what is happening. They are plain ASCII, so every font has them.</summary>
public static class GameTexts
{
    /// <summary>Gets the name of a friend.</summary>
    /// <param name="kind">The friend.</param>
    /// <returns>The name in lower case.</returns>
    public static string Name(AnimalKind kind) => kind switch
    {
        AnimalKind.Cat => "cat",
        AnimalKind.Dog => "dog",
        AnimalKind.Pig => "pig",
        AnimalKind.Bunny => "bunny",
        _ => "panda",
    };

    /// <summary>Describes how strong the fire is.</summary>
    /// <param name="fire">The strength, from 0 to 1.</param>
    /// <param name="balance">The numbers of the game.</param>
    /// <returns>The words.</returns>
    public static string Fire(float fire, GameBalance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (fire <= 0f)
            return "out";
        if (fire < balance.VeryLowFire)
            return "almost out!";
        if (fire < balance.LowFire)
            return "low!";
        return fire < 0.66f ? "burning" : "burning well";
    }

    /// <summary>Describes what the player can do now.</summary>
    /// <param name="hint">The hint.</param>
    /// <param name="wood">The name of the key or button for the wood.</param>
    /// <param name="call">The name of the key or button that calls the friends.</param>
    /// <returns>The words; empty for no hint.</returns>
    public static string Hint(GameHint hint, string wood, string call) => hint switch
    {
        GameHint.TakeWood => Press(wood) + " to pick up the wood",
        GameHint.HandsFull => "You cannot carry more. Bring the wood to the campfire",
        GameHint.FeedFire => Press(wood) + " to put the wood on the fire",
        GameHint.FireIsStrong => "The fire is strong. Keep your wood for later",
        GameHint.BringWood => "The fire is low! Bring your wood to the campfire",
        GameHint.FindWood => "The fire is low! Fireflies show you where wood lies",
        GameHint.LeadHome => "Lead your friends back to the campfire",
        GameHint.CallFriends => Press(call) + " to call your friends",
        _ => string.Empty,
    };

    /// <summary>Describes something that happened.</summary>
    /// <param name="happened">What happened.</param>
    /// <param name="state">The game at the end of that step.</param>
    /// <returns>The words; empty if it needs none.</returns>
    public static string Message(in GameEvent happened, GameSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return happened.Kind switch
        {
            GameEventKind.Answered => Answer(happened.Friend, state),
            GameEventKind.Found => $"You found the {Name(happened.Friend)}! It follows you now",
            GameEventKind.CameHome => $"The {Name(happened.Friend)} is home!",
            GameEventKind.FireFed => "The fire grows",
            _ => string.Empty,
        };
    }

    /// <summary>Describes where a place is, seen from the camera behind the fox.</summary>
    /// <param name="state">The game.</param>
    /// <param name="place">The place.</param>
    /// <returns>The words.</returns>
    public static string Direction(GameSnapshot state, Vector2 place)
    {
        ArgumentNullException.ThrowIfNull(state);
        float turn = Headings.Turn(state.CameraHeading, Headings.Of(place - state.Fox.Position));
        return MathF.Abs(turn) switch
        {
            < MathF.PI / 4f => "ahead of you",
            > MathF.PI * 3f / 4f => "behind you",
            _ => turn > 0f ? "to your left" : "to your right",
        };
    }

    /// <summary>Describes a distance.</summary>
    /// <param name="metres">The distance.</param>
    /// <returns>The words.</returns>
    public static string Distance(float metres) => metres switch
    {
        < 12f => "very near",
        < 24f => "not far",
        _ => "far away",
    };

    /// <summary>Describes how long a game was.</summary>
    /// <param name="seconds">The time.</param>
    /// <returns>The words.</returns>
    public static string Duration(float seconds)
    {
        int minutes = (int)seconds / 60;
        int rest = (int)seconds % 60;
        string restText = rest == 1 ? "1 second" : $"{rest} seconds";
        return minutes == 0 ? restText : $"{(minutes == 1 ? "1 minute" : $"{minutes} minutes")} and {restText}";
    }

    /// <summary>Describes the end of a game that was won.</summary>
    /// <param name="state">The game.</param>
    /// <returns>The words.</returns>
    public static string Won(GameSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return $"All five friends are safe at the campfire. You needed {Duration(state.PlayedSeconds)}.";
    }

    /// <summary>Describes the end of a game that was lost.</summary>
    /// <param name="state">The game.</param>
    /// <returns>The words.</returns>
    public static string Lost(GameSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return $"It is dark now, and {StillMissing(state)} {(state.FriendsHome == 4 ? "is" : "are")} still out there. Bring wood to the fire before you walk far, and again when it is low.";
    }

    /// <summary>Lists the friends that are not at the camp.</summary>
    /// <param name="state">The game.</param>
    /// <returns>For example "the cat, the dog and the pig"; empty if all are home.</returns>
    public static string StillMissing(GameSnapshot state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var names = new List<string>();
        foreach (FriendSnapshot friend in state.Friends)
        {
            if (friend.State != FriendState.Home)
                names.Add("the " + Name(friend.Kind));
        }

        return names.Count switch
        {
            0 => string.Empty,
            1 => names[0],
            _ => string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[^1],
        };
    }

    private static string Answer(AnimalKind kind, GameSnapshot state)
    {
        Vector2 place = state.Friends[(int)kind].Pose.Position;
        return $"The {Name(kind)} answers: {Direction(state, place)}, {Distance(Vector2.Distance(place, state.Fox.Position))}";
    }

    // The long key has no name of one word.
    private static string Press(string name) => name == "Space bar" ? "Press the space bar" : "Press " + name;
}
