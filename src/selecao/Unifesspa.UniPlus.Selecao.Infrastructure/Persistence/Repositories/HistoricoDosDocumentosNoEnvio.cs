namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Compara os arquivos da inscrição, com as mudanças que o envio ainda não gravou, com o que consta dos comprovantes. Arquivo que
/// nunca constou de comprovante sai sem registro, e o que só deixou de ser exigido continua guardado, também sem registro.
/// </summary>
internal sealed class HistoricoDosDocumentosNoEnvio(UniPlusDbContext contexto, IHistoricoDaInscricaoRepository historicos) : IHistoricoDosDocumentosNoEnvio
{
    public async Task RegistrarAsync(AutoriaDoEnvio autoria, IReadOnlyList<DocumentoDoComprovante> enviados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentNullException.ThrowIfNull(enviados);
        List<ArquivoNoEnvio> arquivos = await ArquivosAsync(autoria.InscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDosComprovantes anteriores = await DosComprovantesAnterioresAsync(autoria.InscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDosComprovantes atuais = new(enviados);
        HashSet<(Guid, string?)> comArquivoNovo = [.. arquivos.Where(static a => a.Integrado).Select(static a => (a.Documento.ExigenciaId, a.Documento.MembroId))];
        List<HistoricoDoDocumento> registros =
        [
            .. arquivos.Where(a => a.Saiu && a.ConstaEm(anteriores)).Select(a => Registro(autoria, a,
                comArquivoNovo.Contains((a.Documento.ExigenciaId, a.Documento.MembroId)) ? OperacaoDoHistoricoDoDocumento.Substituido : OperacaoDoHistoricoDoDocumento.Removido)),
            .. arquivos.Where(a => !a.Saiu && a.ConstaEm(atuais) && (a.Integrado || !a.ConstaEm(anteriores)))
                .Select(a => Registro(autoria, a, OperacaoDoHistoricoDoDocumento.Enviado)),
        ];
        await CompletarAsync(autoria.InscricaoId, registros, cancellationToken).ConfigureAwait(false);
    }

    private async Task<List<ArquivoNoEnvio>> ArquivosAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        await contexto.ArquivosDaApresentacao.ForaDeRecurso(contexto.ApresentacoesDeDocumento)
            .Where(a => a.InscricaoId == inscricaoId).LoadAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ApresentacaoDeDocumento> documentos = (await ComMudancasAsync(
            contexto.ApresentacoesDeDocumento.ForaDeRecurso().Where(d => d.InscricaoId == inscricaoId), cancellationToken).ConfigureAwait(false))
            .Where(static d => d.RecursoId is null).ToDictionary(static d => d.Id);
        return [.. contexto.ChangeTracker.Entries<ArquivoDaApresentacao>()
            .Where(e => e.Entity.InscricaoId == inscricaoId && e.Entity.RecursoId is null)
            .Select(e => NoEnvio(e, documentos)).OfType<ArquivoNoEnvio>()];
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

    /// <summary>As linhas do banco e as que o envio acrescentou, alterou ou marcou para apagar, todas ainda por gravar.</summary>
    private async Task<List<T>> ComMudancasAsync<T>(IQueryable<T> gravadas, CancellationToken cancellationToken)
        where T : class
    {
        await gravadas.LoadAsync(cancellationToken).ConfigureAwait(false);
        return [.. contexto.ChangeTracker.Entries<T>().Select(static e => e.Entity)];
    }

    // Todos os comprovantes, e não só o último: o documento de uma exigência que saiu e voltou já consta de um envio mais antigo.
    private async Task<ArquivosDosComprovantes> DosComprovantesAnterioresAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        List<IReadOnlyList<DocumentoDoComprovante>> comprovantes = await contexto.ComprovantesInscricao.AsNoTracking()
            .Where(c => c.InscricaoId == inscricaoId).Select(static c => c.Documentos).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new(comprovantes.SelectMany(static documentos => documentos));
    }

    private static HistoricoDoDocumento Registro(AutoriaDoEnvio autoria, ArquivoNoEnvio arquivo, OperacaoDoHistoricoDoDocumento operacao) =>
        Registro(autoria, arquivo.Documento) with
        {
            ArquivoId = arquivo.Arquivo.Id,
            Formato = arquivo.Arquivo.Formato,
            TamanhoBytes = arquivo.Arquivo.TamanhoBytes ?? 0,
            HashSha256 = arquivo.Arquivo.HashSha256,
            Operacao = operacao,
        };

    private static HistoricoDoDocumento Registro(AutoriaDoEnvio autoria, ApresentacaoDeDocumento documento) => new()
    {
        InscricaoId = autoria.InscricaoId,
        PreenchimentoId = documento.PreenchimentoId,
        GrupoCodigo = documento.GrupoCodigo,
        MembroId = documento.MembroId,
        RecursoId = documento.RecursoId,
        Autoria = AutoriaDoHistorico.PessoaCandidata,
        Conta = autoria.Conta,
        RegistradoEm = autoria.Instante,
        DocumentoId = documento.Id,
        ExigenciaId = documento.ExigenciaId,
        TipoDocumentoCodigo = documento.TipoDocumentoCodigo,
        NomeDoDocumento = documento.NomeDoDocumento,
    };

    /// <summary>Acrescenta ao histórico cada registro com a fase do preenchimento e a pessoa da família a que o documento pertence.</summary>
    private async Task CompletarAsync(Guid inscricaoId, List<HistoricoDoDocumento> registros, CancellationToken cancellationToken)
    {
        if (registros.Count == 0) return;
        Dictionary<Guid, string> fases = (await ComMudancasAsync(contexto.PreenchimentosDoFormulario.ForaDeRecurso().Where(p => p.InscricaoId == inscricaoId), cancellationToken)
            .ConfigureAwait(false)).ToDictionary(static p => p.Id, static p => p.FaseChave);
        List<OcorrenciaDeGrupoDaInscricaoRecord> pessoas = await ComMudancasAsync(
            contexto.OcorrenciasDeGrupoDaInscricao.Where(p => p.InscricaoId == inscricaoId), cancellationToken).ConfigureAwait(false);
        foreach (HistoricoDoDocumento registro in registros)
        {
            historicos.Adicionar(registro with
            {
                FaseChave = fases[registro.PreenchimentoId],
                OcorrenciaId = pessoas.Find(p => p.InscricaoId == inscricaoId && p.GrupoCodigo == registro.GrupoCodigo && p.MembroId == registro.MembroId)?.Id,
            });
        }
    }

    /// <param name="Documento">O documento a que o arquivo pertence depois do envio ou, se saiu, a que pertencia antes dele.</param>
    /// <param name="Integrado">O arquivo passou a pertencer ao documento neste envio.</param>
    private sealed record ArquivoNoEnvio(ArquivoDaApresentacao Arquivo, ApresentacaoDeDocumento Documento, bool Saiu, bool Integrado)
    {
        public bool ConstaEm(ArquivosDosComprovantes comprovantes) => comprovantes.Contem(Documento, Arquivo);
    }
}
