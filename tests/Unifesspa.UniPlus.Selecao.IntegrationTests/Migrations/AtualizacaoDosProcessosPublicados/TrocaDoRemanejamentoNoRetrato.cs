namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class TrocaDoRemanejamentoNoRetrato
{
    internal static async Task ConferirEPrepararAsync(HttpClient cliente, Guid processo, JsonObject corpo)
    {
        await ConferirRecusaAsync(cliente, processo, corpo, "uniplus.selecao.preenchimento_das_vagas.nao_declarado");
        JsonObject configuracao = corpo["configuracao"]!.AsObject();
        JsonObject remanejamentoAntigo = configuracao["ordemDeRemanejamento"]!.AsObject();
        configuracao["preenchimentoDasVagas"] = CriarPreenchimento(remanejamentoAntigo);
        await ConferirRecusaAsync(cliente, processo, corpo, "uniplus.selecao.preenchimento_das_vagas.ordem_de_remanejamento_antiga_nao_aceita");
        configuracao.Remove("ordemDeRemanejamento");
        await ConferirAusenciaAsync(cliente, processo, corpo);
        JsonObject comDestinosInvertidos = corpo.DeepClone().AsObject();
        InverterDestinos(comDestinosInvertidos, remanejamentoAntigo);
        // A regra fixa as linhas do quadro, por isso a recusa vem dela.
        await ConferirRecusaAsync(cliente, processo, comDestinosInvertidos, "uniplus.selecao.preenchimento_das_vagas.linha_diverge_da_regra");
    }

    private static async Task ConferirAusenciaAsync(HttpClient cliente, Guid processo, JsonObject corpo)
    {
        JsonObject semPreenchimento = corpo.DeepClone().AsObject();
        semPreenchimento["configuracao"]!.AsObject().Remove("preenchimentoDasVagas");
        await ConferirRecusaAsync(cliente, processo, semPreenchimento, "uniplus.selecao.preenchimento_das_vagas.nao_declarado");
    }

    internal static JsonObject CriarPreenchimento(JsonObject remanejamentoAntigo)
    {
        string codigoOcupacao = RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo();
        string codigoQuadro = RegraDoQuadroDeRemanejamento.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo();
        JsonObject ocupacao = Declaracao(codigoOcupacao);
        JsonObject quadro = Declaracao(codigoQuadro);
        JsonArray linhas = quadro["quadro_de_remanejamento"]!.AsArray();
        foreach (JsonNode? linha in linhas) PrepararLinha(linha!.AsObject(), remanejamentoAntigo);
        return new JsonObject
        {
            ["regraDeOcupacao"] = Referencia(codigoOcupacao),
            ["ordemDeOcupacao"] = ocupacao["ordem_de_ocupacao"]!.DeepClone(),
            ["regraDoQuadroDeRemanejamento"] = Referencia(codigoQuadro),
            ["quadroDeRemanejamento"] = linhas.DeepClone()
        };
    }

    private static void PrepararLinha(JsonObject linha, JsonObject remanejamentoAntigo)
    {
        string modalidade = linha["modalidade"]!.GetValue<string>();
        linha.Remove("modalidade");
        linha["modalidadeCodigo"] = modalidade;
        JsonNode?[] destinos = [.. remanejamentoAntigo["destinos"]!.AsArray().Where(item => item!["modalidadeOrigemCodigo"]!.GetValue<string>() == modalidade)];
        if (destinos.Length == 0) return;
        linha["destinos"] = new JsonArray([.. destinos.Select(item => (JsonNode?)JsonValue.Create(item!["modalidadeDestinoCodigo"]!.GetValue<string>())),
            JsonValue.Create(remanejamentoAntigo["destinoFinalCodigo"]!.GetValue<string>())]);
    }

    private static JsonObject Declaracao(string codigo) => JsonNode.Parse(RegraCatalogoSeed.Itens
        .Single(item => item.Codigo == codigo && item.Versao == "v1").DeclaracaoDaRegraJson)!.AsObject();

    private static JsonObject Referencia(string codigo) => new() { ["codigo"] = codigo, ["versao"] = "v1" };

    private static void InverterDestinos(JsonObject corpo, JsonObject remanejamentoAntigo)
    {
        string origem = remanejamentoAntigo["destinos"]![0]!["modalidadeOrigemCodigo"]!.GetValue<string>();
        JsonArray linhas = corpo["configuracao"]!["preenchimentoDasVagas"]!["quadroDeRemanejamento"]!.AsArray();
        JsonArray destinos = linhas.Single(linha => linha!["modalidadeCodigo"]!.GetValue<string>() == origem)!["destinos"]!.AsArray();
        string primeiro = destinos[0]!.GetValue<string>();
        destinos[0] = destinos[1]!.GetValue<string>();
        destinos[1] = primeiro;
    }

    private static async Task ConferirRecusaAsync(HttpClient cliente, Guid processo, JsonObject corpo, string codigo)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        string conteudo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, conteudo);
        JsonNode.Parse(conteudo)!["code"]!.GetValue<string>().Should().Be(codigo, conteudo);
    }

    internal static async Task ConferirVersaoAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string versao = await banco.VersoesConfiguracao.Where(item => item.ProcessoSeletivoId == processo)
            .OrderByDescending(item => item.NumeroVersao).Select(item => item.SchemaVersion).FirstAsync();
        versao.Should().Be("0.0.65");
    }
}
