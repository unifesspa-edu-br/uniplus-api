namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Perfis;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// O tamanho do documento da versão, nos três pedidos que o recebem: ausente ou nulo é recusado como campo obrigatório,
/// junto das demais recusas; zero informado segue recusado pela faixa. A recusa de permissão continua antes da conferência.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class TamanhoDoDocumentoObrigatorioEndpointTests : PerfilEndpointTestBase
{
    private const string CodigoDaFaixa = "uniplus.autorizacao.perfil.documento_invalido";
    private const string CodigoDaPermissaoVazia = "uniplus.autorizacao.perfil.sem_permissao";

    public TamanhoDoDocumentoObrigatorioEndpointTests(AutorizacaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Theory(DisplayName = "Criar perfil sem o tamanho do documento, omitido ou nulo, é recusado como obrigatório")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Criar_TamanhoAusente_RecusaObrigatorio(bool omitido)
    {
        using HttpClient diogo = await ClienteDoGestorAsync();

        using HttpResponseMessage resposta = await EnviarAsync(diogo, HttpMethod.Post, Rota, CorpoSemTamanho(omitido, [ConsultarCatalogo]));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoDoDocumento");
    }

    [Fact(DisplayName = "Criar perfil sem o tamanho e sem permissão devolve as duas recusas na mesma resposta")]
    public async Task Criar_TamanhoAusenteESemPermissao_Acumula()
    {
        using HttpClient diogo = await ClienteDoGestorAsync();

        using HttpResponseMessage resposta = await EnviarAsync(diogo, HttpMethod.Post, Rota, CorpoSemTamanho(true, []));

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta, ("permissoes", CodigoDaPermissaoVazia), ("tamanhoDoDocumento", RecusaDeCampoObrigatorioNoDominio.Code));
    }

    [Fact(DisplayName = "Criar perfil com tamanho zero informado segue recusado pela faixa")]
    public async Task Criar_TamanhoZero_RecusaPelaFaixa()
    {
        using HttpClient diogo = await ClienteDoGestorAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            diogo, HttpMethod.Post, Rota, new { nome = Nome(), descricao = Descricao, permissoes = new[] { ConsultarCatalogo }, protocolo = "P-1", tamanhoDoDocumento = 0 });

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("tamanhoDoDocumento", CodigoDaFaixa));
    }

    [Fact(DisplayName = "Propor versão sem o tamanho do documento é recusado como obrigatório")]
    public async Task ProporVersao_TamanhoAusente_RecusaObrigatorio()
    {
        using HttpClient diogo = await ClienteDoGestorAsync();
        Guid perfil = await SemearPerfilVigenteAsync(ConsultarCatalogo);

        using HttpResponseMessage resposta = await EnviarAsync(
            diogo, HttpMethod.Post, $"{Rota}/{perfil}/versoes", CorpoSemTamanho(true, [ConsultarCatalogo, ManterMotivos]));

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoDoDocumento");
    }

    [Fact(DisplayName = "Enviar o documento da versão sem o tamanho, com o anterior recusado, é recusado como obrigatório")]
    public async Task EnviarDocumento_TamanhoAusente_RecusaObrigatorio()
    {
        using HttpClient diogo = await ClienteDoGestorAsync();
        using HttpResponseMessage criada = await EnviarAsync(diogo, HttpMethod.Post, Rota, Corpo(Nome(), [ConsultarCatalogo]));
        Envio envio = LerEnvio(await criada.Content.ReadAsStringAsync());
        await ExecutarAsync("UPDATE autorizacao.documentos_da_versao SET situacao = 'RECUSADO' WHERE id = {0}", envio.DocumentoId);

        using HttpResponseMessage resposta = await EnviarAsync(
            diogo, HttpMethod.Post, $"{Rota}/{envio.PerfilId}/versoes/{envio.VersaoId}/documento", new Dictionary<string, object?>());

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "tamanhoDoDocumento");
    }

    [Fact(DisplayName = "Quem não tem permissão para manter perfis recebe 403 antes da conferência do corpo")]
    public async Task Criar_SemPermissao_RecusaAntesDaConferencia()
    {
        using HttpClient semPermissao = await ClienteComPermissoesAsync("marlene.martins", ConsultarCatalogo);

        using HttpResponseMessage resposta = await EnviarAsync(semPermissao, HttpMethod.Post, Rota, CorpoSemTamanho(true, [ConsultarCatalogo]));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static Dictionary<string, object?> CorpoSemTamanho(bool omitido, string[] permissoes)
    {
        Dictionary<string, object?> corpo = new()
        {
            ["nome"] = Nome(),
            ["descricao"] = Descricao,
            ["permissoes"] = permissoes,
            ["protocolo"] = "23479.000123/2026-11",
        };
        if (!omitido)
        {
            corpo["tamanhoDoDocumento"] = null;
        }

        return corpo;
    }
}
