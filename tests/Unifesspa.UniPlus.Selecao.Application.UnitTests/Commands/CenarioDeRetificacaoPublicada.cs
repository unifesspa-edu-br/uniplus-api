namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// Um processo publicado e as dependências do caminho que congela uma retificação. O registro de codecs reidrata a
/// versão publicada real, porque um registro sem versão faria os testes passarem com a conferência retirada.
/// </summary>
internal sealed class CenarioDeRetificacaoPublicada
{
    private readonly DependenciasDosHandlersQueCongelam _handlers;
    private readonly Dictionary<string, TipoDeAtoCongelado> _tiposCongelados = new(StringComparer.Ordinal);
    private readonly VersaoConfiguracao _versao;
    private ConfiguracaoPublicada _configuracaoPublicada;
    private readonly EixosDeVersaoPublicada _congelado;

    private CenarioDeRetificacaoPublicada(ProcessoSeletivo processo, VersaoConfiguracao versao, ConfiguracaoPublicada configuracaoPublicada, EixosDeVersaoPublicada congelado)
    {
        _handlers = DependenciasDosHandlersQueCongelam.Para(processo);
        _handlers.Servicos.ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente());
        _versao = versao;
        _configuracaoPublicada = configuracaoPublicada;
        _congelado = congelado;
        _handlers.Codecs = Substitute.For<IRegistroCodecsEnvelope>();
        _handlers.CatalogoDeDados = Substitute.For<IDadoCandidatoReader>();
        _handlers.Canonicalizer = CanonicalizerSubstituto(entrada => EntradaCanonicalizada = entrada);
    }

    public ProcessoSeletivo Processo => _handlers.Processo;

    public ServicosDoCongelamentoDeTeste Servicos => _handlers.Servicos;

    /// <summary>A entrada que o handler entregou ao canonicalizador na última chamada.</summary>
    public EntradaCanonicalizacao? EntradaCanonicalizada { get; private set; }

    public static CenarioDeRetificacaoPublicada Publicado(SituacaoDoDadoCitado? situacao = null)
    {
        SituacaoDoDadoCitado dado = situacao ?? new SituacaoDoDadoCitado();
        ProcessoSeletivo processo = ProcessoQueColetaODado(dado.ComItemNovo, dado.ExigenciaCitaDadoAusenteDoCatalogo);
        VersaoConfiguracao versao = Publicar(processo);
        CenarioDeRetificacaoPublicada cenario = new(processo, versao, ConfiguracaoPublicadaDe(processo, dado), EixosCongelados(dado.DominioCongelado));
        cenario.Configurar(dado);

        return cenario;
    }

    public static CenarioDeRetificacaoPublicada DaVersaoPublicada(ProcessoSeletivo processo, VersaoConfiguracao versao)
    {
        SituacaoDoDadoCitado dado = new();
        CenarioDeRetificacaoPublicada cenario = new(processo, versao, ConfiguracaoPublicadaDe(processo, dado), EixosCongelados(dado.DominioCongelado));
        cenario.Configurar(dado);
        return cenario;
    }

    public Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync() => _handlers.RetificarAsync();

    public Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(EditalDeclarado edital) => _handlers.RetificarAsync(edital);

    public string ClassificacaoDoItem(string dado) => Processo.DadosColetados.Single(f => f.DadoCodigo == dado).ClassificacaoProtecao;

    /// <summary>O cadastro vivo das unidades: só as informadas estão vivas.</summary>
    public void ComUnidadesVivas(params UnidadeResponsavelSnapshot[] vivas) =>
        _handlers.Unidades = ResolvedorDeUnidadeDeTeste.Com(vivas);

    /// <summary>A versão publicada declarou o mesmo cronograma que o processo tem agora.</summary>
    public void ComCronogramaPublicadoIgualAoDoProcesso() => ComCronogramaPublicado([.. Processo.CronogramaFases]);

    /// <summary>A versão publicada declarou um cronograma sem fases, que difere do que o processo tem agora.</summary>
    public void ComCronogramaPublicadoDiferenteDoDoProcesso() => ComCronogramaPublicado([]);

    public void ComConfiguracaoPublicadaDoProcesso()
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.DoProcesso(Processo);
        ColetaDeclarada coleta = configuracao.Coleta;
        ColetaDeclarada copia = ColetaDeclarada.ComOpcoesDosDados(coleta.OpcoesDosDados, coleta.Campos, coleta.GruposColetados,
            [.. coleta.Formularios.Select(static formulario => formulario.ComOConteudoDe(formulario))], coleta.TermosExigidos,
            coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        _configuracaoPublicada = ConfiguracaoPublicadaDeTeste.ComColeta(configuracao, copia);
        ConfigurarCodecs(reidratavel: true);
    }

    public void ComConfiguracaoPublicadaDe(ProcessoSeletivo processo)
    {
        _configuracaoPublicada = ConfiguracaoPublicadaDeTeste.DoProcesso(processo);
        ConfigurarCodecs(reidratavel: true);
    }

    public void ComRemanejamentoAntigoPublicado(ConfiguracaoCascataRemanejamento remanejamentoAntigo)
    {
        VagasDeclaradas vagas = _configuracaoPublicada.Vagas;
        _configuracaoPublicada = ConfiguracaoPublicadaDeTeste.ComVagas(_configuracaoPublicada,
            new VagasDeclaradas(vagas.DistribuicaoVagas, vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, remanejamentoAntigo, vagas.AtendimentoEspecializado, null));
        ConfigurarCodecs(reidratavel: true);
    }

    public void ComCronogramaPublicado(IReadOnlyList<FaseCronograma> fases)
    {
        _configuracaoPublicada = ConfiguracaoPublicadaDeTeste.ComCronograma(
            _configuracaoPublicada, new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, fases));
        ConfigurarCodecs(reidratavel: true);
    }

    /// <summary>O tipo da exigência voltou a pendente na proteção de dados depois de vinculado.</summary>
    public void ComTipoDaExigenciaPendente()
    {
        _handlers.TiposDocumento = Substitute.For<ITipoDocumentoReader>();
        _handlers.TiposDocumento.ListarVivosAsync(Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { Protecao = CadastrosVivos.TipoDocumento("LAUDO_MEDICO").Protecao with { Aprovada = false } }]);
    }

    /// <summary>O dado que o gatilho cita voltou a pendente na proteção de dados depois de vinculado.</summary>
    public async Task ComDadoCitadoPendenteAsync()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await _handlers.CatalogoDeDados.ListarAsync(CancellationToken.None);
        _handlers.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>())
            .Returns([.. catalogo.Select(f => f.Codigo == Dado ? f with { ProtecaoAprovada = false } : f)]);
    }

    /// <summary>O catálogo vivo também tem o dado das edições do ENEM, cujas opções o processo declara.</summary>
    public async Task ComEdicoesDoEnemNoCatalogoAsync()
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await _handlers.CatalogoDeDados.ListarAsync(CancellationToken.None);
        DadoCandidatoView edicoes = DadoDoCatalogo(TipoDoDado.Opcao, "PESSOAL") with
        {
            Id = Guid.CreateVersion7(),
            Codigo = "EDICOES_DO_ENEM",
            Nome = "Edições do ENEM",
            Binding = "CAMPO_FORMULARIO:EDICOES_DO_ENEM",
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
            FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso),
            Dependencias = [],
        };
        _handlers.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. catalogo, edicoes]);
    }

    /// <summary>
    /// A versão publicada congelou o resultado do cronograma como tipo comum (não único, não congela), e
    /// o catálogo de hoje o declara único e congelante.
    /// </summary>
    public void ComResultadoCongeladoComoComumEUnicoNoCatalogo()
    {
        _tiposCongelados[FasesDoCronogramaDeTeste.AtoDaClassificacao] = new TipoDeAtoCongelado(FasesDoCronogramaDeTeste.AtoDaClassificacao, Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false);
        _handlers.TiposDeAto.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([new TipoAtoPublicadoView(FasesDoCronogramaDeTeste.AtoDaClassificacao, "Resultado", CongelaConfiguracao: true, UnicoPorObjeto: true, EfeitoIrreversivel: false, EhResultado: true)]);
    }

    /// <summary>A versão publicada tem a fase com preliminar publicado e definitivo pendente; o processo não tem as fases.</summary>
    public void ComPreliminarPublicadoEDefinitivoPendente() =>
        ComPreliminarPublicado("fase", fase => [fase]);

    /// <summary>A versão publicada tem o cronograma do processo e uma fase de prova com preliminar publicado e definitivo pendente.</summary>
    public void ComPreliminarPublicadoJuntoDoCronogramaDoProcesso() =>
        ComPreliminarPublicado("prova", fase => [.. Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase), fase]);

    private void ComPreliminarPublicado(string chave, Func<FaseCronograma, IReadOnlyList<FaseCronograma>> fases)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar);
        FaseCronograma fase = FaseDaProvaComPreliminarEDefinitivo(preliminar, chave);
        _handlers.Codecs.Reidratar(_versao).Returns(Result<EnvelopeReidratado>.Success(EnvelopeDaVersaoComFases(fases(fase))));
        _handlers.Atos.ListarDoProcessoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns([PreliminarJaPublicado(Processo.Id, fase, preliminar)]);
    }

    private static ConfiguracaoPublicada ConfiguracaoPublicadaDe(ProcessoSeletivo processo, SituacaoDoDadoCitado dado) =>
        dado.PublicadoDivergeDoProcesso
            ? VersoesPublicadasDeTeste.DoProcesso(ProcessoSoComOItemPublicado(dado.TipoDoItemPublicado))
            : VersoesPublicadasDeTeste.DoProcesso(processo);

    private static FaseCronograma FaseDaProvaComPreliminarEDefinitivo(ProdutoDaFase preliminar, string chave) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), "PROVA", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: Agora, Fim: Agora.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [preliminar, ProdutoDaFase.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
            bancasRequeridas: []).Value!;

    private static AtoDoProcesso PreliminarJaPublicado(Guid processoId, FaseCronograma fase, ProdutoDaFase preliminar)
    {
        RelogioFixo relogio = new(Agora);
        return AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), processoId, "RESULTADO_PROVA", "Resultado da prova", "1/2026", new DateOnly(2026, 1, 20),
                "Diretor do CEPS", "ceps", "ps-eixos", Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, preliminar), PublicacaoDoItemDoEdital.PrimeiroCiclo)),
            relogio.GetUtcNow()).Value!;
    }

    private EnvelopeReidratado EnvelopeDaVersaoComFases(IReadOnlyList<FaseCronograma> fases)
    {
        ConfiguracaoPublicada configuracao = new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, fases),
            new AvaliacaoDeclarada([.. Processo.Etapas], [.. Processo.CriteriosDesempate], Processo.Classificacao!),
            new VagasDeclaradas([.. Processo.DistribuicaoVagas], new(1, false), Processo.Fada is not null,
                Processo.Fada, null, Processo.AtendimentoEspecializado!, null),
            new ExigenciasDeclaradas([.. Processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);

        return new EnvelopeReidratado(
            configuracao, DadosEdital.Criar("001/2026", Agora, Agora.AddDays(30), Guid.CreateVersion7()).Value!,
            ProcessoSeletivoConformeBuilder.HashFixo, "America/Sao_Paulo", retificacao: null, conformidade: null, new DadosDeCatalogoDaConfiguracaoPublicada());
    }

    private void Configurar(SituacaoDoDadoCitado dado)
    {
        _handlers.Servicos.Certames.ObterParaMutacaoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(CertameDivulgadoDeTeste.DaVersao(_versao));
        _handlers.Repositorio.ObterVersaoAtualAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(_versao);
        _handlers.Repositorio.ObterVersoesAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns([_versao]);
        ConfigurarCodecs(dado.Reidratavel);
        ConfigurarCatalogoDeDados(dado);
    }

    private void ConfigurarCodecs(bool reidratavel)
    {
        EnvelopeReidratado documentoPublicado = new(
            _configuracaoPublicada, DadosDoEdital(), ProcessoSeletivoConformeBuilder.HashFixo, "America/Sao_Paulo", retificacao: null, conformidade: null,
            dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(
                MetadadosDadosCongelados: new Dictionary<string, MetadadoDadoCongelado> { [Dado] = MetadadoCongelado(_congelado) },
                TiposDeAtoCongelados: _tiposCongelados));
        _handlers.Codecs.LeAVersao(_versao.SchemaVersion).Returns(reidratavel);
        _handlers.Codecs.Reidratar(_versao).Returns(Result<EnvelopeReidratado>.Success(documentoPublicado));
    }

    // O catálogo vivo diz o que a versão nova congelaria para o dado citado.
    private void ConfigurarCatalogoDeDados(SituacaoDoDadoCitado dado)
    {
        DadoCandidatoView vivo = DadoDoCatalogo(dado.DominioNoCatalogo, dado.ClassificacaoNoCatalogo);
        DadoCandidatoView citado = dado.DadoCitadoReclassificadoNoCatalogo ? vivo with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) } : vivo;
        DadoCandidatoView novo = DadoNovoDoCatalogo(vivo);
        _handlers.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[citado, dado.ItemNovoReclassificadoNoCatalogo ? novo with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) } : novo]));
    }
}
