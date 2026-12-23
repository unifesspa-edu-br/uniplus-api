namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static CenarioDaPublicacaoDeChamada;

/// <summary>A consulta da unidade aos totais da lista que a próxima chamada teria, pela rota do Ingresso.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PropostaDeChamadaEndpointTests(CascadingFixture fixture)
{
    private const string ContaDaConsulta = "conta-que-consulta-a-proposta";
    private const string NaoPublicada = "uniplus.ingresso.chamada.classificacao_nao_publicada";
    private const string ListaDeEspera = "uniplus.ingresso.chamada.lista_de_espera_indisponivel";

    private static readonly string[] CamposDaProposta =
        ["numero", "atoDaClassificacaoId", "versaoConfiguracaoId", "resumoDaProposta", "totalDeConvocados", "cursos"];

    private static readonly string[] CamposDosConvocados = ["modalidadeCodigo", "modalidadeNome", "quantidade"];

    [Fact(DisplayName = "Sem resultado ligado a um cálculo, a proposta é sempre recusada")]
    public async Task Get_SemResultadoPublicado_422()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("proposta sem resultado");

        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 1);

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal(NaoPublicada);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact(DisplayName = "A proposta traz os totais por curso e modalidade, sem pessoa alguma, e o resumo")]
    public async Task Get_ResultadoPublicado_Totais()
    {
        ResultadoDefinitivoDeTeste resultado = new();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("proposta com resultado", resultado);
        Guid ato = Guid.CreateVersion7();
        resultado.Publicar(ato, cenario.OfertaCursoId, cenario.ModalidadeCodigo, cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 1);
        JsonElement proposta = await LerAsync(resposta);

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        ConferirCampos(proposta, CamposDaProposta);
        proposta.GetProperty("atoDaClassificacaoId").GetGuid().Should().Be(ato);
        proposta.GetProperty("versaoConfiguracaoId").GetGuid().Should().Be(await cenario.VersaoVigenteAsync());
        proposta.GetProperty("totalDeConvocados").GetInt32().Should().Be(2);
        ConferirCurso(proposta.GetProperty("cursos").EnumerateArray().Should().ContainSingle().Subject, cenario);
    }

    [Fact(DisplayName = "O resumo se repete enquanto o resultado é o mesmo e muda com o ato republicado")]
    public async Task Get_AtoRepublicado_OutroResumo()
    {
        ResultadoDefinitivoDeTeste resultado = new();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("resumo da proposta", resultado);
        resultado.Publicar(
            Guid.CreateVersion7(), cenario.OfertaCursoId, cenario.ModalidadeCodigo, cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);

        string primeiro = await ResumoAsync(cenario);
        string segundo = await ResumoAsync(cenario);
        resultado.Publicar(
            Guid.CreateVersion7(), cenario.OfertaCursoId, cenario.ModalidadeCodigo, cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);
        string republicado = await ResumoAsync(cenario);

        segundo.Should().Be(primeiro);
        republicado.Should().NotBe(primeiro);
    }

    [Fact(DisplayName = "A segunda chamada sem resultado devolve as duas recusas, nesta ordem")]
    public async Task Get_SegundaChamadaSemResultado_DuasRecusas()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("segunda proposta");

        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 2);

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal(NaoPublicada, ListaDeEspera);
    }

    [Fact(DisplayName = "A primeira chamada com cadastro de reserva é recusada")]
    public async Task Get_ComCadastroDeReserva_Recusa()
    {
        ResultadoDefinitivoDeTeste resultado = new();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("proposta com reserva", resultado, 1);
        resultado.Publicar(
            Guid.CreateVersion7(), cenario.OfertaCursoId, cenario.ModalidadeCodigo, cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);

        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 1);

        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal(ListaDeEspera);
    }

    [Fact(DisplayName = "Quem não tem a permissão recebe 404, e o resultado nem é lido")]
    public async Task Get_SemPermissao_404SemLeitura()
    {
        ResultadoDefinitivoDeTeste resultado = new();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("proposta sem alcance", resultado);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync("/proposta?numero=1", "conta-sem-permissao");

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        resultado.Leituras.Should().Be(0);
    }

    [Fact(DisplayName = "A chamada já publicada não tem proposta")]
    public async Task Get_ChamadaJaPublicada_409()
    {
        ResultadoDefinitivoDeTeste resultado = new();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComConsultaAsync("proposta de chamada publicada", resultado);
        resultado.Publicar(
            Guid.CreateVersion7(), cenario.OfertaCursoId, cenario.ModalidadeCodigo, cenario.PrimeiraInscricaoId);
        await cenario.PublicarConsultadaAsync();

        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 1);

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.ingresso.chamada.numero_ja_usado");
    }

    private async Task<CenarioDaPublicacaoDeChamada> CriarComConsultaAsync(
        string nome, ResultadoDefinitivoDeTeste? resultado = null, int pessoasDaReservaPorVaga = 0)
    {
        CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, nome, resultado, pessoasDaReservaPorVaga);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            cenario.Servicos, ContaDaConsulta, cenario.UnidadeDaFaseId, "ingresso:chamadas:consultar");
        return cenario;
    }

    private static Task<HttpResponseMessage> ConsultarAsync(CenarioDaPublicacaoDeChamada cenario, int numero) =>
        cenario.ConsultarAsync($"/proposta?numero={numero}", ContaDaConsulta);

    private static async Task<string> ResumoAsync(CenarioDaPublicacaoDeChamada cenario)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, 1);
        return (await LerAsync(resposta)).GetProperty("resumoDaProposta").GetString()!;
    }

    private static void ConferirCurso(JsonElement curso, CenarioDaPublicacaoDeChamada cenario)
    {
        curso.GetProperty("curso").GetProperty("ofertaCursoId").GetGuid().Should().Be(cenario.OfertaCursoId);
        curso.GetProperty("vagasOfertadas").GetInt32().Should().Be(3);
        curso.GetProperty("vagasSemCandidato").GetInt32().Should().Be(1);
        JsonElement convocados = curso.GetProperty("convocados").EnumerateArray().Should().ContainSingle().Subject;
        ConferirCampos(convocados, CamposDosConvocados);
        convocados.GetProperty("quantidade").GetInt32().Should().Be(2);
    }

    // A lista fechada de campos prova que nenhum dado de pessoa sai nos totais.
    private static void ConferirCampos(JsonElement objeto, IEnumerable<string> esperados) =>
        objeto.EnumerateObject().Select(campo => campo.Name).Should().BeEquivalentTo(esperados);

    private static async Task<JsonElement> LerAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(codigo);
    }
}
