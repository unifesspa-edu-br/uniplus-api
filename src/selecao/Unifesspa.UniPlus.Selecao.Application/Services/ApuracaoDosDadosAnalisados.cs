namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura quais dados de uma inscrição uma banca de etapa analisa, na versão da configuração informada. Lê só as respostas que o público
/// da etapa e as exigências que a banca abre citam, não autoriza nem grava: quem chama já decidiu a permissão.
/// </summary>
public sealed class ApuracaoDosDadosAnalisados(IInscricaoRepository inscricoes, ResolucaoDosDadosDasInscricoes resolucao)
{
    /// <returns>Nenhum dado quando a inscrição não foi enviada ou quando não há como avaliar as respostas dela.</returns>
    internal async Task<DadosAnalisados> ApurarAsync(Guid processoSeletivoId, ConfiguracaoVigente versao, BancaDaEtapa banca,
        (Guid InscricaoId, string Modalidade) convocado, CancellationToken cancellationToken)
    {
        EtapaProcesso etapa = versao.Configuracao.Avaliacao.Etapas.Single(candidata => candidata.Id == banca.EtapaProcessoId);
        DadosQueAEtapaAnalisa daEtapa = new(etapa.CondicaoDoPublico, ExigenciasDaBanca.De(versao.Configuracao, banca),
            versao.Configuracao, ProtecaoVigenteDasExigenciasDoProcesso.ClassificacaoDosDerivados(versao.DadosDerivados));
        PedidoDeDadosDasInscricoes pedido = new(processoSeletivoId, versao.NumeroDaVersao, daEtapa.CitacoesDosDocumentos,
            await EnviadaAsync(processoSeletivoId, convocado.InscricaoId, cancellationToken).ConfigureAwait(false))
        {
            Informados = ModalidadeDoCandidato.SoAModalidade(convocado.Modalidade),
            ComFormularioAvaliado = true,
        };

        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> resolvidos = await resolucao.ResolverAsync(pedido, cancellationToken).ConfigureAwait(false);
        return resolvidos.IsSuccess && resolvidos.Value!.TryGetValue(convocado.InscricaoId, out Result<DadosResolvidosDaInscricao>? daInscricao) && daInscricao.IsSuccess
            ? daEtapa.Apurar(daInscricao.Value!.FormularioAvaliado)
            : DadosAnalisados.Nenhum;
    }

    private async Task<IReadOnlyList<InscricaoNaVersaoFixada>> EnviadaAsync(Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes
            .ObterResumosAsync(processoSeletivoId, [inscricaoId], new(false, false), cancellationToken).ConfigureAwait(false);
        return [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada).Select(InscricaoNaVersaoFixada.De)];
    }
}
