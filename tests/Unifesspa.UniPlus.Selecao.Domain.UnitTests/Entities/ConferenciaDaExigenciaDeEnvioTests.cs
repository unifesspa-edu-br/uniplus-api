namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A exigência que usa o arquivo enviado em outra só indica uma que recebe o envio de todo o público dela.</summary>
public sealed class ConferenciaDaExigenciaDeEnvioTests
{
    private static readonly Guid TipoPadrao = Guid.CreateVersion7();
    internal static readonly FaseCronograma Habilitacao = Fase("HABILITACAO", coletaInscricao: false);
    internal static readonly FaseCronograma Inscricao = Fase("INSCRICAO", coletaInscricao: true);

    [Theory(DisplayName = "Exigência condicional usa o arquivo de uma geral, qualquer que seja o tipo de documento")]
    [InlineData("HISTORICO_ESCOLAR")]
    [InlineData("COMPROVANTE_DE_RESIDENCIA")]
    public void Vinculo_ComGeralDoMesmoTipo_Aceita(string codigoDoTipo)
    {
        DocumentoExigido geral = Exigencia("geral", codigo: codigoDoTipo);
        DocumentoExigido condicional = Exigencia("da_modalidade", envio: "geral", codigo: codigoDoTipo, condicional: true);

        Conferir([geral, condicional], [Regra(geral), Regra(condicional)]).Should().BeEmpty();
    }

    [Fact(DisplayName = "A indicada que não está na lista é recusada no campo da exigência que a indica")]
    public void Vinculo_ComChaveInexistente_Recusa()
    {
        DocumentoExigido dependente = Exigencia("dependente", envio: "outra");

        FieldError recusa = Conferir([dependente], [Regra(dependente)]).Should().ContainSingle().Which;

        recusa.Field.Should().Be("exigencias[0].exigenciaDeEnvioChave");
        recusa.Error.Code.Should().Be(DocumentoExigidoErrorCodes.ExigenciaDeEnvioInexistente);
    }

    [Fact(DisplayName = "A exigência que indica a si mesma recebe só essa recusa")]
    public void Vinculo_ComASiMesma_Recusa()
    {
        DocumentoExigido dependente = Exigencia("dependente", envio: "dependente", condicional: true);

        Codigos([dependente], [Regra(dependente)]).Should().Equal(DocumentoExigidoErrorCodes.ExigenciaDeEnvioPropria);
    }

    [Fact(DisplayName = "A indicada que também usa o arquivo de outra é recusada")]
    public void Vinculo_EmCadeia_Recusa()
    {
        DocumentoExigido primeira = Exigencia("primeira");
        DocumentoExigido segunda = Exigencia("segunda", envio: "primeira");
        DocumentoExigido terceira = Exigencia("terceira", envio: "segunda");

        Codigos([primeira, segunda, terceira], [Regra(primeira), Regra(segunda), Regra(terceira)])
            .Should().Equal(DocumentoExigidoErrorCodes.ExigenciaDeEnvioEmCadeia);
    }

    [Fact(DisplayName = "A indicada condicional não recebe o envio de todo o público")]
    public void Vinculo_ComIndicadaCondicional_Recusa()
    {
        DocumentoExigido origem = Exigencia("origem", condicional: true);
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");

        FieldError recusa = Conferir([origem, dependente], [Regra(origem), Regra(dependente)]).Should().ContainSingle().Which;

        recusa.Error.Code.Should().Be(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaoAlcancaOPublico);
        recusa.Error.Message.Should().Contain("'origem'").And.Contain("'dependente'").And.Contain("não é geral");
    }

    [Fact(DisplayName = "A indicada em grupo de quantidade mínima e repetida tem as duas faltas na mensagem")]
    public void Vinculo_ComIndicadaEmGrupoRepetido_DizOQueFalta()
    {
        DocumentoExigido origem = Exigencia("origem");
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");
        RegraDeComprovacao grupo = Grupo(Regra(origem), repeticao: "membros");

        DomainError causa = Conferir([origem, dependente], [.. ComAsContidas(grupo), Regra(dependente)])
            .Should().ContainSingle().Which.Error;

        causa.Message.Should().Contain("grupo de quantidade mínima").And.Contain("se repete por grupo do formulário");
    }

    [Fact(DisplayName = "O arquivo enviado em outro formulário não é reaproveitado")]
    public void Vinculo_EntreFormularios_Recusa()
    {
        DocumentoExigido origem = Exigencia("origem", papel: PapelDoFormularioDeTeste.IsencaoTaxa);
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");

        Codigos([origem, dependente], [Regra(origem), Regra(dependente)])
            .Should().Equal(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroFormulario);
    }

    [Fact(DisplayName = "As duas exigências precisam do mesmo tipo de documento")]
    public void Vinculo_EntreTiposDiferentes_Recusa()
    {
        DocumentoExigido origem = Exigencia("origem", tipo: Guid.CreateVersion7());
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");

        Codigos([origem, dependente], [Regra(origem), Regra(dependente)])
            .Should().Equal(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroTipo);
    }

    [Fact(DisplayName = "Na fase de inscrição cada exigência pede o próprio arquivo")]
    public void Vinculo_NaInscricao_Recusa()
    {
        DocumentoExigido origem = Exigencia("origem", fase: Inscricao);
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem", fase: Inscricao);

        Codigos([origem, dependente], [Regra(origem), Regra(dependente)])
            .Should().Equal(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaInscricao);
    }

    [Fact(DisplayName = "A dependente que se repete pelo grupo que a contém é recusada uma vez")]
    public void Vinculo_ComRepeticaoHerdada_Recusa()
    {
        DocumentoExigido origem = Exigencia("origem");
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");
        RegraDeComprovacao grupo = Grupo(Regra(dependente), repeticao: "membros");

        Codigos([origem, dependente], [Regra(origem), .. ComAsContidas(grupo)])
            .Should().Equal(DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio);
    }

    [Theory(DisplayName = "A indicada precisa garantir os meses, os anos, as ocorrências e a quantidade que a dependente pede")]
    [InlineData(null, null, 1, null, null, 1, true)]
    [InlineData(null, null, 2, null, null, 1, false)]
    [InlineData(null, null, 1, CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-12-01", 2, true)]
    [InlineData(CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-12-01", 2, CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-12-20", 3, true)]
    [InlineData(CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2027-01-01", 1, CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-12-01", 3, false)]
    [InlineData(CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-12-01", 1, null, null, 1, false)]
    [InlineData(CriterioDeDistincaoDasApresentacoes.ExercicioAnual, "2025-01-01", 1, CriterioDeDistincaoDasApresentacoes.ExercicioAnual, "2026-01-01", 2, true)]
    [InlineData(CriterioDeDistincaoDasApresentacoes.ExercicioAnual, "2026-01-01", 1, CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, "2026-01-01", 1, false)]
    public void Vinculo_ComApresentacoes_ConfereAGarantia(
        CriterioDeDistincaoDasApresentacoes? pedido, string? dataPedida, int quantidadePedida,
        CriterioDeDistincaoDasApresentacoes? recebido, string? dataRecebida, int quantidadeRecebida, bool aceita)
    {
        DocumentoExigido origem = Exigencia("origem");
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");

        IReadOnlyList<string> codigos = Codigos([origem, dependente], [
            Regra(origem, quantidadeRecebida, recebido, Data(dataRecebida)),
            Regra(dependente, quantidadePedida, pedido, Data(dataPedida)),
        ]);

        codigos.Should().Equal(aceita ? [] : [DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio]);
    }

    [Theory(DisplayName = "As ocorrências pedidas estão entre as da indicada")]
    [InlineData("a,b", true)]
    [InlineData("a,d", false)]
    public void Vinculo_ComOcorrencias_ConfereAGarantia(string pedidas, bool aceita)
    {
        DocumentoExigido origem = Exigencia("origem");
        DocumentoExigido dependente = Exigencia("dependente", envio: "origem");
        ArgumentNullException.ThrowIfNull(pedidas);
        string[] doPedido = pedidas.Split(',');

        IReadOnlyList<string> codigos = Codigos([origem, dependente], [
            Regra(origem, 3, CriterioDeDistincaoDasApresentacoes.Ocorrencia, ocorrencias: ["c", "b", "a"]),
            Regra(dependente, doPedido.Length, CriterioDeDistincaoDasApresentacoes.Ocorrencia, ocorrencias: doPedido),
        ]);

        codigos.Should().Equal(aceita ? [] : [DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio]);
    }

    [Fact(DisplayName = "As recusas saem por família, na ordem da conferência, com todas as exigências atingidas")]
    public void Vinculos_ComDefeitosDiferentes_SaemNaOrdemDasFamilias()
    {
        DocumentoExigido origem = Exigencia("origem", condicional: true);
        DocumentoExigido deOutroTipo = Exigencia("de_outro_tipo", envio: "origem", tipo: Guid.CreateVersion7());
        DocumentoExigido semOrigem = Exigencia("sem_origem", envio: "ausente");

        IReadOnlyList<FieldError> recusas = Conferir([origem, deOutroTipo, semOrigem], [Regra(origem), Regra(deOutroTipo), Regra(semOrigem)]);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("exigencias[2].exigenciaDeEnvioChave", DocumentoExigidoErrorCodes.ExigenciaDeEnvioInexistente),
            ("exigencias[1].exigenciaDeEnvioChave", DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaoAlcancaOPublico),
            ("exigencias[1].exigenciaDeEnvioChave", DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroTipo));
    }

    private static IReadOnlyList<FieldError> Conferir(IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<RegraDeComprovacao> regras) =>
        ConferenciaDaExigenciaDeEnvio.Conferir(documentos, regras, [Habilitacao, Inscricao]);

    private static IReadOnlyList<string> Codigos(IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<RegraDeComprovacao> regras) =>
        [.. Conferir(documentos, regras).Select(static recusa => recusa.Error.Code)];

    private static DateOnly? Data(string? texto) =>
        texto is null ? null : DateOnly.ParseExact(texto, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    internal static IEnumerable<RegraDeComprovacao> ComAsContidas(RegraDeComprovacao regra) =>
        [regra, .. regra.Itens.SelectMany(ComAsContidas)];

    internal static RegraDeComprovacao Regra(
        DocumentoExigido documento, int quantidade = 1, CriterioDeDistincaoDasApresentacoes? criterio = null,
        DateOnly? dataReferencia = null, IReadOnlyList<string>? ocorrencias = null) =>
        RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, quantidade, criterio, dataReferencia, ocorrencias).Value!;

    internal static RegraDeComprovacao Grupo(RegraDeComprovacao item, string repeticao) => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [item], repeticao).Value!;

    private static FaseCronograma Fase(string codigo, bool coletaInscricao) => FaseCronograma.Criar(
        ChaveLocal.Criar(codigo == "INSCRICAO" ? "inscricao" : "habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    internal static DocumentoExigido Exigencia(
        string chave, string? envio = null, string codigo = "DOCUMENTO", bool condicional = false, Guid? tipo = null,
        FaseCronograma? fase = null, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao) => DocumentoExigido.Criar(
            ChaveLocal.Criar(chave).Value!,
            new DocumentoExigidoDeclarado(
                new CopiaDoTipoDeDocumento(tipo ?? TipoPadrao, codigo, codigo, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia((fase ?? Habilitacao).Id, null, FormularioDeTeste.CodigoDoPapel(papel)),
                new AplicabilidadeDaExigencia(
                    condicional ? Aplicabilidade.Condicional : Aplicabilidade.Geral,
                    condicional ? [ApoioDosDocumentosExigidosDoProcessoSeletivo.GatilhoFaixaEtaria()] : []),
                new IndeferimentoDoDocumento(false, null, []),
                new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null),
                DadosComprovados: null,
                ExigenciaDeEnvioChave: envio is null ? null : ChaveLocal.Criar(envio).Value!)).Value!;
}
