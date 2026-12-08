namespace Unifesspa.UniPlus.Publicacoes.Application.UnitTests.Validators;

using System.Diagnostics.CodeAnalysis;

using AwesomeAssertions;

using Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;

/// <summary>O validador de remoção confere o identificador da rota.</summary>
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit exige tipo de teste público.")]
public sealed class TipoAtoPublicadoValidatorsTests
{
    private readonly RemoverTipoAtoPublicadoCommandValidator _remover = new();

    [Fact(DisplayName = "Remover: identificador vazio é recusado")]
    public void Remover_IdVazio()
    {
        _remover.Validate(new RemoverTipoAtoPublicadoCommand(Guid.Empty)).IsValid.Should().BeFalse();
    }

    [Fact(DisplayName = "Remover: identificador informado passa")]
    public void Remover_Valido()
    {
        _remover.Validate(new RemoverTipoAtoPublicadoCommand(Guid.NewGuid())).IsValid.Should().BeTrue();
    }
}
