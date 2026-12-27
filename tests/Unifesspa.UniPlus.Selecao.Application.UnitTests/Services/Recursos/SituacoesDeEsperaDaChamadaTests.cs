namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SituacoesDeEsperaDaChamadaTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();

    [Fact]
    public async Task Decidir_SemConvocacao_DevolveSituacaoERegistraMotivo()
    {
        _apoio.Convocar(Guid.CreateVersion7(), _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        (await DecisaoAsync(julgamento)).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        _apoio.Motivos().Should().Equal("convocação não encontrada");
    }

    [Fact]
    public async Task Decidir_ModoManual_DevolveSituacaoERegistraMotivo()
    {
        _apoio.Cenario.Modo(new FormaEmVigor(FormaDeEncaminhamento.Manual, 1));
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        (await DecisaoAsync(julgamento)).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        _apoio.Motivos().Should().Equal("modo manual ou não definido");
    }

    [Fact]
    public async Task Decidir_AnaliseNaoIdentificada_DevolveSituacaoERegistraMotivo()
    {
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("avaliadora_primeira", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("avaliadora_outra", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, outra);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?> { ["avaliadora_primeira"] = ["LB_PPI"], ["avaliadora_outra"] = null }));
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        (await DecisaoAsync(julgamento)).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        _apoio.Motivos().Should().Equal("análise não identificada");
    }

    private async Task<DecisaoDoEncaminhamentoDaChamada> DecisaoAsync(JulgamentoDeRecurso julgamento)
    {
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _apoio.Cenario.Formas, _apoio.Cenario.Aptidao);
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await distribuicao.ReunirAsync([julgamento], CancellationToken.None);
        return (await distribuicao.DecidirAsync(_apoio.Processo, reunidas, CancellationToken.None))[julgamento];
    }
}
