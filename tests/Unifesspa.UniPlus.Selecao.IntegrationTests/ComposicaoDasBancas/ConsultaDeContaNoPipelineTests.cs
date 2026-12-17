namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// As duas rotas da consulta de conta no servidor real, da autenticação ao registro de acesso: o que cada recusa devolve, o que
/// o servidor lê do corpo e o que fica registrado. O provedor de identidade, o contador de consultas e o registro de acesso são
/// simulados; o contador no banco tem as próprias provas.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConsultaDeContaNoPipelineTests(CascadingFixture fixture)
{
    private const string CodigoDoCorpoAcimaDoLimite = "uniplus.requisicao.corpo_acima_do_limite";
    private const string CodigoDoRegistroNaoGravado = "uniplus.autorizacao.registro_de_acesso.falha_ao_gravar";

    public static TheoryData<string> Rotas => new() { "fase", "etapa" };

    public static TheoryData<string, bool> RotasComEMSemLogin => new()
    {
        { "fase", true }, { "fase", false }, { "etapa", true }, { "etapa", false },
    };

    [Theory(DisplayName = "Sem permissão na banca, a resposta é 404 e o servidor não lê nenhum byte do corpo")]
    [MemberData(nameof(Rotas))]
    public async Task SemPermissao_Responde404SemLerOCorpo(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();

        using HttpResponseMessage resposta = await host.ConsultarAsync(rota, conta, ConsultaDeContaNoHost.Json(ConsultaDeContaNoHost.CorpoDoPedido));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ConferirCorpoNaoLido(host);
        ConferirBuscaNaoExecutada(host, conta, permitido: false);
    }

    [Theory(DisplayName = "Sem permissão, o corpo acima do limite e sem tamanho declarado também recebe 404, sem leitura")]
    [MemberData(nameof(Rotas))]
    public async Task SemPermissao_CorpoGrandeSemTamanhoDeclarado_Responde404SemLerOCorpo(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();

        using HttpResponseMessage resposta = await host.ConsultarAsync(
            rota, conta, ConsultaDeContaNoHost.JsonSemTamanhoDeclarado(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes * 4));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ConferirCorpoNaoLido(host);
        ConferirBuscaNaoExecutada(host, conta, permitido: false);
    }

    [Theory(DisplayName = "Corpo com tamanho declarado acima de 1024 bytes recebe 413 antes da autenticação, com ou sem login")]
    [MemberData(nameof(RotasComEMSemLogin))]
    public async Task CorpoComTamanhoDeclaradoAcimaDoLimite_Responde413AntesDaAutenticacao(string rota, bool comLogin)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(
            rota, comLogin ? conta : null, ConsultaDeContaNoHost.JsonComTamanho(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes + 1));

        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await ConsultaDeContaNoHost.CodigoDoProblemaAsync(resposta)).Should().Be(CodigoDoCorpoAcimaDoLimite);
        ConferirCorpoNaoLido(host);
        ConferirNenhumaEtapaDaConsulta(host);
    }

    [Theory(DisplayName = "Corpo acima de 1024 bytes sem tamanho declarado: com permissão, o 413 sai durante a leitura e a busca fica não executada")]
    [MemberData(nameof(Rotas))]
    public async Task CorpoSemTamanhoDeclaradoAcimaDoLimite_ComPermissao_Responde413NaLeitura(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(
            rota, conta, ConsultaDeContaNoHost.JsonSemTamanhoDeclarado(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes * 4));

        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await ConsultaDeContaNoHost.CodigoDoProblemaAsync(resposta)).Should().Be(CodigoDoCorpoAcimaDoLimite);
        host.Corpo.BytesEntregues.Should().Be(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes + 1);
        ConferirBuscaNaoExecutada(host, conta, permitido: true);
    }

    [Theory(DisplayName = "Corpo de exatamente 1024 bytes sem tamanho declarado é lido por inteiro e a consulta segue")]
    [MemberData(nameof(Rotas))]
    public async Task CorpoNoLimiteExato_SemTamanhoDeclarado_Segue(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(
            rota, conta, ConsultaDeContaNoHost.JsonSemTamanhoDeclarado(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        host.Corpo.BytesEntregues.Should().Be(ConsultaDeContaNoHost.LimiteDoCorpoEmBytes);
        host.Contas.CpfsConsultados.Should().Equal(ConsultaDeContaNoHost.CpfFicticio);
    }

    [Theory(DisplayName = "Com permissão, a resposta 200 não é guardada em cache e a busca deixa o início e o desfecho registrados")]
    [MemberData(nameof(Rotas))]
    public async Task ComPermissao_Responde200SemCacheERegistraInicioEDesfecho(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(rota, conta, ConsultaDeContaNoHost.Json(ConsultaDeContaNoHost.CorpoDoPedido));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        host.Corpo.BytesEntregues.Should().Be(ConsultaDeContaNoHost.CorpoDoPedido.Length);
        host.Limite.Reservas.Should().Be(1);
        host.Contas.CpfsConsultados.Should().Equal(ConsultaDeContaNoHost.CpfFicticio);
        ConferirInicioEDesfecho(host, conta, SituacaoDaBuscaDeConta.Encontrada);
    }

    [Theory(DisplayName = "Quando o registro final não grava, a resposta é 503 sem nenhum dado da conta")]
    [MemberData(nameof(Rotas))]
    public async Task FalhaAoGravarORegistroFinal_Responde503SemDadoDaConta(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        host.Registro.FalharNaEntradaFinal = true;
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(rota, conta, ConsultaDeContaNoHost.Json(ConsultaDeContaNoHost.CorpoDoPedido));

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await ConsultaDeContaNoHost.CodigoDoProblemaAsync(resposta)).Should().Be(CodigoDoRegistroNaoGravado);
        await ConferirSemDadoDaContaAsync(resposta, host);
        host.Registro.DaConta(conta).Select(r => r.ConsultaDeConta!.Momento).Should().Equal(MomentoDaConsultaDeConta.Inicio);
    }

    [Theory(DisplayName = "Limite de consultas atingido: 429 com Retry-After em segundos inteiros, sem cache e sem chamar o provedor")]
    [MemberData(nameof(Rotas))]
    public async Task LimiteAtingido_Responde429ComRetryAfter(string rota)
    {
        await using ConsultaDeContaNoHost host = await ConsultaDeContaNoHost.CriarAsync(fixture);
        host.Limite.Resultado = new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90.2));
        string conta = NovaConta();
        await host.ConcederPermissaoDeDesignarAsync(conta);

        using HttpResponseMessage resposta = await host.ConsultarAsync(rota, conta, ConsultaDeContaNoHost.Json(ConsultaDeContaNoHost.CorpoDoPedido));

        resposta.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        resposta.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(91));
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        host.Contas.CpfsConsultados.Should().BeEmpty();
        ConferirBuscaNaoExecutada(host, conta, permitido: true, reservas: 1);
    }

    private static string NovaConta() => $"consulta-{Guid.NewGuid():N}";

    private static void ConferirCorpoNaoLido(ConsultaDeContaNoHost host)
    {
        host.Corpo.LeiturasFeitas.Should().Be(0);
        host.Corpo.BytesEntregues.Should().Be(0);
    }

    private static void ConferirNenhumaEtapaDaConsulta(ConsultaDeContaNoHost host)
    {
        host.Registro.Registrados.Should().BeEmpty();
        host.Limite.Reservas.Should().Be(0);
        host.Contas.CpfsConsultados.Should().BeEmpty();
    }

    private static void ConferirBuscaNaoExecutada(ConsultaDeContaNoHost host, string conta, bool permitido, int reservas = 0)
    {
        RegistroDecisaoAcesso registro = host.Registro.DaConta(conta).Should().ContainSingle().Subject;
        registro.ConsultaDeConta!.Momento.Should().Be(MomentoDaConsultaDeConta.Final);
        registro.ConsultaDeConta.Situacao.Should().Be(SituacaoDaBuscaDeConta.BuscaNaoExecutada);
        registro.Permitido.Should().Be(permitido);
        host.Limite.Reservas.Should().Be(reservas);
        host.Contas.CpfsConsultados.Should().BeEmpty();
    }

    private static void ConferirInicioEDesfecho(ConsultaDeContaNoHost host, string conta, SituacaoDaBuscaDeConta situacao)
    {
        IReadOnlyList<RegistroDecisaoAcesso> registros = host.Registro.DaConta(conta);
        registros.Select(r => r.ConsultaDeConta!.Momento).Should().Equal(MomentoDaConsultaDeConta.Inicio, MomentoDaConsultaDeConta.Final);
        registros[1].ConsultaDeConta!.Situacao.Should().Be(situacao);
        registros.Should().OnlyContain(r => r.Permitido);
    }

    private static async Task ConferirSemDadoDaContaAsync(HttpResponseMessage resposta, ConsultaDeContaNoHost host)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        corpo.Should().NotContain(host.Contas.Conta!.ContaId).And.NotContain(host.Contas.Conta.NomeParaExibicao)
            .And.NotContain(ConsultaDeContaNoHost.CpfFicticio);
    }
}
