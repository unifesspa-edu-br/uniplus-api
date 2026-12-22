namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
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

    [Fact]
    public async Task Publicar_UnidadeInvalidaEFormatoHerdadoIncompativel_DevolveAmbasRecusas()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false);

        Result resposta = (await cenario.Com(DefeitoDoCongelamento.UnidadeExcluida).ExecutarAsync()).Resposta;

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
    public async Task Retificar_ExigenciaIncluidaAntesDaMantida_ApontaAPosicaoEnviada()
    {
        Result resposta = await RetificarIncluindoAsync([LaudoComFormatoForaDoEnvio()], "LAUDO_MEDICO");

        resposta.Errors.Single(static e => e.Error.Code == "DocumentoExigido.FormatoDoTipoForaDoEnvio").Field
            .Should().Be("/documentosExigidos/exigencias/0/formatosPermitidos");
    }

    [Fact]
    public async Task Retificar_DuasExigenciasIncluidasRecusadas_DevolveRecusasNaOrdemDoDocumento()
    {
        Result resposta = await RetificarIncluindoAsync([LaudoComFormatoForaDoEnvio(), OutroComFormatosForaDoEnvio()], "OUTRO_DOCUMENTO", "LAUDO_MEDICO");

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
        Result resposta = operacao == OperacaoQueCongela.Publicar
            ? await PublicarComTamanhoAcimaDoTetoAsync() : await RetificarIncluindoAsync([LaudoAcimaDoTeto()], "LAUDO_MEDICO");

        resposta.Errors.Should().Contain(erro => erro.Error.Message.Contains("25 MB", StringComparison.Ordinal)
            && erro.Error.Message.Contains("20 MB", StringComparison.Ordinal));
    }

    private static async Task<Result> PublicarComTamanhoAcimaDoTetoAsync()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        ConfigurarTipoIncompativel(cenario, obrigatorio: false, tamanhoHerdado: true);
        return (await cenario.ExecutarAsync()).Resposta;
    }

    // As exigências incluídas vão antes da publicada, na ordem dos códigos informados.
    private static Task<Result> RetificarIncluindoAsync(TipoDocumentoView[] cadastro, params string[] codigosDosTipos)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]);
        cenario.ComTiposDeDocumentoNoCadastro(cadastro);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        for (int posicao = 0; posicao < codigosDosTipos.Length; posicao++)
        {
            CenarioDasExigenciasNaRetificacao.IncluirSemArquivoDeclarado(enviado, posicao, $"incluida{posicao}", codigosDosTipos[posicao]);
        }

        return cenario.RetificarAsync(enviado);
    }

    private static TipoDocumentoView LaudoComFormatoForaDoEnvio() =>
        CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new("PDF", "PDF"), new("DOCX", "Documento Word")], 10_485_760) };

    private static TipoDocumentoView OutroComFormatosForaDoEnvio() =>
        CadastrosVivos.TipoDocumento("OUTRO_DOCUMENTO") with { PadraoDeArquivo = new([new("ODT", "Documento OpenDocument"), new("DOCX", "Documento Word")], 10_485_760) };

    private static TipoDocumentoView LaudoAcimaDoTeto() =>
        CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new("PDF", "PDF")], 25 * 1024 * 1024) };

    private static void ConfigurarTamanhoAcimaDoTeto(ServicosDoCongelamentoDeTeste servicos) => ConfigurarTipo(servicos, LaudoAcimaDoTeto());

    private static void ConfigurarTipoIncompativel(CenarioDeRecusaNoCongelamento cenario, bool obrigatorio = true, bool tamanhoHerdado = false)
    {
        TipoDocumentoView tipo = LaudoComFormatoForaDoEnvio();
        RequisitosDoDocumento requisitos = new(FormatosPermitidos.Criar(false, [("JPEG", null)]).Value!, null,
            new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir())
        { FormatosHerdados = true, TamanhoHerdado = tamanhoHerdado };
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComTipo(new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(cenario.Processo.CronogramaFases.Single().Id).ComIndeferimento(new(obrigatorio, null, [])).ComRequisitos(requisitos).Construir();
        cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
        if (tamanhoHerdado) ConfigurarTamanhoAcimaDoTeto(cenario.Servicos);
        else ConfigurarTipo(cenario.Servicos, tipo);
    }

    private static void ConfigurarTipo(ServicosDoCongelamentoDeTeste servicos, TipoDocumentoView tipo)
    {
        ITipoDocumentoReader leitor = Substitute.For<ITipoDocumentoReader>();
        leitor.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([tipo]);
        servicos.ComTiposDocumento(leitor);
    }
}
