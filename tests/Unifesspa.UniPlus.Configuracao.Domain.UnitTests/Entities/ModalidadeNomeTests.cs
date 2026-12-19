namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ModalidadeNomeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarCampos_NomeSemConteudo_Recusa(string? nome) =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new(nome, null, null)).Error!.Code.Should().Be(ModalidadeErrorCodes.NomeObrigatorio);

    [Fact]
    public void ValidarCampos_NomeComDuzentosCaracteresEAparado_Aceita() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new("  " + new string('a', 200) + "  ", null, null)).IsSuccess.Should().BeTrue();

    [Fact]
    public void ValidarCampos_NomeComDuzentosEUmCaracteres_Recusa() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new(new string('a', 201), null, null)).Error!.Code.Should().Be(ModalidadeErrorCodes.NomeTamanho);

    [Fact]
    public void ValidarCampos_NomeAusenteEDescricaoLonga_RecusaNaOrdem()
    {
        Result resultado = ValidacaoDosCamposDaModalidade.ValidarCampos(new(null, new string('a', 301), null));
        resultado.Errors.Select(e => e.Field).Should().Equal("nome", "descricao");
    }

    [Fact]
    public void ValidarCampos_DescricaoAcimaDoLimite_Recusa() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new("Nome", new string('a', 301), null)).Error!.Code.Should().Be(ModalidadeErrorCodes.DescricaoTamanho);

    [Fact]
    public void ValidarCampos_BaseLegalAcimaDoLimite_Recusa() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new("Nome", null, new string('a', 501))).Error!.Code.Should().Be(ModalidadeErrorCodes.BaseLegalTamanho);

    [Fact]
    public void ValidarCampos_TresCamposLongos_RecusaNaOrdem()
    {
        Result resultado = ValidacaoDosCamposDaModalidade.ValidarCampos(new(new string('a', 201), new string('b', 301), new string('c', 501)));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ModalidadeErrorCodes.NomeTamanho, ModalidadeErrorCodes.DescricaoTamanho, ModalidadeErrorCodes.BaseLegalTamanho);
    }

    [Fact]
    public void ValidarCampos_DescricaoEBaseLegalNoLimite_Aceita() =>
        ValidacaoDosCamposDaModalidade.ValidarCampos(new("Nome", new string('a', 300), new string('b', 500))).IsSuccess.Should().BeTrue();
}
