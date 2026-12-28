namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// Os registros de envio pendente no Postgres do teste e a rotina que os remove, com o armazenamento
/// escolhido pelo teste.
/// </summary>
internal sealed class EnviosPendentesNoBanco(ProcessoSeletivoDbFixture banco)
{
    public async Task<Guid> NovoProcessoAsync()
    {
        await using UniPlusDbContext context = banco.CreateDbContext();
        return (await ProcessoSeletivoDeTeste.GravarAsync(context, "PS 2027 — envios pendentes")).Id;
    }

    public async Task PersistirAsync(DocumentoAPublicar documento)
    {
        await using UniPlusDbContext context = banco.CreateDbContext();
        context.DocumentosAPublicar.Add(documento);
        await context.SaveChangesAsync();
    }

    public async Task<bool> ExisteDocumentoAsync(Guid id)
    {
        await using UniPlusDbContext context = banco.CreateDbContext();
        return await context.DocumentosAPublicar.AsNoTracking().AnyAsync(d => d.Id == id);
    }

    public async Task ExecutarRemocaoAsync()
    {
        await using UniPlusDbContext context = banco.CreateDbContext();
        DocumentoDaInscricaoRepository inscricoes = new(context);
        RemocaoDeArquivosPendentesVencidos remocao = new(
            new DocumentoAPublicarRepository(context),
            inscricoes,
            new TermoAssinadoDaBancaRepository(context),
            new RemocaoDeEnviosPendentesVencidos(TimeProvider.System, NullLogger<RemocaoDeEnviosPendentesVencidos>.Instance),
            new RemocaoDosArquivosAApagar(new ArquivosAApagarRepository(context), Substitute.For<IArquivoDoCandidatoStorage>(), TimeProvider.System,
                NullLogger<RemocaoDosArquivosAApagar>.Instance));
        await remocao.ExecutarAsync(CancellationToken.None);
    }
}
