namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

public sealed class BancaDeCadaRecursoDoEditalTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();
    private readonly EditalComTodosOsRecursosDeTeste _edital = new();
    private Guid _versaoDaChamada;

    [Fact(DisplayName = "No automático, o recurso documental vai à banca que avaliou a pessoa")]
    public async Task Documental_Automatico_VaiAQuemAvaliou()
    {
        Preparar();
        Avaliacao(_edital.ComRenda, _edital.ComRenda, null);
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_edital.Documental.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        Conferir(julgamento, _edital.ComRenda.Id);
    }

    [Theory(DisplayName = "No automático, o recurso da heteroidentificação vai à banca de recursos apta com menos recursos sem decisão")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Heteroidentificacao_Automatico_EscolheBancaApta(bool impedida)
    {
        Preparar();
        Avaliacao(_edital.Hetero[0], _edital.Hetero[0], impedida ? _edital.Recursos[0] : null);
        _apoio.Cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, int> { [_edital.Recursos[0].Id] = 1, [_edital.Recursos[1].Id] = 3 });
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        Conferir(julgamento, _edital.Recursos[impedida ? 1 : 0].Id);
    }

    [Fact(DisplayName = "No automático, o recurso biopsicossocial vai à outra banca da análise")]
    public async Task Biopsicossocial_Automatico_VaiAOutraBanca()
    {
        Preparar();
        Avaliacao(_edital.Biopsico[0], _edital.Biopsico[0], null);
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_edital.Biopsicossocial.Id, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        Conferir(julgamento, _edital.Biopsico[1].Id);
    }

    [Theory(DisplayName = "No modo manual ou sem modo definido, os recursos das três análises aguardam a unidade")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, true)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, false)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, true)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, false)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, true)]
    [InlineData(TipoMotivoDeDecisao.AvaliacaoBiopsicossocial, false)]
    public async Task NaChamada_ManualOuSemDefinicao_Aguarda(TipoMotivoDeDecisao tipo, bool definido)
    {
        Preparar();
        BancaDaEtapa primeira = Etapa(tipo).Bancas.First();
        Avaliacao(primeira, tipo == TipoMotivoDeDecisao.AnaliseDocumental ? _edital.ComRenda : primeira, null);
        _apoio.Cenario.Modo(definido ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(Etapa(tipo).Id, tipo);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("modo manual ou não definido");
    }

    [Theory(DisplayName = "Fora de chamada, o recurso da classificação vai à única banca em qualquer modo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Classificacao_ManualOuSemDefinicao_VaiAUnicaBanca(bool definido)
    {
        CenarioDoEncaminhamento cenario = new();
        cenario.Modo(definido ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        Guid banca = Guid.CreateVersion7();
        JulgamentoDeRecurso julgamento = cenario.Aberto();
        cenario.Recorrer(julgamento, Fim, CenarioDoRecursoDeUmaChamada.VersaoDoPrazo);
        cenario.Vigora(julgamento, ComBancasDeRecurso(CenarioDoRecursoDeUmaChamada.Psr, banca));
        await cenario.EncaminharAsync(julgamento);
        Conferir(julgamento, banca, CenarioDoRecursoDeUmaChamada.VersaoDoPrazo);
    }

    private void Preparar() => _versaoDaChamada = _apoio.Convocar(_apoio.Chamada, _edital.Publicar(_apoio.Habilitacao));

    private void Avaliacao(BancaDaEtapa primeira, BancaDaEtapa avaliadora, BancaDaEtapa? impedida)
    {
        Guid avaliacao = Guid.CreateVersion7();
        DesignacaoNaBanca pessoa = Composicao(avaliadora);
        if (impedida is not null) { Composicao(impedida); }
        _apoio.Cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), primeira.Id, avaliacao, null, _apoio.Inscricao)]);
        _apoio.Cenario.Avaliacoes.ObterUltimoRegistradoAsync(default!, default).ReturnsForAnyArgs(
            new UltimoParecer(Guid.CreateVersion7(), avaliacao, Guid.CreateVersion7(), avaliadora.Id, _apoio.Cenario.Relogio.GetUtcNow()));
        _apoio.Cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
    }

    private DesignacaoNaBanca Composicao(BancaDaEtapa declarada)
    {
        BancaDeTeste banca = new(declarada.Id);
        DesignacaoNaBanca pessoa = banca.Titular("pessoa_avaliadora", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        banca.Titular("integrante");
        _apoio.Cenario.Composicoes.ObterDaBancaAsync(declarada.Id, Arg.Any<CancellationToken>()).Returns(banca.Composicao);
        return pessoa;
    }

    private EtapaProcesso Etapa(TipoMotivoDeDecisao tipo) => tipo switch
    {
        TipoMotivoDeDecisao.AnaliseDocumental => _edital.Documental,
        TipoMotivoDeDecisao.Heteroidentificacao => _edital.Heteroidentificacao,
        TipoMotivoDeDecisao.AvaliacaoBiopsicossocial => _edital.Biopsicossocial,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    private void Conferir(JulgamentoDeRecurso julgamento, Guid banca) => Conferir(julgamento, banca, _versaoDaChamada);

    private static void Conferir(JulgamentoDeRecurso julgamento, Guid banca, Guid versao)
    {
        EncaminhamentoDoRecurso encaminhamento = julgamento.Encaminhamentos.Should().ContainSingle().Subject;
        encaminhamento.BancaId.Should().Be(banca);
        encaminhamento.VersaoRegenteId.Should().Be(versao);
    }
}
