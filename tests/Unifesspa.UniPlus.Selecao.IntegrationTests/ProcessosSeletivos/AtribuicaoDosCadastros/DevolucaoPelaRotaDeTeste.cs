namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static PreAnalisePelaRotaDeTeste;

/// <summary>O que o teste muda no preparo. Sem informar, a pré-análise é concluída com um pedido de reenvio.</summary>
internal sealed record PreparoDaDevolucaoDeTeste(bool? PermiteEnviarEmAnalise = null, Action<ProcessoSeletivo>? Ajustar = null,
    Func<ConvocadaNaPreAnaliseDeTeste, Task>? Concluir = null);

/// <summary>Um pedido à rota das pré-análises; o sufixo vem depois dela.</summary>
internal sealed record RequisicaoDeTeste(HttpMethod Metodo, string Sufixo, object? Corpo = null, string? ETag = null);

/// <summary>
/// A pré-análise concluída com um pedido de reenvio, o cadastro da mesma convocação na banca que decide e quem a conduz, que consulta e
/// devolve pelas rotas. Pessoas fictícias.
/// </summary>
internal sealed record DevolucaoPelaRotaDeTeste(
    ConvocadaNaPreAnaliseDeTeste Caso, AssuncaoPelaRotaDeTeste Presidencia, Guid DaAnalise) : IAsyncDisposable
{
    internal const string Justificativa = "O pedido de reenvio precisa ser revisto.";

    internal Guid PreAnalise => Caso.Convocado.Cadastro;

    internal static async Task<DevolucaoPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, string nomeDoProcesso, PreparoDaDevolucaoDeTeste? preparo = null)
    {
        ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nomeDoProcesso, preparo?.PermiteEnviarEmAnalise, BancaDeAnalise(), preparo?.Ajustar);
        await (preparo?.Concluir ?? ConcluirComPedidoAsync)(caso);
        AssuncaoPelaRotaDeTeste presidencia = await HabilitarNaAnaliseAsync(fixture, caso, FuncaoNaBanca.Presidencia);
        Guid daAnalise = await caso.Avaliadora.Cenario.EncaminharTambemAsync(caso.Convocado.Cadastro, presidencia.Cenario.Banca.BancaId);
        return new(caso, presidencia, daAnalise);
    }

    internal static async Task ConcluirComPedidoAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        object pedido = await PrepararAsync(caso);
        caso.Candidata.IrPara((await ConcluirAsync(caso, pedido)).AddMinutes(1));
    }

    /// <summary>Uma pessoa na função informada da banca que decide, com a permissão de conduzir na unidade da fase.</summary>
    internal static async Task<AssuncaoPelaRotaDeTeste> HabilitarNaAnaliseAsync(
        CascadingFixture fixture, ConvocadaNaPreAnaliseDeTeste caso, FuncaoNaBanca funcao)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = caso.Avaliadora.Cenario.Designacoes;
        VinculosDaBanca banca = await designacoes.BancaDaEtapaAsync();
        Guid fase = caso.Candidata.Processo.CronogramaFases
            .Single(static f => f.Chave.Valor == ProcessoComHabilitacaoDeTeste.FaseDaChamada).Id;
        AssuncaoPelaRotaDeTeste pessoa = new(
            fixture, new CenarioDeCadastrosDaBanca(designacoes, VinculosDaBanca.From(fase, banca.BancaId, banca.EtapaId).Value!));
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, pessoa.Conta, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.AvaliacoesConduzir.Codigo);
        await pessoa.DesignarAsync(funcao);
        return pessoa;
    }

    /// <summary>A consulta das pré-análises, que traz só a da convocação.</summary>
    internal async Task<JsonElement> ConsultarAsync(AssuncaoPelaRotaDeTeste? pessoa = null)
    {
        using HttpResponseMessage lida = await PedirAsync(new(HttpMethod.Get, ""), pessoa);
        JsonElement corpo = await lida.Content.ReadFromJsonAsync<JsonElement>();
        lida.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        lida.Headers.CacheControl!.NoStore.Should().BeTrue();
        return corpo.EnumerateArray().Single();
    }

    internal async Task<string> ETagAsync() => (await ConsultarAsync()).GetProperty("eTag").GetString()!;

    internal Task<HttpResponseMessage> DevolverAsync(string? etag, AssuncaoPelaRotaDeTeste? pessoa = null,
        WebApplicationFactory<HostAssemblyMarker>? host = null, Guid? preAnalise = null) =>
        PedirAsync(new(HttpMethod.Post, $"/{preAnalise ?? PreAnalise}/devolucoes", new { justificativa = Justificativa }, etag), pessoa, host);

    internal async Task DevolverAceitaAsync()
    {
        using HttpResponseMessage devolvida = await DevolverAsync(await ETagAsync());
        devolvida.StatusCode.Should().Be(HttpStatusCode.Created, await devolvida.Content.ReadAsStringAsync());
    }

    // No host da candidata, cujo relógio está dentro do prazo de envio, quando o teste não informa outro.
    internal async Task<HttpResponseMessage> PedirAsync(RequisicaoDeTeste requisicao,
        AssuncaoPelaRotaDeTeste? pessoa = null, WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        AssuncaoPelaRotaDeTeste quem = pessoa ?? Presidencia;
        string rota = quem.Rota(DaAnalise)[..^"/assuncao".Length] + "/pre-analises" + requisicao.Sufixo;
        using HttpClient cliente = (host ?? Caso.Candidata.Host).CreateClient();
        using HttpRequestMessage pedido = new(requisicao.Metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, quem.Conta);
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, requisicao.Corpo, requisicao.ETag, requisicao.Metodo, chave: null);
        return await cliente.SendAsync(pedido);
    }

    public async ValueTask DisposeAsync()
    {
        await Presidencia.DisposeAsync();
        await Caso.DisposeAsync();
    }
}
