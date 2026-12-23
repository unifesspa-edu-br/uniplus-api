namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>A chamada que a equipe pode consultar e a unidade em que a permissão foi conferida.</summary>
internal sealed record ChamadaConsultada(NumeroDaChamada Numero, Guid UnidadeDaFaseId);

/// <summary>
/// Confere o acesso, a fase e a chamada que a equipe consulta, tudo na mesma leitura da versão publicada. O prazo e as
/// confirmações são do processo e da chamada, e a permissão vale na unidade da fase: por isso só responde a fase organizada
/// em chamadas, e não a de outra unidade do mesmo processo.
/// </summary>
public sealed class ConferenciaDaChamadaConsultada(
    ConfiguracaoVigenteDoProcesso configuracoes, IVerificadorDeAcesso verificador, TimeProvider relogio)
{
    /// <summary>
    /// A permissão é conferida de novo, na unidade desta leitura: uma retificação entre a decisão da borda e a consulta pode
    /// ter passado a fase a outra unidade, e a anterior deixa de ler.
    /// </summary>
    internal async Task<Result<ChamadaConsultada>> ConferirAsync(
        Guid processoSeletivoId, Guid faseId, int numeroDaChamada, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(processoSeletivoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<ChamadaConsultada>.Failure(vigente.Error!);
        }

        FaseCronograma? fase = vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Id == faseId);
        return fase?.UnidadeResponsavel is { } unidade
            ? await ConferirNaUnidadeAsync(processoSeletivoId, fase, unidade.OrigemId, numeroDaChamada, cancellationToken).ConfigureAwait(false)
            : Result<ChamadaConsultada>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private async Task<Result<ChamadaConsultada>> ConferirNaUnidadeAsync(
        Guid processoSeletivoId, FaseCronograma fase, Guid unidadeId, int numeroDaChamada, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await verificador.ExigirAsync(PermissaoSelecao.ManifestacoesDeInteresseConsultar.Requisito,
            AcessoAoProcesso.ResourceDaFase(new UnidadeDaFase(fase.Id, unidadeId), processoSeletivoId), cancellationToken).ConfigureAwait(false);
        if (acesso != ResultadoDoAcesso.Permitido)
        {
            return Result<ChamadaConsultada>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
        }

        Result<NumeroDaChamada> numero = ConferenciaDoPrazoDaManifestacao.ConferirConsulta(fase.OrganizadaEmChamadas, numeroDaChamada);
        return numero.IsFailure
            ? Result<ChamadaConsultada>.ValidationFailure(numero.Errors)
            : Result<ChamadaConsultada>.Success(new(numero.Value!, unidadeId));
    }
}
