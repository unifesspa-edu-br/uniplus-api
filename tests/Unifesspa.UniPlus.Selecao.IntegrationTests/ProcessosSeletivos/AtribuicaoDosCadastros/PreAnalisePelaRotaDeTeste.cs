namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>
/// Os passos da pré-análise pelas rotas: preparar o cadastro, ler, concluir com pedido de reenvio e reabrir. Pessoas fictícias.
/// </summary>
internal static class PreAnalisePelaRotaDeTeste
{
    // A subida aplica os scripts do banco, e depois da conclusão retida esperaria a transação aberta.
    internal static WebApplicationFactory<HostAssemblyMarker> JaNoAr(WebApplicationFactory<HostAssemblyMarker> host)
    {
        _ = host.Services;
        return host;
    }

    /// <summary>A banca que decide, em que cada cadastro fica com uma pessoa.</summary>
    internal static BancaDaEtapa BancaDeAnalise(TipoDeBanca tipo = TipoDeBanca.Entrevista)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_entrevista").Value!,
            TiposDeBancaCopiadosDeTeste.De(tipo, Guid.CreateVersion7()),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "Entrevista").IsSuccess.Should().BeTrue();
        return banca;
    }

    /// <summary>A pessoa designada para a banca que decide, com as permissões de avaliar e de consultar na unidade da fase da chamada.</summary>
    internal static async Task<AssuncaoPelaRotaDeTeste> HabilitarAnalistaAsync(
        CascadingFixture fixture, ConvocadaNaPreAnaliseDeTeste caso, TipoDeBanca tipo = TipoDeBanca.Entrevista)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = caso.Avaliadora.Cenario.Designacoes;
        VinculosDaBanca banca = await designacoes.BancaDaEtapaAsync(tipo);
        Guid fase = caso.Candidata.Processo.CronogramaFases.Single(static f => f.Chave.Valor == ProcessoComHabilitacaoDeTeste.FaseDaChamada).Id;
        AssuncaoPelaRotaDeTeste analista = new(
            fixture, new CenarioDeCadastrosDaBanca(designacoes, VinculosDaBanca.From(fase, banca.BancaId, banca.EtapaId).Value!));
        await analista.ConcederAvaliacaoNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId);
        await analista.ConcederConsultaNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId);
        await analista.DesignarAsync();
        return analista;
    }

    internal static Task<HttpResponseMessage> ReabrirAsync(
        ConvocadaNaPreAnaliseDeTeste caso, string etag, WebApplicationFactory<HostAssemblyMarker> host) =>
        PedirAsync(caso, HttpMethod.Post, "/reaberturas", new { }, etag, (host, Guid.CreateVersion7().ToString("N")));

    internal static async Task<HttpResponseMessage> EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente) =>
        await caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, new { },
            await ETagAsync(caso.Candidata, caso.ConvocacaoId), cliente: cliente);

    // O envio, a assunção e o motivo que o edital oferece; devolve o pedido de reenvio do documento de todos.
    internal static async Task<object> PrepararAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        Guid motivo = await IncluirMotivoAsync(caso);
        await caso.Avaliadora.ConcederConsultaAsync();
        await EnviarAsync(caso);
        using HttpResponseMessage assumido = await caso.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        Guid exigencia = await ExigenciaAsync(caso.Candidata, caso.ConvocacaoId, ProcessoComHabilitacaoDeTeste.DocumentoDeTodos);
        return new { exigenciaId = exigencia, motivoId = motivo, explicacao = "Envie o documento de novo." };
    }

    internal static async Task EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId));

    internal static async Task ReenviarEReabrirAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        (await LerCadastroAsync(caso)).Corpo.GetProperty("preAnalise").GetProperty("podeReabrir").GetBoolean().Should().BeFalse();
        await EnviarAsync(caso);
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        aberto.GetProperty("preAnalise").GetProperty("podeReabrir").GetBoolean().Should().BeTrue();

        using HttpResponseMessage reaberta = await PedirAsync(caso, HttpMethod.Post, "/reaberturas", new { }, etag);

        reaberta.StatusCode.Should().Be(HttpStatusCode.Created, await reaberta.Content.ReadAsStringAsync());
    }

    internal static async Task<DateTimeOffset> ConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso, params object[] pedidos)
    {
        using HttpResponseMessage concluida = await PedirConclusaoAsync(caso, pedidos);
        JsonElement corpo = await concluida.Content.ReadFromJsonAsync<JsonElement>();
        concluida.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        return corpo.GetProperty("registradoEm").GetDateTimeOffset();
    }

    internal static async Task<HttpResponseMessage> PedirConclusaoAsync(ConvocadaNaPreAnaliseDeTeste caso, object[]? pedidos)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        return await PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, pedidos), etag);
    }

    internal static object Conclusao(JsonElement aberto, object[]? pedidos, object? parecerPreliminar = null) => new
    {
        marcacoes = aberto.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => new { chave = item.GetProperty("chave").GetString(), resposta = "ATENDIDO" }).ToArray(),
        pedidos,
        parecerPreliminar,
        versaoDasMarcacoes = aberto.TryGetProperty("rascunhoDaConferencia", out JsonElement rascunho) && rascunho.ValueKind == JsonValueKind.Object
            ? rascunho.GetProperty("versaoDasMarcacoes").GetString()
            : null,
    };

    internal static async Task<(JsonElement Corpo, string ETag)> LerCadastroAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        using HttpResponseMessage lido = await PedirAsync(caso, HttpMethod.Get, "", null, null);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return (corpo, lido.Headers.ETag!.ToString());
    }

    // Os pedidos de quem avalia, no host da candidata, cujo relógio está dentro do prazo de envio.
    internal static async Task<HttpResponseMessage> PedirAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpMethod metodo, string sufixo,
        object? corpo, string? etag, (WebApplicationFactory<HostAssemblyMarker> Host, string Chave)? outro = null)
    {
        string assuncao = caso.Avaliadora.Rota(caso.Convocado.Cadastro);
        using HttpClient cliente = (outro?.Host ?? caso.Candidata.Host).CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(assuncao[..^"/assuncao".Length] + sufixo, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, caso.Avaliadora.Conta);
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, corpo, etag, metodo, outro?.Chave);
        return await cliente.SendAsync(pedido);
    }

    // Sem acento: no JSON, a letra acentuada pode sair como código, e a busca pelo texto não a acharia.
    internal const string DescricaoDoMotivo = "Documento rasurado, motivo de teste.";

    // O motivo desfavorável da análise documental que a pré-análise antecede, incluído no edital já publicado.
    internal static Task<Guid> IncluirMotivoAsync(ConvocadaNaPreAnaliseDeTeste caso, string? codigo = null) => caso.Candidata.ConsultarAsync(async banco =>
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            codigo ?? $"ILEGIVEL_{Guid.NewGuid():N}".ToUpperInvariant(), DescricaoDoMotivo, null, SentidoDoMotivo.Desfavoravel)).Value!;
        banco.Add(motivo);
        await banco.SaveChangesAsync();
        await LigarMotivoAoProcessoAsync(banco, caso.Candidata.Processo, motivo.Id);
        return motivo.Id;
    });

    internal static Task<int> LigarMotivoAoProcessoAsync(UniPlusDbContext banco, ProcessoSeletivo processo, Guid motivoId)
    {
        Guid analise = processo.Etapas.First(static etapa => etapa.EtapaDePreAnaliseChave is not null).Id;
        return banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo
                (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
                 etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {processo.Id}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {analise}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivoId}
            """);
    }
}
