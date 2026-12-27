namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>O que a pessoa escreveu e enviou no recurso, lido pela banca pela API inteira, com o recurso gravado no banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConteudoDoRecursoDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string EscolhaDoAvaliador = "ESCOLHA_DO_AVALIADOR";

    [Fact(DisplayName = "A pessoa designada lê a última versão do recurso, sem CPF, sem guardar a resposta, com a inscrição registrada")]
    public async Task Conteudo_PessoaDesignada_LeERegistra()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarSobreOResultadoDoItemAsync(
            fixture.Factory.Services, cenario.Processo, PersonasDeTeste.KevinCarvalho, DateTimeOffset.UtcNow.AddHours(-1),
            cenario.Banca.BancaId);

        using HttpResponseMessage resposta = await cenario.EnviarAsync(HttpMethod.Get, Conteudo(cenario, julgamento.Id), cenario.Integrante);

        await ConferirConteudoAsync(resposta, cenario.Integrante, julgamento);
    }

    private async Task ConferirConteudoAsync(HttpResponseMessage resposta, DesignacaoNaBanca integrante, JulgamentoDeRecurso julgamento)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        (resposta.Headers.CacheControl?.NoStore).Should().BeTrue();
        using JsonDocument consulta = JsonDocument.Parse(corpo);
        JsonElement recurso = consulta.RootElement.GetProperty("recursos").EnumerateArray().Should().ContainSingle().Subject;
        recurso.GetProperty("versao").GetInt32().Should().Be(1);
        recurso.GetProperty("documentos").GetArrayLength().Should().Be(0);
        ConferirPessoa(consulta.RootElement.GetProperty("pessoa"));
        JsonElement contestado = consulta.RootElement.GetProperty("resultadoContestado");
        contestado.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("SEM_CALCULO");
        contestado.TryGetProperty("cursos", out _).Should().BeFalse();
        corpo.Should().NotContain(PersonasDeTeste.KevinCarvalho.Valor);
        Registros(integrante).Should().ContainSingle().Which.InscricaoId.Should().Be(julgamento.InscricaoId);
    }

    private static void ConferirPessoa(JsonElement pessoa)
    {
        pessoa.TryGetProperty("cpf", out _).Should().BeFalse();
        pessoa.TryGetProperty("nomeCivil", out _).Should().BeFalse();
        pessoa.TryGetProperty("nomeSocial", out _).Should().BeFalse();
    }

    [Fact(DisplayName = "Antes do fim do prazo de recurso a consulta é recusada, sem registrar a inscrição")]
    public async Task Conteudo_PrazoEmCurso_Recusa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await SoComAPresidenciaAsync(fixture, DateTimeOffset.UtcNow.AddDays(1));

        await ExigirRecusaAsync(cenario.EnviarAsync(HttpMethod.Get, Conteudo(cenario, cenario.Julgamento.Id), cenario.Presidencia),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.PrazoEmCurso);

        Registros(cenario.Presidencia).Should().BeEmpty();
    }

    [Fact(DisplayName = "Onde uma só pessoa decide, o recurso só abre para quem não conduz a banca depois de assumido")]
    public async Task Conteudo_UmaSoPessoa_PrecisaAssumir()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide(), formaDeAtribuicao: EscolhaDoAvaliador);
        DesignacaoNaBanca quem = await cenario.DesignarSoParaJulgarAsync();
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarSobreOResultadoDoItemAsync(
            fixture.Factory.Services, cenario.Processo, PersonasDeTeste.KevinCarvalho, DateTimeOffset.UtcNow.AddHours(-1),
            cenario.Banca.BancaId);
        string rota = Conteudo(cenario, julgamento.Id);

        await ExigirRecusaAsync(cenario.EnviarAsync(HttpMethod.Get, rota, quem),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.NaoEstaComVoce);
        Registros(quem).Should().BeEmpty();
        await LerAsync(cenario.EnviarAsync(HttpMethod.Post, $"{rota[..rota.LastIndexOf('/')]}/assuncao", quem), HttpStatusCode.Created);

        await LerAsync(cenario.EnviarAsync(HttpMethod.Get, rota, quem), HttpStatusCode.OK);
    }

    [Fact(DisplayName = "O arquivo que não é do recurso não é encontrado, e só a inscrição fica registrada")]
    public async Task Arquivo_QueNaoEDoRecurso_NaoEncontrado()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        JulgamentoDeRecurso julgamento = await JulgamentoComRecursoNoBanco.GravarSobreOResultadoDoItemAsync(
            fixture.Factory.Services, cenario.Processo, PersonasDeTeste.KevinCarvalho, DateTimeOffset.UtcNow.AddHours(-1),
            cenario.Banca.BancaId);
        string conteudo = Conteudo(cenario, julgamento.Id);
        string arquivo = $"{conteudo[..conteudo.LastIndexOf('/')]}/arquivos/{Guid.CreateVersion7()}/acesso";

        await ExigirRecusaAsync(cenario.EnviarAsync(HttpMethod.Get, arquivo, cenario.Integrante),
            HttpStatusCode.NotFound, "uniplus.selecao.documento_da_inscricao.arquivo_nao_encontrado");

        Registros(cenario.Integrante).Should().ContainSingle().Which.InscricaoId.Should().Be(julgamento.InscricaoId);
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso à inscrição, a consulta responde 503 sem o que a pessoa escreveu")]
    public async Task Conteudo_RegistroFalha_Indisponivel()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalhaNaInscricao>())));
        using HttpClient cliente = comFalha.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(Conteudo(cenario, cenario.Julgamento.Id), UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, cenario.Integrante.Pessoa.ContaId);

        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().NotContain(CenarioDoRecursoGravado.Texto).And.NotContain(cenario.Julgamento.InscricaoId.ToString());
    }

    private static string Conteudo(CenarioDaVotacaoPelaApi cenario, Guid julgamento) =>
        $"{cenario.Rota[..cenario.Rota.LastIndexOf('/')]}/{julgamento}/conteudo";

    private IEnumerable<RegistroDecisaoAcesso> Registros(DesignacaoNaBanca quem) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == quem.Pessoa.ContaId && registro.InscricaoId is not null);
}
