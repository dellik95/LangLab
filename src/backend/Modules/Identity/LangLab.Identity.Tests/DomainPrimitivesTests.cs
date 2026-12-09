using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class DomainPrimitivesTests
{
    [Fact]
    public void Email_Create_NormalizesToLowercaseAndUpperInvariant()
    {
        var outcome = Email.Create("  Student@LangLab.EU  ");

        var email = outcome switch
        {
            Email value => value,
            DomainFailure failure => throw new Xunit.Sdk.XunitException($"Unexpected failure: {failure}")
        };

        Assert.Equal("student@langlab.eu", email.Value);
        Assert.Equal("STUDENT@LANGLAB.EU", email.Normalized);
    }

    [Fact]
    public void Email_Create_InvalidFormat_ReturnsValidationFailure()
    {
        var outcome = Email.Create("not-an-email");

        var validation = outcome switch
        {
            Email => throw new Xunit.Sdk.XunitException("Expected validation failure."),
            DomainFailure failure => failure switch
            {
                ValidationFailure vf => vf,
                _ => throw new Xunit.Sdk.XunitException($"Expected ValidationFailure, got {failure}")
            }
        };

        Assert.Equal(ErrorCodes.InvalidEmail, validation.Code);
        Assert.Contains(FieldNames.Email, validation.FieldErrors.Keys);
    }
}
