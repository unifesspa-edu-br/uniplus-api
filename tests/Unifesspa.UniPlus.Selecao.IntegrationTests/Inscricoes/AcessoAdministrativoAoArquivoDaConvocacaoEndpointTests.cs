namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// A rota administrativa da inscrição atende só os arquivos da inscrição: o arquivo de formulário de convocação responde
/// como o inexistente, e a dona continua a abri-lo. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AcessoAdministrativoAoArquivoDaConvocacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private static readonly PermissaoSelecao[] ConsultarEAbrirTodasAsClasses =
    [
        PermissaoSelecao.InscricoesConsultar,
        PermissaoSelecao.DocumentosPublicosConsultar,
        PermissaoSelecao.DocumentosInternosConsultar,
        PermissaoSelecao.DocumentosPessoaisConsultar,
        PermissaoSelecao.DocumentosIdentificadoresConsultar,
        PermissaoSelecao.DocumentosSensiveisConsultar,
    ];

    private readonly ConcessoesDasPersonas _concessoes = new(fixture);
    private readonly RequisicoesAutenticadas _http = new(fixture);

    public Task InitializeAsync() => _concessoes.RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory(DisplayName = "O arquivo da convocação, em rascunho ou enviado, responde como o inexistente a quem opera o processo, e a dona o abre")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_ArquivoDaConvocacao_SoADonaAbre(bool enviado)
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, $"{nameof(Abrir_ArquivoDaConvocacao_SoADonaAbre)}_{enviado}");
        (Guid convocacao, Guid arquivo) = await AnexarNaConvocacaoAsync(candidata);
        if (enviado)
        {
            await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        }

        await ConcederAsync(candidata, ConsultarEAbrirTodasAsClasses);

        await ConferirQueAConsultaDaInscricaoAbreAsync(candidata);
        (await AbrirComoOperadorAsync(candidata, arquivo)).Should().Be(await AbrirComoOperadorAsync(candidata, Guid.CreateVersion7()));
        using HttpResponseMessage daDona = await candidata.AbrirArquivoAsync(arquivo);
        daDona.StatusCode.Should().Be(HttpStatusCode.OK, await daDona.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "O arquivo trocado no reenvio da convocação responde como o inexistente a quem opera o processo")]
    public async Task Abrir_ArquivoSubstituidoNaConvocacao_RespondeComoInexistente()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, nameof(Abrir_ArquivoSubstituidoNaConvocacao_RespondeComoInexistente));
        (Guid convocacao, Guid antigo) = await AnexarNaConvocacaoAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        using HttpResponseMessage removido = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, antigo);
        removido.IsSuccessStatusCode.Should().BeTrue(await removido.Content.ReadAsStringAsync());
        await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await ConcederAsync(candidata, ConsultarEAbrirTodasAsClasses);

        (await AbrirComoOperadorAsync(candidata, antigo)).Should().Be(await AbrirComoOperadorAsync(candidata, Guid.CreateVersion7()));
    }

    [Fact(DisplayName = "Sem permissão alguma, o arquivo da convocação e o inexistente recebem a mesma resposta")]
    public async Task Abrir_SemPermissao_NaoRevelaQueOArquivoExiste()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, nameof(Abrir_SemPermissao_NaoRevelaQueOArquivoExiste));
        (_, Guid arquivo) = await AnexarNaConvocacaoAsync(candidata);

        (await AbrirComoOperadorAsync(candidata, arquivo)).Should().Be(await AbrirComoOperadorAsync(candidata, Guid.CreateVersion7()));
    }

    private static async Task<(Guid Convocacao, Guid Arquivo)> AnexarNaConvocacaoAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        return (convocacao, (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo);
    }

    private Task ConcederAsync(CandidataInscritaDeTeste candidata, PermissaoSelecao[] permissoes) =>
        _concessoes.ConcederAsync(PersonasDoAcesso.Leandro, candidata.Processo.UnidadeAdministradoraOrigemId, permissoes);

    private async Task ConferirQueAConsultaDaInscricaoAbreAsync(CandidataInscritaDeTeste candidata)
    {
        using HttpResponseMessage detalhe = await _http.GetAsync(PersonasDoAcesso.Leandro, RotaDaInscricao(candidata));
        detalhe.StatusCode.Should().Be(HttpStatusCode.OK, await detalhe.Content.ReadAsStringAsync());
    }

    private async Task<string> AbrirComoOperadorAsync(CandidataInscritaDeTeste candidata, Guid arquivo)
    {
        using HttpResponseMessage resposta = await _http.GetAsync(
            PersonasDoAcesso.Leandro, $"{RotaDaInscricao(candidata)}/documentos/arquivos/{arquivo}/acesso");
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo.ToString());
        return corpo.GetProperty("code").GetString()!;
    }

    private static string RotaDaInscricao(CandidataInscritaDeTeste candidata) =>
        $"/api/selecao/processos-seletivos/{candidata.Processo.Id}/inscricoes/{candidata.InscricaoId}";
}
