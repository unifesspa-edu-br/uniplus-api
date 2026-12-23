namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os documentos obrigatórios que faltam no envio da inscrição (UNI-REQ-0028): a decisão parte do
/// situação da regra de comprovação.
/// </summary>
public sealed class DocumentosAusentesDaInscricaoTests
{
    private const string Familia = "FAMILIA";

    private static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;
    private static readonly Guid Fase = Guid.CreateVersion7();

    [Fact(DisplayName = "O documento obrigatório sem apresentação falta; com apresentação, não")]
    public void Obrigatorio_FaltaSoSemApresentacao()
    {
        DocumentoExigido laudo = Documento("Laudo");

        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!]).Should().ContainSingle()
            .Which.Alternativas.Should().ContainSingle().Which.Should().BeSameAs(laudo);
        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!], Apresentadas(laudo)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento não obrigatório que falta não recusa")]
    public void NaoObrigatorio_NaoFalta() =>
        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(Documento("Laudo do atendimento", obrigatorio: false), 0).Value!]).Should().BeEmpty();

    [Fact(DisplayName = "A exigência cujos espaços o envio não registra (competência mensal) não recusa, e não torna a inscrição impossível de enviar")]
    public void ComChaveDeCompetencia_NaoRecusa() =>
        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(Documento("Contracheque"), 0, quantidadeMinima: 3, criterioDeDistincao: CriterioDeDistincaoDasApresentacoes.CompetenciaMensal, dataReferencia: new DateOnly(2026, 10, 1)).Value!])
            .Should().BeEmpty();

    [Fact(DisplayName = "O documento ligado a um formulário que não é da inscrição não falta no envio dela")]
    public void DeOutroFormulario_NaoFalta() =>
        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(Documento("Comprovante da habilitação", papel: PapelDoFormularioDeTeste.Habilitacao), 0).Value!]).Should().BeEmpty();

    [Fact(DisplayName = "Com dois formulários de inscrição, falta o documento de cada um deles")]
    public void DeDoisFormulariosDaInscricao_FaltaODeCadaUm()
    {
        DocumentoExigido identidade = Documento("RG");
        DocumentoExigido laudo = Documento("Laudo", papel: PapelDoFormularioDeTeste.Habilitacao);

        IReadOnlyList<DocumentoAusente> ausentes = Ausentes(
            [RegraDeComprovacao.CriarRegraDeDocumento(identidade, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(laudo, 1).Value!],
            formularios: [FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)]);

        ausentes.SelectMany(static a => a.Alternativas).Should().BeEquivalentTo([identidade, laudo]);
    }

    [Fact(DisplayName = "Num grupo um ou outro, uma alternativa atendida basta: a pendente ao lado dela não falta")]
    public void QuantidadeMinimaDeItens_AtendidoPorUmaAlternativa_NaoFalta()
    {
        DocumentoExigido laudo = Documento("Laudo"), atestado = Documento("Atestado");

        Ausentes([QuantidadeMinimaDeItens(0, laudo, atestado)], Apresentadas(atestado)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Num grupo um ou outro sem nenhuma alternativa atendida, falta uma recusa só, com as duas alternativas")]
    public void QuantidadeMinimaDeItens_SemNenhuma_FaltaUmaVez()
    {
        DocumentoExigido laudo = Documento("Laudo"), atestado = Documento("Atestado");

        Ausentes([QuantidadeMinimaDeItens(0, laudo, atestado)]).Should().ContainSingle()
            .Which.Alternativas.Should().BeEquivalentTo([laudo, atestado]);
    }

    [Fact(DisplayName = "Num grupo um ou outro cujas alternativas não são obrigatórias, a falta não recusa")]
    public void QuantidadeMinimaDeItens_SemObrigatoria_NaoFalta() =>
        Ausentes([QuantidadeMinimaDeItens(0, Documento("Laudo", obrigatorio: false), Documento("Atestado", obrigatorio: false))]).Should().BeEmpty();

    [Fact(DisplayName = "Em um grupo de todos os itens, cada documento ausente é exigido")]
    public void TodosOsItens_FaltaCadaUm()
    {
        DocumentoExigido rg = Documento("RG"), cpf = Documento("CPF");
        RegraDeComprovacao conjunto = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(cpf, 1).Value!]).Value!;

        Ausentes([conjunto], Apresentadas(rg)).Should().ContainSingle().Which.Alternativas.Should().Equal(cpf);
    }

    [Fact(DisplayName = "Um grupo impossível não esconde o documento obrigatório dos outros itens")]
    public void TodosOsItensImpossivel_NaoEscondeIrmao()
    {
        DocumentoExigido laudo = Documento("Laudo"), rg = Documento("RG");
        // Só o RG se aplica; o grupo exige dois itens e o laudo continua faltando.
        DocumentoExigido cnhNaoAplica = Documento("CNH condicional", gatilhoFalso: true);
        RegraDeComprovacao ouImpossivel = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(cnhNaoAplica, 1).Value!]).Value!;
        RegraDeComprovacao regra = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!, ouImpossivel]).Value!;

        Ausentes([regra]).Select(static a => a.Alternativas[0].TipoDocumentoNome).Should().Contain("Laudo");
    }

    [Fact(DisplayName = "No grupo repetível a falta é de cada ocorrência")]
    public void Repetivel_FaltaPorOcorrencia()
    {
        DocumentoExigido renda = Documento("Comprovante de renda");
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(renda, 0, grupoDoFormularioParaRepeticao: Familia).Value!;

        IReadOnlyList<DocumentoAusente> ausentes = Ausentes(
            [regra], Apresentadas((renda, "m1")), ocorrencias: ["m1", "m2"]);

        ausentes.Should().ContainSingle().Which.OcorrenciaId.Should().Be("m2");
    }

    [Fact(DisplayName = "No grupo um ou outro repetível, o atestado de uma ocorrência não atende a outra")]
    public void QuantidadeMinimaDeItensRepetivel_DecideACadaOcorrencia()
    {
        DocumentoExigido rg = Documento("RG"), cnh = Documento("CNH");
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(cnh, 1).Value!], grupoDoFormularioParaRepeticao: Familia).Value!;

        IReadOnlyList<DocumentoAusente> ausentes = Ausentes(
            [grupo], Apresentadas((cnh, "m1")), ocorrencias: ["m1", "m2"]);

        DocumentoAusente falta = ausentes.Should().ContainSingle().Subject;
        falta.OcorrenciaId.Should().Be("m2");
        falta.Alternativas.Should().BeEquivalentTo([rg, cnh]);
    }

    [Fact(DisplayName = "Duas finalidades do mesmo arquivo dão uma falta só, na exigência que o recebe")]
    public void ArquivoDeOutra_SemArquivo_UmaFaltaNaQueRecebe()
    {
        DocumentoExigido historico = Documento("Historico");
        DocumentoExigido escola = PeloArquivoDe(historico, "escola_publica"), conclusao = PeloArquivoDe(historico, "conclusao");

        Ausentes([.. new[] { historico, escola, conclusao }.Select(static (d, i) => RegraDeComprovacao.CriarRegraDeDocumento(d, i).Value!)])
            .Should().ContainSingle().Which.Alternativas.Should().ContainSingle().Which.Should().BeSameAs(historico);
    }

    [Fact(DisplayName = "A falta da exigência obrigatória se aponta na que recebe o arquivo, ainda que esta seja facultativa")]
    public void ArquivoDeOutra_QueRecebeFacultativa_FaltaNela()
    {
        DocumentoExigido historico = Documento("Historico", obrigatorio: false);
        DocumentoExigido escola = PeloArquivoDe(historico, "escola_publica");

        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(historico, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(escola, 1).Value!])
            .Should().ContainSingle().Which.Alternativas.Should().ContainSingle().Which.Should().BeSameAs(historico);
    }

    [Fact(DisplayName = "No grupo em que basta um, a alternativa que usa o arquivo de outra oferece a que o recebe")]
    public void ArquivoDeOutra_EmGrupo_OfereceAQueRecebe()
    {
        DocumentoExigido historico = Documento("Historico", obrigatorio: false), diploma = Documento("Diploma");
        DocumentoExigido escola = PeloArquivoDe(historico, "escola_publica");

        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(historico, 0).Value!, QuantidadeMinimaDeItens(1, escola, diploma)])
            .Should().ContainSingle().Which.Alternativas.Should().BeEquivalentTo([historico, diploma]);
    }

    [Fact(DisplayName = "A escolha que oferece um documento já cobrado sozinho não gera segunda falta")]
    public void ArquivoDeOutra_QueRecebeJaCobrada_NaoRepeteNaEscolha()
    {
        DocumentoExigido historico = Documento("Historico"), diploma = Documento("Diploma");
        DocumentoExigido escola = PeloArquivoDe(historico, "escola_publica");

        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(historico, 0).Value!, QuantidadeMinimaDeItens(1, escola, diploma)])
            .Should().ContainSingle().Which.Alternativas.Should().ContainSingle().Which.Should().BeSameAs(historico);
    }

    [Fact(DisplayName = "A escolha que pede dois documentos continua cobrada junto do que é exigido sozinho")]
    public void ArquivoDeOutra_EscolhaDeDois_ContinuaCobrada()
    {
        DocumentoExigido historico = Documento("Historico"), diploma = Documento("Diploma"), certificado = Documento("Certificado");
        DocumentoExigido escola = PeloArquivoDe(historico, "escola_publica");

        RegraDeComprovacao doisDeTres = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 1, [],
            [.. new[] { escola, diploma, certificado }.Select((d, i) => RegraDeComprovacao.CriarRegraDeDocumento(d, i).Value!)]).Value!;

        Ausentes([RegraDeComprovacao.CriarRegraDeDocumento(historico, 0).Value!, doisDeTres]).Should().HaveCount(2);
    }

    private static DocumentoExigido PeloArquivoDe(DocumentoExigido origem, string nome) =>
        DocumentoExigido.Criar(ChaveLocal.Criar(nome).Value!, new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(origem.TipoDocumentoOrigemId, origem.TipoDocumentoCodigo, nome, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Fase, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(true, null, []),
            new RequisitosDoDocumento(Qualquer, null, null, null), null, origem.Chave)).Value!;

    private static DocumentoExigido Documento(string nome, bool obrigatorio = true, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao, bool gatilhoFalso = false) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), nome.ToUpperInvariant().Replace(' ', '_'), nome, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Fase, null, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(gatilhoFalso ? Aplicabilidade.Condicional : Aplicabilidade.Geral, gatilhoFalso ? [CondicaoGatilho.Criar(0, "NUNCA", Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement(true)).Value!] : []))
            .ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static RegraDeComprovacao QuantidadeMinimaDeItens(int ordem, params DocumentoExigido[] alternativas) =>
        RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [], [.. alternativas.Select((d, i) => RegraDeComprovacao.CriarRegraDeDocumento(d, i).Value!)]).Value!;

    private static Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Apresentadas(params DocumentoExigido[] documentos) =>
        Apresentadas([.. documentos.Select(static d => (d, (string?)null))]);

    private static Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Apresentadas(params (DocumentoExigido Documento, string? Ocorrencia)[] enviados) =>
        enviados.GroupBy(static e => e.Documento.Id).ToDictionary(
            static g => g.Key,
            static g => (IReadOnlyList<ApresentacaoDocumento>)[.. g.Select(static e => new ApresentacaoDocumento(Guid.CreateVersion7(), e.Ocorrencia, e.Ocorrencia))]);

    private static IReadOnlyList<DocumentoAusente> Ausentes(
        IReadOnlyList<RegraDeComprovacao> regrasSemGrupo,
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>? apresentacoes = null,
        string[]? ocorrencias = null,
        CodigoDoFormulario[]? formularios = null)
    {
        RegrasDeComprovacaoDaVersao regrasDaVersao = RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(regrasSemGrupo);
        Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> instancias = ocorrencias is null
            ? []
            : new() { [Familia] = [.. ocorrencias.Select(static o => new OcorrenciaDoGrupo(o, new Dictionary<string, DadoResolvido>()))] };
        Kernel.Results.Result<ResultadoDaComprovacao> resultado = AvaliadorDaComprovacao.Resolver(
            regrasDaVersao, new Dictionary<string, DadoResolvido> { ["NUNCA"] = DadoResolvido.Resolvido(System.Text.Json.JsonSerializer.SerializeToElement(false)) }, apresentacoes ?? [], instancias);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return DocumentosAusentesDaInscricao.Apurar(regrasDaVersao, resultado.Value!, formularios ?? [FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)]);
    }
}
