namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Contratos;

public sealed class EsquemaDoDocumentoDaConfiguracaoTests
{
    private const string Cabecalho = "\"formato\": \"uniplus.selecao.configuracao\", \"versaoFormato\": 1";

    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();

    private static IReadOnlyList<FieldError> Avaliar(string json) => Esquema.Avaliar(JsonNode.Parse(json)!.AsObject());

    private static IReadOnlyList<FieldError> AvaliarComCabecalho(string resto) => Avaliar($"{{ {Cabecalho}, {resto} }}");

    private static (string? Campo, string Codigo) Resumo(FieldError causa) => (causa.Field, causa.Error.Code);

    [Theory(DisplayName = "Os exemplos publicados validam contra o esquema embutido")]
    [MemberData(nameof(ExemplosDoContrato.Arquivos), MemberType = typeof(ExemplosDoContrato))]
    public void Exemplo_ValidaContraOEsquemaEmbutido(string arquivo) =>
        Avaliar(ExemplosDoContrato.Ler(arquivo)).Should().BeEmpty();

    [Fact(DisplayName = "O documento incompleto, só com formato e versão do formato, é válido")]
    public void DocumentoIncompleto_EValido() => Avaliar($"{{ {Cabecalho} }}").Should().BeEmpty();

    [Fact(DisplayName = "A chamada do cadastro de reserva sem número é válida pela forma, porque a conferência do número é do domínio")]
    public void ChamadaDoCadastroDeReservaSemNumero_EValidaPelaForma() =>
        AvaliarComCabecalho("""
            "cadastroDeReserva": [ { "pessoasDaReservaPorVaga": 0 }, { } ]
            """).Should().BeEmpty();

    [Fact(DisplayName = "O número da chamada com tipo errado continua recusado no ponteiro do número")]
    public void NumeroDaChamadaComTipoErrado_ApontaONumero() =>
        AvaliarComCabecalho("""
            "cadastroDeReserva": [ { "numeroDaChamada": "primeira" } ]
            """).Select(Resumo).Should().Contain(("/cadastroDeReserva/0/numeroDaChamada", DocumentoDaConfiguracaoErrorCodes.TipoInvalido));

    [Fact(DisplayName = "O campo que o esquema não declara é recusado no ponteiro do próprio campo")]
    public void CampoDesconhecido_ApontaOProprioCampo() =>
        AvaliarComCabecalho("""
            "invento": 1, "etapas": [ { "chave": "etapa_1", "outroInvento": true } ]
            """).Select(Resumo).Should().BeEquivalentTo(
        [
            ("/invento", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido),
            ("/etapas/0/outroInvento", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido),
        ]);

    [Fact(DisplayName = "O recurso da etapa que declara o evento que inicia o prazo é recusado: o campo não existe")]
    public void RecursoDaEtapaComEventoInicialDoPrazo_RecusaComoCampoDesconhecido() =>
        AvaliarComCabecalho("""
            "etapas": [ { "chave": "etapa_1", "recursos": [ { "eventoInicialDoPrazo": "PUBLICACAO_DO_ATO" } ] } ]
            """).Select(Resumo).Should().Equal(
            ("/etapas/0/recursos/0/eventoInicialDoPrazo", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido));

    [Fact(DisplayName = "O tipo errado é recusado dizendo o tipo esperado e sem repetir o valor")]
    public void TipoErrado_DizOTipoEsperadoSemRepetirOValor()
    {
        IReadOnlyList<FieldError> causas = AvaliarComCabecalho("""
            "etapas": "SEGREDO-123", "opcoesDeCurso": { "numero": "SEGREDO-456" }
            """);

        causas.Select(Resumo).Should().Contain(("/etapas", DocumentoDaConfiguracaoErrorCodes.TipoInvalido));
        causas.Single(causa => causa.Field == "/etapas").Error.Message.Should().Contain("lista");
        causas.Select(causa => causa.Error.Message).Should().NotContain(mensagem => mensagem.Contains("SEGREDO", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O valor fora da enumeração é recusado como valor inválido, sem repetir o valor")]
    public void ValorForaDaEnumeracao_EValorInvalido()
    {
        IReadOnlyList<FieldError> causas = AvaliarComCabecalho("""
            "opcoesDeCurso": { "numero": 5 }
            """);

        causas.Should().ContainSingle().Which.Field.Should().Be("/opcoesDeCurso/numero");
        causas[0].Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.ValorInvalido);
        causas[0].Error.Message.Should().NotContain("5");
    }

    [Theory]
    [InlineData("cronograma", "fases", "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas/0/consequenciaDaAusencia")]
    [InlineData("etapas", null, "bancas", "/etapas/0/bancas/0/consequenciaDaAusencia")]
    public void ConsequenciaDaAusencia_ValorDesconhecido_RecusadoNoCaminho(string parte, string? fases, string bancas, string caminho)
    {
        string lista = $"[{{\"chave\":\"parte\",\"{bancas}\":[{{\"chave\":\"banca\",\"tipoBancaCodigo\":\"BANCA\",\"consequenciaDaAusencia\":\"DESCONHECIDA\"}}]}}]";
        string valor = fases is null ? lista : $"{{\"{fases}\":{lista}}}";
        AvaliarComCabecalho($"\"{parte}\":{valor}").Select(Resumo).Should().Contain((caminho, DocumentoDaConfiguracaoErrorCodes.ValorInvalido));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData(null)]
    public void ImpedimentoDaBanca_BooleanoOuAusente_EValido(string? valor)
    {
        string declaracao = valor is null ? "" : $",\"impedeQuemAvaliouDeJulgarORecurso\":{valor}";
        AvaliarComCabecalho($"\"etapas\":[{{\"chave\":\"etapa\",\"bancas\":[{{\"chave\":\"banca\",\"tipoBancaCodigo\":\"BANCA\"{declaracao}}}]}}]").Should().BeEmpty();
    }

    [Fact]
    public void ImpedimentoDaBanca_Texto_RecusadoNoCampo() =>
        AvaliarComCabecalho("\"etapas\":[{\"chave\":\"etapa\",\"bancas\":[{\"chave\":\"banca\",\"tipoBancaCodigo\":\"BANCA\",\"impedeQuemAvaliouDeJulgarORecurso\":\"sim\"}]}]")
            .Select(Resumo).Should().Contain(("/etapas/0/bancas/0/impedeQuemAvaliouDeJulgarORecurso", DocumentoDaConfiguracaoErrorCodes.TipoInvalido));

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData(null)]
    public void EnvioComOCadastroEmAnalise_BooleanoOuAusente_EValido(string? valor)
    {
        string declaracao = valor is null ? "" : $",\"permiteEnviarComOCadastroEmAnalise\":{valor}";
        AvaliarComCabecalho($"\"formularios\":[{{\"codigo\":\"INSCRICAO\"{declaracao}}}]").Should().BeEmpty();
    }

    [Fact]
    public void EnvioComOCadastroEmAnalise_Texto_RecusadoNoCampo() =>
        AvaliarComCabecalho("\"formularios\":[{\"codigo\":\"INSCRICAO\",\"permiteEnviarComOCadastroEmAnalise\":\"sim\"}]")
            .Select(Resumo).Should().Contain(("/formularios/0/permiteEnviarComOCadastroEmAnalise", DocumentoDaConfiguracaoErrorCodes.TipoInvalido));

    [Fact(DisplayName = "A consequência da falta de envio desconhecida é recusada no campo do formulário")]
    public void ConsequenciaDaFaltaDeEnvio_ValorDesconhecido_RecusadoNoCaminho() =>
        AvaliarComCabecalho("""
            "formularios": [ { "codigo": "HABILITACAO", "paginas": [], "consequenciaDaFaltaDeEnvio": "DESCONHECIDA" } ]
            """).Select(Resumo).Should().Contain(("/formularios/0/consequenciaDaFaltaDeEnvio", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));

    [Fact]
    public void Exportacao_PrazoDeclaradoEHeranca_ValidaContraOEsquemaReal()
    {
        const string congelado = """{ "formularios": [{ "codigo": "INSCRICAO", "inicioDoEnvio": "2026-03-01T00:00:00Z", "fimDoEnvio": null, "prazoDeEnvio": { "inicio": "2026-03-01T00:00:00Z", "fim": "2026-03-20T00:00:00Z" } }] }""";
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao(Esquema)
            .Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado)).Value!;

        Esquema.Avaliar(documento).Should().BeEmpty();
        JsonObject formulario = documento["formularios"]![0]!.AsObject();
        formulario["inicioDoEnvio"]!.GetValue<string>().Should().Be("2026-03-01T00:00:00Z");
        formulario.ContainsKey("fimDoEnvio").Should().BeFalse();
        formulario.ContainsKey("prazoDeEnvio").Should().BeFalse();
    }

    private const string CongeladoComReferencias = """
        { "cronogramaFases": { "fases": [
            { "id": "11111111-1111-1111-1111-111111111111", "chave": "inscricao", "codigo": "INSCRICAO", "ordem": 0 },
            { "id": "22222222-2222-2222-2222-222222222222", "chave": "analise", "codigo": "HABILITACAO", "ordem": 1,
              "referenciaTemporalDosDados": { "tipo": "INICIO_FASE", "faseId": "11111111-1111-1111-1111-111111111111" } },
            { "id": "33333333-3333-3333-3333-333333333333", "chave": "resultado", "codigo": "RESULTADO_FINAL", "ordem": 2,
              "referenciaTemporalDosDados": { "tipo": "FIM_FASE", "faseId": "11111111-1111-1111-1111-111111111111" } }
          ] },
          "formularios": [{ "codigo": "INSCRICAO", "faseId": "11111111-1111-1111-1111-111111111111", "paginas": [],
            "inicioDoEnvio": "2026-03-01T00:00:00Z", "fimDoEnvio": "2026-03-10T00:00:00Z" }] }
        """;

    [Fact]
    public void Exportacao_ReferenciasDeFase_PreservaChavesNoEsquemaReal()
    {
        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao(Esquema)
            .Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, CongeladoComReferencias)).Value!;

        Esquema.Avaliar(documento).Should().BeEmpty();
        JsonArray fases = documento["cronograma"]!["fases"]!.AsArray();
        fases.Select(fase => fase!["chave"]!.GetValue<string>()).Should().Equal("inscricao", "analise", "resultado");
        fases[1]!["referenciaTemporalDosDados"]!["faseChave"]!.GetValue<string>().Should().Be("inscricao");
        fases[2]!["referenciaTemporalDosDados"]!["faseChave"]!.GetValue<string>().Should().Be("inscricao");
        JsonNode formulario = documento["formularios"]![0]!;
        formulario["faseChave"]!.GetValue<string>().Should().Be("inscricao");
        formulario["inicioDoEnvio"]!.GetValue<string>().Should().Be("2026-03-01T00:00:00Z");
        formulario["fimDoEnvio"]!.GetValue<string>().Should().Be("2026-03-10T00:00:00Z");
    }

    [Fact]
    public void PrazoDoFormulario_InstantesValidosEAusencia_Valida()
    {
        AvaliarComCabecalho("\"formularios\": [{\"codigo\":\"HABILITACAO\",\"paginas\":[],\"inicioDoEnvio\":\"2026-03-01T00:00:00Z\",\"fimDoEnvio\":\"2026-03-10T00:00:00Z\"}]").Should().BeEmpty();
    }

    [Theory]
    [InlineData("inicioDoEnvio")]
    [InlineData("fimDoEnvio")]
    public void PrazoDoFormulario_FormatoInvalido_RecusaNoCampo(string campo)
    {
        AvaliarComCabecalho($"\"formularios\": [{{\"codigo\":\"HABILITACAO\",\"paginas\":[],\"{campo}\":\"invalido\"}}]")
            .Select(Resumo).Should().Contain(causa => causa.Campo == $"/formularios/0/{campo}");
    }

    [Fact(DisplayName = "A chave fora do padrão é recusada como valor inválido")]
    public void ChaveForaDoPadrao_EValorInvalido() =>
        AvaliarComCabecalho("""
            "etapas": [ { "chave": "Etapa Um" } ]
            """).Select(Resumo).Should().Equal(("/etapas/0/chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));

    [Fact(DisplayName = "O campo obrigatório ausente é recusado no ponteiro do campo ausente")]
    public void CampoObrigatorioAusente_ApontaOCampoAusente() =>
        Avaliar("""{ "versaoFormato": 1, "etapas": [ { "nome": "Prova" } ] }""").Select(Resumo).Should().BeEquivalentTo(
        [
            ("/formato", DocumentoDaConfiguracaoErrorCodes.CampoObrigatorioAusente),
            ("/etapas/0/chave", DocumentoDaConfiguracaoErrorCodes.CampoObrigatorioAusente),
        ]);

    [Theory(DisplayName = "O formato ou a versão do formato que o sistema não suporta é recusado como versão não suportada")]
    [InlineData("""{ "formato": "outro.formato", "versaoFormato": 1 }""", "/formato")]
    [InlineData("""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 2 }""", "/versaoFormato")]
    [InlineData("""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": "1" }""", "/versaoFormato")]
    public void FormatoOuVersaoDiferente_EVersaoNaoSuportada(string json, string campo) =>
        Avaliar(json).Select(Resumo).Should().Equal((campo, DocumentoDaConfiguracaoErrorCodes.VersaoDoFormatoNaoSuportada));

    [Fact(DisplayName = "Duas regras violadas no mesmo ponteiro dão uma causa só")]
    public void MesmoPonteiro_UmaCausaSo() =>
        AvaliarComCabecalho("""
            "etapas": [ { "chave": "" } ]
            """).Select(Resumo).Should().Equal(("/etapas/0/chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));

    [Fact(DisplayName = "O que falha na condição que escolhe o ramo não é causa do documento")]
    public void CondicaoQueNaoVale_NaoGeraCausa() =>
        AvaliarComCabecalho("""
            "fada": { "aplica": false, "fator": 1.2 }
            """).Select(Resumo).Should().Equal(("/fada/fator", DocumentoDaConfiguracaoErrorCodes.ValorInvalido));

    [Fact(DisplayName = "As avaliações simultâneas dão o mesmo resultado")]
    public async Task AvaliacoesSimultaneas_DaoOMesmoResultado()
    {
        string json = ExemplosDoContrato.Ler("inscricao-pelo-sistema.json").Replace("\"versaoFormato\": 1", "\"versaoFormato\": 3", StringComparison.Ordinal);

        (string?, string)[][] resultados = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() => Avaliar(json).Select(Resumo).ToArray())));

        resultados.Should().OnlyContain(resultado => resultado.Length == 1 && resultado[0].Item1 == "/versaoFormato");
    }

    [Fact(DisplayName = "Os arquivos do esquema viajam embutidos no assembly, um por arquivo do contrato")]
    public void EsquemaEmbutido_TemUmRecursoPorArquivoDoContrato()
    {
        string pasta = LeituraDoEsquemaDeTeste.Pasta;
        string[] arquivos = [.. Directory.GetFiles(pasta, "*.schema.json").Select(static caminho => Path.GetFileName(caminho))];

        string[] embutidos = [.. typeof(EsquemaDoDocumentoDaConfiguracao).Assembly.GetManifestResourceNames()
            .Where(static nome => nome.StartsWith("Unifesspa.UniPlus.Selecao.Contratos.Configuracao.v1.", StringComparison.Ordinal))
            .Select(static nome => nome["Unifesspa.UniPlus.Selecao.Contratos.Configuracao.v1.".Length..])];

        embutidos.Should().BeEquivalentTo(arquivos).And.NotBeEmpty();
    }

    [Fact(DisplayName = "O identificador que o contrato REST referencia é o $id do arquivo do esquema")]
    public void IdentificadorPublicado_EOIdDoArquivoDoEsquema()
    {
        string caminho = Path.Join(LeituraDoEsquemaDeTeste.Pasta, "documento.schema.json");

        string? id = JsonNode.Parse(File.ReadAllText(caminho))!["$id"]?.GetValue<string>();

        EsquemaPublicadoDoDocumento.Identificador.Should().Be(id);
    }
}
