namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Apura se os convocados de uma modalidade passam por cada lugar que recebe convocados. A modalidade em que foram convocados decide
/// primeiro; as respostas só são lidas quando ela não basta, juntas para todos, na versão do formulário que cada inscrição fixou. Não
/// grava: o dado calculado que a inscrição ainda não gravou vale só para esta apuração.
/// </summary>
public sealed class PassagemDoConvocadoPelosLugares(IInscricaoRepository inscricoes, ResolucaoDosDadosDasInscricoes resolucao)
{
    /// <returns>
    /// Por inscrição, uma resposta por lugar, na ordem recebida; o lugar fica indeterminado quando falta na inscrição um dado de que ele
    /// depende. Falha quando o sistema não consegue ler a versão ou as datas de alguma inscrição.
    /// </returns>
    internal async Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>> ApurarAsync(Guid processoSeletivoId, int numeroDaVersao,
        IReadOnlyList<LugarQueRecebeConvocados> lugares, (string Modalidade, IReadOnlyList<Guid> InscricaoIds) convocados,
        CancellationToken cancellationToken)
    {
        Dictionary<string, DadoResolvido> modalidade = ModalidadeDoCandidato.SoAModalidade(convocados.Modalidade);
        Ternario[] pelaModalidade = [.. lugares.Select(lugar => lugar.Recebe(modalidade))];
        Dictionary<Guid, IReadOnlyList<Ternario>> passagens = convocados.InscricaoIds.Distinct()
            .ToDictionary(static id => id, _ => (IReadOnlyList<Ternario>)pelaModalidade);
        if (!pelaModalidade.Contains(Ternario.Indeterminado))
            return Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>.Success(passagens);

        IReadOnlyList<InscricaoNaVersaoFixada> enviadas = await inscricoes
            .LerEnviadasNaVersaoFixadaAsync(processoSeletivoId, [.. passagens.Keys], cancellationToken).ConfigureAwait(false);
        PedidoDeDadosDasInscricoes pedido = new(processoSeletivoId, numeroDaVersao, DadosQueFaltam(lugares, pelaModalidade), enviadas)
        {
            Informados = modalidade,
        };
        return await ComAsRespostasAsync(pedido, lugares, passagens, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>> ComAsRespostasAsync(PedidoDeDadosDasInscricoes pedido,
        IReadOnlyList<LugarQueRecebeConvocados> lugares, Dictionary<Guid, IReadOnlyList<Ternario>> passagens,
        CancellationToken cancellationToken)
    {
        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> lidos = await resolucao
            .ResolverAsync(pedido, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>.Failure(lidos.Error!);
        foreach ((Guid inscricaoId, Result<DadosResolvidosDaInscricao> daInscricao) in lidos.Value!)
        {
            if (daInscricao.IsFailure) return Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>.Failure(daInscricao.Error!);
            passagens[inscricaoId] = ComAsRespostas(lugares, passagens[inscricaoId], daInscricao.Value!.Dados);
        }

        return Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>>.Success(passagens);
    }

    /// <summary>Os dados que as condições ainda por decidir citam.</summary>
    private static string[] DadosQueFaltam(IReadOnlyList<LugarQueRecebeConvocados> lugares, Ternario[] passagens) =>
        [.. lugares.Where((_, indice) => passagens[indice] == Ternario.Indeterminado)
            .SelectMany(static lugar => lugar.CondicaoDoPublico!.DadosCitados).Distinct(StringComparer.Ordinal)];

    /// <summary>O que a modalidade já decidiu se mantém: os dados lidos são só os que faltavam.</summary>
    private static Ternario[] ComAsRespostas(
        IReadOnlyList<LugarQueRecebeConvocados> lugares, IReadOnlyList<Ternario> passagens, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        [.. passagens.Select((passagem, indice) => passagem == Ternario.Indeterminado ? lugares[indice].Recebe(dados) : passagem)];
}
