namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ProcessoComHabilitacaoDeTeste;

/// <summary>Guardar o rascunho da habilitação pela borda, com a família que decide os documentos pedidos. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GravacaoDoRascunhoDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;

    private static readonly (string Documento, string? Pessoa)[] DaCandidata = [("RG", null), ("CPF", null)];

    private static readonly object Candidata = Pessoa("candidata", CandidatoComoMembro.ProprioCandidato, "2000-01-01");
    private static readonly object Mae = Pessoa("mae", "PAI_OU_MAE", "1975-05-12");
    private static readonly object Filho = Pessoa("filho", "FILHO", "2020-03-03");
    private static readonly object Irmao = Pessoa("irmao", "IRMAO", "2014-08-20");

    [Fact(DisplayName = "Quem mora só guarda a família e recebe, ao abrir e na prévia, só os próprios documentos")]
    public Task Salvar_MoraSo_PedeSoOsDocumentosDaCandidata() =>
        ConferirDocumentosAsync(nameof(Salvar_MoraSo_PedeSoOsDocumentosDaCandidata), [Candidata], DaCandidata);

    [Fact(DisplayName = "Com filho menor, a mãe entrega identidade e CPF, e o filho só recebe o pedido próprio dos menores")]
    public Task Salvar_FilhoMenor_PedidoProprioDosMenores() =>
        ConferirDocumentosAsync(nameof(Salvar_FilhoMenor_PedidoProprioDosMenores), [Candidata, Mae, Filho],
        [
            .. DaCandidata, .. DocumentosDeMembro("mae"),
            ("CERTIDAO_DO_MENOR", "filho"), ("CIN_DO_MENOR", "filho"), ("RG_DO_MENOR", "filho"), ("CPF_DO_MENOR", "filho"),
        ]);

    [Fact(DisplayName = "Com irmão menor, a mãe e o irmão entregam identidade e CPF, e nenhum documento dos menores")]
    public Task Salvar_IrmaoMenor_DocumentosDeMembro() =>
        ConferirDocumentosAsync(nameof(Salvar_IrmaoMenor_DocumentosDeMembro), [Candidata, Mae, Irmao],
            [.. DaCandidata, .. DocumentosDeMembro("mae"), .. DocumentosDeMembro("irmao")]);

    [Fact(DisplayName = "A família guardada numa convocação abre preenchida na seguinte, que a atualiza sem repetir as pessoas")]
    public async Task Salvar_DuasConvocacoes_AtualizaAsMesmasPessoas()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_DuasConvocacoes_AtualizaAsMesmasPessoas));
        Guid primeira = await ConvocarAsync(candidata);
        await SalvarAsync(candidata, primeira, Rascunho(Candidata, Mae, Filho));
        Guid segunda = await candidata.ConvocarNaSegundaChamadaAsync("LB_PPI");
        (int Preenchimentos, int Respostas, int Pessoas, int Aceites) antes = await candidata.ContarGravadosAsync();
        JsonElement aberto = await LerAsync(candidata.AbrirAsync(segunda, Habilitacao));
        Pessoas(aberto).Should().Equal("candidata", "mae", "filho");

        JsonElement salvo = await SalvarAsync(candidata, segunda, Rascunho(Candidata, Pessoa("mae", "PAI_OU_MAE", "1976-06-13"), Filho));

        salvo.GetProperty("grupos").GetProperty(GrupoDaFamilia)[1].GetProperty("respostas")
            .GetProperty(IdadeDoMembro.Nascimento).GetString().Should().Be("1976-06-13");
        (await candidata.ContarGravadosAsync()).Should().Be(antes with { Preenchimentos = antes.Preenchimentos + 1 });
        Pessoas(await LerAsync(candidata.AbrirAsync(primeira, Habilitacao))).Should().Equal("candidata", "mae", "filho");
    }

    [Fact(DisplayName = "A convocação que não pergunta a família não apaga a que foi guardada em outra")]
    public async Task Salvar_ModalidadeSemFamilia_NaoApagaAGuardada()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_ModalidadeSemFamilia_NaoApagaAGuardada));
        Guid primeira = await ConvocarAsync(candidata);
        await SalvarAsync(candidata, primeira, Rascunho(Candidata, Mae));
        Guid ampla = await candidata.ConvocarNaSegundaChamadaAsync("AC");

        await SalvarAsync(candidata, ampla, new { });

        Pessoas(await LerAsync(candidata.AbrirAsync(primeira, Habilitacao))).Should().Equal("candidata", "mae");
    }

    [Fact(DisplayName = "O grupo não enviado fica como estava, e o enviado substitui a lista de pessoas")]
    public async Task Salvar_GrupoAusenteEEnviado_MantemESubstitui()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Salvar_GrupoAusenteEEnviado_MantemESubstitui));
        Guid convocacao = await ConvocarAsync(candidata);
        await SalvarAsync(candidata, convocacao, Rascunho(Candidata, Mae, Irmao));

        Pessoas(await SalvarAsync(candidata, convocacao, new { })).Should().Equal("candidata", "mae", "irmao");
        Pessoas(await SalvarAsync(candidata, convocacao, Rascunho(Candidata, Irmao))).Should().Equal("candidata", "irmao");
    }

    private async Task ConferirDocumentosAsync(string nomeDoProcesso, object[] familia, (string Documento, string? Pessoa)[] esperados)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nomeDoProcesso);
        Guid convocacao = await ConvocarAsync(candidata);
        JsonElement previa = await LerAsync(candidata.AvaliarAsync(convocacao, Habilitacao, Rascunho(familia)));

        JsonElement salvo = await SalvarAsync(candidata, convocacao, Rascunho(familia));

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao));
        Pedidos(previa).Should().BeEquivalentTo(esperados);
        Pedidos(salvo.GetProperty("documentos")).Should().BeEquivalentTo(esperados);
        Pedidos(aberto.GetProperty("documentos")).Should().BeEquivalentTo(esperados);
        aberto.GetProperty("resumo").GetProperty("situacao").ValueKind.Should().NotBe(JsonValueKind.Null, "há rascunho guardado");
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nomeDoProcesso) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, ProcessoComFamiliaNaHabilitacaoDeTeste.Montar(nomeDoProcesso));

    private static async Task<Guid> ConvocarAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];

    /// <summary>Guarda com o ETag da abertura e confere que a resposta traz o novo, no corpo e no cabeçalho.</summary>
    private static async Task<JsonElement> SalvarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, object rascunho)
    {
        string etag = (await LerAsync(candidata.AbrirAsync(convocacao, Habilitacao))).GetProperty("eTag").GetString()!;
        JsonElement salvo = await LerAsync(candidata.SalvarAsync(convocacao, Habilitacao, rascunho, etag));
        salvo.GetProperty("eTag").GetString().Should().NotBe(etag);
        return salvo;
    }

    private static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        if (corpo.TryGetProperty("eTag", out JsonElement etag))
        {
            resposta.Headers.ETag!.ToString().Should().Be(etag.GetString());
        }

        return corpo;
    }

    private static object Pessoa(string id, string parentesco, string nascimento) => new
    {
        id,
        respostas = new Dictionary<string, string>
        {
            [ProcessoComFamiliaNaHabilitacaoDeTeste.Parentesco] = parentesco,
            [IdadeDoMembro.Nascimento] = nascimento,
        },
    };

    private static object Rascunho(params object[] familia) => new { grupos = new Dictionary<string, object[]> { [GrupoDaFamilia] = familia } };

    private static (string, string?)[] DocumentosDeMembro(string pessoa) =>
        [("RG_DO_MEMBRO", pessoa), ("CIN_DO_MEMBRO", pessoa), ("CPF_DO_MEMBRO", pessoa)];

    private static IEnumerable<string?> Pessoas(JsonElement aberto) =>
        aberto.GetProperty("grupos").GetProperty(GrupoDaFamilia).EnumerateArray().Select(static p => p.GetProperty("id").GetString());

    private static IEnumerable<(string Documento, string? Pessoa)> Pedidos(JsonElement documentos) =>
        documentos.GetProperty("fases").EnumerateArray().SelectMany(static fase => fase.GetProperty("documentos").EnumerateArray())
            .Where(static d => d.GetProperty("situacao").GetProperty("codigo").GetString() == "PENDENTE")
            .Select(static d => (d.GetProperty("tipoDocumentoCodigo").GetString()!, d.GetProperty("ocorrenciaId").GetString()));
}
