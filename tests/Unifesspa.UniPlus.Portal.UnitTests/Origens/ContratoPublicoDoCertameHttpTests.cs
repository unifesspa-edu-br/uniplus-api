namespace Unifesspa.UniPlus.Portal.UnitTests.Origens;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class ContratoPublicoDoCertameHttpTests
{
    private const string JsonDosPapeis = """
        {"papeisPorAto":[{"atoId":"11111111-1111-1111-1111-111111111111","papel":{"codigo":"DEFINITIVO","rotulo":"Definitivo"}},{"atoId":"22222222-2222-2222-2222-222222222222","papel":{"codigo":"DEFINITIVO","rotulo":"Definitivo"}},{"atoId":"33333333-3333-3333-3333-333333333333","papel":null}]}
        """;

    private const string MediaType = "application/vnd.uniplus.certame.v1+json";

    private static readonly Guid ProcessoId = Guid.Parse("0192a000-0000-7000-8000-000000000001");
    private static readonly Guid Criador = Guid.Parse("0192a000-0000-7000-8000-0000000000a1");

    private static readonly string CorpoDoCertame = $$"""
        {
          "processoSeletivoId": "{{ProcessoId}}",
          "atoCriadorId": "{{Criador}}",
          "nome": "Medicina 2027",
          "versaoProjecao": "1",
          "hashConfiguracao": "abc",
          "periodo": { "numero": "012/2026", "inicio": "2026-12-10T00:00:00-03:00", "fim": "2026-12-20T23:59:59-03:00" },
          "localidade": { "codigoIbge": "1505536", "nome": "Marabá", "uf": "PA", "fusoHorario": "America/Belem" },
          "situacao": { "codigo": "INSCRICOES_ABERTAS", "rotulo": "Inscrições abertas" },
          "documentoEdital": { "documentoEditalId": "0192a000-0000-7000-8000-0000000000d1", "hashSha256": "abc", "urlDownload": "https://acervo.example/editais/abc.pdf" }
        }
        """;

    private static readonly string EditaisPublicadosComDocumentosInvalidos = $$"""
        "editaisPublicados": [
          {
            "atoId": "{{Criador}}",
            "documentos": [
              { "papel": "principal", "nome": "edital.pdf", "tipoDeMidia": "application/pdf", "tamanhoBytes": 1200, "urlDownload": "https://acervo.example/editais/abc.pdf" },
              { "papel": "anexo", "nome": "Quadro de vagas.docx", "tipoDeMidia": "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "tamanhoBytes": 800, "urlDownload": "https://acervo.example/anexos/quadro.docx" },
              { "papel": "outro", "nome": "papel desconhecido.pdf", "tipoDeMidia": "application/pdf", "tamanhoBytes": 1, "urlDownload": "https://acervo.example/x.pdf" },
              { "papel": "anexo", "nome": "sem endereço.pdf", "tipoDeMidia": "application/pdf", "tamanhoBytes": 1, "urlDownload": "ftp://acervo.example/y.pdf" },
              { "papel": "anexo", "tipoDeMidia": "application/pdf", "tamanhoBytes": 1, "urlDownload": "https://acervo.example/z.pdf" },
              null
            ]
          }
        ]
        """;

    [Fact]
    public async Task Consulta_PapeisSemDocumentos_PreservaNuloERotulo()
    {
        string campos = $$"""
            "papeisPorAto": [{ "atoId": "{{Criador}}", "papel": { "codigo": "PRELIMINAR", "rotulo": "Preliminar" } }, { "atoId": "0192a000-0000-7000-8000-0000000000a2", "papel": null }]
            """;
        string corpo = CorpoDoCertame.Replace("\"situacao\"", campos + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        CertameDaOrigem certame = consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame;
        certame.PapeisPorAto[Criador].Should().Be(new PapelDaPublicacao("PRELIMINAR", "Preliminar"));
        certame.PapeisPorAto[Guid.Parse("0192a000-0000-7000-8000-0000000000a2")].Should().BeNull();
        certame.DocumentosPorAto.Should().BeEmpty();
    }

    [Fact]
    public async Task Consulta_PapeisComIdentificadorRepetido_RecusaConteudo()
    {
        string campos = $$"""
            "papeisPorAto": [{ "atoId": "{{Criador}}", "papel": null }, { "atoId": "{{Criador}}", "papel": null }]
            """;
        string corpo = CorpoDoCertame.Replace("\"situacao\"", campos + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame.PapeisPorAto[Criador].Should().BeNull();
    }

    [Fact]
    public async Task Consulta_OrigemAntigaSemColecao_NaoInventaPapeis()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame.PapeisPorAto.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{ \"atoId\": \"00000000-0000-0000-0000-000000000000\", \"papel\": null }")]
    [InlineData("{ \"atoId\": \"0192a000-0000-7000-8000-0000000000a1\" }")]
    [InlineData("{ \"atoId\": \"0192a000-0000-7000-8000-0000000000a1\", \"papel\": { \"codigo\": \"PRELIMINAR\", \"rotulo\": \" \" } }")]
    public async Task Consulta_IdentificadorVazioOuPapelAusente_RecusaConteudo(string entrada)
    {
        string corpo = CorpoDoCertame.Replace("\"situacao\"", "\"papeisPorAto\": [" + entrada + "], \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame.PapeisPorAto.Values.Should().OnlyContain(papel => papel == null);
    }

    [Fact]
    public async Task Consulta_ResultadoHistoricoECorrecao_ComposicaoUsaIdentificadores()
    {
        Guid correcao = Guid.Parse("0192a000-0000-7000-8000-0000000000a2");
        string papel = "{ \"codigo\": \"PRELIMINAR\", \"rotulo\": \"Preliminar\" }";
        string campos = $"\"papeisPorAto\": [{{ \"atoId\": \"{Criador}\", \"papel\": {papel} }}, {{ \"atoId\": \"{correcao}\", \"papel\": {papel} }}], ";
        campos += $"\"editaisPublicados\": [{{ \"atoId\": \"{Criador}\", \"documentos\": [], \"corrigidaPor\": {{ \"atoId\": \"{correcao}\", \"tipoNome\": \"Resultado\", \"numero\": \"1\", \"natureza\": {{ \"codigo\": \"ERRATA\" }} }} }}], ";
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame.Replace("\"situacao\"", campos + "\"situacao\"", StringComparison.Ordinal), MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        CertameDaOrigem certame = consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame;
        AtoDaOrigem[] atos = [new(Criador, "RESULTADO", "Resultado", 2020, "1", new DateOnly(2020, 1, 1), true, null),
            new(correcao, "RESULTADO", "Resultado", 2020, "1", new DateOnly(2020, 1, 2), false, null)];
        PaginaDoCertame pagina = (await new ComposicaoDaPaginaDoCertame(new ContratoDaConsulta(certame), new RegistroDaConsulta(atos))
            .ComporPorIdentificadorAsync("medicina-2027", CancellationToken.None)).Value!;
        ConferirResultadoECorrecao(pagina, correcao);
    }

    private static void ConferirResultadoECorrecao(PaginaDoCertame pagina, Guid correcao)
    {
        pagina.LinhaDoTempo.Select(evento => evento.Papel!.Rotulo).Should().Equal("Preliminar", "Preliminar");
        pagina.LinhaDoTempo.Select(evento => evento.Id).Should().Equal(correcao, Criador);
        EventoDaLinhaDoTempo original = pagina.LinhaDoTempo.Single(evento => evento.Id == Criador);
        original.CorrigidaPor!.AtoId.Should().Be(correcao);
        original.CorrigidaPor.Natureza.Should().Be(NaturezaDaCorrecaoDoEvento.Errata);
        pagina.LinhaDoTempo.Single(evento => evento.Id == correcao).Papel.Should().Be(original.Papel);
    }

    private sealed class ContratoDaConsulta(CertameDaOrigem certame) : IContratoPublicoDoCertame
    {
        public Task<ConsultaDoCertame> ObterPorIdentificadorAsync(string identificador, CancellationToken cancellationToken) =>
            Task.FromResult<ConsultaDoCertame>(new ConsultaDoCertame.Encontrado(certame));
    }

    private sealed class RegistroDaConsulta(IReadOnlyList<AtoDaOrigem> atos) : IRegistroDeAtosDoCertame
    {
        public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
            Task.FromResult(new LeituraDosAtos(atos, null));
    }

    [Fact]
    public async Task Consulta_ContratoCompartilhado_LePapeisPorId()
    {
        string campos = JsonDosPapeis.Trim()[1..^1];
        string corpo = CorpoDoCertame.Replace("\"situacao\"", campos + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        CertameDaOrigem certame = consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame;
        certame.PapeisPorAto[Guid.Parse("22222222-2222-2222-2222-222222222222")].Should().Be(new PapelDaPublicacao("DEFINITIVO", "Definitivo"));
        certame.PapeisPorAto[Guid.Parse("11111111-1111-1111-1111-111111111111")].Should().Be(new PapelDaPublicacao("DEFINITIVO", "Definitivo"));
        certame.PapeisPorAto[Guid.Parse("33333333-3333-3333-3333-333333333333")].Should().BeNull();
    }

    [Fact]
    public async Task Consulta_CodigoForaDoVocabulario_RecusaConteudo()
    {
        string campos = JsonDosPapeis.Replace("DEFINITIVO", "DESCONHECIDO", StringComparison.Ordinal).Trim()[1..^1];
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame.Replace("\"situacao\"", campos + ", \"situacao\"", StringComparison.Ordinal), MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame.PapeisPorAto.Values.Should().OnlyContain(papel => papel == null);
    }

    [Fact]
    public async Task Consulta_ColecaoNula_ConservaAusenciaDeInformacao()
    {
        string corpo = CorpoDoCertame.Replace("\"situacao\"", "\"papeisPorAto\": null, \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));
        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));
        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame.PapeisPorAto.Should().BeEmpty();
    }

    [Fact]
    public async Task Le_o_certame_pedindo_o_media_type_da_origem()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeEquivalentTo(new ConsultaDoCertame.Encontrado(
            new CertameDaOrigem(
                ProcessoId, Criador, "Medicina 2027", "012/2026", new Uri("https://acervo.example/editais/abc.pdf"), new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>>(), SituacaoDaInscricao.InscricoesAbertas)));

        HttpRequestMessage requisicao = rede.Requisicoes.Single();
        requisicao.RequestUri!.ToString().Should().Be($"{OrigensMontagem.EnderecoSelecao}/api/selecao/certames/medicina-2027");
        requisicao.Headers.Accept.Select(cabecalho => cabecalho.MediaType).Should().Equal(MediaType);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/editais/abc.pdf")]
    [InlineData("ftp://acervo.example/editais/abc.pdf")]
    public async Task Endereco_do_edital_fora_de_http_absoluto_nao_vira_link(string endereco)
    {
        string corpo = CorpoDoCertame.Replace("https://acervo.example/editais/abc.pdf", endereco, StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>()
            .Which.Certame.DocumentoEditalUrl.Should().BeNull();
    }

    [Fact]
    public async Task Documentos_do_edital_viram_lista_por_ato_e_documento_invalido_e_ignorado()
    {
        string corpo = CorpoDoCertame.Replace("\"situacao\"", EditaisPublicadosComDocumentosInvalidos + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        IReadOnlyList<DocumentoDoEvento> documentos = consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>()
            .Which.Certame.DocumentosPorAto[Criador];
        documentos.Select(documento => (documento.Papel, documento.Nome, documento.TamanhoBytes, documento.Url.ToString())).Should().Equal(
            (PapelDoDocumento.Principal, "edital.pdf", 1200L, "https://acervo.example/editais/abc.pdf"),
            (PapelDoDocumento.Anexo, "Quadro de vagas.docx", 800L, "https://acervo.example/anexos/quadro.docx"));
    }

    [Theory]
    [InlineData("\"atoId\": \"0192a000-0000-7000-8000-0000000000a1\", \"documentos\": null")]
    [InlineData("\"atoId\": \"0192a000-0000-7000-8000-0000000000a1\", \"semDocumentos\": []")]
    [InlineData("\"atoId\": \"0192a000-0000-7000-8000-0000000000a1\", \"documentos\": \"edital.pdf\"")]
    [InlineData("\"documentos\": null")]
    [InlineData("\"atoId\": \"00000000-0000-0000-0000-000000000000\", \"documentos\": null")]
    public async Task Edital_publicado_sem_a_lista_de_documentos_vira_indisponivel(string propriedadesDoEdital)
    {
        string editais = $$"""
            "editaisPublicados": [ { {{propriedadesDoEdital}} } ]
            """;
        string corpo = CorpoDoCertame.Replace("\"situacao\"", editais + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
    }

    [Fact]
    public async Task Lista_de_editais_publicados_nula_continua_valida_e_sem_documentos()
    {
        string corpo = CorpoDoCertame.Replace("\"situacao\"", "\"editaisPublicados\": null, \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>()
            .Which.Certame.DocumentosPorAto.Should().BeEmpty();
    }

    [Fact]
    public async Task Edital_publicado_com_lista_de_documentos_vazia_e_valido()
    {
        string editais = $$"""
            "editaisPublicados": [ { "atoId": "{{Criador}}", "documentos": [] } ]
            """;
        string corpo = CorpoDoCertame.Replace("\"situacao\"", editais + ", \"situacao\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>()
            .Which.Certame.DocumentosPorAto[Criador].Should().BeEmpty();
    }

    [Fact]
    public async Task Consulta_sai_sem_credencial_nem_cookie()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame, MediaType));

        await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        HttpRequestMessage requisicao = rede.Requisicoes.Single();
        requisicao.Headers.Authorization.Should().BeNull();
        requisicao.Headers.Contains("Cookie").Should().BeFalse();
    }

    [Fact]
    public async Task Pede_pelo_identificador_legivel_no_mesmo_recurso()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame, MediaType));

        ConsultaDoCertame consulta = await Consultar(
            rede,
            contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Encontrado>();
        rede.Requisicoes.Single().RequestUri!.AbsolutePath.Should().Be("/api/selecao/certames/medicina-2027");
    }

    [Fact]
    public async Task Nao_encontrado_da_origem_chega_como_nao_encontrado_sem_repeticao()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Status(HttpStatusCode.NotFound));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.NaoEncontrado>();
        rede.Chamadas.Should().Be(1, "não encontrado é resposta, não falha transitória");
    }

    [Fact]
    public async Task Origem_fora_do_ar_e_repetida_e_depois_vira_indisponivel()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Status(HttpStatusCode.ServiceUnavailable));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
        rede.Chamadas.Should().Be(2, "uma tentativa e uma repetição, conforme configurado");
    }

    [Fact]
    public async Task Falha_de_rede_vira_indisponivel_em_vez_de_excecao()
    {
        RedeSimulada rede = new((_, _) => throw new HttpRequestException("conexão recusada"));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
    }

    [Fact]
    public async Task Interrupcao_por_falhas_vira_indisponivel_sem_chegar_a_rede()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Status(HttpStatusCode.ServiceUnavailable));
        using ServiceProvider provedor = MontarComInterrupcaoEmDuasChamadas(rede);

        await InterromperComDuasFalhasAsync(provedor);
        int chamadasAntes = rede.Chamadas;

        ConsultaDoCertame consulta = await ConsultarNumEscopoNovoAsync(provedor);

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>(
            "a interrupção por falhas não pode escapar como exceção e virar 500 no tratador global");
        rede.Chamadas.Should().Be(chamadasAntes, "com a interrupção por falhas a consulta nem chega à origem");
    }

    [Fact]
    public async Task Resposta_sem_os_campos_obrigatorios_vira_indisponivel()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(
            $$"""{ "processoSeletivoId": "{{ProcessoId}}", "atoCriadorId": "{{Criador}}" }""",
            MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
    }

    [Fact]
    public async Task Situacao_com_codigo_desconhecido_vira_indisponivel()
    {
        string corpo = CorpoDoCertame.Replace("\"codigo\": \"INSCRICOES_ABERTAS\"", "\"codigo\": \"inscricoesAbertas\"", StringComparison.Ordinal);
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, MediaType));

        ConsultaDoCertame consulta = await Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None));

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
    }

    [Fact]
    public async Task Cancelamento_pedido_por_quem_chama_se_propaga()
    {
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(CorpoDoCertame, MediaType));
        using CancellationTokenSource cancelamento = new();
        await cancelamento.CancelAsync();

        Func<Task> chamada = () => Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", cancelamento.Token));

        await chamada.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Cancelamento_no_meio_da_consulta_se_propaga_em_vez_de_virar_indisponivel()
    {
        using CancellationTokenSource cancelamento = new();
        RedeSimulada rede = new((_, _) =>
        {
            // Quem chama desiste enquanto a requisição está em voo.
            cancelamento.Cancel();
            throw new TaskCanceledException();
        });

        Func<Task> chamada = () => Consultar(rede, contrato => contrato.ObterPorIdentificadorAsync("medicina-2027", cancelamento.Token));

        await chamada.Should().ThrowAsync<OperationCanceledException>(
            "quem desistiu da leitura não quer uma página marcada como indisponível");
    }

    private static ServiceProvider MontarComInterrupcaoEmDuasChamadas(RedeSimulada rede) =>
        OrigensMontagem.Montar(rede, new Dictionary<string, string?>
        {
            ["MaximoDeRetentativas"] = "0",
            ["ChamadasMinimasParaAvaliarInterrupcao"] = "2",
        });

    private static async Task InterromperComDuasFalhasAsync(ServiceProvider provedor)
    {
        for (int tentativa = 0; tentativa < 2; tentativa++)
        {
            await ConsultarNumEscopoNovoAsync(provedor);
        }
    }

    private static async Task<ConsultaDoCertame> ConsultarNumEscopoNovoAsync(ServiceProvider provedor)
    {
        using IServiceScope escopo = provedor.CreateScope();

        return await escopo.ServiceProvider.GetRequiredService<IContratoPublicoDoCertame>()
            .ObterPorIdentificadorAsync("medicina-2027", CancellationToken.None);
    }

    private static async Task<ConsultaDoCertame> Consultar(
        RedeSimulada rede,
        Func<IContratoPublicoDoCertame, Task<ConsultaDoCertame>> consultar)
    {
        using ServiceProvider provedor = OrigensMontagem.Montar(rede);
        using IServiceScope escopo = provedor.CreateScope();

        return await consultar(escopo.ServiceProvider.GetRequiredService<IContratoPublicoDoCertame>());
    }
}
