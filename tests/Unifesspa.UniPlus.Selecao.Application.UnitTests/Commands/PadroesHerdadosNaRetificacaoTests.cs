namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Globalization;
using System.Text.Json.Nodes;

using AwesomeAssertions;
using AwesomeAssertions.Execution;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDasExigenciasNaRetificacao;

public sealed class PadroesHerdadosNaRetificacaoTests
{
    private const long DezMegabytes = 10_485_760;
    private const long CincoMegabytes = 5_242_880;
    private const long VinteECincoMegabytes = 26_214_400;
    private const string Exigencias = "/documentosExigidos/exigencias";

    [Fact]
    public async Task Retificar_CadastroDoTipoMudouDepoisDaPublicacao_ConservaOQueAExigenciaPublicou()
    {
        CenarioDeRecusaNoCongelamento cenario = CenarioDeRecusaNoCongelamento.Para(OperacaoQueCongela.Publicar);
        PublicarExigenciaQueHerdaDoTipo(cenario);
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(cenario.Processo);
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.DaVersaoPublicada(cenario.Processo, versao);
        publicado.ComConfiguracaoPublicadaDoProcesso();
        ConfigurarTipo(publicado.Servicos, ["PDF"], 5_242_880);

        (Result resposta, _) = await publicado.RetificarAsync();

        using AssertionScope escopo = new();
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AfirmarArquivo(publicado.Processo.DocumentosExigidos.Single(), DezMegabytes, FormatoPermitido.Jpeg, FormatoPermitido.Pdf);
    }

    [Theory]
    [InlineData("PDF", VinteECincoMegabytes)]
    [InlineData("DOCX", DezMegabytes)]
    public async Task Retificar_TipoPassouATerPadraoQueOEnvioNaoAceita_AnaliseEEnvioAceitamEAMantidaConserva(string formato, long tamanho)
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(tamanho, formato), static _ => { });

        using AssertionScope escopo = new();
        respostas.DaAnalise.Should().BeEmpty();
        respostas.DoEnvio.IsSuccess.Should().BeTrue(respostas.DoEnvio.Error?.Message);
        AfirmarArquivo(respostas.Processo.DocumentosExigidos.Single(), DezMegabytes, FormatoPermitido.Jpeg, FormatoPermitido.Pdf);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_MesmoArquivoComOCadastroAlterado_NadaMudaEAVersaoNovaConservaOPublicado(bool arquivoOmiteFormatosETamanho)
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(
            Laudo(CincoMegabytes, "DOCX"), arquivoOmiteFormatosETamanho ? OmitirFormatosETamanho : static _ => { });

        using AssertionScope escopo = new();
        respostas.PartesAlteradas.Should().BeEmpty();
        respostas.DaAnalise.Should().BeEmpty();
        respostas.DoEnvio.IsSuccess.Should().BeTrue(respostas.DoEnvio.Error?.Message);
        AfirmarArquivo(respostas.Processo.DocumentosExigidos.Single(), DezMegabytes, FormatoPermitido.Jpeg, FormatoPermitido.Pdf);
    }

    [Fact]
    public async Task Retificar_IncluirExigenciaComAsListasEmOutraOrdem_AceitaSoAInclusao()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(CincoMegabytes, "PDF"), static documento =>
        {
            IncluirOutraDoMesmoTipo(documento);
            foreach ((string nome, JsonNode? invertido) in ListasEmOutraOrdemDeTeste.Inverter(documento)) documento[nome] = invertido?.DeepClone();
        });

        using AssertionScope escopo = new();
        respostas.PartesAlteradas.Should().Equal("Documentos exigidos");
        respostas.DaAnalise.Should().BeEmpty();
        respostas.DoEnvio.IsSuccess.Should().BeTrue(respostas.DoEnvio.Error?.Message);
    }

    [Fact]
    public async Task Retificar_IncluirExigenciaDoMesmoTipo_SoAIncluidaUsaOCadastroAtual()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(CincoMegabytes, "PDF"), IncluirOutraDoMesmoTipo);

        using AssertionScope escopo = new();
        respostas.DaAnalise.Should().BeEmpty();
        respostas.DoEnvio.IsSuccess.Should().BeTrue(respostas.DoEnvio.Error?.Message);
        AfirmarArquivo(Exigencia(respostas.Processo, ChaveDaPublicada), DezMegabytes, FormatoPermitido.Jpeg, FormatoPermitido.Pdf);
        AfirmarArquivo(Exigencia(respostas.Processo, "nova"), CincoMegabytes, FormatoPermitido.Pdf);
    }

    [Fact]
    public async Task Retificar_IncluirExigenciaDeTipoAcimaDoLimite_AnaliseEEnvioRecusamSoAIncluida()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(VinteECincoMegabytes, "PDF"), IncluirOutraDoMesmoTipo);

        using AssertionScope escopo = new();
        respostas.DaAnalise.Select(static erro => erro.Field).Should().Equal($"{Exigencias}/1/tamanhoMaximoBytes");
        respostas.DoEnvio.Errors.Select(Resumo).Should().Equal(respostas.DaAnalise.Select(Resumo));
    }

    [Fact]
    public async Task Retificar_SoOFimDaFase_AnaliseMostraSoOCronogramaEAExigenciaConservaOPublicado()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(CincoMegabytes, "PDF"), static documento =>
        {
            JsonNode fase = documento["cronograma"]!["fases"]![0]!;
            DateTimeOffset publicado = DateTimeOffset.Parse(fase["fim"]!.GetValue<string>(), CultureInfo.InvariantCulture);
            fase["fim"] = publicado.AddDays(1).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        });

        using AssertionScope escopo = new();
        respostas.PartesAlteradas.Should().Equal("Cronograma");
        respostas.DaAnalise.Should().BeEmpty();
        respostas.DoEnvio.IsSuccess.Should().BeTrue(respostas.DoEnvio.Error?.Message);
        AfirmarArquivo(respostas.Processo.DocumentosExigidos.Single(), DezMegabytes, FormatoPermitido.Jpeg, FormatoPermitido.Pdf);
    }

    [Fact]
    public async Task Retificar_MudarOTamanhoDaExigenciaMantida_AnaliseEEnvioOrientamTrocarAExigencia()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(DezMegabytes, "PDF"),
            static documento => documento["documentosExigidos"]!["exigencias"]![0]!["tamanhoMaximoBytes"] = CincoMegabytes);

        AfirmarOrientacaoDeTrocarAExigencia(respostas, $"{Exigencias}/0/tamanhoMaximoBytes");
    }

    [Fact]
    public async Task Retificar_MudarOsFormatosDaExigenciaMantida_AnaliseEEnvioOrientamTrocarAExigencia()
    {
        RespostasDaRetificacao respostas = await AnalisarEEnviarAsync(Laudo(DezMegabytes, "PDF"),
            static documento => documento["documentosExigidos"]!["exigencias"]![0]!["formatosPermitidos"]!["lista"]!.AsArray().RemoveAt(0));

        AfirmarOrientacaoDeTrocarAExigencia(respostas, $"{Exigencias}/0/formatosPermitidos/lista");
    }

    [Fact]
    public void Retificar_ExigenciaReincluidaSemFormatosETamanho_EApontadaComoDiferencaERecusada()
    {
        CenarioDasExigenciasNaRetificacao publicado = Criar(2, chaves: [ChaveDaPublicada, "retirada"], ajustar: HerdandoDoTipo);
        JsonObject semARetirada = SemASegundaExigencia(publicado.Documento);
        JsonObject enviado = (JsonObject)semARetirada.DeepClone();
        IncluirSemArquivoDeclarado(enviado, 1, "retirada", "LAUDO_MEDICO");

        IReadOnlyList<FieldError> recusas = AlteracoesAceitasNaRetificacao.Conferir(
            CompararComAAnterior(publicado.Documento, semARetirada, enviado, "retirada"));

        using AssertionScope escopo = new();
        recusas.Select(static erro => erro.Field).Should().Contain($"{Exigencias}/1/tamanhoMaximoBytes")
            .And.Contain(static campo => campo!.StartsWith($"{Exigencias}/1/formatosPermitidos", StringComparison.Ordinal));
        recusas.Should().OnlyContain(static erro => erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    private static async Task<RespostasDaRetificacao> AnalisarEEnviarAsync(TipoDocumentoView tipoDeAgora, Action<JsonObject> mudar)
    {
        CenarioDasExigenciasNaRetificacao analisado = PublicadaHerdandoDoTipo(tipoDeAgora);
        CenarioDasExigenciasNaRetificacao enviado = PublicadaHerdandoDoTipo(tipoDeAgora);

        AnaliseDaRetificacaoDto analise = await analisado.AnalisarAsync(Mudado(analisado, mudar));
        Result envio = await enviado.RetificarAsync(Mudado(enviado, mudar));

        return new([.. analise.PartesAlteradas.Select(static parte => parte.Nome)], [.. analise.Errors], envio, enviado.Processo);
    }

    private static CenarioDasExigenciasNaRetificacao PublicadaHerdandoDoTipo(TipoDocumentoView tipoDeAgora)
    {
        CenarioDasExigenciasNaRetificacao cenario = Criar(chaves: [ChaveDaPublicada], ajustar: HerdandoDoTipo);
        cenario.ComTiposDeDocumentoNoCadastro(tipoDeAgora);
        return cenario;
    }

    private static void AfirmarOrientacaoDeTrocarAExigencia(RespostasDaRetificacao respostas, string campo)
    {
        using AssertionScope escopo = new();
        respostas.DaAnalise.Should().NotBeEmpty().And.OnlyContain(erro => erro.Field!.StartsWith(campo, StringComparison.Ordinal)
            && erro.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita
            && erro.Error.Message.Contains("retire a exigência e inclua outra, com chave nova", StringComparison.Ordinal));
        respostas.DoEnvio.Errors.Select(Resumo).Should().Equal(respostas.DaAnalise.Select(Resumo));
    }

    private static DocumentoExigidoDeTeste HerdandoDoTipo(DocumentoExigidoDeTeste exigencia) =>
        exigencia.HerdandoDoTipo(FormatosPermitidos.Criar(false, [("JPEG", null), ("PDF", null)]).Value!, (int)DezMegabytes);

    private static JsonObject Mudado(CenarioDasExigenciasNaRetificacao cenario, Action<JsonObject> mudar)
    {
        JsonObject documento = (JsonObject)cenario.Documento.DeepClone();
        mudar(documento);
        return documento;
    }

    private static void OmitirFormatosETamanho(JsonObject documento)
    {
        JsonObject exigencia = documento["documentosExigidos"]!["exigencias"]![0]!.AsObject();
        exigencia.Remove("formatosPermitidos").Should().BeTrue();
        exigencia.Remove("tamanhoMaximoBytes").Should().BeTrue();
    }

    private static void IncluirOutraDoMesmoTipo(JsonObject documento) => IncluirSemArquivoDeclarado(documento, 1, "nova", "LAUDO_MEDICO");

    private static JsonObject SemASegundaExigencia(JsonObject documento)
    {
        JsonObject copia = (JsonObject)documento.DeepClone();
        copia["documentosExigidos"]!["exigencias"]!.AsArray().RemoveAt(1);
        copia["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray().RemoveAt(1);
        return copia;
    }

    private static AlteracoesDoDocumento CompararComAAnterior(JsonObject daAnterior, JsonObject daVigente, JsonObject enviado, string reincluida)
    {
        DocumentoCongelado congelado = new([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao anterior = VersaoConfiguracao.Abrir(Guid.NewGuid(), congelado, Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        VersaoConfiguracao vigente = VersaoConfiguracao.Suceder(anterior, congelado, Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(chamada => Result<JsonObject>.Success((JsonObject)(
            chamada.Arg<VersaoPublicada>().Numero == anterior.NumeroVersao ? daAnterior : daVigente).DeepClone()));
        EsquemaDoDocumentoDaConfiguracao esquema = new();
        ComparacaoComAVersaoBase comparacao = new(projecao, esquema);
        new NormalizacaoDoDocumento(esquema.Forma).Normalizar(enviado);
        PartesJaPublicadasLidas publicadas = new(
            new Dictionary<string, ExigenciaJaPublicada>(StringComparer.Ordinal) { [reincluida] = new(Guid.NewGuid(), anterior) },
            new Dictionary<string, VersaoConfiguracao>(StringComparer.Ordinal));

        return comparacao.CompararComAsJaPublicadas(vigente, enviado, publicadas, comparacao.Comparar(vigente, enviado));
    }

    private static TipoDocumentoView Laudo(long tamanho, string formato) =>
        CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { PadraoDeArquivo = new([new(formato, formato)], tamanho) };

    private static DocumentoExigido Exigencia(ProcessoSeletivo processo, string chave) =>
        processo.DocumentosExigidos.Single(exigencia => exigencia.Chave.Valor == chave);

    private static (string?, string, string) Resumo(FieldError erro) => (erro.Field, erro.Error.Code, erro.Error.Message);

    private static void AfirmarArquivo(DocumentoExigido exigencia, long tamanho, params FormatoPermitido[] formatos)
    {
        exigencia.Requisitos.TamanhoMaximoBytes.Should().Be((int)tamanho);
        exigencia.Requisitos.FormatosPermitidos.Lista!.Select(static formato => formato.Formato).Should().BeEquivalentTo(formatos);
    }

    private static void PublicarExigenciaQueHerdaDoTipo(CenarioDeRecusaNoCongelamento cenario)
    {
        ConfigurarTipo(cenario.Servicos, ["JPEG", "PDF"], 10_485_760);
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        RequisitosDoDocumento requisitos = new(FormatosPermitidos.Criar(false, [("JPEG", null), ("PDF", null)]).Value!, 10_485_760,
            new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir())
        { FormatosHerdados = true, TamanhoHerdado = true };
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComTipo(new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(cenario.Processo.CronogramaFases.Single().Id).ComIndeferimento(new(false, null, [])).ComRequisitos(requisitos).Construir();
        cenario.Processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private static void ConfigurarTipo(ServicosDoCongelamentoDeTeste servicos, string[] formatos, long tamanho)
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with
        {
            PadraoDeArquivo = new([.. formatos.Select(static formato => new FormatoDoTipoView(formato, formato))], tamanho),
        };
        ITipoDocumentoReader leitor = Substitute.For<ITipoDocumentoReader>();
        leitor.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([tipo]);
        servicos.ComTiposDocumento(leitor);
    }

    private sealed record RespostasDaRetificacao(
        IReadOnlyList<string> PartesAlteradas, IReadOnlyList<FieldError> DaAnalise, Result DoEnvio, ProcessoSeletivo Processo);
}
