using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Views.Controls;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class CodeInputTests
{
    private const string OriginalCode = "654321";

    [TestMethod]
    public void ReplaceCode_LeadingZeros_PreservesCompleteCode()
    {
        void VerifyLeadingZeros(CodeInput input)
        {
            const string ExpectedCode = "001234";

            input.ReplaceCode(ExpectedCode);

            Assert.AreEqual(ExpectedCode, input.Code);
        }
        VerifyControl(VerifyLeadingZeros);
    }

    [TestMethod]
    public void ReplaceCode_InvalidCharacters_PreservesPreviousCode()
    {
        void VerifyRejectedReplacement(CodeInput input)
        {
            input.ReplaceCode(OriginalCode);

            input.ReplaceCode("12A456");

            Assert.AreEqual(OriginalCode, input.Code);
        }
        VerifyControl(VerifyRejectedReplacement);
    }

    [TestMethod]
    public void InsertCode_TooLong_DoesNotTruncatePastedText()
    {
        void VerifyOverflow(CodeInput input)
        {
            input.ReplaceCode(OriginalCode);

            input.InsertCode("1234567");

            Assert.AreEqual(OriginalCode, input.Code);
        }
        VerifyControl(VerifyOverflow);
    }

    [TestMethod]
    public void InsertCode_FullCodeFromMiddle_ReplacesAllCharacters()
    {
        void VerifyFullInsertion(CodeInput input)
        {
            input.ReplaceCode("123456");

            input.InsertCode(OriginalCode, startIndex: 3);

            Assert.AreEqual(OriginalCode, input.Code);
        }
        VerifyControl(VerifyFullInsertion);
    }

    [TestMethod]
    public void InsertCode_PartialCode_PreservesOtherPositions()
    {
        void VerifyPartialInsertion(CodeInput input)
        {
            input.ReplaceCode("123456");

            input.InsertCode("98", startIndex: 2);

            Assert.AreEqual("129856", input.Code);
        }
        VerifyControl(VerifyPartialInsertion);
    }

    [TestMethod]
    public void ReplaceCode_MatchLetters_NormalizesUppercase()
    {
        void VerifyMatchCode(CodeInput input)
        {
            input.Kind = CodeKind.Match;

            input.ReplaceCode("ab2345");

            Assert.AreEqual("AB2345", input.Code);
        }
        VerifyControl(VerifyMatchCode);
    }

    [TestMethod]
    [DataRow("AB0234")]
    [DataRow("AB1234")]
    [DataRow("ABI234")]
    [DataRow("ABO234")]
    public void ReplaceCode_AmbiguousMatchCharacter_RejectsInput(string code)
    {
        void VerifyMatchCharacter(CodeInput input)
        {
            input.Kind = CodeKind.Match;

            bool actualAccepted = input.ReplaceCode(code);

            Assert.IsFalse(actualAccepted);
        }
        VerifyControl(VerifyMatchCharacter);
    }

    [TestMethod]
    public void IsComplete_MissingCharacters_DisablesCompletion()
    {
        void VerifyIncompleteCode(CodeInput input)
        {
            input.ReplaceCode("12345");

            Assert.IsFalse(input.IsComplete);
        }
        VerifyControl(VerifyIncompleteCode);
    }

    [TestMethod]
    public void Paste_FullCode_DistributesCharactersAcrossCells()
    {
        void VerifyPasting(CodeInput input)
        {
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox selected = (TextBox)cells.Children[2];
            DataObject data = new DataObject(DataFormats.UnicodeText, OriginalCode);
            DataObjectPastingEventArgs paste = new DataObjectPastingEventArgs(
                data, false, DataFormats.UnicodeText)
            {
                RoutedEvent = DataObject.PastingEvent
            };

            selected.RaiseEvent(paste);

            Assert.AreEqual(OriginalCode, input.Code);
        }
        VerifyControl(VerifyPasting);
    }

    [TestMethod]
    public void TextInput_TypedCharacter_UsesSameValidationAsPaste()
    {
        void VerifyTyping(CodeInput input)
        {
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox selected = (TextBox)cells.Children[0];
            TextComposition composition = new TextComposition(InputManager.Current, selected, "7");
            TextCompositionEventArgs typing = new TextCompositionEventArgs(
                Keyboard.PrimaryDevice, composition)
            {
                RoutedEvent = TextCompositionManager.PreviewTextInputEvent
            };

            selected.RaiseEvent(typing);

            Assert.AreEqual("7", input.Code);
        }
        VerifyControl(VerifyTyping);
    }

    [TestMethod]
    public void FocusCode_PartialCode_SelectsFirstEmptyCharacter()
    {
        void VerifyFocus(FrameworkElement control, Window window)
        {
            CodeInput input = (CodeInput)control;
            input.ReplaceCode("12");
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox expectedFocus = (TextBox)cells.Children[2];

            input.FocusCode();
            IInputElement actualFocus = FocusManager.GetFocusedElement(window);

            Assert.AreSame(expectedFocus, actualFocus);
        }
        WpfTestApplication.Current.VerifyLoadedControl(() => new CodeInput(), VerifyFocus);
    }

    [TestMethod]
    public void Backspace_EmptyCell_RemovesPreviousCharacter()
    {
        void VerifyBackspace(FrameworkElement control, Window window)
        {
            CodeInput input = (CodeInput)control;
            input.ReplaceCode("12");
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox selected = (TextBox)cells.Children[2];
            PresentationSource source = PresentationSource.FromVisual(window)
                ?? throw new InvalidOperationException(
                    "The test window has no presentation source.");
            KeyEventArgs key = new KeyEventArgs(Keyboard.PrimaryDevice,
                source, Environment.TickCount, Key.Back)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            };

            selected.RaiseEvent(key);

            Assert.AreEqual("1", input.Code);
        }
        WpfTestApplication.Current.VerifyLoadedControl(() => new CodeInput(), VerifyBackspace);
    }

    [TestMethod]
    public void RightArrow_FirstCell_MovesFocusToNextCharacter()
    {
        void VerifyArrow(FrameworkElement control, Window window)
        {
            CodeInput input = (CodeInput)control;
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox selected = (TextBox)cells.Children[0];
            TextBox expectedFocus = (TextBox)cells.Children[1];
            PresentationSource source = PresentationSource.FromVisual(window)
                ?? throw new InvalidOperationException(
                    "The test window has no presentation source.");
            KeyEventArgs key = new KeyEventArgs(Keyboard.PrimaryDevice,
                source, Environment.TickCount, Key.Right)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent
            };

            selected.RaiseEvent(key);
            IInputElement actualFocus = FocusManager.GetFocusedElement(window);

            Assert.AreSame(expectedFocus, actualFocus);
        }
        WpfTestApplication.Current.VerifyLoadedControl(() => new CodeInput(), VerifyArrow);
    }

    [TestMethod]
    public void TabNavigation_FirstCell_LeavesCodeAsOneGroup()
    {
        FrameworkElement CreateForm()
        {
            StackPanel form = new StackPanel();
            form.Children.Add(new CodeInput());
            form.Children.Add(new TextBox());
            return form;
        }

        void VerifyNavigation(FrameworkElement control, Window window)
        {
            StackPanel form = (StackPanel)control;
            CodeInput input = (CodeInput)form.Children[0];
            TextBox expectedFocus = (TextBox)form.Children[1];
            Panel cells = (Panel)input.FindName("codeCellsPanel");
            TextBox selected = (TextBox)cells.Children[0];
            input.FocusCode();

            selected.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            IInputElement actualFocus = FocusManager.GetFocusedElement(window);

            Assert.AreSame(expectedFocus, actualFocus);
        }
        WpfTestApplication.Current.VerifyLoadedControl(CreateForm, VerifyNavigation);
    }

    private static void VerifyControl(Action<CodeInput> verification)
    {
        void VerifyCodeControl()
        {
            CodeInput input = new CodeInput();
            verification(input);
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCodeControl);
    }
}
