namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Services;
using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarConvocacoesDaInscricaoQueryHandler
{
    public static async Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> Handle(
        ListarConvocacoesDaInscricaoQuery query,
        AcessoAConvocacao acesso,
        IPreenchimentoDaConvocacaoRepository preenchimentos,
        IUserContext userContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(preenchimentos);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Result<ConvocacoesDaPessoa> daPessoa = await acesso
            .ListarAsync(query.ProcessoSeletivoId, userContext, "ler as convocações", cancellationToken).ConfigureAwait(false);
        return daPessoa.IsFailure
            ? Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Failure(daPessoa.Error!)
            : Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>.Success(
                await ResumosAsync(daPessoa.Value!, preenchimentos, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false));
    }

    private static async Task<List<ConvocacaoDaInscricaoDto>> ResumosAsync(
        ConvocacoesDaPessoa daPessoa, IPreenchimentoDaConvocacaoRepository preenchimentos, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(daPessoa.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        return [.. daPessoa.Convocacoes.Select(c => Resumo(c, situacoes, agora))];
    }

    private static ConvocacaoDaInscricaoDto Resumo(
        ConvocacaoDaPessoa daPessoa, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, DateTimeOffset agora) =>
        new(daPessoa.Convocacao.Id,
            daPessoa.Convocacao.NumeroDaChamada,
            daPessoa.Convocacao.FaseChave,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId,
            NomeDoCurso(daPessoa),
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo,
            daPessoa.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome,
            [.. daPessoa.Formularios.Select(f => ResumoDoFormularioDaConvocacao.De(daPessoa.Convocacao.Id, f, situacoes, agora))]);

    // A oferta vem da versão fixada na chamada: a mudança de nome numa versão posterior não alcança quem já foi convocado.
    private static string NomeDoCurso(ConvocacaoDaPessoa daPessoa)
    {
        Guid oferta = daPessoa.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId;
        return ContextoDaVersaoFixadaResolver.OfertasDaVersao(daPessoa.Versao.Lida.Configuracao)
            .FirstOrDefault(o => o.OfertaCursoOrigemId == oferta)?.Nome
            ?? throw new InvalidOperationException($"A versão fixada na convocação {daPessoa.Convocacao.Id} não tem a oferta {oferta}.");
    }
}
