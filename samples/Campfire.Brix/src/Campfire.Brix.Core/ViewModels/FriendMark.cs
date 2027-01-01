using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using Campfire.Brix.Rendering;
using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml.Media;
using System.Numerics;
using Windows.UI;

namespace Campfire.Brix.ViewModels;

/// <summary>One friend on the display: its name in its own colour, and where it is in its story.</summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class FriendMark : SimpleViewModel
{
    private static readonly Brush LostBrush = CreateBrush(new Vector3(0.72f, 0.72f, 0.76f));
    private static readonly Brush FollowingBrush = CreateBrush(new Vector3(1f, 0.85f, 0.3f));
    private static readonly Brush HomeBrush = CreateBrush(new Vector3(0.45f, 1f, 0.5f));

    private readonly AnimalKind _kind;

    /// <summary>Initializes a new instance of the <see cref="FriendMark"/> class.</summary>
    /// <param name="kind">The friend.</param>
    public FriendMark(AnimalKind kind)
    {
        _kind = kind;
        string name = GameTexts.Name(kind);
        Name = char.ToUpperInvariant(name[0]) + name[1..];
        Brush = CreateBrush(FriendColors.Of(kind));
        NameBrush = CreateBrush(Vector3.Lerp(FriendColors.Of(kind), Vector3.One, 0.55f));
    }

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets the colour of the friend.</summary>
    public Brush Brush { get; }

    /// <summary>Gets a light tone of that colour, for the name.</summary>
    public Brush NameBrush { get; }

    private string _place = "lost";

    /// <summary>Gets where the friend is, in words.</summary>
    public string Place
    {
        get => _place;
        private set => SetProperty(ref _place, value);
    }

    private Brush _placeBrush = LostBrush;

    /// <summary>Gets the colour of those words: a friend that was found stands out.</summary>
    public Brush PlaceBrush
    {
        get => _placeBrush;
        private set => SetProperty(ref _placeBrush, value);
    }

    /// <summary>Shows the newest state.</summary>
    /// <param name="display">What the display shows now.</param>
    public void Show(Hosting.GameDisplay display)
    {
        FriendState state = display.StateOf(_kind);
        Place = state switch { FriendState.Lost => "lost", FriendState.Following => "found", _ => "home" };
        PlaceBrush = state switch { FriendState.Lost => LostBrush, FriendState.Following => FollowingBrush, _ => HomeBrush };
    }

    private static SolidColorBrush CreateBrush(Vector3 color) =>
        new(Color.FromArgb(255, (byte)(color.X * 255f), (byte)(color.Y * 255f), (byte)(color.Z * 255f)));
}
