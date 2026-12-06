namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ColisaoDeCalculoComGrupoTests
{
    [Fact]
    public void DefinirItens_GrupoComCodigoDeCalculo_RecusaApenasColisao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar(
            "RENDA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("RENDA", 0)
            .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO", 0).Construir()).Construir();

        Result resultado = processo.DefinirItens([], grupos: [grupo]);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado);
    }
}
