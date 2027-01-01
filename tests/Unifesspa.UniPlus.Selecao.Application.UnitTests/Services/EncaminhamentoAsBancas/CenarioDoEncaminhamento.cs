namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma chamada cuja fase pede o formulário da habilitação, com as etapas e bancas que o teste declarar, e as pessoas convocadas que
/// ele criar. Toda banca começa pronta, com os titulares e a presidência que o edital exige, e toda análise, no modo automático.
/// </summary>
internal sealed class CenarioDoEncaminhamento
{
    internal static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDosDadosAnalisados _dados = new() { ComHabilitacao = true };
    private readonly IPreenchimentoDaConvocacaoRepository _preenchimentos = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
    private readonly IFormaDeEncaminhamentoRepository _formas = Substitute.For<IFormaDeEncaminhamentoRepository>();
    private readonly HashSet<Guid> _semComposicao = [];
    private readonly HashSet<Guid> _semModoAutomatico = [];
    private readonly HashSet<Guid> _encerradas = [];
    private readonly Guid _chamadaId = Guid.CreateVersion7();
    private Guid _versaoId;

    internal CenarioDoEncaminhamento()
    {
        _preenchimentos.ListarSituacoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        Composicoes.ListarParaLeituraAsync(
                ProcessoId, Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static banca => banca, Composicao));
        Cadastros.ListarEncerradasAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().Where(_encerradas.Contains).ToHashSet());
        _formas.ObterEmVigorAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).ToDictionary(static banca => banca, Forma));
    }

    internal Guid ProcessoId => _dados.ProcessoId;

    internal EncaminhamentosEmMemoria Encaminhamentos { get; } = new();

    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();

    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();

    /// <summary>As bancas que receberam alguém, na ordem.</summary>
    internal IEnumerable<Guid> QueReceberam => Encaminhamentos.Gravados.Select(static gravado => gravado.BancaId);

    internal BancaDaEtapa Banca(string chave, TipoDeBanca tipo, params string[] modalidades)
    {
        _dados.ModalidadesDasBancas[chave] = modalidades;
        return BancasDaChamadaDeTeste.Banca(chave, tipo);
    }

    internal CenarioDoEncaminhamento ComEtapas(params EtapaProcesso[] etapas)
    {
        _versaoId = _dados.Publicar(etapas);
        return this;
    }

    internal static EtapaProcesso Etapa(int ordem, params BancaDaEtapa[] bancas) => BancasDaChamadaDeTeste.Etapa(ordem, null, bancas);

    internal static EtapaProcesso EtapaDe(int ordem, PredicadoDnf publico, params BancaDaEtapa[] bancas) =>
        BancasDaChamadaDeTeste.Etapa(ordem, publico, bancas);

    /// <summary>A banca que a unidade cadastra, sem retificar, ao lado da que o edital declara.</summary>
    internal Guid Cadastrar(BancaDaEtapa origem)
    {
        Guid cadastrada = Guid.CreateVersion7();
        _dados.BancasDaUnidade.Add(new(cadastrada, origem.Id, "Banca cadastrada"));
        return cadastrada;
    }

    internal void Encerrar(Guid banca) => _encerradas.Add(banca);

    internal void SemComposicao(params BancaDaEtapa[] bancas) => _semComposicao.UnionWith(bancas.Select(static banca => banca.Id));

    internal void ComComposicao(BancaDaEtapa banca) => _semComposicao.Remove(banca.Id);

    /// <summary>A unidade indica a banca de cada pessoa nas análises que estas bancas identificam, por serem a primeira delas.</summary>
    internal void NoManual(params BancaDaEtapa[] primeiras) => _semModoAutomatico.UnionWith(primeiras.Select(static banca => banca.Id));

    internal void NoAutomatico(BancaDaEtapa primeira) => _semModoAutomatico.Remove(primeira.Id);

    /// <summary>Uma pessoa convocada que enviou o formulário da habilitação nesta convocação.</summary>
    internal ConvocacaoView QueEnviou(string modalidade)
    {
        ConvocacaoView convocacao = Convocada(modalidade);
        Preencheu(convocacao, convocacao.Id, SituacaoDoPreenchimento.Enviado);
        return convocacao;
    }

    internal ConvocacaoView Convocada(string modalidade) => new(Guid.CreateVersion7(), _chamadaId, Guid.CreateVersion7(), 1, ProcessoId,
        BancasDaChamadaDeTeste.ChaveDaFase.Valor, _versaoId, new(Agora.AddDays(-10), Agora.AddDays(5)), new(Guid.CreateVersion7(), modalidade, modalidade));

    internal void Preencheu(ConvocacaoView convocacao, Guid naConvocacao, SituacaoDoPreenchimento situacao)
    {
        SituacaoDoPreenchimentoDaConvocacao guardada = new(naConvocacao, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao).Valor,
            situacao, situacao == SituacaoDoPreenchimento.Enviado ? Agora : null);
        _preenchimentos.ListarSituacoesAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([guardada]);
    }

    internal Task<ResultadoDoEncaminhamento> EncaminharAsync(ConvocacaoView convocacao) => Servico().EncaminharAsync(convocacao, CancellationToken.None);

    internal EncaminhamentoDaConvocacaoAsBancas Servico()
    {
        EscolhaDoDestinoDaConvocacao destinos = new(new(Composicoes, Cadastros), _formas, Encaminhamentos);
        return new(Analises(), destinos, new(Encaminhamentos), Composicoes, Encaminhamentos, new FakeTimeProvider(Agora),
            new CenarioDaMarcacaoDasEntrevistas().Marcacao());
    }

    /// <summary>A fase da chamada e as etapas dela, como a versão publicada as declara.</summary>
    internal async Task<IReadOnlyList<LugarQueRecebeConvocados>> LugaresAsync()
    {
        if (_versaoId == Guid.Empty)
        {
            return [];
        }

        ConfiguracaoPublicada configuracao = (await _dados.Configuracoes.LerDaVersaoAsync(ProcessoId, _versaoId, CancellationToken.None)).Value!.Configuracao;

        return LugarQueRecebeConvocados.Da(
            configuracao.Cronograma.CronogramaFases.Single(static fase => fase.Chave.Valor == BancasDaChamadaDeTeste.ChaveDaFase.Valor), configuracao);
    }

    /// <summary>As análises da fase da chamada sem banca para as modalidades dadas.</summary>
    internal async Task<AnalisesSemBanca?> SemBancaAsync(params string[] modalidades) =>
        await SemBancaNaFaseAsync(FaseDaChamada.Na(
            (await _dados.Configuracoes.LerDaVersaoAsync(ProcessoId, _versaoId, CancellationToken.None)).Value!.Configuracao,
            BancasDaChamadaDeTeste.ChaveDaFase.Valor).Id, modalidades);

    internal Task<AnalisesSemBanca?> SemBancaNaFaseAsync(Guid faseId, params string[] modalidades) =>
        new AnalisesSemBancaDosConvocados(_dados.Configuracoes, new(Composicoes, Cadastros), NullLogger<AnalisesSemBancaDosConvocados>.Instance)
            .ApurarAsync(ProcessoId, faseId, _versaoId, modalidades, Agora);

    /// <summary>Se alguma inscrição foi lida.</summary>
    internal bool LeuInscricoes => _dados.Inscricoes.ReceivedCalls().Any() || _dados.Respostas.ReceivedCalls().Any();

    internal AnalisesDevidasDaConvocacao Analises() =>
        new(_dados.Configuracoes, _preenchimentos, Encaminhamentos, new(_dados.Inscricoes, _dados.Resolucao()));

    private FormaEmVigor Forma(Guid primeiraBanca) =>
        _semModoAutomatico.Contains(primeiraBanca) ? FormaEmVigor.SemDefinicao : new(FormaDeEncaminhamento.Automatica, 1);

    private ComposicaoDaBanca Composicao(Guid bancaId) => new(bancaId, _semComposicao.Contains(bancaId)
        ? [] : TitularesDeTeste.Tres(bancaId, Agora), []);
}
