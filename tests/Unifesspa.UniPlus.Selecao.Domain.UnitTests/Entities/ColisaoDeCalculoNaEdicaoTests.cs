namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ColisaoDeCalculoNaEdicaoTests
{
    [Fact]
    public void Editar_CalculoEItemComMesmoCodigo_RecusaColisao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDerivacaoDado calculo = Calculo("RENDA");
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("RENDA", 0).Construir()]).IsSuccess.Should().BeTrue();

        Result recusa = processo.DefinirRegrasDerivacao([calculo]);

        recusa.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(erro =>
            erro.Field == "[0].codigoDado" && erro.Error.Code == ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
    }

    [Fact]
    public void EditarColeta_CalculoExistenteComMesmoCodigo_RecusaColisao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirRegrasDerivacao([Calculo("RENDA")]).IsSuccess.Should().BeTrue();

        Result recusa = processo.DefinirItens([DadoColetadoDeTeste.Coletando("RENDA", 0).Construir()]);

        recusa.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
    }

    [Fact]
    public void DefinirRegrasDerivacao_RepetidaECalculadaPelaOferta_ApontaCadaPosicao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDerivacaoDado regra = Calculo("RENDA");
        ConfiguracaoDerivacaoDado oferta = Calculo("MODALIDADE");

        Result resultado = processo.DefinirRegrasDerivacao([regra, regra, oferta]);

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "[1].codigoDado", "[2].codigoDado");
        resultado.Errors[0].Error.Code.Should().Be(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
    }

    private static ConfiguracaoDerivacaoDado Calculo(string codigo) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;

}
