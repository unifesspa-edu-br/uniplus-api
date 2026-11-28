namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.FaseDoCronogramaPublicavelDeTeste;

/// <summary>
/// A retificação de um processo publicado cujas fases passaram a ser organizadas em chamadas sem formulário obrigatório responde 422
/// com uma recusa por fase, na ordem do cronograma, cada uma com o código estável do módulo, a posição da fase, o código do tipo de
/// fase em <c>identificadores</c> e a mensagem que cita a fase pelo nome e diz como resolver. Nenhuma versão nova é criada.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ChamadasSemFormularioObrigatorioNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string Codigo = "uniplus.selecao.formulario_processo.chamadas_sem_formulario_obrigatorio";
    private const string Habilitacao = "HABILITACAO";
    private const string Avaliacao = "AVALIACAO";

    [Fact(DisplayName = "A retificação com duas fases agora em chamadas sem formulário obrigatório recusa uma por fase, na ordem do cronograma, sem criar versão")]
    public async Task DuasFasesEmChamadasSemObrigatorio_RecusaUmaPorFaseSemCriarVersao()
    {
        (ProcessoPublicavelComAMarca processo, IReadOnlyList<ErroDaRecusa> recusas) = await RetificarComDuasFasesEmChamadasAsync("Retificação com duas fases sem obrigatório");

        recusas.Select(static erro => (erro.Codigo, erro.Campo)).Should().Equal((Codigo, "/cronograma/fases/1"), (Codigo, "/cronograma/fases/2"));
        (await processo.VersoesPublicadasAsync()).Should().Be(1);
    }

    [Fact(DisplayName = "Cada recusa da retificação traz a lista de fases com o código do tipo da própria fase")]
    public async Task DuasFasesEmChamadasSemObrigatorio_CadaRecusaIdentificaASuaFase()
    {
        (_, IReadOnlyList<ErroDaRecusa> recusas) = await RetificarComDuasFasesEmChamadasAsync("Retificação que identifica cada fase");

        recusas[0].Identificadores.Should().Equal(new ItemIdentificado("fases", Habilitacao));
        recusas[1].Identificadores.Should().Equal(new ItemIdentificado("fases", Avaliacao));
    }

    [Fact(DisplayName = "A mensagem de cada recusa da retificação cita a própria fase pelo nome e diz como resolver")]
    public async Task DuasFasesEmChamadasSemObrigatorio_MensagemCitaAFaseEOrientaComoResolver()
    {
        (_, IReadOnlyList<ErroDaRecusa> recusas) = await RetificarComDuasFasesEmChamadasAsync("Retificação com mensagem por fase");

        recusas[0].Mensagem.Should().Be(MensagemEsperada("Habilitação"));
        recusas[1].Mensagem.Should().Be(MensagemEsperada("Avaliação"));
    }

    private static string MensagemEsperada(string nomeDaFase) =>
        $"A fase '{nomeDaFase}' é organizada em chamadas e precisa de ao menos um formulário obrigatório. "
        + "Grave um formulário obrigatório ligado a essa fase e repita a operação; em processo já publicado, grave-o numa retificação.";

    private async Task<(ProcessoPublicavelComAMarca Processo, IReadOnlyList<ErroDaRecusa> Recusas)> RetificarComDuasFasesEmChamadasAsync(string nome)
    {
        ProcessoPublicavelComAMarca processo = await ProcessoPublicavelComAMarca.SemearAsync(fixture, nome, 1, Criar(Habilitacao, 2, 3), Criar(Avaliacao, 3, 4));
        using HttpResponseMessage publicada = await processo.PublicarAsync();
        publicada.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicada.Content.ReadAsStringAsync());
        await processo.OrganizarAFaseEmChamadasNoBancoAsync(Habilitacao);
        await processo.OrganizarAFaseEmChamadasNoBancoAsync(Avaliacao);

        using HttpResponseMessage retificada = await processo.RetificarAsync();

        return (processo, [.. (await ErrosDaRecusaAsync(retificada)).Where(static erro => erro.Codigo == Codigo)]);
    }
}
