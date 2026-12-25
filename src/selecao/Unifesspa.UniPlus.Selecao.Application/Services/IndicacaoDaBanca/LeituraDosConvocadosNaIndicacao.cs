namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a consulta e a indicação leem dos convocados das chamadas. Não confere acesso: quem chama já autorizou.</summary>
public sealed class LeituraDosConvocadosNaIndicacao(IConvocacaoReader convocacoes, IPreenchimentoDaConvocacaoRepository preenchimentos,
    IEncaminhamentosDaConvocacaoRepository encaminhamentos, PassagemDoConvocadoPelosLugares passagem)
{
    internal Task<IReadOnlyList<ConvocacaoView>> DaChamadaAsync(ChamadaNaIndicacao chamada, CancellationToken cancellationToken) =>
        convocacoes.DaChamadaAsync(chamada.Chamada.ChamadaId, cancellationToken);

    internal Task<IReadOnlyList<ConvocacaoView>> DasChamadasAsync(IReadOnlyCollection<Guid> chamadaIds, CancellationToken cancellationToken) =>
        convocacoes.DasChamadasAsync(chamadaIds, cancellationToken);

    internal async Task<SituacaoDosConvocados> SituacaoAsync(IReadOnlyCollection<ConvocacaoView> convocados, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. convocados.Select(static convocado => convocado.Id)];
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> envios = await preenchimentos
            .ListarSituacoesDasConvocacoesAsync(ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid> bancas = await encaminhamentos
            .ListarBancasDasConvocacoesAsync(ids, cancellationToken).ConfigureAwait(false);
        return new(envios.ToLookup(static envio => envio.ConvocacaoId), bancas);
    }

    /// <summary>
    /// Por convocação, se a pessoa passa pela fase ou etapa da análise; indeterminado quando falta um dado na inscrição. Quem foi
    /// convocado na mesma modalidade é apurado junto.
    /// </summary>
    /// <param name="convocados">Convocações de um mesmo processo, de chamadas que seguem a versão informada.</param>
    /// <param name="lugar">A fase ou etapa, como essa versão a declara.</param>
    /// <param name="numeroDaVersao">A versão do edital que as chamadas seguem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<IReadOnlyDictionary<Guid, Ternario>> PassamAsync(IReadOnlyCollection<ConvocacaoView> convocados,
        LugarQueRecebeConvocados lugar, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Ternario> porConvocacao = [];
        foreach (IGrouping<string, ConvocacaoView> daModalidade in convocados
            .GroupBy(static convocacao => convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, StringComparer.Ordinal))
        {
            IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>> porInscricao = await ApurarAsync(
                daModalidade.First().ProcessoSeletivoId, numeroDaVersao, lugar,
                (daModalidade.Key, [.. daModalidade.Select(static convocacao => convocacao.InscricaoId)]), cancellationToken).ConfigureAwait(false);
            foreach (ConvocacaoView convocacao in daModalidade) porConvocacao[convocacao.Id] = porInscricao[convocacao.InscricaoId][0];
        }

        return porConvocacao;
    }

    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>> ApurarAsync(Guid processoId, int numeroDaVersao,
        LugarQueRecebeConvocados lugar, (string Modalidade, IReadOnlyList<Guid> InscricaoIds) convocados, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>> apurada = await passagem
            .ApurarAsync(processoId, numeroDaVersao, [lugar], convocados, cancellationToken).ConfigureAwait(false);
        return apurada.IsSuccess
            ? apurada.Value!
            : throw new InvalidOperationException($"Não foi possível apurar por quais etapas o convocado passa: {apurada.Error!.Code}.");
    }
}
