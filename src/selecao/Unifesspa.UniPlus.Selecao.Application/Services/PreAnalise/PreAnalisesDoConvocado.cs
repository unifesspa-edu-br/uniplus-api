namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Uma pré-análise da pessoa convocada, a banca que a faz e o nome dessa banca.</summary>
internal sealed record PreAnaliseDoConvocadoEncontrada(CadastroRecebido Cadastro, BancaDaEtapa Banca, string BancaNome);

/// <summary>
/// Acha, a partir do cadastro que a banca de análise conduz, as pré-análises da mesma convocação, nas bancas que a versão da chamada
/// liga à análise.
/// </summary>
public sealed class PreAnalisesDoConvocado(LeituraDoCadastroDeQuemConduz cadastros, ICadastrosDaBancaReader reader)
{
    internal async Task<Result<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>>> ListarAsync(
        AtoAutorizadoDaBanca ato, Guid processoSeletivoId, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> daAnalise = await cadastros
            .LerAsync(ato, processoSeletivoId, avaliacaoId, cancellationToken).ConfigureAwait(false);
        return daAnalise.IsFailure
            ? Result<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>>.ValidationFailure(daAnalise.Errors)
            : Result<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>>.Success(
                await DaConvocacaoAsync(daAnalise.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<PreAnaliseDoConvocadoEncontrada>> DaConvocacaoAsync(
        CadastroPermitido daAnalise, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = daAnalise.Recebido.Encaminhamento;
        ConfiguracaoVigente vigente = daAnalise.NaVersao.Versao;
        BancaDaEtapa[] bancas = BancasDaPreAnalise.Da(vigente.Configuracao, encaminhamento.BancaId);
        if (bancas.Length == 0)
        {
            return [];
        }

        IReadOnlyList<CadastroRecebido> recebidos = await reader.ListarDaConvocacaoAsync(
            encaminhamento.ConvocacaoId, [.. bancas.Select(static banca => banca.Id)], cancellationToken).ConfigureAwait(false);
        return [.. recebidos.Select(recebido => Encontrada(vigente, bancas, recebido))];
    }

    private static PreAnaliseDoConvocadoEncontrada Encontrada(
        ConfiguracaoVigente vigente, BancaDaEtapa[] bancas, CadastroRecebido recebido)
    {
        BancaDaEtapa banca = bancas.Single(daPreAnalise => daPreAnalise.Id == recebido.Encaminhamento.BancaId);
        BancaDeclarada declarada = BancasDeclaradasNaConfiguracao.Das(vigente.Configuracao).Single(outra => outra.Id == banca.Id);
        return new(recebido, banca, vigente.BancasDaUnidade.NomeOuCitacaoDe(declarada));
    }
}
