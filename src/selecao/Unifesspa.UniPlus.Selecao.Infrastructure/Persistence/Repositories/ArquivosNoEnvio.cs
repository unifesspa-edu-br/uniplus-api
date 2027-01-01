namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Os arquivos da inscrição, com as mudanças que o envio ainda não gravou, ligados ao documento a que pertencem e ao que
/// passou a valer neste envio. Arquivo que não pertence a documento da inscrição, nem antes nem depois do envio, fica fora.
/// </summary>
internal sealed class ArquivosNoEnvio
{
    private ArquivosNoEnvio(IReadOnlyList<ArquivoNoEnvio> todos) => Todos = todos;

    public IReadOnlyList<ArquivoNoEnvio> Todos { get; }

    /// <summary>Lê os arquivos e os documentos da inscrição, os gravados e os que o envio acrescentou, alterou ou marcou para apagar.</summary>
    internal static async Task<ArquivosNoEnvio> LerAsync(UniPlusDbContext contexto, Guid inscricaoId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        await contexto.ArquivosDaApresentacao.ForaDeRecurso(contexto.ApresentacoesDeDocumento)
            .Where(a => a.InscricaoId == inscricaoId).LoadAsync(ct).ConfigureAwait(false);
        await contexto.ApresentacoesDeDocumento.ForaDeRecurso().Where(d => d.InscricaoId == inscricaoId).LoadAsync(ct).ConfigureAwait(false);
        Dictionary<Guid, ApresentacaoDeDocumento> documentos = contexto.ChangeTracker.Entries<ApresentacaoDeDocumento>()
            .Where(static e => e.Entity.RecursoId is null).Select(static e => e.Entity).ToDictionary(static d => d.Id);
        return new([.. contexto.ChangeTracker.Entries<ArquivoDaApresentacao>()
            .Where(e => e.Entity.InscricaoId == inscricaoId && e.Entity.RecursoId is null)
            .Select(e => NoEnvio(e, documentos)).OfType<ArquivoNoEnvio>()]);
    }

    /// <summary>Verdadeiro quando o arquivo saiu e outro entrou para a mesma exigência e a mesma pessoa neste envio.</summary>
    internal bool FoiSubstituido(ArquivoNoEnvio arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return arquivo.Saiu && Todos.Any(integrado => integrado.Integrado
            && integrado.Documento.ExigenciaId == arquivo.Documento.ExigenciaId
            && string.Equals(integrado.Documento.MembroId, arquivo.Documento.MembroId, StringComparison.Ordinal));
    }

    /// <summary>Nulo quando o arquivo não pertence a documento da inscrição, nem antes nem depois do envio.</summary>
    private static ArquivoNoEnvio? NoEnvio(EntityEntry<ArquivoDaApresentacao> entrada, Dictionary<Guid, ApresentacaoDeDocumento> documentos)
    {
        Guid? antes = entrada.Property(static a => a.ApresentacaoId).OriginalValue;
        Guid? depois = entrada.State == EntityState.Deleted ? null : entrada.Entity.ApresentacaoId;
        return (depois ?? antes) is { } documentoId && documentos.TryGetValue(documentoId, out ApresentacaoDeDocumento? documento)
            ? new(entrada.Entity, documento, Saiu: depois is null, Integrado: depois is not null && antes != depois)
            : null;
    }
}

/// <param name="Documento">O documento a que o arquivo pertence depois do envio ou, se saiu, a que pertencia antes dele.</param>
/// <param name="Integrado">O arquivo passou a pertencer ao documento neste envio.</param>
internal sealed record ArquivoNoEnvio(ArquivoDaApresentacao Arquivo, ApresentacaoDeDocumento Documento, bool Saiu, bool Integrado)
{
    public bool ConstaEm(ArquivosDosComprovantes comprovantes) => comprovantes.Contem(Documento, Arquivo);
}
