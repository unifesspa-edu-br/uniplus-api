namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>Uma pessoa que consulta os cadastros da banca pela API, com a permissão e a designação que o teste lhe dá.</summary>
internal sealed class LeituraPelaRotaDeTeste(CascadingFixture fixture, AssuncaoPelaRotaDeTeste pessoa) : IAsyncDisposable
{
    internal const string Lista = "avaliacoes";
    internal const string Resumo = "resumo-das-avaliacoes";
    internal const string Designacoes = "designacoes-em-exercicio";

    internal AssuncaoPelaRotaDeTeste Pessoa => pessoa;
    internal CenarioDeCadastrosDaBanca Cenario => pessoa.Cenario;

    internal static async Task<LeituraPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR") =>
        new(fixture, await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, limite, forma));

    /// <summary>A mesma consulta na banca que decide por votação.</summary>
    internal static async Task<LeituraPelaRotaDeTeste> CriarComVotacaoAsync(CascadingFixture fixture) => new(fixture,
        new AssuncaoPelaRotaDeTeste(fixture, await CenarioDeCadastrosDaBanca.CriarComVotacaoAsync(() => AssuncaoPelaRotaDeTeste.CriarContexto(fixture))));

    /// <summary>A mesma pessoa, diante das rotas da banca do outro cenário.</summary>
    internal LeituraPelaRotaDeTeste NaBancaDe(CenarioDeCadastrosDaBanca outro) =>
        new(fixture, new AssuncaoPelaRotaDeTeste(fixture, outro, pessoa.Conta));

    /// <summary>A pessoa como integrante, que só avalia, ou na função informada, com as permissões da análise.</summary>
    internal async Task<DesignacaoNaBanca> HabilitarAsync(FuncaoNaBanca funcao = FuncaoNaBanca.Integrante)
    {
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo,
            PermissaoSelecao.AvaliacoesConsultar.Codigo);
        return await pessoa.DesignarAsync(funcao);
    }

    internal Task<DesignacaoNaBanca> DesignarOutraAsync(string? nome = null) =>
        Cenario.DesignarAsync(new PessoaDaBanca("emissor-de-outra", $"outra.ficticia.{Guid.NewGuid():N}", nome));

    /// <summary>A mesma pessoa envia uma inscrição no processo.</summary>
    internal async Task InscreverPessoaAsync()
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(Cenario.ProcessoId, DateTimeOffset.UtcNow);
        inscricao.EmissorToken = TestAuthHandler.DefaultIssuer;
        inscricao.ContaId = pessoa.Conta;
        Cenario.Designacoes.Contexto.Add(inscricao);
        await Cenario.Designacoes.Contexto.SaveChangesAsync();
    }

    internal static string Cadastro(Guid cadastro) => $"{Lista}/{cadastro}";

    internal static string RotaDe(Guid processo, Guid fase, Guid etapa, Guid banca, string caminho) =>
        $"/api/selecao/processos-seletivos/{processo}/fases/{fase}/etapas/{etapa}/bancas/{banca}/{caminho}";

    internal string Rota(string caminho) =>
        RotaDe(Cenario.ProcessoId, Cenario.Banca.FaseId, Cenario.Banca.EtapaId!.Value, Cenario.Banca.BancaId, caminho);

    internal Task<HttpResponseMessage> ObterAsync(string caminho) => EnviarAsync(Rota(caminho));

    internal async Task<HttpResponseMessage> EnviarAsync(string rota, bool autenticada = true)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        if (autenticada)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa.Conta);
        }

        return await cliente.SendAsync(pedido);
    }

    /// <summary>O corpo da resposta, depois de conferir que ela é 200, do tipo informado e não se guarda.</summary>
    internal async Task<JsonElement> CorpoAsync(string caminho, string tipo)
    {
        using HttpResponseMessage resposta = await ObterAsync(caminho);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be($"application/vnd.uniplus.{tipo}.v1+json");
        return await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
    }

    internal static string[] Campos(JsonElement objeto) => [.. objeto.EnumerateObject().Select(static campo => campo.Name)];

    public ValueTask DisposeAsync() => pessoa.DisposeAsync();
}
