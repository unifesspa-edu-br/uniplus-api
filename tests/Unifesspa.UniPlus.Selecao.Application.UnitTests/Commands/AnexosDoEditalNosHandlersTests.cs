namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DublesDoCongelamentoDeTeste;
using static PublicacaoDeTeste;
using static RegrasLegaisDeTeste;

/// <summary>
/// Os anexos chegam ao envelope congelado: o handler da publicação entrega ao canonicalizador os
/// anexos guardados, e o da retificação herda os da versão vigente quando o pedido não traz a lista.
/// O canonicalizador escreve em <c>hashesEdital.anexos</c> exatamente o que recebe em
/// <c>DadosEdital.Anexos</c>, o que a golden fixture e o round-trip do envelope provam.
/// </summary>
public sealed class AnexosDoEditalNosHandlersTests
{
    [Fact(DisplayName = "Publicar com dois anexos válidos entrega os dois, na ordem guardada, ao envelope")]
    public async Task Publicar_ComDoisAnexos_EntregaOsDoisAoCanonicalizador()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        (DocumentoAPublicar quadro, DocumentoAPublicar formulario) = AnexosComApresentacao(processo.Id);
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await PublicarAsync(
            processo, RepositorioDeDocumento(processo.Id, quadro, formulario), CanonicalizerSubstituto(e => entrada = e));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada.Should().NotBeNull();
        entrada!.Dados.Anexos.Select(static a => (a.DocumentoId, a.NomeArquivo, a.TipoDeMidia, a.TamanhoBytes, a.HashSha256)).Should().Equal(
            (quadro.Id, "Quadro de vagas.pdf", TiposDeMidiaDeArquivo.Pdf, 2048L, quadro.HashSha256!),
            (formulario.Id, "Formulário.docx", TiposDeMidiaDeArquivo.Docx, 4096L, formulario.HashSha256!));
    }

    [Fact(DisplayName = "Publicar com anexos registra o ato da versão com os mesmos anexos, na ordem do edital")]
    public async Task Publicar_ComAnexos_RegistraOAtoComOsAnexosDoEdital()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        (DocumentoAPublicar quadro, DocumentoAPublicar formulario) = AnexosComApresentacao(processo.Id);
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();

        (Result resposta, _) = await PublicarAsync(
            processo, RepositorioDeDocumento(processo.Id, quadro, formulario), CanonicalizerSubstituto(_ => { }), atos);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AnexosDoAtoRegistrado(atos).Should().Equal(
            (quadro.Id, "Quadro de vagas.pdf", 0),
            (formulario.Id, "Formulário.docx", 1));
    }

    private static IEnumerable<(Guid DocumentoAPublicarId, string NomeDeExibicao, int Ordem)> AnexosDoAtoRegistrado(IAtoDoProcessoRepository atos) =>
        ((AtoDoProcesso)atos.ReceivedCalls().Single().GetArguments()[0]!).Anexos.Select(static a => (a.DocumentoAPublicarId, a.NomeDeExibicao, a.Ordem));

    [Fact(DisplayName = "Publicar sem anexos congela a lista vazia")]
    public async Task Publicar_SemAnexos_CongelaListaVazia()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await PublicarAsync(
            processo, RepositorioDeDocumento(processo.Id), CanonicalizerSubstituto(e => entrada = e));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.Dados.Anexos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Publicar sem apresentação guardada usa os nomes dos arquivos na ordem recebida")]
    public async Task Publicar_SemApresentacaoGuardada_UsaNomesEOrdemDosDocumentos()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar primeiro = Anexo(processo.Id, "primeiro.pdf", TiposDeMidiaDeArquivo.Pdf, 10);
        DocumentoAPublicar segundo = Anexo(processo.Id, "segundo.pdf", TiposDeMidiaDeArquivo.Pdf, 20);
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await PublicarAsync(processo, RepositorioDeDocumento(processo.Id, primeiro, segundo),
            CanonicalizerSubstituto(e => entrada = e));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.Dados.Anexos.Select(static a => (a.DocumentoId, a.NomeArquivo)).Should().Equal(
            (primeiro.Id, primeiro.NomeArquivo), (segundo.Id, segundo.NomeArquivo));
    }

    [Fact(DisplayName = "Publicar recusa quantidade excedida e anexo guardado não confirmado")]
    public async Task Publicar_ComQuantidadeExcedidaEAnexoPendente_RecusaAmbos()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar pendente = CenarioDoDocumentoAPublicar.Pendente(processo.Id);
        DocumentoAPublicar[] documentos = [pendente, .. Enumerable.Range(0, 20)
            .Select(i => Anexo(processo.Id, $"Anexo {i}", TiposDeMidiaDeArquivo.Pdf, 10))];
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, _) = await PublicarAsync(processo, RepositorioDeDocumento(processo.Id, documentos), canonicalizer);

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(AnexoDoEditalErrorCodes.QuantidadeExcedida, AnexoDoEditalErrorCodes.NaoConfirmado);
        _ = canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
    }

    [Fact(DisplayName = "Retificar sem lista de anexos herda os da versão vigente, com a mesma identidade")]
    public async Task Retificar_SemAnexosNoPedido_HerdaOsDaVigente()
    {
        Guid anexoId = Guid.CreateVersion7();
        Guid documentoId = Guid.CreateVersion7();
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado(EnvelopeComAnexo(anexoId, documentoId));
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await RetificarAsync(processo, vigente, CanonicalizerSubstituto(e => entrada = e), anexos: null);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AnexoDoEdital herdado = entrada!.Dados.Anexos.Should().ContainSingle().Subject;
        herdado.Id.Should().Be(anexoId);
        herdado.DocumentoId.Should().Be(documentoId);
        herdado.NomeArquivo.Should().Be("Cronograma.pdf");
    }

    [Fact(DisplayName = "Retificar com lista vazia retira os anexos da vigente")]
    public async Task Retificar_ComListaVazia_RetiraOsAnexos()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado(EnvelopeComAnexo(Guid.CreateVersion7(), Guid.CreateVersion7()));
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await RetificarAsync(processo, vigente, CanonicalizerSubstituto(e => entrada = e), anexos: []);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.Dados.Anexos.Should().BeEmpty();
    }

    [Theory(DisplayName = "Retificar com a lista pedida mantém a identidade só do anexo que não mudou")]
    [InlineData("Cronograma", true)]
    [InlineData("Cronograma revisado", false)]
    public async Task Retificar_ComLista_MantemAIdentidadeSoDoQueNaoMudou(string nomePedido, bool mantemAIdentidade)
    {
        Guid anexoId = Guid.CreateVersion7();
        DocumentoAPublicar documento = Anexo(Guid.CreateVersion7(), "Cronograma", TiposDeMidiaDeArquivo.Pdf, 777);
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado(EnvelopeComAnexo(anexoId, documento.Id));
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await RetificarAsync(
            processo, vigente, CanonicalizerSubstituto(e => entrada = e), [new AnexoSolicitadoDoEdital(documento.Id, nomePedido)], documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AnexoDoEdital anexo = entrada!.Dados.Anexos.Should().ContainSingle().Subject;
        (anexo.Id == anexoId).Should().Be(mantemAIdentidade);
    }

    [Fact(DisplayName = "Retificar com a lista pedida não depende de a vigente ter anexos legíveis")]
    public async Task Retificar_ComLista_NaoLancaComEnvelopeIlegivelDaVigente()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado("{}"u8.ToArray());
        DocumentoAPublicar novo = Anexo(processo.Id, "quadro", TiposDeMidiaDeArquivo.Pdf, 10);
        EntradaCanonicalizacao? entrada = null;

        (Result resposta, _) = await RetificarAsync(
            processo, vigente, CanonicalizerSubstituto(e => entrada = e), [new AnexoSolicitadoDoEdital(novo.Id, "Quadro")], novo);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.Dados.Anexos.Should().ContainSingle();
    }

    [Fact(DisplayName = "Retificar sem lista, com envelope ilegível na vigente, falha de forma visível")]
    public async Task Retificar_SemLista_ComEnvelopeIlegivel_Lanca()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado("{}"u8.ToArray());

        Func<Task> retificar = () => RetificarAsync(processo, vigente, CanonicalizerSubstituto(), anexos: null);

        await retificar.Should().ThrowAsync<InvalidOperationException>();
    }

    private static byte[] EnvelopeComAnexo(Guid anexoId, Guid documentoId)
    {
        JsonObject envelope = new()
        {
            ["hashesEdital"] = new JsonObject
            {
                ["anexos"] = new JsonArray(AnexoDoEnvelope(anexoId, documentoId)),
            },
        };
        return System.Text.Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static JsonObject AnexoDoEnvelope(Guid anexoId, Guid documentoId) => new()
    {
        ["anexoId"] = anexoId,
        ["documentoId"] = documentoId,
        ["nomeArquivo"] = "Cronograma.pdf",
        ["tipoDeMidia"] = TiposDeMidiaDeArquivo.Pdf,
        ["tamanhoBytes"] = 777,
        ["hashSha256"] = new string('a', 64),
    };

    private static (DocumentoAPublicar Quadro, DocumentoAPublicar Formulario) AnexosComApresentacao(Guid processoId)
    {
        DocumentoAPublicar quadro = Anexo(processoId, "quadro", TiposDeMidiaDeArquivo.Pdf, 2048);
        DocumentoAPublicar formulario = Anexo(processoId, "formulario", TiposDeMidiaDeArquivo.Docx, 4096);
        quadro.DefinirApresentacaoNoEdital(1, "Quadro de vagas");
        formulario.DefinirApresentacaoNoEdital(2, "Formulário");
        return (quadro, formulario);
    }

    private static DocumentoAPublicar Anexo(Guid processoId, string nome, string tipoDeMidia, long tamanho)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nome, tipoDeMidia, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(tamanho, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        ProcessoSeletivo processo,
        IDocumentoAPublicarRepository documentos,
        ISnapshotPublicacaoCanonicalizer canonicalizer,
        IAtoDoProcessoRepository? atos = null) =>
        ServicosDoCongelamento(processo, documentos, canonicalizer)
            .ComAtos(atos ?? Substitute.For<IAtoDoProcessoRepository>())
            .PublicarAsync(new PublicarProcessoSeletivoCommand(
                processo.Id, "001/2026", null, null, DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto()));

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(
        ProcessoSeletivo processo,
        VersaoConfiguracao vigente,
        ISnapshotPublicacaoCanonicalizer canonicalizer,
        IReadOnlyList<AnexoSolicitadoDoEdital>? anexos,
        params DocumentoAPublicar[] documentosDoProcesso)
    {
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamento(
            processo, RepositorioDeDocumento(processo.Id, documentosDoProcesso), canonicalizer);
        servicos.ComVersaoVigente(processo, vigente);

        return servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(
            processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), anexos), NovoAto()));
    }

    private static ServicosDoCongelamentoDeTeste ServicosDoCongelamento(
        ProcessoSeletivo processo, IDocumentoAPublicarRepository documentos, ISnapshotPublicacaoCanonicalizer canonicalizer) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComDocumentos(documentos)
            .ComCanonicalizer(canonicalizer)
            .ComObrigatoriedadesLegais(RepositorioCom(RegraQueAprova()))
            .ComCalendario(Substitute.For<ICalendarioVigenteReader>());
}
