namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LimitesDeclaradosTests
{
    private const string Mensagem = "O tamanho máximo informado (25 MB) passa do limite de 20 MB que o sistema aceita.";

    [Fact]
    public void ValidarTamanho_AcimaDoTeto_RecusaComValores() =>
        RequisitosDoDocumento.ValidarTamanho(25 * 1024 * 1024).Single().Error.Message.Should().Be(Mensagem);

    [Fact]
    public void Criar_FormatoAcimaDoTeto_RecusaComValores() =>
        FormatosPermitidos.Criar(false, [("PDF", 25 * 1024 * 1024)]).Error!.Message.Should().Be(Mensagem);
}
