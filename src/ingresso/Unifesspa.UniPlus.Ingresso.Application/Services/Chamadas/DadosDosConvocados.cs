namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Lê na Seleção os dados das pessoas de um curso, só os que quem consulta pode ver: o que não foi permitido não é lido
/// nem decifrado. Quem chama já registrou o acesso às inscrições.
/// </summary>
public sealed class DadosDosConvocados(
    INumerosDasInscricoes numeros, IIdentificacaoDasInscricoes identificacoes, IClassificacaoDefinitivaPublicada classificacoes)
{
    internal async Task<DadosLidosDosConvocados> LerAsync(
        Guid processoSeletivoId, Guid ofertaCursoId, Guid[] inscricoes, DecisoesDaProjecao decisoes,
        CancellationToken cancellationToken) => new(
        await numeros.LerAsync(processoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false),
        await SePermitidoAsync(
            decisoes, nameof(ConvocadoDaPropostaDto.Nome),
            () => identificacoes.LerNomesAsync(processoSeletivoId, inscricoes, cancellationToken)).ConfigureAwait(false),
        await SePermitidoAsync(
            decisoes, nameof(ConvocadoDaPropostaDto.CpfMascarado),
            () => identificacoes.LerCpfsMascaradosAsync(processoSeletivoId, inscricoes, cancellationToken)).ConfigureAwait(false),
        await SePermitidoAsync(
            decisoes, nameof(ConvocadoDaPropostaDto.ModalidadesConcorridas),
            () => classificacoes.ModalidadesConcorridasAsync(processoSeletivoId, ofertaCursoId, inscricoes, cancellationToken))
            .ConfigureAwait(false));

    private static async Task<IReadOnlyDictionary<Guid, T>?> SePermitidoAsync<T>(
        DecisoesDaProjecao decisoes, string campo, Func<Task<IReadOnlyDictionary<Guid, T>>> ler) =>
        decisoes.PermitePropriedade<ConvocadoDaPropostaDto>(campo) ? await ler().ConfigureAwait(false) : null;
}

/// <summary>Os dados lidos, por inscrição. O conjunto que quem consulta não pode ver é nulo.</summary>
internal sealed record DadosLidosDosConvocados(
    IReadOnlyDictionary<Guid, string> Numeros,
    IReadOnlyDictionary<Guid, string>? Nomes,
    IReadOnlyDictionary<Guid, string>? CpfsMascarados,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>>? ModalidadesConcorridas)
{
    public override string ToString() => nameof(DadosLidosDosConvocados);
}
