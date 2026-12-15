namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Sementes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class AplicarModelosPsrMedicina2027Tests
{
    [Fact]
    public async Task Publicar_HabilitacaoSemeada_FormularioPublicoDisponivel() =>
        await ComTiposDeDeficienciaSemeadosAsync(async (_, _) => await PublicarEConferirHabilitacaoAsync());

    private async Task PublicarEConferirHabilitacaoAsync()
    {
        await TiposDeAtoSeeder.SemearAsync(_fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearProcessoPublicavelComEnemAsync();
        await AplicarModelosAoProcessoAsync(processoId);
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpResponseMessage publicacao = await ApoioDaPublicacaoDoProcessoSeletivo.PostPublicarAsync(cliente, processoId, documentoId, ApoioDaPublicacaoDoProcessoSeletivo.MakeIdempotencyKey());
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        await new ApoioDoFormularioPeloEndpoint.Contexto(_fixture.Factory, cliente, processoId, documentoId).EsperarDivulgacaoAsync();
        using HttpResponseMessage formulario = await cliente.GetAsync(new Uri($"/api/selecao/processos-seletivos/{processoId}/formularios/HABILITACAO", UriKind.Relative));
        formulario.StatusCode.Should().Be(HttpStatusCode.OK, await formulario.Content.ReadAsStringAsync());
        using JsonDocument documento = JsonDocument.Parse(await formulario.Content.ReadAsStringAsync());
        ConferirTermoDaHabilitacao(documento.RootElement.GetProperty("formulario"));
    }

    private async Task AplicarModelosAoProcessoAsync(Guid processoId)
    {
        await AplicarModeloEAfirmarSucessoAsync(processoId, SementePsrMedicina2027.ModeloDeInscricaoSemProva, FormulariosDoProcessoDeTeste.Inscricao);
        await AplicarModeloEAfirmarSucessoAsync(processoId, SementePsrMedicina2027.ModeloDeHabilitacao, FormulariosDoProcessoDeTeste.Habilitacao);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoPublicavelComEnemAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoProcessoSnapshot tipo = TipoDeProcessoRegular();
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(10);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Medicina 2027 {Guid.CreateVersion7()}",
            Tipo = tipo,
            ClassificacaoPeloEnem = true,
            ComBancaDeImportacaoDasNotas = true,
            ComDadosDaInscricao = true,
            OrdemDaFaseDeResultado = 2,
            InicioDaFaseDeResultado = inicio.AddDays(20),
            FimDasInscricoes = inicio.AddDays(21),
            FasesAdicionais = [FasePublicavel("INSCRICAO", 1, inicio), FasePublicavel("HABILITACAO", 3, inicio.AddDays(30))],
            Complementar = DefinirFormulariosNasFases,
        });
        return (processo.Id, documento.Id);
    }

    private static TipoProcessoSnapshot TipoDeProcessoRegular() =>
        TipoProcessoSnapshot.Criar(SementePsrMedicina2027.TipoProcessoId,
            SementePsrMedicina2027.TipoProcessoCodigo, "Processo Seletivo Regular Unificado").Value!;

    private static FaseCronograma FasePublicavel(string codigo, int ordem, DateTimeOffset inicio) =>
        FaseCronograma.Criar(ChaveLocal.Criar(codigo == "INSCRICAO" ? "fase_inscricao" : "fase_habilitacao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital,
                agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: codigo == "INSCRICAO", coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, inicio, inicio.AddDays(10), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], null), bancasRequeridas: []).Value!;

    private static void DefinirFormulariosNasFases(ProcessoSeletivo processo)
    {
        MoverOFormularioDeInscricaoParaAFaseDeInscricao(processo);
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!);
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.Habilitacao,
            processo.CronogramaFases.Single(static f => f.Codigo == "HABILITACAO").Id, obrigatorio: true);
    }

    private static void ConferirTermoDaHabilitacao(JsonElement formulario)
    {
        JsonElement termo = formulario.GetProperty("termos").EnumerateArray().Single();
        string codigo = termo.GetProperty("codigoNasRegras").GetString()!;
        JsonElement regra = formulario.GetProperty("regras").GetProperty("termos").EnumerateArray()
            .Single(t => t.GetProperty("codigo").GetString() == codigo);
        JsonElement condicao = regra.GetProperty("regras").GetProperty("exibicao")[0][0];
        condicao.GetProperty("dado").GetString().Should().Be("MODALIDADE_CONVOCACAO");
        condicao.GetProperty("valor").EnumerateArray().Select(static v => v.GetString()).Should().BeEquivalentTo(["LB_EP", "LB_PPI", "LB_Q", "LB_PCD"]);
    }
}
