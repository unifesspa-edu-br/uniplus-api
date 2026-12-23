namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um número fixo de consultas, qualquer que seja o número de pessoas. Elas não precisam da mesma transação: um cálculo registrado nunca
/// muda.
/// </summary>
public sealed class LeitorDasPessoasDoCurso(UniPlusDbContext dbContext) : ILeitorDasPessoasDoCurso
{
    public async Task<IReadOnlyList<PessoaDoCurso>?> ListarAsync(
        Guid processoId, Guid calculoId, Guid ofertaCursoOrigemId, Guid? inscricaoId = null, CancellationToken cancellationToken = default)
    {
        bool cursoNoCalculo = await dbContext.CalculosDaClassificacao.AnyAsync(c => c.Id == calculoId && c.ProcessoSeletivoId == processoId
            && c.Ofertas.Any(o => o.OfertaCursoOrigemId == ofertaCursoOrigemId), cancellationToken).ConfigureAwait(false);
        if (!cursoNoCalculo) return null;
        List<PessoaDoCurso> pessoas = await SemAsColocacoes(calculoId, ofertaCursoOrigemId, inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ColocacaoNaListaDoCalculo> colocacoes = await dbContext.ColocacoesNaListaDoCalculo.AsNoTracking()
            .Where(c => c.CalculoId == calculoId && c.OfertaCursoOrigemId == ofertaCursoOrigemId && (inscricaoId == null || c.InscricaoId == inscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ColocacaoDaPessoaNaModalidade> porInscricao = colocacoes.ToLookup(
            static c => c.InscricaoId, static c => new ColocacaoDaPessoaNaModalidade(c.Modalidade, c.Colocacao));
        return [.. pessoas.Select(pessoa => pessoa with { Colocacoes = [.. porInscricao[pessoa.InscricaoId]] })];
    }

    public async Task<IReadOnlyList<ParticipacaoNoCalculo>> LerNoCursoAsync(
        Guid processoId, Guid calculoId, Guid ofertaCursoOrigemId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        IQueryable<CalculoDaClassificacao> doProcesso = dbContext.CalculosDaClassificacao.Where(c => c.ProcessoSeletivoId == processoId);
        return await DoCurso(calculoId, ofertaCursoOrigemId).AsSplitQuery()
            .Include(static p => p.Edicoes).ThenInclude(static e => e.Eliminacoes)
            .Where(p => inscricaoIds.Contains(p.InscricaoId) && doProcesso.Any(c => c.Id == p.CalculoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<ParticipacaoNoCalculo> DoCurso(Guid calculoId, Guid ofertaCursoOrigemId) =>
        dbContext.ParticipacoesNoCalculo.AsNoTracking().Where(p => p.CalculoId == calculoId && p.OfertaCursoOrigemId == ofertaCursoOrigemId);

    private IQueryable<PessoaDoCurso> SemAsColocacoes(Guid calculoId, Guid ofertaCursoOrigemId, Guid? inscricaoId) =>
        from participacao in DoCurso(calculoId, ofertaCursoOrigemId).Where(p => inscricaoId == null || p.InscricaoId == inscricaoId)
        join noCalculo in dbContext.InscricoesNoCalculo on new { participacao.CalculoId, participacao.InscricaoId } equals new { noCalculo.CalculoId, noCalculo.InscricaoId }
        join inscricao in dbContext.Inscricoes on participacao.InscricaoId equals inscricao.Id
        select new PessoaDoCurso
        {
            InscricaoId = participacao.InscricaoId,
            NumeroInscricao = inscricao.NumeroInscricao,
            NumeroDaOpcao = participacao.NumeroDaOpcao,
            Posicao = participacao.Posicao,
            Modalidades = participacao.Modalidades,
            Eliminada = participacao.Situacao == SituacaoDaParticipacao.Eliminada,
            EmDisputaPelaUltimaVaga = participacao.EmDisputaPelaUltimaVaga,
            Vaga = participacao.Vaga == null ? null : new VagaDaPessoaNoCurso(participacao.Vaga.ModalidadeDaVaga, participacao.Vaga.ModalidadeUtilizada),
            TemVagaEmOutroCurso = noCalculo.TemVaga && participacao.Vaga == null,
        };
}
