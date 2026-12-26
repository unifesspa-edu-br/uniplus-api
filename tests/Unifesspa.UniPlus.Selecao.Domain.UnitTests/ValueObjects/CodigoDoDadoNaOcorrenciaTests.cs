namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CodigoDoDadoNaOcorrenciaTests
{
    [Theory(DisplayName = "O código escrito se lê de volta com o mesmo grupo, ocorrência e dado, mesmo com barra na ocorrência")]
    [InlineData("membro-1")]
    [InlineData("a/b")]
    [InlineData("/")]
    public void Ler_CodigoEscrito_DevolveAsTresPartes(string ocorrenciaId)
    {
        CodigoDoDadoNaOcorrencia codigo = new("FAMILIA", ocorrenciaId, "CPF_MEMBRO_FAMILIA");

        CodigoDoDadoNaOcorrencia lido = CodigoDoDadoNaOcorrencia.Ler(codigo.Codigo);

        lido.Should().Be(codigo);
        (lido.Grupo, lido.OcorrenciaId, lido.Dado).Should().Be(("FAMILIA", ocorrenciaId, "CPF_MEMBRO_FAMILIA"));
        CodigoDoDadoNaOcorrencia.EhDeOcorrencia(codigo.Codigo).Should().BeTrue();
    }

    [Theory(DisplayName = "Grupo ou dado vazio ou com barra, e ocorrência vazia, são recusados sem repetir o que veio")]
    [InlineData("", "membro-1", "CPF")]
    [InlineData("FAMILIA/A", "membro-1", "CPF")]
    [InlineData("FAMILIA", "membro-1", " ")]
    [InlineData("FAMILIA", "membro-1", "CPF/RG")]
    [InlineData("FAMILIA", "", "CPF")]
    [InlineData("FAMILIA", "  ", "CPF")]
    public void Construir_ParteInvalida_Recusa(string grupo, string ocorrenciaId, string dado)
    {
        Action construir = () => _ = new CodigoDoDadoNaOcorrencia(grupo, ocorrenciaId, dado);

        construir.Should().Throw<ArgumentException>().Which.Message.Should().NotContain("membro-1");
    }

    [Theory(DisplayName = "O código de dado fora de grupo não se lê como dado de ocorrência")]
    [InlineData("RG_NUMERO")]
    [InlineData("FAMILIA/CPF")]
    [InlineData("FAMILIA//CPF")]
    public void Ler_CodigoQueNaoEDeOcorrencia_Recusa(string codigo)
    {
        Action ler = () => CodigoDoDadoNaOcorrencia.Ler(codigo);

        ler.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Os códigos se comparam caractere a caractere: maiúscula e grupo fazem códigos diferentes")]
    public void Equals_PartesParecidas_SaoDiferentes()
    {
        CodigoDoDadoNaOcorrencia codigo = new("FAMILIA", "a", "CPF");

        codigo.Should().NotBe(new CodigoDoDadoNaOcorrencia("FAMILIA", "A", "CPF"))
            .And.NotBe(new CodigoDoDadoNaOcorrencia("DEPENDENTES", "a", "CPF"));
    }
}
