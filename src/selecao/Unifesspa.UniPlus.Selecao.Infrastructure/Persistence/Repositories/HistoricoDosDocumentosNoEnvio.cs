namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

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
        ArquivosNoEnvio noEnvio = await ArquivosNoEnvio.LerAsync(contexto, autoria.InscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDosComprovantes anteriores = await DosComprovantesAnterioresAsync(autoria.InscricaoId, cancellationToken).ConfigureAwait(false);
        ArquivosDosComprovantes atuais = new(enviados);
        List<HistoricoDoDocumento> registros =
        [
            .. noEnvio.Todos.Where(a => a.Saiu && a.ConstaEm(anteriores)).Select(a => Registro(autoria, a,
                noEnvio.FoiSubstituido(a) ? OperacaoDoHistoricoDoDocumento.Substituido : OperacaoDoHistoricoDoDocumento.Removido)),
            .. noEnvio.Todos.Where(a => !a.Saiu && a.ConstaEm(atuais) && (a.Integrado || !a.ConstaEm(anteriores)))
                .Select(a => Registro(autoria, a, OperacaoDoHistoricoDoDocumento.Enviado)),
        ];
        await CompletarAsync(autoria.InscricaoId, registros, cancellationToken).ConfigureAwait(false);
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
}
