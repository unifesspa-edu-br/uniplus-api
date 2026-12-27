namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
        await ConferirDestinosInvertidosAsync(cliente, processo, corpo, remanejamentoAntigo);
        configuracao["preenchimentoDasVagas"] = PreenchimentoDaRetificacao.Criar();
        await PreenchimentoDaRetificacao.ConferirAnaliseAsync(cliente, processo, configuracao);
    }

    private static async Task ConferirDestinosInvertidosAsync(HttpClient cliente, Guid processo, JsonObject corpo, JsonObject remanejamentoAntigo)
    {
        JsonObject comDestinosInvertidos = corpo.DeepClone().AsObject();
        InverterDestinos(comDestinosInvertidos, remanejamentoAntigo);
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
        JsonObject ocupacao = Declaracao(codigoOcupacao, "v2");
        JsonObject quadro = Declaracao(codigoQuadro, "v1");
        JsonArray linhas = quadro["quadro_de_remanejamento"]!.AsArray();
        foreach (JsonNode? linha in linhas) PrepararLinha(linha!.AsObject(), remanejamentoAntigo);
        return new JsonObject
        {
            ["regraDeOcupacao"] = Referencia(codigoOcupacao, "v2"),
            ["ordemDeOcupacao"] = ocupacao["ordem_de_ocupacao"]!.DeepClone(),
            ["regraDoQuadroDeRemanejamento"] = Referencia(codigoQuadro, "v1"),
            ["quadroDeRemanejamento"] = linhas.DeepClone(),
            ["regraDoMomentoDoRemanejamento"] = Referencia("REMANEJAMENTO_NA_HORA", "v1")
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

    private static JsonObject Declaracao(string codigo, string versao) => JsonNode.Parse(RegraCatalogoSeed.Itens
        .Single(item => item.Codigo == codigo && item.Versao == versao).DeclaracaoDaRegraJson)!.AsObject();

    private static JsonObject Referencia(string codigo, string versao) => new() { ["codigo"] = codigo, ["versao"] = versao };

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

    internal static async Task<VersaoConfiguracao[]> LerVersoesAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.VersoesConfiguracao.AsNoTracking().Where(item => item.ProcessoSeletivoId == processo)
            .OrderBy(item => item.NumeroVersao).ToArrayAsync();
    }

    internal static async Task ConferirVersoesAnterioresAsync(IServiceProvider servicos, Guid processo, VersaoConfiguracao[] anteriores)
    {
        VersaoConfiguracao[] atuais = await LerVersoesAsync(servicos, processo);
        anteriores.Should().NotBeEmpty();
        atuais.Should().HaveCount(anteriores.Length + 1);
        for (int i = 0; i < anteriores.Length; i++)
        {
            atuais[i].NumeroVersao.Should().Be(anteriores[i].NumeroVersao);
            atuais[i].SchemaVersion.Should().Be(anteriores[i].SchemaVersion);
            atuais[i].ConfiguracaoCongeladaCanonica.Should().Equal(anteriores[i].ConfiguracaoCongeladaCanonica);
        }
        atuais[^1].NumeroVersao.Should().Be(anteriores[^1].NumeroVersao + 1);
    }

    internal static async Task ConferirVersaoAsync(IServiceProvider servicos, Guid processo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.Where(item => item.ProcessoSeletivoId == processo)
            .OrderByDescending(item => item.NumeroVersao).FirstAsync();
        versao.SchemaVersion.Should().Be("0.0.68");
        JsonNode preenchimento = JsonNode.Parse(versao.ConfiguracaoCongelada)!["preenchimentoDasVagas"]!;
        preenchimento["regraDeOcupacao"]!["codigo"]!.GetValue<string>().Should().Be(RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo());
        preenchimento["regraDeOcupacao"]!["versao"]!.GetValue<string>().Should().Be("v2");
        preenchimento["ordemDeOcupacao"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal(
            "AC", "LI_EP", "LI_PCD", "LI_Q", "LI_PPI", "LB_EP", "LB_PCD", "LB_Q", "LB_PPI", "AC_PCD");
        preenchimento["regraDoMomentoDoRemanejamento"]!["codigo"]!.GetValue<string>().Should().Be("REMANEJAMENTO_NA_HORA");
        preenchimento["regraDoMomentoDoRemanejamento"]!["versao"]!.GetValue<string>().Should().Be("v1");
    }
}
