namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo conforme cujas etapas são de avaliação humana, com recurso, e a banca de recursos declarada com o número de
/// integrantes e o quórum dados. A referência de cada regra é a do catálogo de teste, a que o leitor confirma.
/// </summary>
internal static class ProcessoComCorrecaoIndependente
{
    public static ReferenciaRegra CorrecaoIndependente => RegrasDeConsolidacaoDeTeste.CorrecaoIndependente.Referencia();

    public static ReferenciaRegra AvaliacaoUnica => RegrasDeConsolidacaoDeTeste.AvaliacaoUnica.Referencia();

    public static ReferenciaRegra MaioriaSimples => RegrasDeConsolidacaoDeTeste.ConceitoMaioriaSimples.Referencia();

    public static ReferenciaRegra Unanimidade => RegrasDeConsolidacaoDeTeste.ConceitoUnanimidade.Referencia();

    /// <summary>Uma etapa de avaliação humana para cada regra dada, na ordem, sem banca declarada.</summary>
    public static ProcessoSeletivo ComRegras(params ReferenciaRegra[] consolidacoes) =>
        ComEtapas(ProcessoSeletivoConformeBuilder.Criar("PS regras de consolidação"), [.. consolidacoes.Select(static (regra, indice) => Entrevista($"Etapa {indice + 1}", indice + 1, regra))]);

    /// <summary>
    /// Uma etapa que referencia a regra de consolidação dada, a correção independente quando não se informa, cuja banca de
    /// recursos é a da própria etapa.
    /// </summary>
    public static ProcessoSeletivo ComBancaDaEtapa(int integrantes, int quorum = 2, ReferenciaRegra? consolidacao = null)
    {
        EtapaProcesso etapa = Entrevista("Redação", 1, consolidacao ?? CorrecaoIndependente);
        DeclararBancaDaEtapa(etapa, integrantes, quorum);
        return ComEtapas(ProcessoSeletivoConformeBuilder.Criar("PS banca da etapa"), etapa);
    }

    /// <summary>Uma etapa de correção independente e outra de avaliação única, julgadas pela banca de recursos da fase.</summary>
    public static ProcessoSeletivo ComBancaDaFase(int integrantes, int quorum = 2, bool bancaDaEtapaComChaveBanca = false)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar(bancaDaEtapaComChaveBanca ? "banca_fase" : "banca").Value,
            TiposDeBancaCopiadosDeTeste.DeRecursos(Guid.CreateVersion7()), [], BancasDeTeste.Regra(integrantes, quorum));

        EtapaProcesso primeira = Entrevista("Redação", 1, CorrecaoIndependente);
        EtapaProcesso segunda = Entrevista("Entrevista", 2, AvaliacaoUnica);
        primeira.DefinirBancas([BancaDeCorrecao(bancaDaEtapaComChaveBanca ? "banca" : "correcao_primeira")]);
        segunda.DefinirBancas([BancaDeCorrecao("correcao_segunda")]);
        return ComEtapas(ProcessoSeletivoConformeBuilder.Criar("PS banca da fase", [banca], out _), primeira, segunda);
    }

    /// <summary>
    /// O processo de uma etapa de correção independente publicado com a banca no mínimo que a regra exige, e depois com a banca
    /// redeclarada no número de integrantes dado, como o da versão que a retificação e o fechamento da sessão congelam.
    /// </summary>
    public static (ProcessoSeletivo Processo, VersaoConfiguracao Versao) PublicadoComBancaRedeclarada(int integrantes)
    {
        ProcessoSeletivo processo = ComBancaDaEtapa(integrantes: 3);
        VersaoConfiguracao versao = processo.Publicar(Pedido(processo, ComOsNumerosDoSeed())).Value!;
        processo.DequeueDomainEvents();
        DeclararBancaDaEtapa(processo.Etapas.Single(), integrantes, quorum: 2);

        return (processo, versao);
    }

    /// <summary>Os serviços do congelamento sobre o processo, com o calendário de dias úteis que o prazo do recurso exige.</summary>
    public static ServicosDoCongelamentoDeTeste Servicos(ProcessoSeletivo processo) =>
        ServicosSemCalendario(processo).ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente());

    /// <summary>Os serviços do congelamento sobre o processo, sem calendário de dias úteis vigente no cadastro.</summary>
    public static ServicosDoCongelamentoDeTeste ServicosSemCalendario(ProcessoSeletivo processo)
    {
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);

        return servicos;
    }

    /// <summary>O pedido que o agregado congela quando o catálogo dá a cada regra o número dado, com a configuração apta.</summary>
    public static PedidoDeCongelamento Pedido(ProcessoSeletivo processo, CorretoresDasEtapas corretores) => new()
    {
        Dados = PublicacaoDeTeste.DadosDoEdital(),
        Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", ProcessoSeletivoConformeBuilder.HashFixo),
        AtorUsuarioContaId = "user-conta-1",
        Instante = PublicacaoDeTeste.Agora,
        ConfiguracaoApta = Apta(processo, corretores),
    };

    private static ConfiguracaoAptaACongelar Apta(ProcessoSeletivo processo, CorretoresDasEtapas corretores)
    {
        ContextoDeContagemDePrazos contexto = new(
            CalendarioDiasUteisCongelado.Criar(
                Guid.CreateVersion7(), "2026", CoberturaDoCalendarioCongelada.Criar(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).Value, [DiaNaoUtilCongelado.Criar(new DateOnly(2026, 1, 1), "NACIONAL", null, null, null).Value!]).Value,
            FusoInstitucional: TimeZoneInfo.Utc);
        Result<ConfiguracaoAptaACongelar> conferida = ConfiguracaoAptaACongelar.Conferir(
            processo.Id, processo.Declaracao(), CadastrosDeTeste.Com(contexto, corretores: corretores, motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo));
        conferida.IsSuccess.Should().BeTrue(conferida.Error?.Message);

        return conferida.Value!;
    }

    /// <summary>Os números que o seed declara para as duas regras.</summary>
    public static CorretoresDasEtapas ComOsNumerosDoSeed() =>
        new(new Dictionary<ReferenciaRegra, CorretoresDaRegra> { [CorrecaoIndependente] = CorretoresDaRegra.SemNovoCorretor(3), [AvaliacaoUnica] = CorretoresDaRegra.SemNovoCorretor(1) });

    private static BancaDaEtapa BancaDeCorrecao(string chave) =>
        BancaDaEtapa.Criar(ChaveLocal.Criar(chave).Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.CorrecaoDeRedacoes, Guid.CreateVersion7()), BancasDeTeste.Regra());

    private static void DeclararBancaDaEtapa(EtapaProcesso etapa, int integrantes, int quorum) =>
        etapa.DefinirBancas([BancasDeTeste.DeRecursosDaEtapa(BancasDeTeste.Regra(integrantes, quorum))]);

    private static ProcessoSeletivo ComEtapas(ProcessoSeletivo processo, params EtapaProcesso[] etapas)
    {
        processo.DefinirFormulario(new FormularioDeclarado(CodigoDoFormulario.Criar("RECURSO").Value!,
            processo.CronogramaFases.Single().Id, false), null, FormularioDeTeste.Paginas(), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
        DeclararPublicoEConferencias(processo, etapas);
        processo.DefinirAlgoritmoContagemPrazo(
            RegrasDoCatalogoDeTeste.AvancaDataUtil.Referencia()).IsSuccess.Should().BeTrue();
        foreach (EtapaProcesso etapa in processo.Etapas)
        {
            ComRecurso(etapa);
        }

        return processo;
    }

    private static void DeclararPublicoEConferencias(ProcessoSeletivo processo, EtapaProcesso[] etapas)
    {
        foreach (EtapaProcesso etapa in etapas)
        {
            etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        }

        ConferenciasDasBancasPorChave conferencias = new(etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));
        processo.DefinirEtapas(etapas, conferencias).IsSuccess.Should().BeTrue();
    }

    private static EtapaProcesso Entrevista(string nome, int ordem, ReferenciaRegra consolidacao) => EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar(ordem == 1 ? "etapa" : $"etapa_{ordem}").Value!,
        new IdentificacaoDaEtapa(
            Nome: nome, Carater: CaraterEtapa.Classificatoria,
            TipoEtapa: TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe("ENTREVISTA"), "ENTREVISTA", "Entrevista", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!,
            Ordem: ordem, FaseCodigo: "RESULTADO_FINAL"),
        new DeclaracaoDaAvaliacaoDaEtapa(
            Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: 0.5m,
            FormaDeAvaliacao: FormaDeAvaliacao.Humana, RegraConsolidacao: consolidacao, EscalaDeAtendimento: null)).Value!;

    private static void ComRecurso(EtapaProcesso etapa)
    {
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_PROVA", PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();
        Guid preliminar = etapa.Produtos.Single(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        RegraRecursoFase prazo = RegraRecursoFase.Criar(
            RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
            ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas),
            preliminar).Value!;
        etapa.DefinirRecursos([RecursoDaEtapa.Criar(prazo.Regra, ParametrosDoRecursoDeTeste.DeclaradosDe(prazo.Parametros) with { FormularioCodigo = "RECURSO" }, preliminar).Value!])
            .IsSuccess.Should().BeTrue();
    }
}
