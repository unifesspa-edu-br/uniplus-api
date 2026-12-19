namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed class ModalidadeValidacaoDosCamposTests
{
    [Fact]
    public void ValidarCampos_CamposValidos_Aceita() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new("Modalidade de teste", null, null)).IsSuccess.Should().BeTrue();
}
