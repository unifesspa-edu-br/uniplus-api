namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal static class ConferenciaDaAnaliseDaRetificacao
{
    internal static async Task AnalisarEEnviarAsync(
        ApoioDaAtualizacaoDosProcessos apoio, IServiceProvider servicos, HttpClient cliente, Guid processo, JsonObject configuracao)
    {
        (JsonObject publicada, string etag) = await LerVersaoPublicadaAsync(cliente, processo);
        configuracao = DocumentoNaOrdemDaVersaoPublicada.Criar(configuracao, publicada);
        string[] versao = await apoio.Banco.LerStringsAsync($"SELECT hash_configuracao FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{processo}' AND numero_versao = 1");
        versao.Should().ContainSingle();
        etag.Should().Be($"\"{versao[0].Trim()}\"");
        await ConferirAnaliseInicialAsync(apoio, cliente, processo, configuracao, etag);
        await PublicarEConferirAsync(apoio, servicos, cliente, processo, configuracao, publicada, etag);
    }

    private static async Task ConferirAnaliseInicialAsync(ApoioDaAtualizacaoDosProcessos apoio, HttpClient cliente,
        Guid processo, JsonObject configuracao, string etag)
    {
        string[] antes = await LerRegistrosAsync(apoio);
        await AnalisarAsync(cliente, processo, configuracao, etag);
        (await LerRegistrosAsync(apoio)).SequenceEqual(antes).Should().BeTrue("a análise não deve alterar os registros");
        (_, string vigente) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        vigente.Should().Be(etag);
    }

    private static async Task PublicarEConferirAsync(ApoioDaAtualizacaoDosProcessos apoio, IServiceProvider servicos,
        HttpClient cliente, Guid processo, JsonObject configuracao, JsonObject publicada, string etag)
    {
        string[] dadosAnteriores = await ConferenciaDasVersoesPublicadas.LerVersaoAnteriorAsync(apoio, processo);
        dadosAnteriores.Should().ContainSingle();
        string[] inscricoes = await ConferenciaDosRegistrosDaRetificacao.LerAsync(apoio, processo);
        string[] historico = await ConferenciaDosRegistrosDaRetificacao.LerHistoricoAsync(apoio, processo);
        ConferirHomologacao(publicada, configuracao);
        await EnviarAsync(apoio, servicos, cliente, processo, configuracao, etag);
        await ConferenciaDosRegistrosDaRetificacao.ConferirAsync(apoio, processo, inscricoes);
        await ConferenciaDosRegistrosDaRetificacao.ConferirHistoricoAsync(apoio, processo, historico, configuracao);
        await ConferenciaDasVersoesPublicadas.ConferirAsync(apoio, cliente, processo, configuracao, publicada, etag, dadosAnteriores);
        await InscricaoDepoisDaRetificacao.EnviarAsync(cliente, servicos, processo);
        await AnalisarNovamenteAsync(apoio, cliente, processo);
    }

    private static void ConferirHomologacao(JsonObject anterior, JsonObject atual)
    {
        JsonArray fasesAnteriores = anterior["cronograma"]!["fases"]!.AsArray();
        JsonNode[] homologacao = fasesAnteriores.OfType<JsonNode>().Where(fase => fase["tipoFaseCodigo"]!.GetValue<string>() == "HOMOLOGACAO_INSCRICOES").ToArray();
        homologacao.Should().ContainSingle();
        homologacao[0]["inicio"]!.GetValue<DateTimeOffset>().Should().BeAfter(InstanteDoRetrato.Valor);
        atual["cronograma"]!["fases"]!.AsArray().Should().NotContain(fase => fase!["tipoFaseCodigo"]!.GetValue<string>() == "HOMOLOGACAO_INSCRICOES");
    }

    private static async Task AnalisarNovamenteAsync(ApoioDaAtualizacaoDosProcessos apoio, HttpClient cliente, Guid processo)
    {
        using HttpResponseMessage exportacao = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, 2);
        exportacao.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonObject documento = JsonNode.Parse(await exportacao.Content.ReadAsStringAsync())!.AsObject();
        string etag = exportacao.Headers.ETag!.Tag;
        string[] antes = await LerRegistrosAsync(apoio);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, documento, etag);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        JsonNode corpo = await ConferirRespostaAsync(resposta, HttpStatusCode.OK);
        if (corpo["errors"]!.AsArray().Count != 0) throw new Xunit.Sdk.XunitException(Diagnostico(resposta, corpo));
        (await LerRegistrosAsync(apoio)).SequenceEqual(antes).Should().BeTrue("a análise não deve alterar os registros");
        (_, string vigente) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        vigente.Should().Be(etag);
    }

    private static async Task<(JsonObject Documento, string ETag)> LerVersaoPublicadaAsync(HttpClient cliente, Guid processo)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, 1);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonObject documento = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        return (documento, resposta.Headers.ETag!.Tag);
    }

    private static async Task AnalisarAsync(HttpClient cliente, Guid processo, JsonObject configuracao, string etag)
    {
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.analise-da-retificacao.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        JsonNode corpo = await ConferirRespostaAsync(resposta, HttpStatusCode.OK);
        string diagnostico = Diagnostico(resposta, corpo);
        if (corpo["errors"]!.AsArray().Count != 0)
            throw new Xunit.Sdk.XunitException(diagnostico);
        string?[] partes = [.. corpo["partesAlteradas"]!.AsArray().Select(parte => parte!["ponteiro"]!.GetValue<string>())];
        partes.Should().BeEquivalentTo(new[] { "/formularios", "/preenchimentoDasVagas", "/cronograma", "/motivosDeDecisao", "/etapas", "/documentosExigidos" }, diagnostico);
    }

    private static async Task EnviarAsync(ApoioDaAtualizacaoDosProcessos apoio, IServiceProvider servicos,
        HttpClient cliente, Guid processo, JsonObject configuracao, string etag)
    {
        Guid documento = await RetificacaoAposAtualizacao.CriarDocumentoAsync(servicos, processo);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documento, DateOnly.FromDateTime(InstanteDoRetrato.Valor.UtcDateTime));
        corpo["configuracao"] = configuracao.DeepClone();
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await ConferirRespostaAsync(resposta, HttpStatusCode.NoContent);
        string[] versao = await apoio.Banco.LerStringsAsync($"SELECT hash_configuracao FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{processo}' AND numero_versao = 2");
        versao.Should().ContainSingle();
        resposta.Headers.ETag!.Tag.Should().Be($"\"{versao[0].Trim()}\"");
        await ConferirAtoAsync(apoio, processo);
    }

    private static async Task ConferirAtoAsync(ApoioDaAtualizacaoDosProcessos apoio, Guid processo)
    {
        string[] atos = await apoio.Banco.LerStringsAsync($"SELECT novo.id::text FROM selecao.versoes_configuracao antiga JOIN selecao.versoes_configuracao nova ON nova.processo_seletivo_id = antiga.processo_seletivo_id JOIN selecao.atos_do_processo novo ON novo.id = nova.ato_criador_id WHERE antiga.processo_seletivo_id = '{processo}' AND antiga.numero_versao = 1 AND nova.numero_versao = 2 AND novo.ato_corrigido_id = antiga.ato_criador_id");
        atos.Should().ContainSingle();
    }

    private static async Task<string[]> LerRegistrosAsync(ApoioDaAtualizacaoDosProcessos apoio)
    {
        string[] consultas = await apoio.Banco.LerStringsAsync("""
            SELECT format('SELECT %L || coalesce(jsonb_agg(to_jsonb(registro) ORDER BY to_jsonb(registro)::text)::text, ''[]'') FROM %I.%I registro', n.nspname || '.' || c.relname || ':', n.nspname, c.relname)
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname IN ('selecao', 'publicacoes') AND c.relkind IN ('r', 'p')
            ORDER BY n.nspname, c.relname
            """);
        consultas.Should().NotBeEmpty();
        List<string> registros = [];
        foreach (string consulta in consultas)
            registros.AddRange(await apoio.Banco.LerStringsAsync(consulta));
        return [.. registros];
    }

    private static async Task<JsonNode> ConferirRespostaAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        string texto = await resposta.Content.ReadAsStringAsync();
        JsonNode corpo = string.IsNullOrWhiteSpace(texto) ? new JsonObject() : JsonNode.Parse(texto)!;
        if (resposta.StatusCode != esperado)
            throw new Xunit.Sdk.XunitException(Diagnostico(resposta, corpo));
        return corpo;
    }

    private static string Diagnostico(HttpResponseMessage resposta, JsonNode corpo)
    {
        string codigo = corpo["code"]?.ToString() ?? "ausente";
        JsonArray erros = corpo["errors"] as JsonArray ?? [];
        string detalhes = string.Join(", ", erros.Select(erro => $"({erro?["code"]}, {erro?["field"]})"));
        return $"HTTP {(int)resposta.StatusCode}; code: {codigo}; errors: {detalhes}";
    }
}
