namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Leva as linhas atuais da inscrição às desejadas pela chave natural: a ocorrência casa pelo grupo e pelo membro, a resposta
/// pela ocorrência, pelo dado, pela posição e pelo recurso, o endereço pela ocorrência, pelo dado e pelo recurso, o aceite pelo
/// preenchimento e pela ordem. Resposta e endereço têm a chave do índice único, sem o preenchimento: o valor vale para a
/// inscrição, e a linha passa ao preenchimento que grava. Linha que casa continua a mesma e só recebe o conteúdo novo; assim
/// nenhuma colide com o índice único dentro da mesma gravação.
/// </summary>
internal sealed class SincronizacaoDasLinhasDaInscricao
{
    private readonly UniPlusDbContext _dbContext;
    private readonly IArquivosAApagarRepository _arquivosAApagar;

    public SincronizacaoDasLinhasDaInscricao(UniPlusDbContext dbContext, IArquivosAApagarRepository arquivosAApagar)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        _dbContext = dbContext;
        _arquivosAApagar = arquivosAApagar;
    }

    public async Task SincronizarAsync(LinhasDaInscricao atuais, LinhasDaInscricao desejadas, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        HashSet<(string, string)> pessoas = [.. desejadas.Ocorrencias.Select(static p => (p.GrupoCodigo, p.MembroId))];
        IEnumerable<OcorrenciaDeGrupoDaInscricaoRecord> retiradas = atuais.Ocorrencias.Where(p => !pessoas.Contains((p.GrupoCodigo, p.MembroId)));
        await new RemocaoDosDocumentosDaPessoa(_dbContext, _arquivosAApagar).RemoverAsync(retiradas, agora, cancellationToken).ConfigureAwait(false);
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> sobrantes = PrepararOcorrencias(atuais, desejadas);
        SincronizarConteudo(atuais, desejadas, sobrantes);
    }

    public void Sincronizar(LinhasDaInscricao atuais, LinhasDaInscricao desejadas)
    {
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> sobrantes = PrepararOcorrencias(atuais, desejadas);
        SincronizarConteudo(atuais, desejadas, sobrantes);
    }

    private Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> PrepararOcorrencias(LinhasDaInscricao atuais, LinhasDaInscricao desejadas)
    {
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> sobrantes =
            atuais.Ocorrencias.ToDictionary(static o => (o.GrupoCodigo, o.MembroId));
        Dictionary<Guid, Guid> ids = ReaproveitarOcorrencias(desejadas.Ocorrencias, sobrantes);
        ReligarAsOcorrencias(desejadas, ids);
        return sobrantes;
    }

    private void SincronizarConteudo(LinhasDaInscricao atuais, LinhasDaInscricao desejadas,
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> sobrantes)
    {
        SincronizarRespostas(atuais, desejadas);
        SincronizarEnderecos(atuais, desejadas);
        SincronizarAceites(atuais, desejadas);
        _dbContext.OcorrenciasDeGrupoDaInscricao.RemoveRange(sobrantes.Values);
    }

    private Dictionary<Guid, Guid> ReaproveitarOcorrencias(
        IReadOnlyList<OcorrenciaDeGrupoDaInscricaoRecord> desejadas,
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> ocorrenciasSobrantes)
    {
        Dictionary<Guid, Guid> idDaOcorrencia = [];
        foreach (OcorrenciaDeGrupoDaInscricaoRecord desejada in desejadas)
        {
            idDaOcorrencia[desejada.Id] = OcorrenciaQueFica(desejada, ocorrenciasSobrantes).Id;
        }

        return idDaOcorrencia;
    }

    private OcorrenciaDeGrupoDaInscricaoRecord OcorrenciaQueFica(
        OcorrenciaDeGrupoDaInscricaoRecord desejada,
        Dictionary<(string, string), OcorrenciaDeGrupoDaInscricaoRecord> ocorrenciasSobrantes)
    {
        if (ocorrenciasSobrantes.Remove((desejada.GrupoCodigo, desejada.MembroId), out OcorrenciaDeGrupoDaInscricaoRecord? atual))
        {
            atual.PreenchimentoId = desejada.PreenchimentoId;
            atual.Ordem = desejada.Ordem;
            return atual;
        }

        _dbContext.OcorrenciasDeGrupoDaInscricao.Add(desejada);
        return desejada;
    }

    private static void ReligarAsOcorrencias(LinhasDaInscricao desejadas, Dictionary<Guid, Guid> idDaOcorrencia)
    {
        foreach (RespostaDaInscricaoRecord resposta in desejadas.Respostas.Where(static r => r.OcorrenciaId is not null))
        {
            resposta.OcorrenciaId = idDaOcorrencia[resposta.OcorrenciaId!.Value];
        }

        foreach (EnderecoDaInscricaoRecord endereco in desejadas.Enderecos.Where(static e => e.OcorrenciaId is not null))
        {
            endereco.OcorrenciaId = idDaOcorrencia[endereco.OcorrenciaId!.Value];
        }
    }

    private void SincronizarRespostas(LinhasDaInscricao atuais, LinhasDaInscricao desejadas) =>
        SincronizarPorChave(
            _dbContext.RespostasDaInscricao,
            atuais.Respostas,
            desejadas.Respostas,
            static r => (r.OcorrenciaId, r.DadoCodigo, r.Posicao, r.RecursoId),
            ValorGravadoDaResposta.CopiarConteudo);

    private void SincronizarEnderecos(LinhasDaInscricao atuais, LinhasDaInscricao desejadas) =>
        SincronizarPorChave(
            _dbContext.EnderecosDaInscricao,
            atuais.Enderecos,
            desejadas.Enderecos,
            static e => (e.OcorrenciaId, e.DadoCodigo, e.RecursoId),
            EnderecoGravadoDaInscricao.CopiarConteudo);

    private void SincronizarAceites(LinhasDaInscricao atuais, LinhasDaInscricao desejadas) =>
        SincronizarPorChave(
            _dbContext.AceitesDaInscricao,
            atuais.Aceites,
            desejadas.Aceites,
            static a => (a.PreenchimentoId, a.Ordem),
            CopiarAceite);

    private static void CopiarAceite(AceiteDaInscricaoRecord de, AceiteDaInscricaoRecord para)
    {
        para.TermoCodigo = de.TermoCodigo;
        para.VersaoId = de.VersaoId;
        para.HashVersao = de.HashVersao;
    }

    private static void SincronizarPorChave<TRecord, TChave>(
        DbSet<TRecord> conjunto,
        IReadOnlyList<TRecord> atuais,
        IReadOnlyList<TRecord> desejadas,
        Func<TRecord, TChave> chave,
        Action<TRecord, TRecord> copiar)
        where TRecord : class
        where TChave : notnull
    {
        Dictionary<TChave, TRecord> porChave = atuais.ToDictionary(chave);
        foreach (TRecord desejada in desejadas) SincronizarLinha(conjunto, porChave, desejada, chave, copiar);
        conjunto.RemoveRange(porChave.Values);
    }

    private static void SincronizarLinha<TRecord, TChave>(DbSet<TRecord> conjunto, Dictionary<TChave, TRecord> porChave,
        TRecord desejada, Func<TRecord, TChave> chave, Action<TRecord, TRecord> copiar)
        where TRecord : class
        where TChave : notnull
    {
        if (porChave.Remove(chave(desejada), out TRecord? atual)) copiar(desejada, atual);
        else conjunto.Add(desejada);
    }
}
