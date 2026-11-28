namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.FaseDoCronogramaPublicavelDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

/// <summary>
/// A fase organizada em chamadas sem formulário obrigatório recusa a publicação com 422, uma recusa por fase, cada uma com o
/// código estável do módulo, a posição da fase no cronograma do documento, o código do tipo de fase em <c>identificadores</c> e a
/// mensagem que cita a fase pelo nome e diz como resolver.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ChamadasSemFormularioObrigatorioNaPublicacaoEndpointTests
{
    private const string Codigo = "uniplus.selecao.formulario_processo.chamadas_sem_formulario_obrigatorio";

    private readonly CascadingFixture _fixture;

    public ChamadasSemFormularioObrigatorioNaPublicacaoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A publicação com duas fases em chamadas sem formulário obrigatório responde 422 com uma recusa por fase, na ordem do cronograma")]
    public async Task DuasFasesEmChamadasSemObrigatorio_RecusaComCodigoECampoPosicional()
    {
        IReadOnlyList<ErroDaRecusa> recusas = await RecusasDaPublicacaoAsync(nameof(DuasFasesEmChamadasSemObrigatorio_RecusaComCodigoECampoPosicional));

        recusas.Select(static erro => (erro.Codigo, erro.Campo)).Should().Equal((Codigo, "/cronograma/fases/1"), (Codigo, "/cronograma/fases/2"));
    }

    [Fact(DisplayName = "Cada recusa traz a lista de fases com o código do tipo de fase recusada, e o identificador aponta a mesma fase do campo")]
    public async Task DuasFasesEmChamadasSemObrigatorio_CadaRecusaIdentificaASuaFase()
    {
        IReadOnlyList<ErroDaRecusa> recusas = await RecusasDaPublicacaoAsync(nameof(DuasFasesEmChamadasSemObrigatorio_CadaRecusaIdentificaASuaFase));

        recusas[0].Identificadores.Should().Equal(new ItemIdentificado("fases", "HABILITACAO"));
        recusas[1].Identificadores.Should().Equal(new ItemIdentificado("fases", "AVALIACAO"));
    }

    [Fact(DisplayName = "A mensagem de cada recusa cita a própria fase pelo nome, diz como resolver e não traz o código da fase")]
    public async Task DuasFasesEmChamadasSemObrigatorio_MensagemCitaAFaseEOrientaComoResolver()
    {
        IReadOnlyList<ErroDaRecusa> recusas = await RecusasDaPublicacaoAsync(nameof(DuasFasesEmChamadasSemObrigatorio_MensagemCitaAFaseEOrientaComoResolver));

        recusas[0].Mensagem.Should().Be(MensagemEsperada("Habilitação"));
        recusas[1].Mensagem.Should().Be(MensagemEsperada("Avaliação"));
        recusas.Should().OnlyContain(static erro => !erro.Mensagem.Contains("HABILITACAO", StringComparison.Ordinal) && !erro.Mensagem.Contains("AVALIACAO", StringComparison.Ordinal));
    }

    private static string MensagemEsperada(string nomeDaFase) =>
        $"A fase '{nomeDaFase}' é organizada em chamadas e precisa de ao menos um formulário obrigatório. "
        + "Grave um formulário obrigatório ligado a essa fase e repita a operação; em processo já publicado, grave-o numa retificação.";

    private async Task<IReadOnlyList<ErroDaRecusa>> RecusasDaPublicacaoAsync(string nomeDoTeste)
    {
        await TiposDeAtoSeeder.SemearAsync(_fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearAsync(DuasFasesEmChamadasNoCronograma(nomeDoTeste));

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarAsync(client, processoId, documentoId);

        return [.. (await ErrosDaRecusaAsync(resposta)).Where(static erro => erro.Codigo == Codigo)];
    }

    private static OpcoesDoProcessoSeletivoPublicavel DuasFasesEmChamadasNoCronograma(string nomeDoTeste) => new()
    {
        Nome = $"{nomeDoTeste} {Guid.CreateVersion7()}",
        FasesAdicionais =
        [
            FaseDoCronogramaPublicavelDeTeste.Criar(OrigemNoEdital("HABILITACAO").ComChamadas(true), 2, new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 2, 10, 0, 0, 0, TimeSpan.Zero)),
            FaseDoCronogramaPublicavelDeTeste.Criar(OrigemNoEdital("AVALIACAO").ComChamadas(true), 3, new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 10, 0, 0, 0, TimeSpan.Zero)),
        ],
    };

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync(OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes);
        return (processo.Id, documento.Id);
    }
}
