namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DevolucaoPelaRotaDeTeste;
using static PreAnalisePelaRotaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>
/// A devolução da pré-análise concluída pela presidência ou pela vice-presidência da banca que decide (UNI-REQ-0645 e 0647). Pessoas
/// fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DevolucaoDaPreAnaliseEndpointTests(CascadingFixture fixture)
{
    private const string NaoConcluida = "uniplus.selecao.pre_analise.nao_concluida";
    private const string ItemDaLista = "Documento legível";

    [Fact]
    public async Task Devolver_PreAnaliseConcluida_RespondeADevolucaoEPassaAImpedirOutra()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Devolver_PreAnaliseConcluida_RespondeADevolucaoEPassaAImpedirOutra));
        JsonElement antes = await caso.ConsultarAsync();

        using HttpResponseMessage devolvida = await caso.DevolverAsync(antes.GetProperty("eTag").GetString());

        JsonElement corpo = await devolvida.Content.ReadFromJsonAsync<JsonElement>();
        devolvida.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        devolvida.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.devolucao-da-pre-analise.v1+json");
        LeituraPelaRotaDeTeste.Campos(corpo).Should().Equal("preAnaliseId", "registradoEm");
        ConferirAntes(antes, caso.PreAnalise);
        ConferirDepois(await caso.ConsultarAsync(), devolvida.Headers.ETag!.Tag);
    }

    [Fact]
    public async Task Consultar_DepoisDaDevolucao_EntregaORascunhoComAListaEAJustificativaAQuemPreAnalisou()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture,
            nameof(Consultar_DepoisDaDevolucao_EntregaORascunhoComAListaEAJustificativaAQuemPreAnalisou),
            new(Concluir: ConcluirComAListaAsync));

        await caso.DevolverAceitaAsync();

        JsonElement aberto = (await LerCadastroAsync(caso.Caso)).Corpo;
        aberto.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        aberto.GetProperty("ultimaDevolucao").GetProperty("justificativa").GetString().Should().Be(Justificativa);
        aberto.TryGetProperty("rascunhoDaConferencia", out JsonElement rascunho).Should().BeTrue();
        rascunho.GetProperty("versaoDasMarcacoes").GetString().Should().NotBeNullOrEmpty();
        aberto.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => (item.GetProperty("texto").GetString(), item.GetProperty("resposta").GetString()))
            .Should().Equal((ItemDaLista, "ATENDIDO"));
    }

    [Fact]
    public async Task Devolver_ConclusaoComPedidoEParecer_ContinuaGuardadaEReservaOCadastroDaAnalise()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture,
            nameof(Devolver_ConclusaoComPedidoEParecer_ContinuaGuardadaEReservaOCadastroDaAnalise), new(Concluir: ConcluirComParecerAsync));
        string[] antes = await RegistrosDaConclusaoAsync(caso);

        await caso.DevolverAceitaAsync();

        antes.Should().HaveCount(3);
        (await RegistrosDaConclusaoAsync(caso)).Should().BeEquivalentTo(antes);
        (await QuemConcluiuAsync(caso)).Should().ContainSingle().Which.ContaId.Should().Be(caso.Caso.Avaliadora.Conta);
    }

    [Fact]
    public async Task Reenviar_ComNao_RecusaDaDevolucaoAteANovaConclusao()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Reenviar_ComNao_RecusaDaDevolucaoAteANovaConclusao), new(PermiteEnviarEmAnalise: false));
        (await caso.ConsultarAsync()).GetProperty("formularios").EnumerateArray().Single()
            .GetProperty("novoEnvioBloqueadoSeDevolvida").GetBoolean().Should().BeTrue();

        await caso.DevolverAceitaAsync();

        using (HttpResponseMessage recusado = await EnviarPelaCandidataAsync(caso.Caso))
        {
            recusado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            (await recusado.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise");
        }

        await ConcluirAsync(caso.Caso);
        using HttpResponseMessage aceito = await EnviarPelaCandidataAsync(caso.Caso);
        aceito.StatusCode.Should().Be(HttpStatusCode.OK, await aceito.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    [InlineData(FuncaoNaBanca.Integrante)]
    public async Task Devolver_PelaFuncaoNaBancaDeAnalise_SoAceitaQuemConduz(FuncaoNaBanca funcao)
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, $"{nameof(Devolver_PelaFuncaoNaBancaDeAnalise_SoAceitaQuemConduz)}_{funcao}");
        await using AssuncaoPelaRotaDeTeste outra = await HabilitarNaAnaliseAsync(fixture, caso.Caso, funcao);
        string etag = await caso.ETagAsync();

        using HttpResponseMessage resposta = await caso.DevolverAsync(etag, outra);

        resposta.StatusCode.Should().Be(funcao == FuncaoNaBanca.Integrante ? HttpStatusCode.NotFound : HttpStatusCode.Created,
            await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Consultar_PelaPresidenciaDeOutraBanca_RespondeComoProcessoInexistenteNasDuasRotas()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Consultar_PelaPresidenciaDeOutraBanca_RespondeComoProcessoInexistenteNasDuasRotas));
        string etag = await caso.ETagAsync();
        await using AssuncaoPelaRotaDeTeste daPreAnalise = new(fixture, caso.Caso.Avaliadora.Cenario);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, daPreAnalise.Conta,
            UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.AvaliacoesConduzir.Codigo);
        await daPreAnalise.DesignarAsync(FuncaoNaBanca.Presidencia);
        // A rota é a da banca de análise, em que esta pessoa não tem função.
        await using AssuncaoPelaRotaDeTeste naRota = new(fixture, caso.Presidencia.Cenario, daPreAnalise.Conta);

        using HttpResponseMessage consulta = await caso.PedirAsync(new(HttpMethod.Get, ""), naRota);
        using HttpResponseMessage devolucao = await caso.DevolverAsync(etag, naRota);

        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound, await consulta.Content.ReadAsStringAsync());
        devolucao.StatusCode.Should().Be(HttpStatusCode.NotFound, await devolucao.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Devolver_PreAnaliseDeOutraConvocacaoOuDeBancaNaoLigada_NaoEncontra()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Devolver_PreAnaliseDeOutraConvocacaoOuDeBancaNaoLigada_NaoEncontra));
        Guid deOutraConvocacao = await caso.Caso.Avaliadora.Cenario.NovoCadastroComAsync(caso.Caso.Designacao);
        string etag = await caso.ETagAsync();

        foreach (Guid alheia in (Guid[])[deOutraConvocacao, caso.DaAnalise, Guid.CreateVersion7()])
        {
            using HttpResponseMessage resposta = await caso.DevolverAsync(etag, preAnalise: alheia);
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
            (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.avaliacao.nao_encontrada");
        }
    }

    // O corpo inteiro: fora dos identificadores, das recusas e dos formulários, nada do que a pré-análise viu ou pediu.
    [Fact]
    public async Task Consultar_PreAnaliseConcluida_TrazSoOsCamposDoContrato()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Consultar_PreAnaliseConcluida_TrazSoOsCamposDoContrato), new(Concluir: ConcluirComParecerAsync));

        JsonElement item = await caso.ConsultarAsync();

        LeituraPelaRotaDeTeste.Campos(item).Should().BeEquivalentTo(
            "preAnaliseId", "bancaNome", "eTag", "podeDevolver", "impedimentosDaDevolucao", "situacao", "concluidaEm", "formularios");
        // O título só vem quando o edital o declara.
        LeituraPelaRotaDeTeste.Campos(item.GetProperty("formularios")[0]).Where(static campo => campo != "titulo").Should()
            .BeEquivalentTo("formularioCodigo", "fimDoPrazo", "prazoEncerrado", "novoEnvioBloqueadoSeDevolvida");
    }

    private static void ConferirAntes(JsonElement item, Guid preAnalise)
    {
        item.GetProperty("preAnaliseId").GetGuid().Should().Be(preAnalise);
        item.GetProperty("bancaNome").GetString().Should().Be("Banca de pré-análise documental 1");
        item.GetProperty("situacao").GetString().Should().Be("CONCLUIDA");
        item.GetProperty("podeDevolver").GetBoolean().Should().BeTrue();
        item.GetProperty("impedimentosDaDevolucao").GetArrayLength().Should().Be(0);
    }

    private static void ConferirDepois(JsonElement item, string etagDaDevolucao)
    {
        item.GetProperty("eTag").GetString().Should().Be(etagDaDevolucao);
        item.TryGetProperty("situacao", out _).Should().BeFalse();
        item.TryGetProperty("concluidaEm", out _).Should().BeFalse();
        item.GetProperty("impedimentosDaDevolucao").EnumerateArray()
            .Select(static impedimento => impedimento.GetProperty("codigo").GetString()).Should().Equal(NaoConcluida);
    }

    private static async Task<HttpResponseMessage> EnviarPelaCandidataAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        await caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, new { },
            await ETagAsync(caso.Candidata, caso.ConvocacaoId));

    // A unidade escolhe a lista antes de a pessoa conferir: as marcações passam a ser dos itens dela.
    private static async Task ConcluirComAListaAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        await caso.Candidata.ConsultarAsync(async banco =>
        {
            ListaDeConferenciaCopiada lista = new(Guid.CreateVersion7(), "LISTA_DE_TESTE", "Lista fictícia",
                [new ItemDaListaCopiado(ChaveLocal.Criar("legivel").Value!, ItemDaLista)]);
            banco.Add(EscolhaDaListaDeConferencia.Registrar(caso.Candidata.Processo.Id, caso.Avaliadora.Cenario.Banca.BancaId, null,
                lista, new PessoaDaBanca("emissor-de-teste", "quem.escolhe.a.lista"), DateTimeOffset.UtcNow));
            return await banco.SaveChangesAsync();
        });
        await ConcluirComPedidoAsync(caso);
    }

    private static async Task ConcluirComParecerAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        object pedido = await PrepararAsync(caso);
        Guid motivo = await IncluirMotivoAsync(caso);
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        using HttpResponseMessage concluida = await PreAnalisePelaRotaDeTeste.PedirAsync(caso, HttpMethod.Post, "/conclusoes",
            Conclusao(aberto, [pedido], new { motivoId = motivo, texto = "Parecer fictício." }), etag);
        JsonElement corpo = await concluida.Content.ReadFromJsonAsync<JsonElement>();
        concluida.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        caso.Candidata.IrPara(corpo.GetProperty("registradoEm").GetDateTimeOffset().AddMinutes(1));
    }

    // As linhas inteiras da conclusão, dos pedidos e dos itens pedidos, com o conteúdo cifrado, como estão no banco.
    private static Task<string[]> RegistrosDaConclusaoAsync(DevolucaoPelaRotaDeTeste caso) =>
        caso.Caso.Candidata.ConsultarAsync(banco => banco.Database.SqlQuery<string>($"""
            SELECT to_jsonb(conclusao)::text AS "Value" FROM selecao.conclusoes_da_pre_analise conclusao
            WHERE conclusao.avaliacao_id = {caso.PreAnalise}
            UNION ALL
            SELECT to_jsonb(pedido)::text FROM selecao.pedidos_de_reenvio pedido
            JOIN selecao.conclusoes_da_pre_analise conclusao ON conclusao.id = pedido.conclusao_id
            WHERE conclusao.avaliacao_id = {caso.PreAnalise}
            UNION ALL
            SELECT to_jsonb(item)::text FROM selecao.itens_do_pedido_de_reenvio item
            JOIN selecao.pedidos_de_reenvio pedido ON pedido.id = item.pedido_id
            JOIN selecao.conclusoes_da_pre_analise conclusao ON conclusao.id = pedido.conclusao_id
            WHERE conclusao.avaliacao_id = {caso.PreAnalise}
            """).ToArrayAsync());

    // De quem a reserva do cadastro da análise sai: de quem concluiu a pré-análise, devolvida ou não.
    private static Task<IReadOnlyList<QuemConcluiuAPreAnalise>> QuemConcluiuAsync(DevolucaoPelaRotaDeTeste caso) =>
        caso.Caso.Candidata.ConsultarAsync(banco => new CadastrosDaBancaReader(banco).ListarQuemConcluiuAPreAnaliseAsync(
            [caso.Caso.ConvocacaoId], [caso.Caso.Avaliadora.Cenario.Banca.BancaId], CancellationToken.None));
}
