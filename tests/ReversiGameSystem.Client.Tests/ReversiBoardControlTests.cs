using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Game;
using ReversiGameSystem.Preferences;
using ReversiGameSystem.Services;
using ReversiGameSystem.Views;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ReversiBoardControlTests
{
    [STATestMethod]
    [DataRow(false, 0)]
    [DataRow(true, 1)]
    public void Preview_MouseLeaves_KeepsOnlyPendingSelection(bool pending, int expectedCount)
    {
        ReversiBoardControl control = new ReversiBoardControl();
        ReversiBoard board = ReversiBoard.CreateInitial();
        BoardPosition position = new BoardPosition(2, 3);
        control.ShowInteractiveBoard(board, DiscColor.Black, board.GetValidMoves(DiscColor.Black));
        Grid interaction = (Grid)control.FindName("interactionGrid");
        Border square = interaction.Children.Cast<Border>()
            .Single(border => position.Equals(border.Tag));
        square.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0)
        {
            RoutedEvent = Mouse.MouseEnterEvent
        });
        if (pending)
        {
            control.ShowPendingPosition(position);
        }

        square.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0)
        {
            RoutedEvent = Mouse.MouseLeaveEvent
        });

        Assert.AreEqual(expectedCount, ((Grid)control.FindName("previewGrid")).Children.Count);
    }

    [STATestMethod]
    public void ShowBoard_ProfilePiecesWithoutPhoto_LoadsEmbeddedDefaultPicture()
    {
        UserPreferencesState.ApplyPreferences(new PlayerPreferences
        {
            PieceStyleCode = PlayerPreferences.ProfilePicturesPieceStyle
        });
        try
        {
            ReversiBoardControl control = new ReversiBoardControl();
            control.ShowBoard(ReversiBoard.CreateInitial());
            Grid pieces = (Grid)control.FindName("piecesGrid");
            Grid firstPiece = (Grid)pieces.Children[0];
            Ellipse disc = (Ellipse)firstPiece.Children[1];
            ImageBrush pictureBrush = (ImageBrush)disc.Fill;
            BitmapSource picture = (BitmapSource)pictureBrush.ImageSource;
            byte[] pixel = new byte[4];

            picture.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, pixel.Length, 0);

            Assert.IsGreaterThan(0, picture.PixelWidth);
        }
        finally
        {
            UserPreferencesState.Reset();
        }
    }
    [STATestMethod]
    [DataRow((byte)0)]
    [DataRow((byte)255)]
    public void ShowBoard_CustomBackground_KeepsGridContrast(byte backgroundLevel)
    {
        const int BoardPixels = 500;
        const int PixelBytes = 4;
        const double Resolution = 96;
        BitmapSource background = BitmapSource.Create(1, 1, Resolution, Resolution,
            PixelFormats.Bgra32, null,
            new byte[] { backgroundLevel, backgroundLevel, backgroundLevel, 255 }, PixelBytes);
        background.Freeze();
        UserPreferencesState.SetBoardBackground(background);
        UserPreferencesState.ApplyPreferences(new PlayerPreferences
        {
            UseCustomBoardBackground = true
        });
        try
        {
            ReversiBoardControl control = new ReversiBoardControl();
            control.ShowBoard(ReversiBoard.CreateInitial());
            control.Measure(new Size(BoardPixels, BoardPixels));
            control.Arrange(new Rect(0, 0, BoardPixels, BoardPixels));
            control.UpdateLayout();
            RenderTargetBitmap rendered = new RenderTargetBitmap(
                BoardPixels, BoardPixels, Resolution, Resolution, PixelFormats.Pbgra32);
            rendered.Render(control);
            const int SampleWidth = 5;
            byte[] pixels = new byte[SampleWidth * PixelBytes];

            rendered.CopyPixels(new Int32Rect(72, 30, SampleWidth, 1),
                pixels, pixels.Length, 0);
            byte minimum = byte.MaxValue;
            byte maximum = byte.MinValue;
            for (int offset = 0; offset < pixels.Length; offset += PixelBytes)
            {
                minimum = System.Math.Min(minimum, pixels[offset]);
                maximum = System.Math.Max(maximum, pixels[offset]);
            }

            const int MinimumContrast = 100;
            Assert.IsGreaterThanOrEqualTo(MinimumContrast, maximum - minimum);
        }
        finally
        {
            UserPreferencesState.Reset();
        }
    }

    [STATestMethod]
    public void ShowBoard_StandardPieces_HasLightAndDarkBorders()
    {
        UserPreferencesState.Reset();
        ReversiBoardControl control = new ReversiBoardControl();

        control.ShowBoard(ReversiBoard.CreateInitial());
        Grid pieces = (Grid)control.FindName("piecesGrid");
        Grid piece = (Grid)pieces.Children[0];
        Ellipse outerBorder = (Ellipse)piece.Children[0];
        Ellipse innerBorder = (Ellipse)piece.Children[1];

        Assert.AreEqual(Colors.Black, ((SolidColorBrush)outerBorder.Stroke).Color);
        Assert.AreEqual(Colors.White, ((SolidColorBrush)innerBorder.Stroke).Color);
    }
    [STATestMethod]
    public void ShowBoard_SystemWithProfilePieces_UsesRobotAvatar()
    {
        UserPreferencesState.ApplyPreferences(new PlayerPreferences
        {
            PieceStyleCode = PlayerPreferences.ProfilePicturesPieceStyle
        });
        try
        {
            ReversiBoardControl control = new ReversiBoardControl
            {
                SystemPlayerColor = DiscColor.White
            };
            control.ShowBoard(ReversiBoard.CreateInitial(), DiscColor.Black);
            Grid pieces = (Grid)control.FindName("piecesGrid");
            Grid systemPiece = (Grid)pieces.Children[0];
            Ellipse picture = (Ellipse)systemPiece.Children[1];
            BitmapImage avatar = (BitmapImage)((ImageBrush)picture.Fill).ImageSource;

            Assert.EndsWith("/SystemProfilePicture.png", avatar.UriSource.AbsoluteUri);
        }
        finally
        {
            UserPreferencesState.Reset();
        }
    }

    [STATestMethod]
    public void ShowBoard_CustomBackground_PreservesOriginalBoardMask()
    {
        const double Resolution = 96;
        BitmapSource background = BitmapSource.Create(1, 1, Resolution, Resolution,
            PixelFormats.Bgra32, null, new byte[] { 0, 0, 0, 255 }, 4);
        background.Freeze();
        UserPreferencesState.SetBoardBackground(background);
        UserPreferencesState.ApplyPreferences(new PlayerPreferences
        {
            UseCustomBoardBackground = true
        });
        try
        {
            ReversiBoardControl control = new ReversiBoardControl();

            control.ShowBoard(ReversiBoard.CreateInitial());
            Image originalMask = (Image)control.FindName("boardMaskImage");

            Assert.AreEqual(Visibility.Visible, originalMask.Visibility);
        }
        finally
        {
            UserPreferencesState.Reset();
        }
    }
    [STATestMethod]
    [DataRow(0, 0, false)]
    [DataRow(3, 3, false)]
    [DataRow(2, 3, true)]
    public void ShowInteractiveBoard_Square_HitTestingMatchesValidity(
        int row, int column, bool expectedHitTesting)
    {
        ReversiBoardControl control = new ReversiBoardControl();
        ReversiBoard board = ReversiBoard.CreateInitial();
        BoardPosition position = new BoardPosition(row, column);

        control.ShowInteractiveBoard(board, DiscColor.Black, board.GetValidMoves(DiscColor.Black));
        Grid interaction = (Grid)control.FindName("interactionGrid");
        Border square = interaction.Children.OfType<Border>()
            .Single(cell => position.Equals(cell.Tag));

        Assert.AreEqual(expectedHitTesting, square.IsHitTestVisible);
    }

    [STATestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(3, 3, 0)]
    [DataRow(2, 3, 1)]
    public void ShowInteractiveBoard_SquareClick_NotifiesOnlyValidPositions(
        int row, int column, int expectedSelections)
    {
        ReversiBoardControl control = new ReversiBoardControl();
        ReversiBoard board = ReversiBoard.CreateInitial();
        BoardPosition position = new BoardPosition(row, column);
        int selections = 0;
        control.SquareSelected += (sender, arguments) => selections++;
        control.ShowInteractiveBoard(board, DiscColor.Black, board.GetValidMoves(DiscColor.Black));
        Grid interaction = (Grid)control.FindName("interactionGrid");
        Border square = interaction.Children.OfType<Border>()
            .Single(cell => position.Equals(cell.Tag));

        square.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = UIElement.MouseLeftButtonUpEvent
        });

        Assert.AreEqual(expectedSelections, selections);
    }
}
