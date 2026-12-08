namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormatosHerdadosAoPublicarTests
{
    [Fact]
    public async Task Publicar_FormatoHerdadoIncompativelEConfiguracaoPendente_AcumulaRecusas()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar)
            .Com(DefeitoDoCongelamento.Cronograma);
        ConfigurarTipoIncompativel(cenario);

        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();

        eventos.Should().BeEmpty();
        cenario.Processo.Situacao.Should().Be(Unifesspa.UniPlus.Selecao.Domain.Enums.SituacaoDoProcessoSeletivo.Rascunho);
        await cenario.Servicos.NadaFoiGravadoAsync();
        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Select(static causa => causa.Error.Code).Should().Equal(
            "DocumentoExigido.FormatoDoTipoForaDoEnvio", "ProcessoSeletivo.AvaliacaoSemEtapa", "ProcessoSeletivo.ConformidadeInsuficiente");
    }

    [Theory]
    [InlineData(OperacaoQueCongela.Publicar)]
    [InlineData(OperacaoQueCongela.Retificar)]
    public async Task Congelar_UnidadeInvalidaEFormatoHerdadoIncompativel_DevolveAmbasRecusas(OperacaoQueCongela operacao)
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false);

        Result resposta = operacao == OperacaoQueCongela.Publicar
            ? (await cenario.Com(DefeitoDoCongelamento.UnidadeExcluida).ExecutarAsync()).Resposta
            : await RetificarComUnidadeInvalidaAsync(cenario);

        resposta.Errors.Select(static erro => erro.Error.Code).Should().Contain("FaseCronograma.UnidadeResponsavelNaoEncontrada")
            .And.Contain("DocumentoExigido.FormatoDoTipoForaDoEnvio");
    }

    [Fact]
    public async Task Publicar_FormatoHerdadoIncompativel_ApontaCampoDaExigencia()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario);

        (Result resposta, _) = await cenario.ExecutarAsync();

        resposta.Errors.Single(static erro => erro.Error.Code == "DocumentoExigido.FormatoDoTipoForaDoEnvio").Field
            .Should().Be("/documentosExigidos/exigencias/0/formatosPermitidos");
    }

    [Fact]
    public async Task Retificar_ExigenciasReordenadas_ApontaExigenciaCorreta()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false);
        AcrescentarOutraExigencia(cenario);
        DocumentoExigido[] naOrdemDoProcesso = [.. cenario.Processo.Declaracao().Exigencias.DocumentosExigidos];
        JsonObject configuracao = DocumentoComExigencias([.. naOrdemDoProcesso.Reverse()]);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(cenario.Processo);
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.DaVersaoPublicada(cenario.Processo, versao);
        ConfigurarTipos(publicado.Servicos, incluirOutro: true);
        Result resposta = await RetificarComDocumentoAsync(publicado, configuracao);
        int posicao = Array.FindIndex(naOrdemDoProcesso.Reverse().ToArray(), static e => e.Requisitos.FormatosHerdados);
        resposta.Errors.Single(static e => e.Error.Code == "DocumentoExigido.FormatoDoTipoForaDoEnvio").Field
            .Should().Be($"/documentosExigidos/exigencias/{posicao}/formatosPermitidos");
    }

    [Fact]
    public async Task Retificar_DuasExigenciasRecusadasInvertidas_DevolveRecusasNaOrdemDoDocumento()
    {
        (CenarioDeRetificacaoPublicada publicado, JsonObject configuracao) = RetificacaoComExigenciasInvertidas();
        Result resposta = await RetificarComDocumentoAsync(publicado, configuracao);

        FieldError[] recusas = [.. resposta.Errors.Where(static e => e.Error.Code == "DocumentoExigido.FormatoDoTipoForaDoEnvio")];
        recusas.Select(static e => e.Field).Should().Equal(
            "/documentosExigidos/exigencias/0/formatosPermitidos", "/documentosExigidos/exigencias/0/formatosPermitidos",
            "/documentosExigidos/exigencias/1/formatosPermitidos");
        recusas[0].Error.Message.Should().Contain("ODT — Documento OpenDocument");
        recusas[1].Error.Message.Should().Contain("DOCX — Documento Word");
    }

    [Theory]
    [InlineData(OperacaoQueCongela.Publicar)]
    [InlineData(OperacaoQueCongela.Retificar)]
    public async Task Congelar_TamanhoHerdadoAcimaDoTeto_Recusa(OperacaoQueCongela operacao)
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false, tamanhoHerdado: true);
        Result resposta = operacao == OperacaoQueCongela.Publicar
            ? (await cenario.ExecutarAsync()).Resposta : await RetificarComTamanhoAcimaDoTetoAsync(cenario);
        resposta.Errors.Should().Contain(erro => erro.Error.Message.Contains("25 MB", StringComparison.Ordinal)
            && erro.Error.Message.Contains("20 MB", StringComparison.Ordinal));
    }

    private static async Task<Result> RetificarComTamanhoAcimaDoTetoAsync(CenarioDeRecusaNoCongelamento cenario)
    {
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(cenario.Processo);
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.DaVersaoPublicada(cenario.Processo, versao);
        ConfigurarTamanhoAcimaDoTeto(publicado.Servicos);
        return (await publicado.RetificarAsync()).Resposta;
    }

    private static void ConfigurarTamanhoAcimaDoTeto(ServicosDoCongelamentoDeTeste servicos)
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new("PDF", "PDF")], 25 * 1024 * 1024) };
        ITipoDocumentoReader leitor = Substitute.For<ITipoDocumentoReader>();
        leitor.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([tipo]);
        servicos.ComTiposDocumento(leitor);
    }

    private static (CenarioDeRetificacaoPublicada Publicado, JsonObject Documento) RetificacaoComExigenciasInvertidas()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false);
        AcrescentarOutraExigencia(cenario, formatosHerdados: true);
        DocumentoExigido[] exigencias = [.. cenario.Processo.Declaracao().Exigencias.DocumentosExigidos];
        JsonObject documento = DocumentoComExigencias([.. exigencias.Reverse()]);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(cenario.Processo);
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.DaVersaoPublicada(cenario.Processo, versao);
        ConfigurarTipos(publicado.Servicos, incluirOutro: true, outroIncompativel: true);
        return (publicado, documento);
    }

    private static void AcrescentarOutraExigencia(CenarioDeRecusaNoCongelamento cenario, bool formatosHerdados = false)
    {
        DocumentoExigido primeira = cenario.Processo.DocumentosExigidos.Single();
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("OUTRO_DOCUMENTO");
        DocumentoExigido outra = new DocumentoExigidoBuilder().ComTipo(new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(cenario.Processo.CronogramaFases.Single().Id).ComIndeferimento(new(false, null, []))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!, null,
                new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir())
            { FormatosHerdados = formatosHerdados }).Construir();
        cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(primeira, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(outra, 1).Value!]).IsSuccess.Should().BeTrue();
    }

    private static JsonObject DocumentoComExigencias(DocumentoExigido[] exigencias) => new()
    {
        ["documentosExigidos"] = new JsonObject
        {
            ["exigencias"] = new JsonArray(
            [.. exigencias.Select(static e => (JsonNode)new JsonObject { ["chave"] = e.Chave.Valor })])
        },
    };

    private static async Task<Result> RetificarComDocumentoAsync(CenarioDeRetificacaoPublicada cenario, JsonObject documento)
    {
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, documento.ToJsonString(),
            "Correção do prazo", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        return (await cenario.Servicos.RetificarAsync(comando, ServicosDoCongelamentoDeTeste.EsquemaVazio(), (JsonObject)documento.DeepClone())).Resposta;
    }

    private static async Task<Result> RetificarComUnidadeInvalidaAsync(CenarioDeRecusaNoCongelamento cenario)
    {
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(cenario.Processo);
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.DaVersaoPublicada(cenario.Processo, versao);
        publicado.ComUnidadesVivas();
        ConfigurarTipos(publicado.Servicos);
        return (await publicado.RetificarAsync()).Resposta;
    }

    private static void ConfigurarTipoIncompativel(CenarioDeRecusaNoCongelamento cenario, bool obrigatorio = true, bool tamanhoHerdado = false)
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new("PDF", "PDF"), new("DOCX", "Documento Word")], 10_485_760) };
        RequisitosDoDocumento requisitos = new(FormatosPermitidos.Criar(false, [("JPEG", null)]).Value!, null,
            new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir())
        { FormatosHerdados = true, TamanhoHerdado = tamanhoHerdado };
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComTipo(new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(cenario.Processo.CronogramaFases.Single().Id).ComIndeferimento(new(obrigatorio, null, [])).ComRequisitos(requisitos).Construir();
        cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
        if (tamanhoHerdado) ConfigurarTamanhoAcimaDoTeto(cenario.Servicos);
        else ConfigurarTipos(cenario.Servicos);
    }

    private static void ConfigurarTipos(ServicosDoCongelamentoDeTeste servicos, bool incluirOutro = false, bool outroIncompativel = false)
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new("PDF", "PDF"), new("DOCX", "Documento Word")], 10_485_760) };
        ITipoDocumentoReader leitor = Substitute.For<ITipoDocumentoReader>();
        TipoDocumentoView outro = CadastrosVivos.TipoDocumento("OUTRO_DOCUMENTO");
        if (outroIncompativel) outro = outro with { PadraoDeArquivo = new([new("ODT", "Documento OpenDocument"), new("DOCX", "Documento Word")], 10_485_760) };
        leitor.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns(incluirOutro ? [tipo, outro] : [tipo]);
        servicos.ComTiposDocumento(leitor);
    }
}
