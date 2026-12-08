namespace Unifesspa.UniPlus.Configuracao.IntegrationTests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AtualizacoesComCadastroInexistenteEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Theory]
    [InlineData("locais-oferta", "tipo", "uniplus.configuracao.local_oferta.tipo_invalido", "uniplus.configuracao.local_oferta.nao_encontrado")]
    [InlineData("referencias-reserva-demografica", "ppiPercentual", "uniplus.configuracao.referencia_reserva_demografica.percentual_fora_de_faixa", "uniplus.configuracao.referencia_reserva_demografica.nao_encontrada")]
    [InlineData("termos-consentimento", "textoRascunho", "uniplus.configuracao.termo_consentimento.texto_tamanho", "uniplus.configuracao.termo_consentimento.nao_encontrado")]
    [InlineData("tipos-banca", "nome", "uniplus.configuracao.tipo_banca.nome_obrigatorio", "uniplus.configuracao.tipo_banca.nao_encontrado")]
    [InlineData("tipos-conceito", "definicao.nome", "uniplus.configuracao.tipo_conceito.nome_obrigatorio", "uniplus.configuracao.tipo_conceito.nao_encontrado")]
    [InlineData("tipos-documento", "nome", "uniplus.configuracao.tipo_documento.nome_obrigatorio", "uniplus.configuracao.tipo_documento.nao_encontrado")]
    [InlineData("tipos-etapa", "nome", "uniplus.configuracao.tipo_etapa.nome_obrigatorio", "uniplus.configuracao.tipo_etapa.nao_encontrado")]
    [InlineData("tipos-de-fase", "nome", "uniplus.configuracao.tipo_fase.nome_obrigatorio", "uniplus.configuracao.tipo_fase.nao_encontrado")]
    [InlineData("tipos-processo", "nome", "uniplus.configuracao.tipo_processo.nome_obrigatorio", "uniplus.configuracao.tipo_processo.nao_encontrado")]
    public async Task Atualizar_CampoInvalidoECadastroInexistente_RetornaRecusaEAviso(
        string cadastro, string campo, string codigo, string aviso)
    {
        Guid id = Guid.CreateVersion7();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(cadastro, id);
        using HttpResponseMessage response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("code").GetString().Should().Be(codigo);
        JsonElement[] erros = [.. json.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Should().HaveCount(2);
        erros[0].GetProperty("field").GetString().Should().Be(campo);
        erros[0].GetProperty("code").GetString().Should().Be(codigo);
        erros[1].TryGetProperty("field", out _).Should().BeFalse();
        erros[1].GetProperty("code").GetString().Should().Be(aviso);
    }

    private static HttpRequestMessage Requisicao(string cadastro, Guid id)
    {
        string sufixo = cadastro == "termos-consentimento" ? "/rascunho" : "";
        HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/{cadastro}/{id}{sufixo}", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(Corpo(cadastro, id));
        return request;
    }

    private static object Corpo(string cadastro, Guid id) => cadastro switch
    {
        "locais-oferta" => new { id, tipo = "INEXISTENTE", cidadeCodigoIbge = "1504208", cidadeNome = "Marabá", cidadeUf = "PA", campusResponsavelId = Guid.CreateVersion7() },
        "referencias-reserva-demografica" => new { id, censoReferencia = "2022", ppiPercentual = 101m, quilombolaPercentual = 1m, pcdPercentual = 1m, baseLegal = "Lei" },
        "termos-consentimento" => new { id, textoRascunho = new string('a', 20001), baseLegalRascunho = "Lei" },
        "tipos-banca" => new { id, nome = "", papel = "IMPORTA_CANDIDATOS", exigeDuasOuMaisBancas = false, encerraRecursoNaPrimeiraInstancia = false, tiposDeDecisaoJulgados = Array.Empty<string>() },
        "tipos-conceito" => new { id, definicao = new { nome = "", natureza = "NUMERICO", numerico = new { escalaMinima = 0m, escalaMaxima = 10m, casasDecimais = 2 } } },
        "tipos-documento" => new { id, codigo = "CIN", nome = "", categoria = "OUTROS", formatosAceitos = new[] { "PDF" }, tamanhoMaximoBytes = 10 * 1024 * 1024, classificacaoProtecao = "PESSOAL", finalidadeTratamento = "Comprovação documental.", hipoteseLegal = "CUMPRIMENTO_OBRIGACAO_LEGAL" },
        "tipos-etapa" => new { id, nome = "", avaliacao = new { admitePontuacao = true, admiteEliminacao = true, exigeCorrecaoIndependente = false, conceitosAdmitidos = Array.Empty<string>() } },
        "tipos-de-fase" => new { id, nome = "", origemData = "NO_EDITAL", agrupaEtapas = false, permitePedidoDeReenvio = false, coletaInscricao = false, coletaSolicitacaoIsencao = false, organizadaEmChamadas = false },
        _ => new { id, nome = "" },
    };
}
