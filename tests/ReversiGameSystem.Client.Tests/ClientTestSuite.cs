using System;
using System.Collections.Generic;

namespace ReversiGameSystem.Client.Tests;

internal static class ClientTestSuite
{
    internal static Action[] CreateTests()
    {
        List<Action> tests = new List<Action>();
        tests.AddRange(CreateEmailPolicyTests());
        tests.AddRange(CreateGuestUsernamePolicyTests());
        tests.AddRange(CreateInstructionsServiceTests());
        tests.AddRange(CreateMatchCodePolicyTests());
        tests.AddRange(CreatePasswordPolicyTests());
        tests.AddRange(CreateReversiBoardTests());
        tests.AddRange(CreateTurnTimePolicyTests());
        tests.AddRange(CreateUsernamePolicyTests());
        return tests.ToArray();
    }

    private static Action[] CreateEmailPolicyTests()
    {
        EmailPolicyTests tests = new EmailPolicyTests();
        return new Action[]
        {
            tests.Validate_OrdinaryAddress_ReturnsNone,
            tests.Validate_TaggedAddress_ReturnsNone,
            tests.Validate_InternationalizedDomain_ReturnsNone,
            tests.Validate_AddressAtMaximumLength_ReturnsNone,
            tests.Validate_AddressAboveMaximumLength_ReturnsTooLong,
            tests.Validate_MissingAtSign_ReturnsInvalidStructure,
            tests.Validate_MultipleAtSigns_ReturnsInvalidStructure,
            tests.Validate_ConsecutiveLocalDots_ReturnsInvalidLocalPart,
            tests.Validate_LocalPartAboveMaximum_ReturnsInvalidLocalPart,
            tests.Validate_AccentedLocalPart_ReturnsInvalidLocalPart,
            tests.Validate_DisplayName_ReturnsInvalidLocalPart,
            tests.Validate_SingleLabelDomain_ReturnsInvalidDomain,
            tests.Validate_HyphenAtDomainStart_ReturnsInvalidDomain,
            tests.Validate_ConsecutiveDomainDots_ReturnsInvalidDomain,
            tests.Validate_TrailingDomainDot_ReturnsInvalidDomain,
            tests.Validate_DomainLabelAboveMaximum_ReturnsInvalidDomain,
        };
    }

    private static Action[] CreateGuestUsernamePolicyTests()
    {
        GuestUsernamePolicyTests tests = new GuestUsernamePolicyTests();
        return new Action[]
        {
            tests.Validate_ValidName_ReturnsNone,
            tests.Validate_WhitespaceOnly_ReturnsMissing,
            tests.Normalize_NameWithOuterWhitespace_ReturnsBaseName,
        };
    }

    private static Action[] CreateInstructionsServiceTests()
    {
        InstructionsServiceTests tests = new InstructionsServiceTests();
        return new Action[]
        {
            tests.LoadGeneral_CompleteResources_ReturnsContent,
            tests.LoadForMatch_CompleteResources_AddsContext,
            tests.LoadGeneral_MissingResource_PropagatesFailure,
            tests.LoadForMatch_InvalidFormat_PropagatesFailure,
        };
    }

    private static Action[] CreateMatchCodePolicyTests()
    {
        MatchCodePolicyTests tests = new MatchCodePolicyTests();
        return new Action[]
        {
            tests.Normalize_LowercaseCode_ReturnsUppercaseCode,
            () => tests.IsValid_IncorrectLength_ReturnsFalse("ABC12"),
            () => tests.IsValid_IncorrectLength_ReturnsFalse("ABC2345"),
            tests.IsValid_AmbiguousCharacters_ReturnsFalse,
        };
    }

    private static Action[] CreatePasswordPolicyTests()
    {
        PasswordPolicyTests tests = new PasswordPolicyTests();
        return new Action[]
        {
            tests.Validate_SevenCharacters_ReturnsTooShort,
            tests.Validate_EightCharacters_ReturnsNone,
            tests.Validate_AsteriskAsSymbol_ReturnsNone,
            tests.Validate_UnicodeLettersAndDigits_ReturnsNone,
            tests.Validate_OneHundredTwentyEightCharacters_ReturnsNone,
            tests.Validate_OneHundredTwentyNineCharacters_ReturnsTooLong,
            tests.Validate_SupplementarySymbols_CountsCodePoints,
            tests.Validate_WithoutUppercase_ReturnsMissingUppercaseLetter,
            tests.Validate_WithoutLowercase_ReturnsMissingLowercaseLetter,
            tests.Validate_WithoutDigit_ReturnsMissingDigit,
            tests.Validate_WithoutSymbol_ReturnsMissingSymbol,
            tests.Validate_SpaceWithoutSymbol_ReturnsMissingSymbol,
            tests.Validate_ControlCharacter_ReturnsUnsupportedCharacter,
            tests.Validate_LineSeparator_ReturnsUnsupportedCharacter,
            tests.Validate_InvisibleFormatCharacter_ReturnsUnsupportedCharacter,
            tests.Validate_UnpairedSurrogate_ReturnsUnsupportedCharacter,
        };
    }

    private static Action[] CreateReversiBoardTests()
    {
        ReversiBoardTests tests = new ReversiBoardTests();
        return new Action[]
        {
            tests.CreateInitial_HasStandardFourCenterDiscs,
            tests.CreateInitial_HasTwoDiscsOfEachColor,
            tests.GetValidMoves_InitialBlackTurn_ReturnsFourPositions,
            tests.FromRows_ValidSnapshot_ParsesEveryCell,
            tests.FromRows_InvalidCell_ThrowsArgumentException,
        };
    }

    private static Action[] CreateTurnTimePolicyTests()
    {
        TurnTimePolicyTests tests = new TurnTimePolicyTests();
        return new Action[]
        {
            tests.IsValid_DefaultValue_ReturnsTrue,
            tests.IsValid_MinimumAndMaximum_ReturnTrue,
            tests.IsValid_OutsideRange_ReturnsFalse,
        };
    }

    private static Action[] CreateUsernamePolicyTests()
    {
        UsernamePolicyTests tests = new UsernamePolicyTests();
        return new Action[]
        {
            tests.Validate_ValidUsername_ReturnsNone,
            tests.Validate_UsernameWithUnderscore_ReturnsNone,
            tests.Validate_EmptyUsername_ReturnsMissing,
            tests.Validate_TooShortUsername_ReturnsInvalidLength,
            tests.Validate_TooLongUsername_ReturnsInvalidLength,
            tests.Validate_LeadingUnderscore_ReturnsInvalidCharacters,
            tests.Validate_UsernameWithSpace_ReturnsInvalidCharacters,
        };
    }
}
