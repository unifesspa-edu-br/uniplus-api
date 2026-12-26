namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O nome do familiar no comprovante do formulário da convocação: é o do envio que o comprovante registra, e só quem fez a inscrição o
/// lê por esta rota. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class NomeDoFamiliarNoComprovanteEndpointTests(CascadingFixture fixture)
{
    private const string NomeAntigo = "Marina Exemplo";
    private const string NomeCorrigido = "Marina Exemplo da Silva";
    private const string ContaDaOutraPessoa = "sub-outra-pessoa-inscrita";

    [Theory(DisplayName = "O comprovante mostra o nome do familiar no envio dele, a correção não muda o anterior e a integridade dos dois confere")]
    [InlineData("PESSOAL", true)]
    [InlineData("IDENTIFICADOR", false)]
    public async Task Obter_NomeCorrigido_CadaComprovanteComOSeu(string classificacao, bool emClaro)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(
            $"{nameof(Obter_NomeCorrigido_CadaComprovanteComOSeu)} {classificacao}", classificacao);
        Guid convocacao = await PrepararAsync(candidata);
        await EnviarAsync(candidata, convocacao, Mae(NomeAntigo));
        string codigo = CodigoDeIntegridade(await ComprovanteAsync(candidata, convocacao, 1));

        await EnviarAsync(candidata, convocacao, Mae(NomeCorrigido));

        JsonElement primeiro = await ComprovanteAsync(candidata, convocacao, 1);
        ConferirFamiliares(primeiro, NomeAntigo);
        ConferirFamiliares(await ComprovanteAsync(candidata, convocacao, 2), NomeCorrigido);
        CodigoDeIntegridade(primeiro).Should().Be(codigo);
        await ConferirIntegridadeAsync(candidata, convocacao, comprovantes: 2);
        (await ComprovantesAsync(candidata, convocacao)).Should().OnlyContain(c => TemNomeEmClaro(c.Grupos) == emClaro);
    }

    [Fact(DisplayName = "O familiar sem nome informado continua com o número no comprovante")]
    public async Task Obter_SemNome_MostraONumero()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_SemNome_MostraONumero));
        Guid convocacao = await PrepararAsync(candidata);

        await EnviarAsync(candidata, convocacao, Mae(nome: null));

        ConferirFamiliares(await ComprovanteAsync(candidata, convocacao, 1), "Integrante 1");
    }

    [Fact(DisplayName = "Quem não entrou no sistema não lê o comprovante, nem o nome do familiar")]
    public async Task Obter_SemEntrar_NaoAutorizado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_SemEntrar_NaoAutorizado));
        Guid convocacao = await PrepararAsync(candidata);
        await EnviarAsync(candidata, convocacao, Mae(NomeAntigo));
        using HttpRequestMessage pedido = PedidoDoComprovante(candidata, convocacao);

        await ConferirRecusaSemONomeAsync(pedido, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Outra pessoa inscrita no processo, com o próprio login, não lê o comprovante, nem o nome do familiar")]
    public async Task Obter_OutraPessoaInscrita_NaoEncontrado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Obter_OutraPessoaInscrita_NaoEncontrado));
        Guid convocacao = await PrepararAsync(candidata);
        await EnviarAsync(candidata, convocacao, Mae(NomeAntigo));
        await InscreverOutraPessoaAsync(candidata.Processo.Id);
        using HttpRequestMessage pedido = PedidoDoComprovante(candidata, convocacao);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, ContaDaOutraPessoa);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);

        (await ConferirRecusaSemONomeAsync(pedido, HttpStatusCode.NotFound))
            .Should().Contain("uniplus.selecao.preenchimento_da_convocacao.convocacao_nao_encontrada");
    }

    private static HttpRequestMessage PedidoDoComprovante(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(
            $"/api/selecao/processos-seletivos/{candidata.Processo.Id}/inscricao/convocacoes/{convocacao}/formularios/{Habilitacao}/comprovantes/1", UriKind.Relative));
        pedido.Headers.Add("Accept", "application/vnd.uniplus.comprovante-da-convocacao.v1+json");
        return pedido;
    }

    private async Task<string> ConferirRecusaSemONomeAsync(HttpRequestMessage pedido, HttpStatusCode status)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        corpo.Should().NotContain(NomeAntigo);
        return corpo;
    }

    private async Task InscreverOutraPessoaAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>()
            .AdicionarAsync(CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, processo, ContaDaOutraPessoa));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    // A mãe apresenta documento próprio, e o nome dela aparece na ficha e em cada documento.
    private static void ConferirFamiliares(JsonElement comprovante, string mae)
    {
        JsonElement formulario = comprovante.GetProperty("formulario");
        formulario.GetProperty("secoes").EnumerateArray().SelectMany(static s => s.GetProperty("grupos").EnumerateArray())
            .SelectMany(static g => g.GetProperty("ocorrencias").EnumerateArray()).Select(static o => o.GetProperty("titulo").GetString())
            .Should().Equal("Você (candidato)", mae);
        ILookup<string, string?> pessoas = formulario.GetProperty("documentos").EnumerateArray().ToLookup(
            static d => d.GetProperty("nome").GetString()!, static d => d.TryGetProperty("integrante", out JsonElement pessoa) ? pessoa.GetString() : null);
        pessoas["Documento RG_DO_MEMBRO"].Should().Equal(mae);
        pessoas["Documento CPF_DO_MEMBRO"].Should().Equal(mae);
        pessoas["Documento RG"].Should().Equal((string?)null);
        pessoas["Documento CPF"].Should().Equal((string?)null);
    }

    // O código de integridade cobre também os dados cifrados, que só o repositório devolve ao comprovante lido.
    private async Task ConferirIntegridadeAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int comprovantes)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IComprovanteDaInscricaoRepository repositorio = escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>();
        for (int numero = 1; numero <= comprovantes; numero++)
        {
            ComprovanteNaPosicao? lido = await repositorio.ObterComprovanteDaConvocacaoAsync(candidata.InscricaoId, convocacao, Habilitacao, numero);
            lido!.Total.Should().Be(comprovantes);
            lido.Comprovante.IntegridadeConfere().Should().BeTrue();
        }
    }

    private static string CodigoDeIntegridade(JsonElement comprovante) =>
        comprovante.GetProperty("inscricao").GetProperty("envio").GetProperty("hashIntegridade").GetString()!;

    private static object Mae(string? nome)
    {
        Dictionary<string, string> respostas = new()
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = "PAI_OU_MAE",
            [IdadeDoMembro.Nascimento] = "1975-05-12",
        };
        if (nome is not null) respostas[ProcessoComFamiliaNaHabilitacaoDeTeste.Nome] = nome;
        return new { id = "mae", respostas };
    }

    private static async Task<Guid> PrepararAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = await ConvocarAsync(candidata);
        await GuardarFamiliaAsync(candidata, convocacao, Candidata, Mae(nome: null));
        foreach ((string documento, string? pessoa) in new[] { ("RG", null), ("CPF", null), ("RG_DO_MEMBRO", "mae"), ("CPF_DO_MEMBRO", (string?)"mae") })
        {
            await AnexarVerificadoAsync(candidata, convocacao, documento, pessoa);
        }

        return convocacao;
    }

    private static async Task EnviarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, object mae)
    {
        object corpo = new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = [Candidata, mae] } };
        using HttpResponseMessage enviado = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, corpo, await ETagAsync(candidata, convocacao));
        enviado.StatusCode.Should().Be(HttpStatusCode.OK, await enviado.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> ComprovanteAsync(CandidataInscritaDeTeste candidata, Guid convocacao, int numero)
    {
        using HttpResponseMessage lido = await candidata.ComprovanteAsync(convocacao, Habilitacao, numero);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }

    private static bool TemNomeEmClaro(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        grupos.Values.SelectMany(static pessoas => pessoas).Any(static p => p.Respostas.ContainsKey(ProcessoComFamiliaNaHabilitacaoDeTeste.Nome));

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso, string classificacaoDoNome = "PESSOAL") =>
        CandidataInscritaDeTeste.CriarAsync(
            fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso, classificacaoDoNome: classificacaoDoNome));
}
