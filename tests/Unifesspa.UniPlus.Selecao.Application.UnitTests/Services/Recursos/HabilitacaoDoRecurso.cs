namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O edital do PSR com uma fase de habilitação, e o que o banco guarda de quem recorre contra a análise documental: a convocação, a
/// linha do resultado publicado, as decisões do parecer por documento e o comprovante da convocação.
/// </summary>
internal sealed class HabilitacaoDoRecurso : IRegistroCodecsEnvelope
{
    internal static readonly Guid Identidade = Guid.Parse("01a30000-0000-7000-8000-000000000011");
    internal static readonly Guid RendaDaFamilia = Guid.Parse("01a30000-0000-7000-8000-000000000012");
    internal static readonly Guid Residencia = Guid.Parse("01a30000-0000-7000-8000-000000000013");
    internal const string PrimeiraPessoa = "membro-1";
    internal const string SegundaPessoa = "membro-2";
    internal const string Grupo = "COMPOSICAO_FAMILIAR";
    internal const string NomeDoFamiliar = "NOME_MEMBRO_FAMILIA";
    internal const string NomeInventado = "Zunilda Exemplo";
    internal const int TamanhoMaximo = 4096;

    private static readonly Guid FaseDeEnvio = Guid.Parse("01a30000-0000-7000-8000-0000000000f0");

    private readonly EditalSemHomologacao _edital;
    private readonly bool _comOCandidato;
    private readonly bool _encaminhada;
    private readonly bool _semEnvio;
    private readonly bool _retificada;
    private readonly bool _porBanca;
    private readonly bool? _nomeIdentificador;
    private Guid _atoId;
    private readonly BancaRequerida _banca = EditalComAnaliseDocumentalDeTeste.Banca(0);
    private readonly BancaRequerida? _outraBanca;
    private readonly TipoMotivoDeDecisao? _outraDecisao;
    private readonly FaseCronograma _fase;
    private readonly Guid _parecerId;
    private readonly IEncaminhamentosDaConvocacaoRepository _encaminhamentos = Substitute.For<IEncaminhamentosDaConvocacaoRepository>();
    private readonly IResultadosDasAvaliacoesRepository _resultados = Substitute.For<IResultadosDasAvaliacoesRepository>();
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    private readonly ICifradorDoParecer _cifrador = Substitute.For<ICifradorDoParecer>();
    private readonly MotivoDeDecisao _motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(
        TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTO_ILEGIVEL", "O documento está ilegível.", null, SentidoDoMotivo.Desfavoravel)).Value!;

    /// <param name="encaminhada">Falso para quem a banca não recebeu: não há encaminhamento nem resultado dele.</param>
    /// <param name="semEnvio">Verdadeiro para quem não concluiu o envio: não há encaminhamento, e o resultado publicado é a falta dele.</param>
    /// <param name="retificada">
    /// Verdadeiro quando o edital foi retificado entre a chamada e o resultado: a versão do prazo já não exige o documento de identidade.
    /// </param>
    /// <param name="porBanca">Verdadeiro quando o resultado preliminar é o de uma banca, e não o consolidado.</param>
    /// <param name="comOCandidato">Verdadeiro quando a composição familiar inclui a própria pessoa, que é a primeira ocorrência.</param>
    /// <param name="outraBanca">Outra banca da mesma fase, que avaliou a pessoa e também não deferiu; o recurso a pode contestar.</param>
    internal HabilitacaoDoRecurso(
        bool encaminhada = true, bool semEnvio = false, bool retificada = false, bool porBanca = false, bool comOCandidato = false,
        bool segundaPessoaAceita = false,
        TipoDeBanca? outraBanca = null,
        bool? nomeIdentificador = null)
    {
        if (outraBanca is { } tipo)
        {
            _outraBanca = EditalComAnaliseDocumentalDeTeste.Banca(1, tipo);
            _outraDecisao = tipo == TipoDeBanca.Heteroidentificacao
                ? TipoMotivoDeDecisao.Heteroidentificacao
                : TipoMotivoDeDecisao.AvaliacaoBiopsicossocial;
        }

        _comOCandidato = comOCandidato;
        _nomeIdentificador = nomeIdentificador;
        _edital = new(coleta => ComGrupoFamiliar(coleta, comOCandidato, nomeIdentificador), ExigenciasDaHabilitacao);
        _encaminhada = encaminhada && !semEnvio;
        _semEnvio = semEnvio;
        _retificada = retificada;
        _porBanca = porBanca;
        _fase = EditalComAnaliseDocumentalDeTeste.Fase(Bancas, RecursoContraAClassificacaoDoPsr.Formulario, _outraDecisao);
        _parecerId = PrepararParecer();
        ItensDoParecer.ListarAsync(_parecerId, Arg.Any<CancellationToken>()).Returns(
        [
            NaoAceito(Identidade), NaoAceito(RendaDaFamilia, PrimeiraPessoa),
            segundaPessoaAceita ? Aceito(RendaDaFamilia, SegundaPessoa) : NaoAceito(RendaDaFamilia, SegundaPessoa), Aceito(Residencia),
        ]);
    }

    internal Guid ChamadaId { get; } = Guid.CreateVersion7();

    internal Guid BancaId => _banca.Id;

    internal Guid ConvocacaoId { get; } = Guid.CreateVersion7();

    internal Guid MotivoId => _motivo.Id;

    internal bool DoisDocumentosNaMesmaComprovacao { get; set; }

    internal void RecusarDoisDocumentosDaMesmaComprovacao() => ItensDoParecer
        .ListarAsync(_parecerId, Arg.Any<CancellationToken>()).Returns([NaoAceito(Identidade), NaoAceito(Residencia)]);

    internal static IReadOnlyList<(string GrupoCodigo, string MembroId)> Familia { get; } = [(Grupo, PrimeiraPessoa), (Grupo, SegundaPessoa)];

    /// <summary>A versão do edital que valia na chamada; é a do prazo quando não houve retificação.</summary>
    internal VersaoConfiguracao? VersaoDaChamada { get; private set; }

    /// <summary>A decisão que o recurso contra esta chamada contesta.</summary>
    internal DecisaoContestadaDto DecisaoDaAnalise =>
        new(_fase.TipoFaseOrigemId, null, TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), Alvo: null, ChamadaId);

    /// <summary>A decisão da outra banca, que o recurso pode contestar sem contestar a análise documental.</summary>
    internal DecisaoContestadaDto DecisaoDaOutraBanca =>
        new(_fase.TipoFaseOrigemId, null, _outraDecisao!.Value.Codigo(), Alvo: null, ChamadaId);

    private IReadOnlyList<BancaRequerida> Bancas => _outraBanca is null ? [_banca] : [_banca, _outraBanca];

    internal IItensDoParecerPublicado ItensDoParecer { get; } = Substitute.For<IItensDoParecerPublicado>();

    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();

    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();

    internal ILeitorDosEnviosDasInscricoes Envios { get; } = Substitute.For<ILeitorDosEnviosDasInscricoes>();

    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();

    internal async Task EnviarComFamiliaEmOutraOrdemAsync(Guid inscricaoId, DateTimeOffset instante)
    {
        EnviosDasInscricoes anteriores = await Envios.ListarAsync([inscricaoId], CancellationToken.None);
        ComprovanteInscricao anterior = (await Comprovantes.ObterPorIdAsync(inscricaoId, anteriores.Comprovantes[0].Id, CancellationToken.None))!;
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            [Grupo] = [.. anterior.Grupos[Grupo].Reverse()],
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []);
        ComprovanteInscricao novo = ComprovanteInscricao.EmitirDaConvocacao(inscricaoId, "000123", instante, preenchimento,
            new Dictionary<string, JsonElement>(), [],
            new ConvocacaoDoComprovante(ConvocacaoId, "habilitacao", Guid.CreateVersion7(), new("AC", "Ampla concorrência"), null));
        Envios.ListarAsync(default!, default).ReturnsForAnyArgs(new EnviosDasInscricoes(
            [], [.. anteriores.Comprovantes, new(novo.Id, inscricaoId, ConvocacaoId, "HABILITACAO", instante, null)]));
        Comprovantes.ObterPorIdAsync(inscricaoId, novo.Id, Arg.Any<CancellationToken>()).Returns(novo);
    }

    internal LeituraDaPessoaNasBancas Leitura => new(_encaminhamentos, _resultados, _avaliacoes, _cifrador, Convocacoes);

    public bool LeAVersao(string schemaVersion) => _edital.LeAVersao(schemaVersion);

    public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
    {
        EnvelopeReidratado lido = _edital.Reidratar(versao).Value!;
        CronogramaDeclarado cronograma = lido.Configuracao.Cronograma;
        ConfiguracaoPublicada daVersao = _retificada && VersaoDaChamada is { } daChamada && daChamada.Id != versao.Id
            ? SemODocumentoDeIdentidade(lido.Configuracao)
            : lido.Configuracao;
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComCronograma(daVersao, new(
            cronograma.Localidade, cronograma.AlgoritmoContagemPrazo, [.. cronograma.CronogramaFases, _fase], cronograma.ConferenciasDasBancas));

        return Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo));
    }

    /// <summary>O preliminar da habilitação, publicado para a chamada.</summary>
    internal AtoDoProcesso Ato(VersaoConfiguracao versao)
    {
        VersaoDaChamada = _retificada
            ? RecursoContraAClassificacaoDoPsr.Edital(CenarioDoRecurso.ProcessoId, File.ReadAllBytes(
                Path.Join(AppContext.BaseDirectory, "historicos-prd", $"{CenarioDoRecurso.Psr}-publicado-em-producao.envelope.json")))
            : versao;
        AtoDoProcesso ato = RecursoContraAClassificacaoDoPsr.ResultadoPreliminar(
            versao, Guid.CreateVersion7(), new(ChamadaId, VersaoDaChamada.Id, _porBanca ? _banca.Id : null),
            (Reidratar(versao).Value!.Configuracao, _fase.RegraRecurso!.ProdutoAncoraId));
        _atoId = ato.Id;

        return ato;
    }

    /// <summary>Publica depois outro resultado, de outra chamada, em que a pessoa consta sem envio.</summary>
    internal void PublicarOutroResultado(Guid inscricaoId) => _resultados
        .ListarDoAtoAsync(Arg.Any<Guid>(), Arg.Is<Guid>(atoId => atoId != _atoId), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns([new ResultadoPublicadoDaAvaliacao(Guid.CreateVersion7(), inscricaoId, OrigemDoResultadoDaAvaliacao.SemEnvio, null)]);

    /// <summary>Quem diz as decisões que a pessoa teve: a análise documental e, quando houver, a outra banca.</summary>
    internal IReadOnlyList<IDecisoesDaPessoaNoResultado> Provedores(Inscricao inscricao) => _outraDecisao switch
    {
        TipoMotivoDeDecisao.Heteroidentificacao => [Decisoes(inscricao), new DecisoesDaPessoaNaHeteroidentificacao(Leitura)],
        TipoMotivoDeDecisao.AvaliacaoBiopsicossocial => [Decisoes(inscricao), new DecisoesDaPessoaNaAvaliacaoBiopsicossocial(Leitura)],
        _ => [Decisoes(inscricao)],
    };

    private DecisoesDaPessoaNaAnaliseDocumental Decisoes(Inscricao inscricao)
    {
        ChamadaDosConvocados chamada = new(ChamadaId, NumeroDaChamada.Criar(1).Value!, inscricao.ProcessoSeletivoId, Guid.CreateVersion7());
        _encaminhamentos.ListarDaInscricaoNaChamadaAsync(inscricao.Id, ChamadaId, Arg.Any<CancellationToken>()).Returns(_encaminhada
            ? [.. Bancas.Select(banca => EncaminhamentoDaConvocacao.Criar(
                chamada, new(ConvocacaoId, inscricao.Id, "AC"), banca.Id, banca.Id, RecursoContraAClassificacaoDoPsr.PublicadoEm))]
            : []);
        PrepararConvocacao(inscricao);
        _resultados.ListarDoAtoAsync(Arg.Any<Guid>(), Arg.Is<Guid>(atoId => atoId == _atoId), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Linhas(inscricao));
        Motivos.ListarDaVersaoPublicadaAsync(inscricao.ProcessoSeletivoId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(
            [MotivoDeDecisaoDoProcesso.Copiar(inscricao.ProcessoSeletivoId, LugarDaDecisao.DaFase(_fase.TipoFaseOrigemId), _motivo, versaoDeEntrada: 1, justificativa: null)]);

        return new(Leitura);
    }

    /// <summary>O edital também escolheu o motivo para uma etapa, com outra descrição, e essa escolha vem antes na lista.</summary>
    internal void EscolherOMotivoTambemNumaEtapa(Guid processoId, string descricaoNaEtapa)
    {
        MotivoDeDecisaoDoProcesso daFase = MotivoDeDecisaoDoProcesso.Copiar(
            processoId, LugarDaDecisao.DaFase(_fase.TipoFaseOrigemId), _motivo, versaoDeEntrada: 1, justificativa: null);
        _motivo.Atualizar(descricaoNaEtapa).IsSuccess.Should().BeTrue();
        MotivoDeDecisaoDoProcesso daEtapa = MotivoDeDecisaoDoProcesso.Copiar(
            processoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), _motivo, versaoDeEntrada: 1, justificativa: null);
        Motivos.ListarDaVersaoPublicadaAsync(processoId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([daEtapa, daFase]);
    }

    private IReadOnlyList<ResultadoPublicadoDaAvaliacao> Linhas(Inscricao inscricao)
    {
        if (_semEnvio)
        {
            return [new ResultadoPublicadoDaAvaliacao(Guid.CreateVersion7(), inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null)];
        }

        return _encaminhada
            ? [.. Bancas.Select(banca => new ResultadoPublicadoDaAvaliacao(
                Guid.CreateVersion7(), inscricao.Id, OrigemDoResultadoDaAvaliacao.Parecer, new(Guid.CreateVersion7(), banca.Id, _parecerId)))]
            : [];
    }

    // A própria pessoa e as duas da família respondem o grupo no formulário da convocação.
    private void PrepararConvocacao(Inscricao inscricao)
    {
        ConvocacaoView convocacao = new(ConvocacaoId, ChamadaId, inscricao.Id, 1, inscricao.ProcessoSeletivoId, "habilitacao",
            Guid.CreateVersion7(), new(CenarioDoRecurso.PublicadoEm, CenarioDoRecurso.Fim), new(Guid.CreateVersion7(), "AC", "Ampla concorrência"));
        Convocacoes.DaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([convocacao]);
        ComprovanteInscricao comprovante = ComprovanteDaFamilia(inscricao.Id);
        Envios.ListarAsync(default!, default).ReturnsForAnyArgs(new EnviosDasInscricoes(
            [], [new(comprovante.Id, inscricao.Id, ConvocacaoId, "HABILITACAO", CenarioDoRecurso.PublicadoEm, null)]));
        Comprovantes.ObterPorIdAsync(inscricao.Id, comprovante.Id, Arg.Any<CancellationToken>()).Returns(comprovante);
    }

    private ComprovanteInscricao ComprovanteDaFamilia(Guid inscricaoId)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            [Grupo] = [new(PrimeiraPessoa, RespostasDaPrimeira()), new(SegundaPessoa, new Dictionary<string, JsonElement>())],
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []);
        preenchimento = ComNomeProtegido(preenchimento);

        return ComprovanteInscricao.EmitirDaConvocacao(inscricaoId, "000123", CenarioDoRecurso.PublicadoEm, preenchimento,
            new Dictionary<string, JsonElement>(), [],
            new ConvocacaoDoComprovante(ConvocacaoId, "habilitacao", Guid.CreateVersion7(), new("AC", "Ampla concorrência"), null));
    }

    private PreenchimentoDoCandidato ComNomeProtegido(PreenchimentoDoCandidato preenchimento) => _nomeIdentificador == true
        ? preenchimento.ComRespostasSensiveis(new Dictionary<string, JsonElement>
        {
            [new CodigoDoDadoNaOcorrencia(Grupo, PrimeiraPessoa, NomeDoFamiliar).Codigo] = JsonSerializer.SerializeToElement(NomeInventado),
        })
        : preenchimento;

    private static ConfiguracaoPublicada SemODocumentoDeIdentidade(ConfiguracaoPublicada configuracao) => new(
        configuracao.Cronograma, configuracao.Avaliacao, configuracao.Vagas,
        new ExigenciasDeclaradas(
            [.. configuracao.Exigencias.DocumentosExigidos.Where(static documento => documento.Id != Identidade)],
            [.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.DocumentoExigido?.Id != Identidade)]),
        configuracao.Coleta, configuracao.DivulgacaoETaxa, configuracao.IdentificadorLegivel);

    private Dictionary<string, JsonElement> RespostasDaPrimeira() => _comOCandidato
        ? new() { [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(CandidatoComoMembro.ProprioCandidato) }
        : _nomeIdentificador == false ? new() { [NomeDoFamiliar] = JsonSerializer.SerializeToElement(NomeInventado) } : [];

    private static ColetaDeclarada ComGrupoFamiliar(ColetaDeclarada coleta, bool comOCandidato, bool? nomeIdentificador)
    {
        FormularioProcesso doRecurso = coleta.Formularios.Single(
            static formulario => formulario.Codigo.Valor == RecursoContraAClassificacaoDoPsr.Formulario);
        // Um código que nenhum formulário pergunta: o mesmo não cabe duas vezes na definição do processo.
        DadoColetado campo = DadoColetado.Criar(
            comOCandidato ? CandidatoComoMembro.DadoParentesco : "PARENTESCO", 0, null, new ApresentacaoDoCampo("Parentesco", TipoDeCampo.SimOuNao, null, false),
            new RegrasDoCampo(null, comOCandidato ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca, [], null), ProtecaoDoDadoDeTeste.Copia(), doRecurso).Value!;
        GrupoColetado familia = GrupoColetado.Criar(
            Grupo, 900, paginaCodigo: null, "Composição familiar", new OcorrenciasDoGrupo(comOCandidato ? 1 : 0, 5, comOCandidato),
            new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Nunca),
            nomeIdentificador is null ? [campo] : [campo, CampoDoNome(doRecurso, nomeIdentificador.Value)]).Value!;

        return ColetaDeclarada.ComOpcoesDosDados(
            coleta.OpcoesDosDados, coleta.Campos, [.. coleta.GruposColetados, familia], coleta.Formularios, coleta.TermosExigidos,
            coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
    }

    private static DadoColetado CampoDoNome(FormularioProcesso formulario, bool identificador) => DadoColetado.Criar(
        NomeDoFamiliar, 1, null, new ApresentacaoDoCampo("Nome", TipoDeCampo.Texto, null, false),
        new RegrasDoCampo(null, Obrigatoriedade.Nunca, [], null),
        ProtecaoDoDadoDeTeste.Copia(identificador ? "IDENTIFICADOR" : "PESSOAL", formato: "LIVRE"), formulario).Value!;

    private Guid PrepararParecer()
    {
        CenarioDaConsultaDosCadastros cadastros = new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);
        ParecerDaBanca parecer = ParecerVigenteNoCadastroAbertoTests.Registrar(
            cadastros, ParecerVigenteNoCadastroAbertoTests.Receber(cadastros).Avaliacao);
        _avaliacoes.ListarPareceresAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([parecer]);
        _cifrador.DecifrarParecerAsync(parecer.Id, parecer.Conteudo, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDoParecer(parecer.Id, Deferida: false, null, null));

        return parecer.Id;
    }

    private ExigenciasDeclaradas ExigenciasDaHabilitacao(ExigenciasDeclaradas doEdital)
    {
        ExigenciasDeclaradas exigencias = Acrescentar(doEdital);
        if (!DoisDocumentosNaMesmaComprovacao)
        {
            return exigencias;
        }

        RegraDeComprovacao[] regras = [.. exigencias.RegrasDeComprovacao.Where(r => r.DocumentoExigidoId == Identidade || r.DocumentoExigidoId == Residencia)];
        RegraDeComprovacao grupo = RegraDeComprovacao.ReidratarGrupo(
            Guid.CreateVersion7(), 200, new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), [], regras, null);
        return new(exigencias.DocumentosExigidos, [.. exigencias.RegrasDeComprovacao.Except(regras), grupo]);
    }

    private static ExigenciasDeclaradas Acrescentar(ExigenciasDeclaradas doEdital)
    {
        ExigenciasDeclaradas comAsDoRecurso = DocumentosNoRecursoDoPsr.Acrescentar(doEdital);
        DocumentoExigidoDeTeste daHabilitacao = DocumentoExigidoDeTeste.Novo().NaFase(FaseDeEnvio).ComTamanhoMaximo(TamanhoMaximo);
        DocumentoExigido[] documentos =
        [
            daHabilitacao.ComTipo("IDENTIDADE", "Documento de identidade", "PESSOAL").Reidratar(Identidade),
            daHabilitacao.ComTipo("RENDA", "Comprovante de renda da família", "RENDA").Reidratar(RendaDaFamilia),
            daHabilitacao.ComTipo("RESIDENCIA", "Comprovante de residência", "PESSOAL").Reidratar(Residencia),
        ];

        return new(
            [.. comAsDoRecurso.DocumentosExigidos, .. documentos],
            [.. comAsDoRecurso.RegrasDeComprovacao, .. documentos.Select(static (documento, indice) => RegraDeComprovacao.ReidratarRegraDeDocumento(
                documento.Id, 200 + indice, documento, quantidadeMinima: 1, distincao: null, documento.Id == RendaDaFamilia ? Grupo : null))]);
    }

    // Os documentos aceitos e os não aceitos foram analisados sobre o mesmo arquivo.
    private static ArquivosAnalisados OMesmoArquivo => ArquivosAnalisados.De([new string('a', 64)]);

    private ItemDoParecerPublicado NaoAceito(Guid exigencia, string? pessoa = null) => new(exigencia, pessoa, new(
        Guid.CreateVersion7(), ResultadoDoItemDoParecer.NaoAceito, _motivo.Id, ["9.14"], "Não é possível ler a data.",
        OMesmoArquivo)
    { DataDeEmissao = null, DataDeVencimento = null });

    private static ItemDoParecerPublicado Aceito(Guid exigencia, string? pessoa = null) => new(exigencia, pessoa, new(
        Guid.CreateVersion7(), ResultadoDoItemDoParecer.Aceito, null, [], null,
        OMesmoArquivo)
    { DataDeEmissao = null, DataDeVencimento = null });
}
