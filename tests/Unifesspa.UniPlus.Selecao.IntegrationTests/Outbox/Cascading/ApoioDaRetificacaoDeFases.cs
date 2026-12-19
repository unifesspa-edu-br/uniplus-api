namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal static class ApoioDaRetificacaoDeFases
{
    internal static readonly DateTimeOffset Inicio = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    internal static async Task GarantirTipoDeFaseAsync(CascadingFixture fixture)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await db.TiposFase.ToListAsync()).Exists(t => t.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> tipo = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(false, false, false, false, false));
        tipo.IsSuccess.Should().BeTrue(tipo.Error?.Message);
        db.TiposFase.Add(tipo.Value!);
        await db.SaveChangesAsync();
    }

    internal static EtapaProcesso Etapa(string chave, string nome, int ordem) => EtapaProcesso.Criar(
        ChaveLocal.Criar(chave).Value!,
        new IdentificacaoDaEtapa(nome, CaraterEtapa.Classificatoria,
            TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "PROVA_DISCURSIVA", "Prova discursiva", true, true, false, false).Value!,
            ordem, "ENSALAMENTO"),
        new DeclaracaoDaAvaliacaoDaEtapa(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null)).Value!;

    internal static async Task<(int Fases, int Etapas, int Versoes)> ContarAsync(CascadingFixture fixture, Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return (await db.FasesCronograma.CountAsync(f => f.ProcessoSeletivoId == processo),
            await db.EtapasProcesso.CountAsync(e => e.ProcessoSeletivoId == processo),
            await db.VersoesConfiguracao.CountAsync(v => v.ProcessoSeletivoId == processo));
    }

    internal static async Task<JsonObject> ConfiguracaoAsync(CenarioDaRetificacaoAtomica cenario) =>
        (await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId)).Item1;

    internal static async Task<HttpResponseMessage> EnviarAsync(CenarioDaRetificacaoAtomica cenario, JsonObject configuracao, Guid? documento = null) =>
        await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cenario.Cliente, cenario.ProcessoId,
            documento ?? await cenario.SemearDocumentoAsync(), configuracao, DateOnly.FromDateTime(Inicio.UtcDateTime));
}
