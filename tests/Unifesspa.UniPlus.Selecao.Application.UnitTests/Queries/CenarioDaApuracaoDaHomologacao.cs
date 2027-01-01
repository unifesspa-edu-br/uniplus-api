namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDaApuracaoDaHomologacao
{
    private readonly CenarioDosProdutosPrevistos _produtos = new();
    internal ProdutoDaFase Preliminar { get; } = CenarioDosProdutosPrevistos.Par().Preliminar;
    internal ProdutoDaFase Definitivo { get; } = CenarioDosProdutosPrevistos.Par().Definitivo;
    internal FaseCronograma Fase { get; private set; } = null!;
    internal EtapaProcesso? Etapa { get; private set; }
    internal int NumeroDaVersao { get; private set; }
    internal Guid VersaoId { get; private set; }

    internal async Task PrepararAsync(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<ProdutoDaFase> produtos, bool comEtapa = false, bool semValidacao = false)
    {
        Fase = semValidacao ? CriarFaseSemValidacao(regra, produtos) : CriarFase(regra, produtos);
        Etapa = comEtapa ? CriarEtapaDoEnem() : null;
        _produtos.Cronograma([Fase], Etapa is null ? [] : [Etapa]);
        VersaoConfiguracao versao = (await _produtos.Processos.ObterVersaoVigenteAsync(_produtos.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        NumeroDaVersao = versao.NumeroVersao;
        VersaoId = versao.Id;
        _produtos.Processos.ObterVersaoPorNumeroAsync(_produtos.ProcessoId, NumeroDaVersao, Arg.Any<CancellationToken>()).Returns(versao);
        _produtos.Processos.ObterVersoesAsync(_produtos.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
    }

    internal Guid ProcessoId => _produtos.ProcessoId;
    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();
    internal ILeitorDaEvidenciaDoRetornoDoInep Leitor { get; } = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();

    internal ILeitorDasRespostasDasInscricoes LeitorDasRespostas { get; } = Substitute.For<ILeitorDasRespostasDasInscricoes>();

    internal ApuracaoDaHomologacao Servico() => new(
        new(new(_produtos.Processos, _produtos.Codecs), new(_produtos.Atos, new(_produtos.Processos, _produtos.Codecs))),
        new(Inscricoes), Leitor, new(Resolucao()),
        new(Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));

    internal ResolucaoDosDadosDasInscricoes Resolucao() => new(new(_produtos.Processos, _produtos.Codecs), LeitorDasRespostas,
        new(_produtos.Processos, _produtos.Codecs), new ResolvedorFusoDeTeste());

    internal async Task<int> LeiturasDaVersaoAsync(Func<Task> acao)
    {
        _produtos.Codecs.ClearReceivedCalls();
        await acao();
        return _produtos.Codecs.ReceivedCalls().Count(static chamada => chamada.GetMethodInfo().Name == nameof(IRegistroCodecsEnvelope.Reidratar));
    }

    /// <summary>As respostas de uma inscrição que não respondeu a nenhum campo.</summary>
    internal RespostasLidas SemRespostas(Guid id) => new(id, 1, FormularioDaInscricao.Reidratar(VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));

    internal async Task IncluirPeriodoDaInscricaoAsync(IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>? datas = null)
    {
        VersaoConfiguracao versao = (await _produtos.Processos.ObterVersaoPorNumeroAsync(ProcessoId, NumeroDaVersao, CancellationToken.None))!;
        EnvelopeReidratado original = _produtos.Codecs.Reidratar(versao).Value!;
        FaseCronograma fase = FaseDeInscricao();
        FormularioProcesso formulario = FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, fase.Id),
            CronogramaDoProcesso.Do([fase]), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Inscricao)).Value!;
        ConfiguracaoPublicada c = original.Configuracao;
        ConfiguracaoPublicada configuracao = new(new(c.Cronograma.Localidade, null, [Fase, fase]), c.Avaliacao, c.Vagas,
            c.Exigencias, new([], [], [formulario], [], [], [], null), c.DivulgacaoETaxa, null)
        { DatasDeReferenciaDosDados = datas ?? c.DatasDeReferenciaDosDados };
        _produtos.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(configuracao, original.Dados,
            original.HashDocumento, original.FusoHorario, null, null, original.DadosDeCatalogo)));
    }

    internal async Task<VersaoConfiguracao> IncluirVersaoVigenteComRegraVaziaAsync()
    {
        VersaoConfiguracao anterior = (await _produtos.Processos.ObterVersaoPorNumeroAsync(ProcessoId, NumeroDaVersao, CancellationToken.None))!;
        EnvelopeReidratado original = _produtos.Codecs.Reidratar(anterior).Value!;
        VersaoConfiguracao vigente = VersaoConfiguracao.Suceder(anterior, new DocumentoCongelado([2], CenarioDosProdutosPrevistos.Versao, "canonical-json/sha256@v1", new string('b', 64)), Guid.CreateVersion7(), "sub", CenarioDosProdutosPrevistos.Agora);
        FaseCronograma fase = FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Fase.TipoFaseOrigemId, "HOMOLOGACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([Preliminar], RegraRecurso: null, RegraDeHomologacao: Regra()), []).Value!;
        ConfiguracaoPublicada c = original.Configuracao;
        ConfiguracaoPublicada configuracao = new(new(c.Cronograma.Localidade, null, [fase]), c.Avaliacao, c.Vagas, c.Exigencias, c.Coleta, c.DivulgacaoETaxa, null);
        _produtos.Codecs.Reidratar(vigente).Returns(Result<EnvelopeReidratado>.Success(new(configuracao, original.Dados, original.HashDocumento, original.FusoHorario, null, null, original.DadosDeCatalogo)));
        _produtos.Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(vigente);
        _produtos.Processos.ObterVersaoPorNumeroAsync(ProcessoId, vigente.NumeroVersao, Arg.Any<CancellationToken>()).Returns(vigente);
        _produtos.Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([anterior, vigente]);
        return vigente;
    }

    private static FaseCronograma FaseDeInscricao() => FaseCronograma.Criar(ChaveLocal.Criar("inscricao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), []).Value!;

    internal static RegraDeHomologacaoDasInscricoes Regra(params AlternativaDeCondicoes[] alternativas) =>
        RegraDeHomologacaoDasInscricoes.Declarar(CenarioDosProdutosPrevistos.Materia, alternativas);

    internal static AlternativaDeCondicoes Alternativa(params CondicaoDeHomologacao[] condicoes) =>
        AlternativaDeCondicoes.Declarar(condicoes).Value!;

    internal static CondicaoDeHomologacao Condicao(int edicao, bool comEnquadramento = false, string dadoDoEnquadramento = "MODALIDADE")
    {
        PredicadoDnf? enquadramento = comEnquadramento ? PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(dadoDoEnquadramento, Operador.Igual, JsonSerializer.SerializeToElement("AMPLA")).Value!)]).Value! : null;
        Result<CondicaoDeHomologacao> resultado = CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", edicao, null, enquadramento);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    internal OcorrenciaDoItemDoEdital Ocorrencia(FaseCronograma fase, ProdutoDaFase produto, int ciclo = 1) =>
        OcorrenciaDoItemDoEdital.Criar(_produtos.ProcessoId, IdentidadeDoItemDoEdital.DaFase(fase, produto).Chave, ciclo);

    internal async Task<Result<HomologacaoResolvida>> ResolverAsync(OcorrenciaDoItemDoEdital ocorrencia, int? numeroDaVersao = null) =>
        await Resolvedor().ResolverAsync(ocorrencia, numeroDaVersao ?? NumeroDaVersao, CancellationToken.None);

    internal async Task<Result<HomologacaoResolvida>> ResolverDaFaseAsync(Guid tipoFaseOrigemId, int? numeroDaVersao = null) =>
        await Resolvedor().ResolverDaFaseAsync(ProcessoId, tipoFaseOrigemId, numeroDaVersao ?? NumeroDaVersao, CancellationToken.None);

    internal void PublicarOCicloSeguinteDe(ProdutoDaFase produto)
    {
        IdentidadeDoItemDoEdital item = _produtos.ItensDoCronograma[produto.Id];
        AtoDoProcesso primeiro = _produtos.Publicar(CenarioDosProdutosPrevistos.Materia, produto.Id);
        _produtos.Publicar(CenarioDosProdutosPrevistos.Materia, produto.Id, publicacao: PublicacaoDoItemDoEdital.Original(item, 2, primeiro.Id));
    }

    internal CenarioDosProdutosPrevistos Produtos => _produtos;

    internal ResolvedorDaOcorrenciaDaHomologacao Resolvedor() =>
        new(new(_produtos.Processos, _produtos.Codecs), new(_produtos.Atos, new(_produtos.Processos, _produtos.Codecs)));

    internal async Task<HomologacaoResolvida> HomologacaoAsync() =>
        new(Ocorrencia(Fase, Preliminar), await _produtos.VigenteAsync(), Fase, 0, new(1, null, null));

    internal static FaseCronograma CriarFase(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<ProdutoDaFase> produtos, IReadOnlyList<BancaRequerida>? bancas = null)
    {
        Result<FaseCronograma> resultado = FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(produtos, RegraRecurso: null, RegraDeHomologacao: regra), bancas ?? []);
        resultado.IsSuccess.Should().BeTrue($"a fase deve ser válida: {resultado.Error}");
        return resultado.Value!;
    }

    private static FaseCronograma CriarFaseSemValidacao(RegraDeHomologacaoDasInscricoes? regra, IReadOnlyList<ProdutoDaFase> produtos) =>
        FaseCronograma.Adotar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: CenarioDosProdutosPrevistos.Agora, Fim: CenarioDosProdutosPrevistos.Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(produtos, RegraRecurso: null, RegraDeHomologacao: regra), []);

    private static EtapaProcesso CriarEtapaDoEnem() => EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
        new IdentificacaoDaEtapa("ENEM", CaraterEtapa.Classificatoria,
            TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "ENEM", "ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, 1, null),
        new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
}
