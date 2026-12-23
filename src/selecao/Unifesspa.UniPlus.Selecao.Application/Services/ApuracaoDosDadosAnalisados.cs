namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura quais dados de uma inscrição uma etapa analisa, na versão da configuração informada. Lê só as respostas que o público e as
/// exigências da etapa citam, não autoriza nem grava: quem chama já decidiu a permissão.
/// </summary>
public sealed class ApuracaoDosDadosAnalisados(IInscricaoRepository inscricoes, ApuracaoPorVersaoDoFormulario apuracao)
{
    /// <returns>Nenhum dado quando a inscrição não foi enviada ou quando não há como avaliar as respostas dela.</returns>
    internal async Task<DadosAnalisados> ApurarAsync(Guid processoSeletivoId, ConfiguracaoVigente versao, EtapaProcesso etapa,
        (Guid InscricaoId, string Modalidade) convocado, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes
            .ObterResumosAsync(processoSeletivoId, [convocado.InscricaoId], new(false, false), cancellationToken).ConfigureAwait(false);
        DadosQueAEtapaAnalisa daEtapa = new(
            etapa, versao.Configuracao, ProtecaoVigenteDasExigenciasDoProcesso.ClassificacaoDosDerivados(versao.DadosDerivados));

        Result<Dictionary<Guid, Result<DadosAnalisados>>> apurados = await apuracao.ApurarAsync(
            processoSeletivoId, versao.NumeroDaVersao, [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada)],
            contexto => new DadosAnalisadosNaVersaoFixada(contexto, daEtapa, convocado.Modalidade), cancellationToken).ConfigureAwait(false);

        return apurados.IsSuccess && apurados.Value!.TryGetValue(convocado.InscricaoId, out Result<DadosAnalisados>? daInscricao) && daInscricao.IsSuccess
            ? daInscricao.Value!
            : DadosAnalisados.Nenhum;
    }
}
