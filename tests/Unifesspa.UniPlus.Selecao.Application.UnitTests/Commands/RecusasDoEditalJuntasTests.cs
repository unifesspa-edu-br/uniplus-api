namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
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
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.EnvelopeComAnexoDeTeste;

/// <summary>
/// As recusas dos anexos e do período do edital saem juntas, na publicação e na retificação, na ordem quantidade, cada anexo,
/// repetição e período, cada uma no próprio campo. O processo destes testes tem fase que coleta inscrição, então o período
/// informado no pedido é recusado em cada campo informado.
/// </summary>
public sealed class RecusasDoEditalJuntasTests
{
    private const string NaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset Fim = new(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3));

    [Fact]
    public async Task Retificar_FormaRecusadaSemListaEVersaoIlegivel_RetornaRecusasDaForma()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado("{}"u8.ToArray());
        RetificarProcessoSeletivoCommand pedido = Retificacao(processo, [], null, null) with
        { Configuracao = null!, Ato = null, Edital = new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null) };

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, []).RetificarAsync(pedido);

        Sequencia(resposta).Should().Equal(("configuracao", CodigosDeValidacao.Obrigatorio), ("ato", CodigosDeValidacao.Obrigatorio));
    }

    [Fact]
    public async Task Publicar_AnexosGuardados_EntregaNaOrdemAoRegistro()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 2);
        documentos[0].DefinirApresentacaoNoEdital(0, "primeiro");
        documentos[1].DefinirApresentacaoNoEdital(1, "segundo");
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos);
        (Result resposta, _) = await servicos.PublicarAsync(new PublicarProcessoSeletivoCommand(processo.Id, "001/2026", null, null, Guid.NewGuid(), NovoAto()));
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        servicos.AtoEntregue().Anexos.Should().Equal(documentos.Select(d => new AnexoDoAtoPublicado(d.NomeNoEdital!, d.TipoDeMidia, d.HashSha256!)));
    }

    [Fact]
    public async Task Publicar_NomeRepetido_RecusaSemGravar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 2);
        documentos[0].DefinirApresentacaoNoEdital(0, "quadro");
        documentos[1].DefinirApresentacaoNoEdital(1, "quadro.pdf");
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos);
        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(new PublicarProcessoSeletivoCommand(processo.Id, "001/2026", null, null, Guid.NewGuid(), NovoAto()));
        Sequencia(resposta).Should().Equal(("anexos[1].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido));
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_NomeRepetidoNoPedido_RecusaSemGravar()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 2);
        ServicosDoCongelamentoDeTeste servicos = ServicosParaRetificacao(processo, vigente, documentos);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "quadro"), new(documentos[1].Id, "quadro.pdf")];
        (Result resposta, IEnumerable<object> eventos) = await servicos.RetificarAsync(Retificacao(processo, pedidos, Inicio, null));
        Sequencia(resposta).Should().Equal(("anexos[1].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido), ("periodoInscricaoInicio", NaoInformavel));
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Retificar soma quantidade excedida, nome inválido, repetição e período informado, nessa ordem")]
    public async Task Retificar_SomaQuantidadeAnexoRepeticaoEPeriodo()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, AnexoDoEdital.QuantidadeMaxima);
        AnexoSolicitadoDoEdital[] pedidos = PedidosComUmNomeInvalidoEUmDocumentoRepetido(documentos);

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, documentos).RetificarAsync(Retificacao(processo, pedidos, Inicio, Fim));

        Sequencia(resposta).Should().Equal(
            ("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[20].documentoId", AnexoDoEditalErrorCodes.Repetido),
            ("periodoInscricaoInicio", NaoInformavel),
            ("periodoInscricaoFim", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.QuantidadeExcedida);
    }

    [Fact(DisplayName = "Retificar recusa a ausência do documento antes da quantidade excedida e das recusas de cada anexo")]
    public async Task Retificar_DocumentoAusenteSaiAntesDaQuantidadeEDosAnexos()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, AnexoDoEdital.QuantidadeMaxima);
        AnexoSolicitadoDoEdital[] pedidos = PedidosComUmNomeInvalidoEUmDocumentoRepetido(documentos);
        pedidos[2] = pedidos[2] with { DocumentoId = null };

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, documentos).RetificarAsync(Retificacao(processo, pedidos, null, null));

        // A falta de um dado do pedido sai antes das recusas dos anexos.
        Sequencia(resposta).Should().Equal(
            ("anexos[2].documentoId", CodigosDeValidacao.Obrigatorio),
            ("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[20].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Fact(DisplayName = "Retificar soma a repetição de anexos e o período informado, sem gravar nem emitir evento")]
    public async Task Retificar_SomaRepeticaoEInicio()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo")];

        ServicosDoCongelamentoDeTeste servicos = ServicosParaRetificacao(processo, vigente, documentos);

        (Result resposta, IEnumerable<object> eventos) = await servicos.RetificarAsync(Retificacao(processo, pedidos, Inicio, null));

        Sequencia(resposta).Should().Equal(("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido), ("periodoInscricaoInicio", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Retificar soma documento inexistente e repetição dos demais")]
    public async Task Retificar_DocumentoInexistenteERepeticao_SaemJuntos()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo"), new(Guid.CreateVersion7(), "Terceiro")];

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, documentos).RetificarAsync(Retificacao(processo, pedidos, null, null));

        Sequencia(resposta).Should().Equal(("anexos[2].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado), ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Fact(DisplayName = "Retificar conta como repetido o anexo que tem nome inválido")]
    public async Task Retificar_AnexoComNomeInvalido_EntraNaRepeticao()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "a/b")];

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, documentos).RetificarAsync(Retificacao(processo, pedidos, null, null));

        Sequencia(resposta).Should().Equal(("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Fact(DisplayName = "Retificar soma a repetição de anexos e o período informado, com a mesma ordem da publicação")]
    public async Task Retificar_SomaRepeticaoEPeriodo()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo")];
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos);
        servicos.Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(vigente);

        (Result resposta, IEnumerable<object> eventos) = await servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(
            processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", Inicio, Fim, Guid.CreateVersion7(), pedidos), NovoAto()));

        Sequencia(resposta).Should().Equal(
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido), ("periodoInscricaoInicio", NaoInformavel), ("periodoInscricaoFim", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar acumula a ausência do ato e a repetição de anexos")]
    public async Task Retificar_AtoAusenteEAnexoRepetido_AcumulaARepeticao()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo")];
        RetificarProcessoSeletivoCommand pedido = Retificacao(processo, pedidos, null, null) with { Ato = null };

        (Result resposta, _) = await ServicosParaRetificacao(processo, vigente, documentos).RetificarAsync(pedido);

        Sequencia(resposta).Should().Equal(("ato", CodigosDeValidacao.Obrigatorio), ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    [Fact(DisplayName = "Publicar recusa somente a finalidade do anexo indicado como documento principal")]
    public async Task Publicar_AnexoComoPrincipal_RecusaSomenteFinalidade()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar anexo = AnexoConfirmado(processo.Id, "Cronograma.pdf");
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, [anexo]).ComDocumentos(RepositorioComOPrincipal(processo.Id, anexo));
        PublicarProcessoSeletivoCommand pedido = new(processo.Id, "001/2026", null, null, anexo.Id, NovoAto());

        (Result resposta, _) = await servicos.PublicarAsync(pedido);

        Sequencia(resposta).Should().Equal(("documentoEditalId", ConferenciaDoDocumentoDoEdital.FinalidadeIncompativel));
    }

    [Theory(DisplayName = "Retificar recusa somente a finalidade do anexo indicado como documento principal")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retificar_AnexoComoPrincipal_RecusaSomenteFinalidade(bool comLista)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar anexo = AnexoConfirmado(processo.Id, "Cronograma.pdf");
        VersaoConfiguracao vigente = Publicar(processo, EnvelopeComAnexo(Guid.NewGuid(), anexo.Id));
        ServicosDoCongelamentoDeTeste servicos = ServicosComDocumentoPrincipal(processo, vigente, anexo);
        AnexoSolicitadoDoEdital[]? pedidos = comLista ? [new(anexo.Id, "Cronograma.pdf")] : null;
        RetificarProcessoSeletivoCommand pedido = Retificacao(processo, [], null, null) with
        { Edital = new EditalDeclarado("001/2026-R1", null, null, anexo.Id, pedidos) };

        (Result resposta, _) = await servicos.RetificarAsync(pedido);

        Sequencia(resposta).Should().Equal(("documentoEditalId", ConferenciaDoDocumentoDoEdital.FinalidadeIncompativel));
    }

    [Fact(DisplayName = "Retificar recusa por finalidade o documento principal usado como anexo")]
    public async Task Retificar_PrincipalComoAnexo_RecusaSomenteFinalidade()
    {
        Result resposta = await RetificarComPrincipalComoAnexo(1);

        Sequencia(resposta).Should().Equal(("anexos[0].documentoId", AnexoDoEditalErrorCodes.FinalidadeIncompativel));
    }

    [Fact(DisplayName = "Retificar recusa a finalidade de dois anexos com o principal e a repetição do segundo")]
    public async Task Retificar_PrincipalEmDoisAnexos_RecusaFinalidadeERepeticaoDoSegundo()
    {
        Result resposta = await RetificarComPrincipalComoAnexo(2);

        Sequencia(resposta).Should().Equal(("anexos[0].documentoId", AnexoDoEditalErrorCodes.FinalidadeIncompativel),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.FinalidadeIncompativel),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.Repetido));
    }

    private static async Task<Result> RetificarComPrincipalComoAnexo(int quantidade)
    {
        (ProcessoSeletivo processo, VersaoConfiguracao vigente) = ProcessoPublicado();
        DocumentoAPublicar principal = DocumentoConfirmado(processo.Id);
        AnexoSolicitadoDoEdital[] pedidos = [.. Enumerable.Range(0, quantidade).Select(i => new AnexoSolicitadoDoEdital(principal.Id, $"Anexo {i}"))];
        ServicosDoCongelamentoDeTeste servicos = ServicosComDocumentoPrincipal(processo, vigente, principal);
        RetificarProcessoSeletivoCommand pedido = Retificacao(processo, pedidos, null, null) with
        { Edital = new EditalDeclarado("001/2026-R1", null, null, principal.Id, pedidos) };
        (Result resposta, _) = await servicos.RetificarAsync(pedido);
        return resposta;
    }

    private static ServicosDoCongelamentoDeTeste ServicosComDocumentoPrincipal(
        ProcessoSeletivo processo, VersaoConfiguracao vigente, DocumentoAPublicar principal) =>
        ServicosParaRetificacao(processo, vigente, []).ComDocumentos(RepositorioComOPrincipal(processo.Id, principal));

    private static IDocumentoAPublicarRepository RepositorioComOPrincipal(Guid processoId, DocumentoAPublicar principal)
    {
        IDocumentoAPublicarRepository repositorio = RepositorioDeDocumento(processoId, principal);
        repositorio.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(principal);
        return repositorio;
    }

    // Um pedido a mais que o máximo: o segundo com nome inválido e o último com o documento do primeiro.
    private static AnexoSolicitadoDoEdital[] PedidosComUmNomeInvalidoEUmDocumentoRepetido(DocumentoAPublicar[] documentos)
    {
        AnexoSolicitadoDoEdital[] pedidos =
        [
            .. documentos.Select(static d => new AnexoSolicitadoDoEdital(d.Id, d.NomeArquivo)),
            new AnexoSolicitadoDoEdital(documentos[0].Id, "Mesmo documento"),
        ];
        pedidos[1] = pedidos[1] with { Nome = "a/b" };

        return pedidos;
    }

    private static IEnumerable<(string? Campo, string Codigo)> Sequencia(Result resposta) =>
        resposta.Errors.Select(static e => (e.Field, e.Error.Code));

    private static RetificarProcessoSeletivoCommand Retificacao(
        ProcessoSeletivo processo, IReadOnlyList<AnexoSolicitadoDoEdital> anexos, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        new(processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", inicio, fim, Guid.CreateVersion7(), anexos), NovoAto());

    private static ServicosDoCongelamentoDeTeste ServicosParaRetificacao(
        ProcessoSeletivo processo, VersaoConfiguracao vigente, DocumentoAPublicar[] documentos)
    {
        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos);
        servicos.Repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(vigente);
        return servicos;
    }

    private static DocumentoAPublicar[] DocumentosDoProcesso(ProcessoSeletivo processo, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(i => AnexoConfirmado(processo.Id, $"Anexo {i}"))];

    private static ServicosDoCongelamentoDeTeste Servicos(ProcessoSeletivo processo, DocumentoAPublicar[] documentos) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComDocumentos(RepositorioDeDocumento(processo.Id, documentos))
            .ComCanonicalizer(CanonicalizerSubstituto())
            .ComObrigatoriedadesLegais(RepositorioCom(RegraQueAprova()))
            .ComCalendario(CalendarioVigenteReaderDeTeste.ComVigente())
            .ComAtos(Substitute.For<IAtoDoProcessoRepository>());
}
