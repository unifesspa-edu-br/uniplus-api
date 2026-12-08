namespace Unifesspa.UniPlus.Regras.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class DerivacaoDoDadoTodasAsRecusasTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Criar_DuasContribuicoesInvalidasEAutorreferencia_DevolveTodasEmOrdem(bool booleano)
    {
        RegraDerivacao[] regras = [Regra("FORA", true), Regra("OUTRO", false)];
        Result<DerivacaoDoDado> resultado = booleano
            ? DerivacaoDoDado.CriarBooleana("ALVO", regras, ["ALVO"])
            : DerivacaoDoDado.Criar("ALVO", regras, ["ALVO"], ["VALIDO"]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("[0].contribui", DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio),
            ("[1].contribui", DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio),
            (null, DerivacaoDoDadoErrorCodes.DerivacaoAutorreferente));
    }

    [Fact]
    public void Criar_UmaContribuicaoInvalida_MantemCodigoEMensagem()
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar("ALVO", [Regra("FORA", false)], [], ["VALIDO"]);

        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(DerivacaoDoDadoErrorCodes.ContribuiForaDoDominio);
        erro.Error.Message.Should().Be("A regra que contribui 'FORA' cita um código fora do domínio de 'ALVO'.");
        erro.Field.Should().Be("[0].contribui");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Criar_SemRegras_NaoAcrescentaRecusaDependente(bool booleano)
    {
        Result<DerivacaoDoDado> resultado = booleano
            ? DerivacaoDoDado.CriarBooleana("ALVO", [], ["OUTRO"])
            : DerivacaoDoDado.Criar("ALVO", [], ["OUTRO"], ["VALIDO"]);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DerivacaoDoDadoErrorCodes.SemRegras);
    }

    [Fact]
    public void Criar_AutorreferenciaEDependenciasIncoerentes_DevolveAmbasEmOrdem()
    {
        Result<DerivacaoDoDado> resultado = DerivacaoDoDado.Criar("ALVO", [Regra("VALIDO", true)], [], ["VALIDO"]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            (null, DerivacaoDoDadoErrorCodes.DerivacaoAutorreferente),
            (null, DerivacaoDoDadoErrorCodes.DependenciasIncoerentes));
    }

    private static RegraDerivacao Regra(string contribui, bool citaAlvo)
    {
        PredicadoDnf predicado = citaAlvo
            ? PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
                "ALVO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!
            : PredicadoDnf.SemClausula;
        return RegraDerivacao.Criar(predicado, contribui).Value!;
    }
}
