namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

[Collection(CascadingCollection.Name)]
public sealed class DecisaoDoRecursoPeloEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset PublicadaEm = new(2030, 1, 10, 21, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Outra pessoa recebe a mesma resposta para recurso existente e inexistente")]
    public async Task Obter_OutraPessoa_RespondeComoRecursoInexistente()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        using HttpResponseMessage inexistente = await cenario.ObterComoOutraPessoaAsync();
        JsonElement antes = await CenarioDoRecursoPeloEndpoint.LerAsync(inexistente, HttpStatusCode.NotFound);
        await cenario.GravarSemPublicarAsync();

        using HttpResponseMessage existente = await cenario.ObterComoOutraPessoaAsync();
        JsonElement depois = await CenarioDoRecursoPeloEndpoint.LerAsync(existente, HttpStatusCode.NotFound);

        CamposDaRecusa(depois).Should().BeEquivalentTo(CamposDaRecusa(antes));
    }

    [Fact(DisplayName = "O recurso que espera julgamento não mostra decisões publicadas")]
    public async Task Obter_SemJulgamento_NaoMostraDecisoes()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        await cenario.GravarSemPublicarAsync();
        using HttpResponseMessage resposta = await cenario.ObterAsync();

        JsonElement recurso = await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);

        recurso.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Antes do definitivo, a decisão do julgamento não altera a resposta do recurso")]
    public async Task Obter_JulgamentoDecididoSemDefinitivo_RespondeComoAntesDaDecisao()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        using HttpResponseMessage antes = await cenario.ObterAsync();
        JsonElement semDecisao = await CenarioDoRecursoPeloEndpoint.LerAsync(antes, HttpStatusCode.OK);
        await GravarDecisaoAsync(cenario, recurso);

        using HttpResponseMessage depois = await cenario.ObterAsync();
        JsonElement decidido = await CenarioDoRecursoPeloEndpoint.LerAsync(depois, HttpStatusCode.OK);

        decidido.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        decidido.GetRawText().Should().Be(semDecisao.GetRawText());
    }

    [Fact(DisplayName = "Antes do definitivo, recurso julgado e sem julgar dão a mesma resposta em todas as rotas da pessoa candidata")]
    public async Task TodasAsRotas_JulgadoSemDefinitivo_MesmaRespostaDoNaoJulgado()
    {
        await using DocumentosDoRecursoPeloEndpoint documentos = await DocumentosDoRecursoPeloEndpoint.CriarAsync(fixture);
        CenarioDoRecursoPeloEndpoint cenario = documentos.Cenario;
        Guid arquivo = await documentos.EnviarAsync();
        await ApresentarAsync(cenario);
        await documentos.VerificarAsync(arquivo, VeredictoDaVerificacao.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        JulgamentoDeRecurso julgamento = await EsperarJulgamentoAsync(cenario);
        Dictionary<string, string> semJulgar = await RespostasDasRotasAsync(documentos, arquivo);

        await DecidirAsync(cenario, julgamento);

        Dictionary<string, string> julgado = await RespostasDasRotasAsync(documentos, arquivo);

        // A decisão só sai depois do definitivo publicado; o julgamento não muda nenhuma outra rota.
        julgado.Should().BeEquivalentTo(semJulgar);
    }

    [Fact(DisplayName = "A decisão só aparece para a dona após a publicação do definitivo")]
    public async Task Obter_DecisaoPublicadaNoDefinitivo_MostraADecisaoSomenteADona()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(fixture);
        JsonElement recusa = await ObterComoOutraPessoaAsync(cenario);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        JsonElement antes = await ObterDaDonaAsync(cenario);
        (JulgamentoDeRecurso julgamento, MotivoDeDecisao motivo) = await DecisaoLegivelDeTeste.GravarAsync(
            cenario.Servidor.Services, recurso, cenario.BancaDeRecursosId, cenario.VersaoDoPrazoId,
            RecursoContraAClassificacaoDoPsr.Fim, SentidoDoMotivo.Favoravel);
        JsonElement decidido = await ObterDaDonaAsync(cenario);
        decidido.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        decidido.GetRawText().Should().Be(antes.GetRawText());
        await PublicarDefinitivoAsync(cenario, julgamento);
        ConferirDecisao(await ObterDaDonaAsync(cenario), antes, motivo);
        JsonElement recusaDepois = await ObterComoOutraPessoaAsync(cenario);
        CamposDaRecusa(recusaDepois).Should().BeEquivalentTo(CamposDaRecusa(recusa));
    }

    [Fact(DisplayName = "A decisão tomada por uma só pessoa também aparece para a dona após a publicação do definitivo")]
    public async Task Obter_DecisaoDeUmaSoPessoaPublicadaNoDefinitivo_MostraADecisao()
    {
        await using CenarioDoRecursoPeloEndpoint cenario = await CenarioDoRecursoPeloEndpoint.CriarAsync(
            fixture, RecursoContraAClassificacaoDoPsr.ComDecisaoPorUmaSoPessoa);
        RecursoApresentado recurso = await cenario.GravarSemPublicarAsync();
        JsonElement antes = await ObterDaDonaAsync(cenario);
        (JulgamentoDeRecurso julgamento, MotivoDeDecisao motivo) = await DecisaoLegivelDeTeste.GravarDeUmaSoPessoaAsync(
            cenario.Servidor.Services, recurso, cenario.BancaDeRecursosId, cenario.VersaoDoPrazoId,
            RecursoContraAClassificacaoDoPsr.Fim, SentidoDoMotivo.Favoravel);
        await ConferirAusenteAntesDoDefinitivoAsync(cenario, antes);

        await PublicarDefinitivoAsync(cenario, julgamento);

        ConferirDecisao(await ObterDaDonaAsync(cenario), antes, motivo);
        await ConferirDecisaoSemVotacaoAsync(cenario, julgamento);
    }

    private static async Task ConferirAusenteAntesDoDefinitivoAsync(CenarioDoRecursoPeloEndpoint cenario, JsonElement antes)
    {
        JsonElement decidido = await ObterDaDonaAsync(cenario);
        decidido.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        decidido.GetRawText().Should().Be(antes.GetRawText());
    }

    private static async Task ConferirDecisaoSemVotacaoAsync(CenarioDoRecursoPeloEndpoint cenario, JulgamentoDeRecurso julgamento)
    {
        Guid? votacao = await cenario.NoBancoAsync(banco => banco.Set<DecisaoDeRecurso>().AsNoTracking()
            .Where(decisao => decisao.JulgamentoId == julgamento.Id).Select(static decisao => decisao.VotacaoId).SingleAsync());
        votacao.Should().BeNull();
    }

    private static async Task ApresentarAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        using HttpResponseMessage recibo = await cenario.ApresentarAsync(RecursoContraAClassificacaoDoPsr.Pedido());
        await CenarioDoRecursoPeloEndpoint.LerAsync(recibo, HttpStatusCode.Created);
    }

    private static async Task<JulgamentoDeRecurso> EsperarJulgamentoAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        await EsperaPorCondicao.AguardarAsync(
            async _ => await JulgamentoAbertoAsync(cenario) is not null, TimeSpan.FromSeconds(30),
            () => Task.FromResult("O consumidor não abriu o julgamento do recurso recebido."));
        return (await JulgamentoAbertoAsync(cenario))!;
    }

    private static Task<JulgamentoDeRecurso?> JulgamentoAbertoAsync(CenarioDoRecursoPeloEndpoint cenario) =>
        cenario.NoBancoAsync(banco => banco.JulgamentosDeRecurso.AsNoTracking()
            .Include(static julgamento => julgamento.Encaminhamentos)
            .SingleOrDefaultAsync(julgamento => julgamento.ProcessoSeletivoId == cenario.ProcessoId));

    private static async Task DecidirAsync(CenarioDoRecursoPeloEndpoint cenario, JulgamentoDeRecurso julgamento) =>
        await cenario.NoBancoAsync(async banco =>
        {
            await RecursoEncaminhadoNoBanco.DecidirAsync(banco, julgamento);
            return true;
        });

    private static async Task<JsonElement> ObterDaDonaAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        using HttpResponseMessage resposta = await cenario.ObterAsync();
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);
    }

    private static async Task<JsonElement> ObterComoOutraPessoaAsync(CenarioDoRecursoPeloEndpoint cenario)
    {
        using HttpResponseMessage resposta = await cenario.ObterComoOutraPessoaAsync();
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.NotFound);
    }

    private static async Task PublicarDefinitivoAsync(CenarioDoRecursoPeloEndpoint cenario, JulgamentoDeRecurso julgamento)
    {
        Guid ato = Guid.CreateVersion7();
        Guid fase = Guid.CreateVersion7();
        string sql = $"""
            INSERT INTO selecao.atos_do_processo
                (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
                 identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
                 documento_principal_id, created_at, item_do_edital, ciclo_do_item)
            SELECT '{ato}', '{julgamento.ProcessoSeletivoId}', 'RESULTADO', 'Resultado', 'Responsável', current_date,
                '2030-01-10T21:00:00Z', 'uni', 'processo', id, '2030-01-10T21:00:00Z', 'fase:{fase}|RESULTADO|DEFINITIVO', 1
            FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = '{julgamento.ProcessoSeletivoId}' LIMIT 1;
            INSERT INTO selecao.julgamentos_do_definitivo (id, ato_id, processo_seletivo_id, chamada_id, inscricao_id, julgamento_id)
            VALUES ('{Guid.CreateVersion7()}', '{ato}', '{julgamento.ProcessoSeletivoId}', NULL, '{julgamento.InscricaoId}', '{julgamento.Id}');
            """;
        await cenario.NoBancoAsync(async banco => await banco.Database.ExecuteSqlRawAsync(sql));
    }

    private static void ConferirDecisao(JsonElement recurso, JsonElement antes, MotivoDeDecisao motivo)
    {
        JsonElement lista = recurso.GetProperty("decisoesPublicadas");
        lista.GetArrayLength().Should().Be(1);
        JsonElement decisao = lista[0];
        decisao.GetProperty("decisao").GetRawText().Should().Be(antes.GetProperty("decisoes")[0].GetRawText());
        decisao.GetProperty("resultado").GetProperty("codigo").GetString().Should().Be("DEFERIDO");
        decisao.GetProperty("resultado").GetProperty("rotulo").GetString().Should().Be("Deferido");
        decisao.GetProperty("motivo").GetProperty("codigo").GetString().Should().Be(motivo.Codigo.Valor);
        decisao.GetProperty("motivo").GetProperty("descricao").GetString().Should().Be(motivo.Descricao);
        decisao.GetProperty("justificativa").GetString().Should().Be(DecisaoLegivelDeTeste.Justificativa);
        decisao.GetProperty("banca").GetProperty("codigo").GetString().Should().Be("BANCA_ANALISE_RECURSOS");
        decisao.GetProperty("banca").GetProperty("nome").GetString().Should().Be("Banca de análise de recursos");
        decisao.GetProperty("unidadeResponsavel").GetString().Should().Be("Centro de Processos Seletivos");
        decisao.GetProperty("publicadaEm").GetDateTimeOffset().Should().Be(PublicadaEm);
    }

    private static async Task GravarDecisaoAsync(CenarioDoRecursoPeloEndpoint cenario, RecursoApresentado recurso)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, RecursoContraAClassificacaoDoPsr.Fim);
        julgamento.Receber(recurso.Decisoes[0]);
        julgamento.Encaminhar(cenario.BancaDeRecursosId, cenario.VersaoDoPrazoId, RecursoContraAClassificacaoDoPsr.Fim)
            .IsSuccess.Should().BeTrue();
        await cenario.NoBancoAsync(async banco =>
        {
            banco.Add(julgamento);
            await banco.SaveChangesAsync();
            await RecursoEncaminhadoNoBanco.DecidirAsync(banco, julgamento);
            return true;
        });
    }

    private static Dictionary<string, string> CamposDaRecusa(JsonElement problema) => problema.EnumerateObject()
        .Where(static campo => campo.Name is not ("instance" or "traceId"))
        .ToDictionary(static campo => campo.Name, static campo => campo.Value.GetRawText(), StringComparer.Ordinal);

    private static async Task<Dictionary<string, string>> RespostasDasRotasAsync(DocumentosDoRecursoPeloEndpoint documentos, Guid arquivo)
    {
        // Status e corpo de cada rota. O ETag é cabeçalho e não muda porque a versão do recurso não muda;
        // a hora da leitura é fixada pelo relógio do cenário, então também não muda.
        CenarioDoRecursoPeloEndpoint cenario = documentos.Cenario;
        return new(StringComparer.Ordinal)
        {
            ["lista"] = await CapturarAsync(cenario.ListarAsync()),
            ["formulario"] = await CapturarAsync(cenario.ObterFormularioAsync()),
            ["recurso"] = await CapturarAsync(cenario.ObterAsync()),
            ["versoes"] = await CapturarAsync(cenario.ListarVersoesAsync()),
            ["comprovante"] = await CapturarAsync(cenario.ObterComprovanteAsync(1)),
            ["documento"] = await CapturarAcessoAsync(documentos.AbrirAsync(arquivo)),
        };
    }

    private static async Task<string> CapturarAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return $"{(int)resposta.StatusCode}|{corpo}";
    }

    // A URL pré-assinada muda com o relógio do armazenamento; o caminho do arquivo e a validade não.
    private static async Task<string> CapturarAcessoAsync(Task<HttpResponseMessage> envio)
    {
        using HttpResponseMessage resposta = await envio;
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        JsonElement acesso = JsonDocument.Parse(corpo).RootElement.Clone();
        return $"{(int)resposta.StatusCode}|{new Uri(acesso.GetProperty("url").GetString()!).AbsolutePath}|"
            + $"{acesso.GetProperty("expiraEm").GetDateTimeOffset():O}";
    }
}
