namespace Unifesspa.UniPlus.Portal.UnitTests.Origens;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class RelacoesDoCertameHttpTests
{
    private static readonly Guid Original = Guid.Parse("0192a000-0000-7000-8000-000000000001");
    private static readonly Guid Posterior = Guid.Parse("0192a000-0000-7000-8000-000000000002");

    [Theory(DisplayName = "Leitura reconhece errata e retificação")]
    [InlineData("ERRATA", NaturezaDaCorrecaoDoEvento.Errata)]
    [InlineData("RETIFICACAO", NaturezaDaCorrecaoDoEvento.Retificacao)]
    public async Task Consultar_CorrecaoConhecida_EntregaRelacoes(string codigo, NaturezaDaCorrecaoDoEvento natureza)
    {
        string correcao = $$"""{ "atoId": "{{Posterior}}", "tipoNome": "Correção", "numero": "2", "natureza": { "codigo": "{{codigo}}" } }""";
        CertameDaOrigem certame = await Consultar(correcao, Substituicao("2026-12-06"));

        certame.RelacoesPorAto[Original].CorrigidaPor.Should().Be(new CorrecaoDaOrigem(Posterior, "Correção", "2", natureza));
        certame.RelacoesPorAto[Original].SubstituidaPor.Should().Be(new SubstituicaoDaOrigem(Posterior, "Resultado", null, new DateOnly(2026, 12, 6)));
    }

    [Theory(DisplayName = "Correção inválida não impede a entrega do certame ou da substituição")]
    [InlineData("{ \"atoId\": \"0192a000-0000-7000-8000-000000000002\", \"tipoNome\": \"Correção\", \"natureza\": { \"codigo\": \"OUTRA\" } }")]
    [InlineData("{ \"tipoNome\": \"Correção\", \"natureza\": { \"codigo\": \"ERRATA\" } }")]
    [InlineData("{ \"atoId\": \"0192a000-0000-7000-8000-000000000002\", \"natureza\": { \"codigo\": \"ERRATA\" } }")]
    public async Task Consultar_CorrecaoInvalida_IgnoraSomenteCorrecao(string correcao)
    {
        CertameDaOrigem certame = await Consultar(correcao, Substituicao("2026-12-06"));

        certame.Nome.Should().Be("Certame");
        certame.DocumentosPorAto[Original].Should().BeEmpty();
        certame.RelacoesPorAto[Original].CorrigidaPor.Should().BeNull();
        certame.RelacoesPorAto[Original].SubstituidaPor.Should().NotBeNull();
    }

    [Fact(DisplayName = "Substituição sem data é ignorada")]
    public async Task Consultar_SubstituicaoSemData_IgnoraSomenteSubstituicao()
    {
        string correcao = $$"""{ "atoId": "{{Posterior}}", "tipoNome": "Errata", "natureza": { "codigo": "ERRATA" } }""";
        CertameDaOrigem certame = await Consultar(correcao, $$"""{ "atoId": "{{Posterior}}", "tipoNome": "Resultado" }""");

        certame.Nome.Should().Be("Certame");
        certame.DocumentosPorAto[Original].Should().BeEmpty();
        certame.RelacoesPorAto[Original].CorrigidaPor.Should().NotBeNull();
        certame.RelacoesPorAto[Original].SubstituidaPor.Should().BeNull();
    }

    [Theory(DisplayName = "Valor incompatível deixa o certame indisponível")]
    [InlineData("{ \"atoId\": 42 }")]
    [InlineData("{ \"dataDoAto\": \"2026-02-30\" }")]
    public async Task Consultar_ValorIncompativel_CertameIndisponivel(string substituicao)
    {
        ConsultaDoCertame consulta = await ConsultarResposta("null", substituicao);

        consulta.Should().BeOfType<ConsultaDoCertame.Indisponivel>();
    }

    private static string Substituicao(string data) =>
        $$"""{ "atoId": "{{Posterior}}", "tipoNome": "Resultado", "dataDoAto": "{{data}}" }""";

    private static async Task<CertameDaOrigem> Consultar(string correcao, string substituicao) =>
        (await ConsultarResposta(correcao, substituicao)).Should().BeOfType<ConsultaDoCertame.Encontrado>().Which.Certame;

    private static async Task<ConsultaDoCertame> ConsultarResposta(string correcao, string substituicao)
    {
        string corpo = $$"""
            { "processoSeletivoId": "{{Original}}", "atoCriadorId": "{{Original}}", "nome": "Certame",
              "situacao": { "codigo": "EM_BREVE" }, "editaisPublicados": [
                { "atoId": "{{Original}}", "documentos": [], "corrigidaPor": {{correcao}}, "substituidaPor": {{substituicao}} }
              ] }
            """;
        RedeSimulada rede = new((_, _) => RedeSimulada.Json(corpo, "application/vnd.uniplus.certame.v1+json"));
        using ServiceProvider provedor = OrigensMontagem.Montar(rede);
        using IServiceScope escopo = provedor.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<IContratoPublicoDoCertame>()
            .ObterPorIdentificadorAsync("certame", CancellationToken.None);
    }
}
