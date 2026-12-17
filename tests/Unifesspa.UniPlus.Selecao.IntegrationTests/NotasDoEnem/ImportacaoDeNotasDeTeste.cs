namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>A importação de um arquivo de retorno do INEP pela API, como administrador da plataforma.</summary>
internal static class ImportacaoDeNotasDeTeste
{
    /// <summary>Grava, no processo publicado, a inscrição submetida de cada pessoa indicada, pela posição em <see cref="PersonasDeTeste.Candidatas"/>.</summary>
    public static async Task<Dictionary<int, Guid>> InscreverAsync(
        CascadingFixture fixture, Publicado publicado, IEnumerable<int> inscritas, IReadOnlyCollection<int> semSegundaOpcao)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid versaoId = await VersaoDoProcessoAsync(db, publicado);
        Dictionary<int, Guid> inscricoes = [];
        foreach (int i in inscritas)
        {
            inscricoes[i] = await InscreverUmaAsync(scope.ServiceProvider, db, publicado, versaoId, i, semSegundaOpcao.Contains(i));
        }

        return inscricoes;
    }

    private static Task<Guid> VersaoDoProcessoAsync(UniPlusDbContext db, Publicado publicado) =>
        db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == publicado.ProcessoId)
            .Select(v => v.Id)
            .SingleAsync();

    private static Task<Guid> InscreverUmaAsync(
        IServiceProvider servicos, UniPlusDbContext db, Publicado publicado, Guid versaoId, int pessoa, bool semSegundaOpcao) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(
            db,
            servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            new(publicado.ProcessoId, PersonasDeTeste.Candidatas[pessoa], SituacaoInscricao.Enviada, Edicao)
            {
                OfertaCursoId = publicado.OfertaTecnologicaId,
                OfertaCursoSegundaOpcaoId = semSegundaOpcao ? null : publicado.OfertaHumanisticaId,
                VersaoFormularioId = versaoId,
                Nome = PersonasDeTeste.Candidatas[pessoa].Nome,
            });

}
