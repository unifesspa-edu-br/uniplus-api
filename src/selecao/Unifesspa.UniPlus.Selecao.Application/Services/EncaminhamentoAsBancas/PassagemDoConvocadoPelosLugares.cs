namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Apura se um convocado passa por cada lugar que recebe convocados. A modalidade em que ele foi convocado decide primeiro; as
/// respostas só são lidas quando ela não basta, na versão do formulário que a inscrição fixou. Não grava: o dado calculado que a
/// inscrição ainda não gravou vale só para esta apuração.
/// </summary>
public sealed class PassagemDoConvocadoPelosLugares(IInscricaoRepository inscricoes, ResolucaoDosDadosDasInscricoes resolucao)
{
    /// <returns>Uma resposta por lugar, na ordem recebida; o lugar que a inscrição não permite decidir fica indeterminado.</returns>
    internal async Task<Result<IReadOnlyList<Ternario>>> ApurarAsync(Guid processoSeletivoId, int numeroDaVersao,
        IReadOnlyList<LugarQueRecebeConvocados> lugares, (Guid InscricaoId, string Modalidade) convocado, CancellationToken cancellationToken)
    {
        Dictionary<string, DadoResolvido> modalidade = ModalidadeDoCandidato.SoAModalidade(convocado.Modalidade);
        Ternario[] passagens = [.. lugares.Select(lugar => lugar.Recebe(modalidade))];
        if (!passagens.Contains(Ternario.Indeterminado)) return Result<IReadOnlyList<Ternario>>.Success(passagens);

        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> lidos = await LerRespostasAsync(processoSeletivoId, numeroDaVersao,
            convocado.InscricaoId, DadosQueFaltam(lugares, passagens), modalidade, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<IReadOnlyList<Ternario>>.Failure(lidos.Error!);

        return Result<IReadOnlyList<Ternario>>.Success(lidos.Value!.GetValueOrDefault(convocado.InscricaoId) is { IsSuccess: true } daInscricao
            ? ComAsRespostas(lugares, passagens, daInscricao.Value!.Dados) : passagens);
    }

    private async Task<Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>> LerRespostasAsync(Guid processoSeletivoId, int numeroDaVersao,
        Guid inscricaoId, string[] dadosQueFaltam, Dictionary<string, DadoResolvido> modalidade, CancellationToken cancellationToken)
    {
        IReadOnlyList<InscricaoNaVersaoFixada> enviada = await inscricoes
            .LerEnviadaNaVersaoFixadaAsync(processoSeletivoId, inscricaoId, cancellationToken).ConfigureAwait(false);
        PedidoDeDadosDasInscricoes pedido = new(processoSeletivoId, numeroDaVersao, dadosQueFaltam, enviada) { Informados = modalidade };
        return await resolucao.ResolverAsync(pedido, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Os dados que as condições ainda por decidir citam.</summary>
    private static string[] DadosQueFaltam(IReadOnlyList<LugarQueRecebeConvocados> lugares, Ternario[] passagens) =>
        [.. lugares.Where((_, indice) => passagens[indice] == Ternario.Indeterminado)
            .SelectMany(static lugar => lugar.CondicaoDoPublico!.DadosCitados).Distinct(StringComparer.Ordinal)];

    /// <summary>O que a modalidade já decidiu se mantém: os dados lidos são só os que faltavam.</summary>
    private static Ternario[] ComAsRespostas(
        IReadOnlyList<LugarQueRecebeConvocados> lugares, Ternario[] passagens, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        [.. passagens.Select((passagem, indice) => passagem == Ternario.Indeterminado ? lugares[indice].Recebe(dados) : passagem)];
}
