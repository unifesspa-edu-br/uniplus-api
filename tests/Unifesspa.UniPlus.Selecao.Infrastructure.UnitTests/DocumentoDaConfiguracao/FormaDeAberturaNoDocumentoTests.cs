namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormaDeAberturaNoDocumentoTests
{
    private const string Codigo = "RESULTADO_POR_BANCA";
    private static readonly Guid Publicacao = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();
    private static readonly LeituraDoDocumentoDaConfiguracao Leitura = new(Esquema);
    private static readonly ReferenciaRegra Regra = ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64));

    [Fact]
    public void Ler_FormaPorBancaNaFaseENaEtapa_PassaPeloEsquemaEExportaCodigoERotulo()
    {
        Result<DocumentoLido> lido = Leitura.Ler(Documento(Codigo));
        lido.IsSuccess.Should().BeTrue();
        JsonObject documento = lido.Value!.Documento;
        string fase = documento["cronograma"]!["fases"]![0]!["regraRecurso"]!["formaDeAberturaDoRecurso"]!.GetValue<string>();
        string etapa = documento["etapas"]![0]!["recursos"]![0]!["formaDeAberturaDoRecurso"]!.GetValue<string>();

        JsonObject exportado = Exportar(fase, etapa);

        ConferirForma(exportado["cronograma"]!["fases"]![0]!["regraRecurso"]!);
        ConferirForma(exportado["etapas"]![0]!["recursos"]![0]!);
        Esquema.Avaliar(exportado).Should().BeEmpty();
    }

    [Fact]
    public void Ler_FormaDesconhecidaNaFaseENaEtapa_RecusaNoEsquema()
    {
        Result<DocumentoLido> lido = Leitura.Ler(Documento("OUTRA_FORMA"));

        lido.IsFailure.Should().BeTrue();
        lido.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(
            ("/cronograma/fases/0/regraRecurso/formaDeAberturaDoRecurso", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido));
        lido.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(
            ("/etapas/0/recursos/0/formaDeAberturaDoRecurso", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido));
    }

    private static string Documento(string codigo) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "cronograma": { "fases": [ { "chave": "fase", "tipoFaseCodigo": "INSCRICAO",
            "regraRecurso": { "regraCodigo": "PRAZO", "regraVersao": "v1", "prazoValor": 2, "prazoUnidade": "DIAS_UTEIS", "admiteInstanciaSuperior": false, "efeitoSuspensivo": "SEM_EFEITO_SUSPENSIVO", "formaDeAberturaDoRecurso": "{{codigo}}" } } ] },
          "etapas": [ { "chave": "etapa", "recursos": [ { "regraCodigo": "PRAZO", "regraVersao": "v1", "prazoValor": 2, "prazoUnidade": "DIAS_UTEIS", "admiteInstanciaSuperior": false, "efeitoSuspensivo": "SEM_EFEITO_SUSPENSIVO", "formaDeAberturaDoRecurso": "{{codigo}}" } ] } ] }
        """;

    private static JsonObject Exportar(string fase, string etapa)
    {
        JsonObject regra = SerializacaoDoCronograma.SerializarRegraRecursoFase(RegraRecursoFase.Criar(Regra, ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = fase }, Publicacao).Value!);
        JsonObject recurso = SerializacaoDasEtapas.SerializarRecurso(RecursoDaEtapa.Criar(Regra, ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = etapa }, Publicacao).Value!);
        JsonObject congelado = new()
        {
            ["cronogramaFases"] = new JsonObject { ["fases"] = new JsonArray(new JsonObject { ["chave"] = "fase", ["codigo"] = "INSCRICAO", ["regraRecurso"] = regra, ["publicacoesPrevistas"] = Publicacoes() }) },
            ["tiposDeAto"] = new JsonArray(new JsonObject { ["codigo"] = "RESULTADO", ["nome"] = "Resultado" }),
            ["etapas"] = new JsonArray(new JsonObject { ["chave"] = "etapa", ["recursos"] = new JsonArray(recurso), ["publicacoesPrevistas"] = Publicacoes() }),
        };
        return ApoioDaProjecaoDaVersaoPublicada.CriarProjecao(Esquema).Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, congelado.ToJsonString())).Value!;
    }

    private static JsonArray Publicacoes() =>
        new(new JsonObject { ["id"] = Publicacao, ["atoCodigo"] = "RESULTADO", ["papel"] = "PRELIMINAR" });

    private static void ConferirForma(JsonNode recurso)
    {
        recurso["formaDeAberturaDoRecurso"]!.GetValue<string>().Should().Be(Codigo);
        recurso["formaDeAberturaDoRecursoRotulo"]!.GetValue<string>().Should().Be("Resultado por banca");
    }
}
