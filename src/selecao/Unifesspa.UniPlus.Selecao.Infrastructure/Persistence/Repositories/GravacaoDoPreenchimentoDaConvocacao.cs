namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Grava o que a pessoa guardou ou enviou de um formulário de convocação nas mesmas tabelas e com a mesma cifra da inscrição,
/// atualizando no lugar o que outra convocação já tenha guardado: a pessoa e o valor valem para a inscrição.
/// </summary>
internal sealed class GravacaoDoPreenchimentoDaConvocacao(
    UniPlusDbContext contexto, TraducaoDaInscricao traducao, IArquivosAApagarRepository arquivosAApagar)
{
    public async Task<PreenchimentoGravadoDaConvocacao> GravarAsync(
        PreenchimentoDaConvocacao preenchimento, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        List<PreenchimentoDoFormularioRecord> deConvocacoes = await DeConvocacoesAsync(preenchimento.InscricaoId, cancellationToken).ConfigureAwait(false);
        PreenchimentoDoFormularioRecord? existente = deConvocacoes.Find(
            p => p.ConvocacaoId == preenchimento.Convocacao.Id && p.FormularioCodigo == preenchimento.FormularioCodigo);
        PreenchimentoDoFormularioRecord proprio = existente ?? RegistroDoPreenchimentoDaConvocacao.Novo(
            preenchimento.InscricaoId, preenchimento.Convocacao.Id, preenchimento.FormularioCodigo, agora);
        LinhasDaInscricao desejadas = await DesejadasAsync(preenchimento, proprio, cancellationToken).ConfigureAwait(false);
        LinhasDaInscricao atuais = await AtuaisAsync(preenchimento, deConvocacoes, desejadas, cancellationToken).ConfigureAwait(false);
        PreenchimentoGravadoDaConvocacao gravado = new(proprio, atuais, desejadas);

        RegistroDoPreenchimentoDaConvocacao.Registrar(contexto, proprio, preenchimento.Convocacao, agora);
        await new SincronizacaoDasLinhasDaInscricao(contexto, arquivosAApagar)
            .SincronizarAsync(atuais, desejadas, agora, cancellationToken).ConfigureAwait(false);
        return gravado;
    }

    private Task<List<PreenchimentoDoFormularioRecord>> DeConvocacoesAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null && p.RecursoId == null)
            .ToListAsync(cancellationToken);

    /// <summary>As linhas do banco que esta gravação pode alterar ou apagar.</summary>
    private async Task<LinhasDaInscricao> AtuaisAsync(PreenchimentoDaConvocacao preenchimento,
        List<PreenchimentoDoFormularioRecord> deConvocacoes, LinhasDaInscricao desejadas, CancellationToken cancellationToken)
    {
        LinhasDaInscricao guardadas = await LinhasDaInscricao
            .CarregarParaGravarAsync(contexto, preenchimento.InscricaoId, deConvocacoes, cancellationToken).ConfigureAwait(false);
        return new LinhasAtuaisDaConvocacao(guardadas, desejadas, preenchimento).Selecionar();
    }

    // A cifra pode falhar, e por isso acontece antes de alterar qualquer linha rastreada.
    private async Task<LinhasDaInscricao> DesejadasAsync(
        PreenchimentoDaConvocacao preenchimento, PreenchimentoDoFormularioRecord proprio, CancellationToken cancellationToken)
    {
        LinhasDaInscricao desejadas = await traducao.LinhasAsync(
            ConteudoParaGravar.Da(preenchimento), [proprio], cancellationToken).ConfigureAwait(false);
        await RecusarLinhaDaInscricaoAsync(preenchimento.InscricaoId, desejadas, cancellationToken).ConfigureAwait(false);
        return desejadas;
    }

    // Cada dado é perguntado por um só formulário. Se a inscrição já guarda um dos que esta gravação leva, a configuração
    // publicada está incoerente, e gravar tomaria a resposta dela.
    private async Task RecusarLinhaDaInscricaoAsync(Guid inscricaoId, LinhasDaInscricao desejadas, CancellationToken cancellationToken)
    {
        IQueryable<Guid> daInscricao = contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId == null).Select(static p => p.Id);
        if (await GuardaDadoAsync(daInscricao, inscricaoId, desejadas, cancellationToken).ConfigureAwait(false)
            || await GuardaPessoaAsync(daInscricao, inscricaoId, desejadas, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException(
                $"A inscrição {inscricaoId} já guarda, fora de convocação, um dado que o formulário da convocação também pergunta.");
        }
    }

    private async Task<bool> GuardaDadoAsync(
        IQueryable<Guid> daInscricao, Guid inscricaoId, LinhasDaInscricao desejadas, CancellationToken cancellationToken)
    {
        string[] respostas = [.. desejadas.Respostas.Where(static r => r.OcorrenciaId is null).Select(static r => r.DadoCodigo).Distinct()];
        string[] enderecos = [.. desejadas.Enderecos.Where(static e => e.OcorrenciaId is null).Select(static e => e.DadoCodigo)];
        return await contexto.RespostasDaInscricao.AnyAsync(r => r.InscricaoId == inscricaoId && r.OcorrenciaId == null && r.RecursoId == null
                && respostas.Contains(r.DadoCodigo) && daInscricao.Contains(r.PreenchimentoId), cancellationToken).ConfigureAwait(false)
            || await contexto.EnderecosDaInscricao.AnyAsync(e => e.InscricaoId == inscricaoId && e.OcorrenciaId == null && e.RecursoId == null
                && enderecos.Contains(e.DadoCodigo) && daInscricao.Contains(e.PreenchimentoId), cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> GuardaPessoaAsync(
        IQueryable<Guid> daInscricao, Guid inscricaoId, LinhasDaInscricao desejadas, CancellationToken cancellationToken)
    {
        string[] membros = [.. desejadas.Ocorrencias.Select(static p => p.MembroId).Distinct()];
        var guardadas = await contexto.OcorrenciasDeGrupoDaInscricao
            .Where(p => p.InscricaoId == inscricaoId && membros.Contains(p.MembroId) && daInscricao.Contains(p.PreenchimentoId))
            .Select(static p => new { p.GrupoCodigo, p.MembroId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        return guardadas.Exists(g => desejadas.Ocorrencias.Exists(p => p.GrupoCodigo == g.GrupoCodigo && p.MembroId == g.MembroId));
    }
}
