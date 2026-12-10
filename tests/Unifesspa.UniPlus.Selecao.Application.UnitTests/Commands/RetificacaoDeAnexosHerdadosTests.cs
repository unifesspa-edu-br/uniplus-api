namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RetificacaoDeAnexosHerdadosTests
{
    [Fact]
    public async Task Retificar_HerdadosRepetidosEPeriodoInformado_RecusaSemGravarEAceitaListaCorrigida()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeComAnexos(repetidos: true)));
        EditalDeclarado edital = new("001/2026-R1", new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Guid.NewGuid(), null);
        (Result resposta, _) = await cenario.RetificarAsync(edital);
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido),
            ("periodoInscricaoInicio", "ProcessoSeletivo.PeriodoInscricaoNaoInformavel"),
            ("periodoInscricaoFim", "ProcessoSeletivo.PeriodoInscricaoNaoInformavel"));
        await ConferirSemGravacaoAsync(cenario);
        await ReenviarListaCorrigidaAsync(cenario, edital);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_DocumentoETipoRecusadosComHerdadosRepetidos_AcumulaNaOrdem(bool formaRecusada)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeComAnexos(repetidos: true)));
        ConfigurarRecusas(cenario);
        RetificarProcessoSeletivoCommand pedido = Pedido(processo, formaRecusada);
        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(pedido);
        (string?, string)[] esperadas = [("documentoEditalId", ConferenciaDoDocumentoDoEdital.NaoEncontrado),
            ("ato.tipoAtoCodigo", ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente), ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido)];
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(formaRecusada ? [("configuracao", CodigosDeValidacao.Obrigatorio), .. esperadas] : esperadas);
        eventos.Should().BeEmpty();
        await ConferirSemGravacaoAsync(cenario);
    }

    private static void ConfigurarRecusas(CenarioDeRetificacaoPublicada cenario)
    {
        cenario.Servicos.ComDocumentos(Substitute.For<IDocumentoAPublicarRepository>());
        cenario.Servicos.TiposDeAto.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TipoAtoPublicadoView?>(null));
    }

    private static RetificarProcessoSeletivoCommand Pedido(ProcessoSeletivo processo, bool formaRecusada) =>
        new(processo.Id, PrecondicaoIfMatch.Curinga, formaRecusada ? null! : ConfiguracaoDeTeste.SemMudancas,
            "Correção do prazo", new EditalDeclarado("001/2026-R1", null, null, Guid.NewGuid(), null), NovoAto());

    private static async Task ReenviarListaCorrigidaAsync(CenarioDeRetificacaoPublicada cenario, EditalDeclarado edital)
    {
        DocumentoAPublicar[] documentos = [AnexoConfirmado(cenario.Processo.Id, "arquivo.pdf"), AnexoConfirmado(cenario.Processo.Id, "arquivo.pdf")];
        cenario.Servicos.Documentos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(documentos);
        (Result corrigida, _) = await cenario.RetificarAsync(edital with
        {
            PeriodoInscricaoInicio = null,
            PeriodoInscricaoFim = null,
            Anexos = [new(documentos[0].Id, "quadro"), new(documentos[1].Id, "cronograma")]
        });
        corrigida.IsSuccess.Should().BeTrue(corrigida.Error?.Message);
        cenario.Servicos.AtoEntregue().Anexos.Select(static a => a.Nome).Should().Equal("quadro.pdf", "cronograma.pdf");
    }

    [Fact]
    public async Task Retificar_SemLista_HerdaAnexosNaOrdemEEntregaAoRegistro()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeComAnexos(repetidos: false)));
        (Result resposta, _) = await cenario.RetificarAsync();
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        cenario.Servicos.AtoEntregue().Anexos.Should().Equal(new AnexoDoAtoPublicado("quadro.pdf", "application/pdf", new string('a', 64)),
            new AnexoDoAtoPublicado("cronograma.pdf", "application/pdf", new string('a', 64)));
    }

    private static byte[] EnvelopeComAnexos(bool repetidos)
    {
        JsonNode envelope = JsonNode.Parse(EnvelopeCongeladoDeTeste.SemAnexos())!;
        JsonArray anexos = envelope["hashesEdital"]!["anexos"]!.AsArray();
        for (int i = 0; i < 2; i++)
        {
            anexos.Add(AnexoDoEnvelope(i == 0 || repetidos ? "quadro.pdf" : "cronograma.pdf"));
        }

        return Encoding.UTF8.GetBytes(envelope.ToJsonString());
    }

    private static JsonObject AnexoDoEnvelope(string nome) => new()
    {
        ["anexoId"] = Guid.NewGuid(),
        ["documentoId"] = Guid.NewGuid(),
        ["nomeArquivo"] = nome,
        ["tipoDeMidia"] = "application/pdf",
        ["tamanhoBytes"] = 10,
        ["hashSha256"] = new string('a', 64)
    };

    private static async Task ConferirSemGravacaoAsync(CenarioDeRetificacaoPublicada cenario)
    {
        await cenario.Servicos.Registro.DidNotReceive().RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>());
        await cenario.Servicos.NadaFoiGravadoAsync();
    }
}
