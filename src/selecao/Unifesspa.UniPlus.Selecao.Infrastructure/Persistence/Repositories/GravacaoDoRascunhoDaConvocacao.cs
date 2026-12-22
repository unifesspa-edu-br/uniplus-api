namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Grava o rascunho de um formulário de convocação nas mesmas tabelas e com a mesma cifra da inscrição, atualizando no lugar
/// o que outra convocação já tenha guardado: a pessoa e o valor valem para a inscrição.
/// </summary>
internal sealed class GravacaoDoRascunhoDaConvocacao(
    UniPlusDbContext contexto, TraducaoDaInscricao traducao, IDocumentoDaInscricaoRepository documentos)
{
    public async Task GravarAsync(PreenchimentoDaConvocacao preenchimento, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        List<PreenchimentoDoFormularioRecord> deConvocacoes = await DeConvocacoesAsync(preenchimento.InscricaoId, cancellationToken).ConfigureAwait(false);
        PreenchimentoDoFormularioRecord? existente = deConvocacoes.Find(
            p => p.ConvocacaoId == preenchimento.Convocacao.Id && p.FormularioCodigo == preenchimento.FormularioCodigo);
        PreenchimentoDoFormularioRecord proprio = existente ?? Novo(preenchimento, agora);
        LinhasDaInscricao desejadas = await DesejadasAsync(preenchimento, proprio, cancellationToken).ConfigureAwait(false);
        LinhasDaInscricao guardadas = await LinhasDaInscricao
            .CarregarParaGravarAsync(contexto, preenchimento.InscricaoId, deConvocacoes, cancellationToken).ConfigureAwait(false);

        Registrar(proprio, novo: existente is null, preenchimento.Convocacao, agora);
        await SincronizarAsync(new(guardadas, desejadas, preenchimento), desejadas, agora, cancellationToken).ConfigureAwait(false);
    }

    private Task<List<PreenchimentoDoFormularioRecord>> DeConvocacoesAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        contexto.PreenchimentosDoFormulario
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null && p.RecursoId == null)
            .ToListAsync(cancellationToken);

    // A cifra pode falhar, e por isso acontece antes de alterar qualquer linha rastreada.
    private async Task<LinhasDaInscricao> DesejadasAsync(
        PreenchimentoDaConvocacao preenchimento, PreenchimentoDoFormularioRecord proprio, CancellationToken cancellationToken)
    {
        LinhasDaInscricao desejadas = await traducao.LinhasAsync(
            ConteudoParaGravar.DoRascunho(preenchimento), [proprio], cancellationToken).ConfigureAwait(false);
        await RecusarLinhaDaInscricaoAsync(preenchimento.InscricaoId, desejadas, cancellationToken).ConfigureAwait(false);
        return desejadas;
    }

    private async Task SincronizarAsync(
        LinhasAtuaisDaConvocacao daConvocacao, LinhasDaInscricao desejadas, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        await new SincronizacaoDasLinhasDaInscricao(contexto, documentos)
            .SincronizarAsync(daConvocacao.Selecionar(), desejadas, agora, cancellationToken).ConfigureAwait(false);
    }

    private static PreenchimentoDoFormularioRecord Novo(PreenchimentoDaConvocacao preenchimento, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        FormularioCodigo = preenchimento.FormularioCodigo,
        Motivo = MotivoDoPreenchimento.Formulario,
        ConvocacaoId = preenchimento.Convocacao.Id,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = agora,
    };

    private void Registrar(PreenchimentoDoFormularioRecord registro, bool novo, ConvocacaoDoPreenchimento convocacao, DateTimeOffset agora)
    {
        if (novo)
        {
            contexto.PreenchimentosDoFormulario.Add(registro);
        }

        registro.FaseChave = convocacao.FaseChave;
        registro.VersaoConfiguracaoId = convocacao.VersaoConfiguracaoId;
        registro.ModalidadeCodigo = convocacao.Modalidade.Codigo;
        registro.ModalidadeNome = convocacao.Modalidade.Nome;
        registro.UpdatedAt = agora;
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
