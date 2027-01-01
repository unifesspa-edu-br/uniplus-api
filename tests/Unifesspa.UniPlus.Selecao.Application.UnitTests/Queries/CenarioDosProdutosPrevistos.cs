namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Monta a configuração publicada e os atos usados nas consultas de produtos previstos.</summary>
internal sealed class CenarioDosProdutosPrevistos
{
    internal const string Materia = "RESULTADO_HOMOLOGACAO";
    internal const string OutraMateria = "RESULTADO_ISENCAO";
    internal const string Versao = "0.0.10";
    internal const string NomeDoProcesso = "PS 2027 — Medicina";
    internal static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    internal readonly Guid ProcessoId = Guid.CreateVersion7();
    internal readonly IProcessoSeletivoRepository Processos = Substitute.For<IProcessoSeletivoRepository>();
    internal readonly ICertameDivulgadoRepository Certames = Substitute.For<ICertameDivulgadoRepository>();
    internal readonly IAtoDoProcessoRepository Atos = Substitute.For<IAtoDoProcessoRepository>();
    internal IPrazoDeRecursoRepository Prazos { get; } = Substitute.For<IPrazoDeRecursoRepository>();
    internal IPublicacoesDoCalculoRepository PublicacoesDoCalculo { get; } = Substitute.For<IPublicacoesDoCalculoRepository>();
    internal readonly IDocumentoAPublicarRepository Documentos = Substitute.For<IDocumentoAPublicarRepository>();
    internal readonly IRegistroCodecsEnvelope Codecs = Substitute.For<IRegistroCodecsEnvelope>();
    internal readonly ITipoAtoPublicadoReader Tipos = Substitute.For<ITipoAtoPublicadoReader>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();
    internal readonly List<DocumentoAPublicar> DocumentosDoProcesso = [];
    internal readonly List<AtoDoProcesso> AtosDoProcesso = [];
    internal readonly Dictionary<string, string> NomesDasCopias = new(StringComparer.Ordinal);
    internal Dictionary<Guid, IdentidadeDoItemDoEdital> ItensDoCronograma = [];
    internal Guid VersaoPublicadaId { get; private set; }
    internal readonly CenarioDoAcessoAsPublicacoes Acesso;

    /// <summary>O que a configuração publicada declara sobre a manifestação de interesse; nulo quando não a prevê.</summary>
    internal ManifestacaoDeInteresse? Manifestacao { get; set; }

    public CenarioDosProdutosPrevistos()
    {
        Acesso = new CenarioDoAcessoAsPublicacoes(ProcessoId).QueAcompanhaOProcesso();
        Processos.ExisteAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(true);
        Processos.ObterNomeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(NomeDoProcesso);
        Atos.ListarDoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => AtosDoProcesso.ToList());
        Documentos.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => DocumentosDoProcesso.ToList());
        ComCalculoLigado();
        Codecs.LeAVersao(Versao).Returns(true);
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        TiposVigentes(Materia, OutraMateria);
    }

    internal void FusoIndisponivel(DomainError erro) => _fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

    internal void ComCalculoLigado(params Guid[] atos) =>
        PublicacoesDoCalculo.ListarAtosComCalculoAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(atos.ToHashSet());

    internal void TiposVigentes(params string[] codigos) =>
        Tipos.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(codigos.Select(c => new TipoAtoPublicadoView(c, $"Nome de {c}", false, true, false, true)).ToList());

    internal void Cronograma(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas = null, ConfiguracaoDivulgacao? divulgacao = null, ConferenciasDasBancasPorChave? conferencias = null)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar(NomeDoProcesso);
        ItensDoCronograma = IdentidadeDoItemDoEdital.Dos(fases, etapas ?? [.. processo.Etapas]);
        Acesso.Publicar(fases, etapas ?? [.. processo.Etapas]);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            ProcessoId, new DocumentoCongelado([1], Versao, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", Agora);
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
        Processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        VersaoPublicadaId = versao.Id;
        Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(RegistroReidratado(processo, fases, etapas, divulgacao, conferencias)));
    }

    private Dictionary<string, TipoDeAtoCongelado> CopiasDosTiposDeclarados(IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas) =>
        fases.SelectMany(static f => f.Produtos.Select(static p => p.AtoCodigo))
            .Concat((etapas ?? []).SelectMany(static e => e.Produtos.Select(static p => p.AtoCodigo)))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(static c => c, c => new TipoDeAtoCongelado(c, NomesDasCopias.GetValueOrDefault(c) ?? $"Cópia de {c}", false, true, false), StringComparer.Ordinal);

    private EnvelopeReidratado RegistroReidratado(
        ProcessoSeletivo processo, IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso>? etapas, ConfiguracaoDivulgacao? divulgacao, ConferenciasDasBancasPorChave? conferencias) =>
        new(new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, fases, conferencias),
            new AvaliacaoDeclarada(etapas ?? [.. processo.Etapas], [.. processo.CriteriosDesempate], processo.Classificacao!),
            new VagasDeclaradas([.. processo.DistribuicaoVagas], new(1, false), processo.Fada is not null,
                processo.Fada, null, processo.AtendimentoEspecializado!, null),
            new ExigenciasDeclaradas([.. processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(divulgacao, null), null)
        { ManifestacaoDeInteresse = Manifestacao },
            DadosEdital.Criar("001/2027", Agora, Agora.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null, dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: CopiasDosTiposDeclarados(fases, etapas)));

    internal static FaseCronograma Fase(string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        FaseDeOrigem(Guid.CreateVersion7(), codigo, ordem, produtos);

    internal static FaseCronograma FaseDeOrigem(Guid origem, string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        FaseDaUnidade(UnidadesDeTeste.Ceps, origem, codigo, ordem, produtos);

    internal static FaseCronograma FaseDaUnidade(UnidadeResponsavelSnapshot? unidade, Guid origem, string codigo, int ordem, params ProdutoDaFase[] produtos) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origem, codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Agora, Fim: Agora.AddDays(10), UnidadeResponsavel: unidade),
            new PublicacoesDaFase(Produtos: produtos, RegraRecurso: null),
            bancasRequeridas: []).Value!;

    internal static EtapaProcesso Etapa(string nome, string? faseCodigo, params ProdutoDaEtapa[] produtos) =>
        EtapaComChave("etapa", 1, nome, faseCodigo, produtos);

    internal static EtapaProcesso EtapaComChave(string chave, int ordem, string nome, string? faseCodigo, params ProdutoDaEtapa[] produtos)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar(chave).Value!,
            new IdentificacaoDaEtapa(Nome: nome, Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe("PROVA_OBJETIVA"), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!, Ordem: ordem, FaseCodigo: faseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirProdutos(produtos).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private DocumentoAPublicar Documento()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            ProcessoId, FinalidadeDoDocumento.DocumentoDeAto, "lista.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('c', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        DocumentosDoProcesso.Add(documento);
        return documento;
    }

    internal AtoDoProcesso Publicar(string tipo, Guid? produtoId, Guid? corrige = null, DateTimeOffset? publicadoEm = null,
        PublicacaoDoItemDoEdital? publicacao = null)
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), ProcessoId, tipo, $"Nome de {tipo}", "5/2027", new DateOnly(2027, 1, 20),
                "Diretor do CEPS", "ceps", "psm-medicina-2027", Documento().Id, [],
                PublicacaoDoItem: publicacao ?? PublicacaoDoItemDe(produtoId, corrige), AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação"),
            publicadoEm ?? Agora.AddMinutes(-10 + AtosDoProcesso.Count)).Value!;
        AtosDoProcesso.Add(ato);
        return ato;
    }

    private PublicacaoDoItemDoEdital? PublicacaoDoItemDe(Guid? produtoId, Guid? corrige) => produtoId switch
    {
        null => null,
        { } id when corrige is null => PublicacaoDoItemDoEdital.Original(ItensDoCronograma[id], PublicacaoDoItemDoEdital.PrimeiroCiclo),
        { } id => PublicacaoDoItemDoEdital.Correcao(ItensDoCronograma[id]),
    };

    internal async Task<ConfiguracaoVigente> VigenteAsync() =>
        (await new ConfiguracaoVigenteDoProcesso(Processos, Codecs)
            .LerAsync(ProcessoId, Agora, CancellationToken.None)).Value!;

    internal async Task<Result<ProdutosPrevistosDoProcessoDto>> Consultar() =>
        await new ListarProdutosPrevistosDoProcessoQueryHandler(
            new ConfiguracaoVigenteDoProcesso(Processos, Codecs), new LeituraDosCiclosDosItens(Atos, new DeclaracoesDeCicloNovoDasVersoes(Processos, Codecs)), new LeituraDoQueOsAtosMostram(Documentos, Certames), PublicacoesDoCalculo, Tipos, new RecursoContraOsItensPrevistos(Prazos, new ConfiguracaoVigenteDoProcesso(Processos, Codecs), new([new DecisoesDaPessoaNaClassificacao(Substitute.For<IResultadoDaPessoaNaClassificacao>(), Atos)]), Substitute.For<IJulgamentosDeRecurso>()), new LeituraDoInstanteDoComando(new RelogioFixo(Agora), _fuso))
            .Handle(new ListarProdutosPrevistosDoProcessoQuery(ProcessoId), Acesso.Servico(), Processos, new CalculoDoPrazoDeRecurso(_fuso), CancellationToken.None);

    internal async Task<ProdutoPrevistoDto> ItemDaFase(Guid produtoId)
    {
        Result<ProdutosPrevistosDoProcessoDto> resultado = await Consultar();
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!.Fases.SelectMany(f => f.Produtos).Single(p => p.Id == produtoId);
    }

    internal static (ProdutoDaFase Preliminar, ProdutoDaFase Definitivo) Par(string materia = Materia) =>
        (ProdutoDaFase.Criar(materia, PapelDaPublicacaoPrevista.Preliminar), ProdutoDaFase.Criar(materia, PapelDaPublicacaoPrevista.Definitivo));

}
