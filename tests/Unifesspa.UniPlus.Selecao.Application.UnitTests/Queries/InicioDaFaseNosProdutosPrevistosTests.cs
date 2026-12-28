namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

public sealed class InicioDaFaseNosProdutosPrevistosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task Consultar_FaseComData_MostraInicioDeclarado(int dias)
    {
        DateTimeOffset inicio = Agora.AddDays(dias);
        _cenario.Cronograma([FaseComInicio(inicio)]);

        (await _cenario.Consultar()).Value!.Fases.Single().InicioDaFase.Should().Be(inicio);
    }

    [Fact]
    public async Task Consultar_FaseSemData_MostraInicioNulo()
    {
        _cenario.Cronograma([FaseComInicio(null)]);

        (await _cenario.Consultar()).Value!.Fases.Single().InicioDaFase.Should().BeNull();
    }

    private static FaseCronograma FaseComInicio(DateTimeOffset? inicio) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO", inicio is null ? OrigemDataFase.NaExecucao : OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, inicio, inicio?.AddDays(10), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: []).Value!;
}
