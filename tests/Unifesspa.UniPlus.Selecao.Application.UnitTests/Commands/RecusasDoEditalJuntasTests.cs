namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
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
/// As recusas dos anexos e do período do edital saem juntas, na publicação e na retificação, na ordem quantidade, cada anexo,
/// repetição e período, cada uma no próprio campo. O processo destes testes tem fase que coleta inscrição, então o período
/// informado no pedido é recusado em cada campo informado.
/// </summary>
public sealed class RecusasDoEditalJuntasTests
{
    private const string NaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset Fim = new(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3));

    private static readonly FakeTimeProvider Relogio = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact(DisplayName = "Publicar soma quantidade excedida, nome inválido, repetição e período informado, nessa ordem")]
    public async Task Publicar_SomaQuantidadeAnexoRepeticaoEPeriodo()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, AnexoDoEdital.QuantidadeMaxima);
        AnexoSolicitadoDoEdital[] pedidos = PedidosComUmNomeInvalidoEUmDocumentoRepetido(documentos);

        (Result resposta, _) = await Servicos(processo, documentos).PublicarAsync(Publicacao(processo, pedidos, Inicio, Fim));

        Sequencia(resposta).Should().Equal(
            ("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos", AnexoDoEditalErrorCodes.Repetido),
            ("periodoInscricaoInicio", NaoInformavel),
            ("periodoInscricaoFim", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.QuantidadeExcedida);
    }

    [Fact(DisplayName = "Publicar recusa a ausência do documento antes da quantidade excedida e das recusas de cada anexo")]
    public async Task Publicar_DocumentoAusenteSaiAntesDaQuantidadeEDosAnexos()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, AnexoDoEdital.QuantidadeMaxima);
        AnexoSolicitadoDoEdital[] pedidos = PedidosComUmNomeInvalidoEUmDocumentoRepetido(documentos);
        pedidos[2] = pedidos[2] with { DocumentoId = null };

        (Result resposta, _) = await Servicos(processo, documentos).PublicarAsync(Publicacao(processo, pedidos, null, null));

        // A ausência de forma é de uma família anterior à dos anexos, cuja ordem é quantidade, cada anexo, repetição.
        Sequencia(resposta).Should().Equal(
            ("anexos[2].documentoId", CodigosDeValidacao.Obrigatorio),
            ("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "Publicar soma a repetição de anexos e o período informado, sem gravar nem emitir evento")]
    public async Task Publicar_SomaRepeticaoEPeriodo()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo")];

        ServicosDoCongelamentoDeTeste servicos = Servicos(processo, documentos);

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(Publicacao(processo, pedidos, Inicio, null));

        Sequencia(resposta).Should().Equal(("anexos", AnexoDoEditalErrorCodes.Repetido), ("periodoInscricaoInicio", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "Publicar confere a repetição só com os anexos aceitos: o documento inexistente não entra nela")]
    public async Task Publicar_AnexoRecusadoSomaARepeticaoDosAceitos()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "Segundo"), new(Guid.CreateVersion7(), "Terceiro")];

        (Result resposta, _) = await Servicos(processo, documentos).PublicarAsync(Publicacao(processo, pedidos, null, null));

        Sequencia(resposta).Should().Equal(("anexos[2].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado), ("anexos", AnexoDoEditalErrorCodes.Repetido));
    }

    [Fact(DisplayName = "Publicar não conta como repetido o anexo que só tem o nome inválido, porque ele sai dos aceitos")]
    public async Task Publicar_AnexoSoComNomeInvalido_NaoEntraNaRepeticao()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        DocumentoAPublicar[] documentos = DocumentosDoProcesso(processo, 1);
        AnexoSolicitadoDoEdital[] pedidos = [new(documentos[0].Id, "Primeiro"), new(documentos[0].Id, "a/b")];

        (Result resposta, _) = await Servicos(processo, documentos).PublicarAsync(Publicacao(processo, pedidos, null, null));

        Sequencia(resposta).Should().Equal(("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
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
            ("anexos", AnexoDoEditalErrorCodes.Repetido), ("periodoInscricaoInicio", NaoInformavel), ("periodoInscricaoFim", NaoInformavel));
        resposta.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.Repetido);
        eventos.Should().BeEmpty();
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

    private static PublicarProcessoSeletivoCommand Publicacao(
        ProcessoSeletivo processo, IReadOnlyList<AnexoSolicitadoDoEdital> anexos, DateTimeOffset? inicio, DateTimeOffset? fim) =>
        new(processo.Id, "001/2026", inicio, fim, DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto(), Anexos: anexos);

    private static DocumentoAPublicar[] DocumentosDoProcesso(ProcessoSeletivo processo, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(i => AnexoConfirmado(processo.Id, $"Anexo {i}"))];

    private static DocumentoAPublicar AnexoConfirmado(Guid processoId, string nome)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.AnexoDoEdital, nome, TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), Relogio).IsSuccess.Should().BeTrue();

        return documento;
    }

    private static ServicosDoCongelamentoDeTeste Servicos(ProcessoSeletivo processo, DocumentoAPublicar[] documentos) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComDocumentos(RepositorioDeDocumento(processo.Id, documentos))
            .ComCanonicalizer(CanonicalizerSubstituto())
            .ComObrigatoriedadesLegais(RepositorioCom(RegraQueAprova()))
            .ComCalendario(Substitute.For<ICalendarioVigenteReader>())
            .ComAtos(Substitute.For<IAtoDoProcessoRepository>());
}
