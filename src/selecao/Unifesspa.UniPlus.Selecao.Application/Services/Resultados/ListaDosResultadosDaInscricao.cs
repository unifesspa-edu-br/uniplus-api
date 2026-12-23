namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os resultados publicados da classificação, cada um com o que diz da inscrição.</summary>
public sealed class ListaDosResultadosDaInscricao(
    LeituraDasPublicacoesDaClassificacao publicacoes,
    IResultadoDaPessoaNaClassificacao resultados,
    MontagemDosDetalhesDoResultado detalhes,
    IPrazoDeRecursoRepository prazos)
{
    public async Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> ListarAsync(Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        // O rascunho não é inscrição enviada: não entrou em resultado algum.
        if (inscricao.EhRascunho)
        {
            return Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Success([]);
        }

        Result<IReadOnlyList<PublicacaoDaClassificacao>> publicadas = await publicacoes
            .ListarAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return publicadas.IsFailure
            ? Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Failure(publicadas.Error!)
            : Result<IReadOnlyList<ResultadoDaInscricaoDto>>.Success(
                await DaInscricaoAsync(inscricao, publicadas.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<List<ResultadoDaInscricaoDto>> DaInscricaoAsync(
        Inscricao inscricao, IReadOnlyList<PublicacaoDaClassificacao> publicadas, CancellationToken cancellationToken)
    {
        Dictionary<Guid, PrazoDeRecurso> prazosPorAto = (await prazos.ListarDoProcessoAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            .ToDictionary(static prazo => prazo.AtoId);
        VersoesCitadasNoResultado versoes = detalhes.AbrirVersoes(inscricao.ProcessoSeletivoId, publicadas);
        List<ResultadoDaInscricaoDto> lista = [];
        foreach (PublicacaoDaClassificacao publicacao in publicadas)
        {
            ResultadoDaPessoaNaClassificacao? daPessoa = await resultados
                .ObterAsync(inscricao.ProcessoSeletivoId, publicacao.UltimoAtoId, inscricao.Id, cancellationToken).ConfigureAwait(false);
            DetalhesDoResultado lidos = await detalhes.MontarAsync(publicacao, daPessoa, versoes, cancellationToken).ConfigureAwait(false);
            lista.Add(Montar(publicacao, daPessoa?.Situacao, lidos, prazosPorAto.GetValueOrDefault(publicacao.Original.Id)));
        }

        return lista;
    }

    private static ResultadoDaInscricaoDto Montar(
        PublicacaoDaClassificacao publicacao, SituacaoNaClassificacao? situacao, DetalhesDoResultado detalhes, PrazoDeRecurso? prazo) =>
        new(
            Publicacao(publicacao),
            situacao is { } informada ? CodigoComRotulo<SituacaoNaClassificacao>.De(informada) : null,
            detalhes.Vaga,
            detalhes.Parecer,
            detalhes.Responsavel,
            prazo is null ? null : new(prazo.Id, new(prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo)));

    private static PublicacaoDoResultadoDto Publicacao(PublicacaoDaClassificacao publicacao) => new(
        publicacao.UltimoAtoId,
        publicacao.Original.TipoCodigo,
        publicacao.Original.TipoNome,
        publicacao.Original.CicloDaPublicacao!.Value,
        publicacao.Original.PublicadoEm,
        ProjecaoDoPapelDaPublicacao.De(publicacao.Item.Papel)!);
}
