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
        Guid processoSeletivoId, Guid ofertaCursoId, string? dadoDoFada, Guid[] inscricoes, DecisoesDaProjecao decisoes,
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
            .ConfigureAwait(false),
        await SolicitacoesDoFadaAsync(processoSeletivoId, dadoDoFada, inscricoes, decisoes, cancellationToken).ConfigureAwait(false));

    // Sem o dado citado na versão do edital não há o que ler, e o campo não sai.
    private async Task<IReadOnlyDictionary<Guid, bool>?> SolicitacoesDoFadaAsync(
        Guid processoSeletivoId, string? dadoDoFada, Guid[] inscricoes, DecisoesDaProjecao decisoes,
        CancellationToken cancellationToken) =>
        dadoDoFada is null
            ? null
            : await SePermitidoAsync(
                decisoes, nameof(ConvocadoDaPropostaDto.SolicitouFada),
                () => classificacoes.SolicitacoesDoFadaAsync(processoSeletivoId, dadoDoFada, inscricoes, cancellationToken))
                .ConfigureAwait(false);

    private static async Task<IReadOnlyDictionary<Guid, T>?> SePermitidoAsync<T>(
        DecisoesDaProjecao decisoes, string campo, Func<Task<IReadOnlyDictionary<Guid, T>>> ler) =>
        decisoes.PermitePropriedade<ConvocadoDaPropostaDto>(campo) ? await ler().ConfigureAwait(false) : null;
}

/// <summary>
/// Os dados lidos, por inscrição. É nulo o conjunto que quem consulta não pode ver, e o do FADA quando a versão do edital
/// não cita o dado.
/// </summary>
internal sealed record DadosLidosDosConvocados(
    IReadOnlyDictionary<Guid, string> Numeros,
    IReadOnlyDictionary<Guid, string>? Nomes,
    IReadOnlyDictionary<Guid, string>? CpfsMascarados,
    IReadOnlyDictionary<Guid, IReadOnlyList<string>>? ModalidadesConcorridas,
    IReadOnlyDictionary<Guid, bool>? SolicitacoesDoFada)
{
    public override string ToString() => nameof(DadosLidosDosConvocados);
}
