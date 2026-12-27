namespace Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>A chamada que a equipe pode consultar, a fase pedida e a unidade em que a permissão foi conferida.</summary>
internal sealed record ChamadaConsultada(NumeroDaChamada Numero, ChaveLocal FaseChave, Guid UnidadeDaFaseId);

/// <summary>
/// Confere o acesso, a fase e a chamada que a equipe consulta, tudo na mesma leitura da versão publicada. A permissão vale na
/// unidade da fase pedida, e só a fase organizada em chamadas responde. Isso não separa duas fases em chamadas: quem lê o prazo
/// ou as confirmações ainda compara a fase gravada no prazo com a fase pedida.
/// </summary>
public sealed class ConferenciaDaChamadaConsultada(
    ConfiguracaoVigenteDoProcesso configuracoes, IVerificadorDeAcesso verificador, TimeProvider relogio)
{
    /// <summary>
    /// A permissão é conferida de novo, na unidade desta leitura: uma retificação entre a decisão da borda e a consulta pode
    /// ter passado a fase a outra unidade, e a anterior deixa de ler. Cada consulta diz quais permissões a admitem.
    /// </summary>
    internal async Task<Result<ChamadaConsultada>> ConferirAsync(
        Guid processoSeletivoId, Guid faseId, int numeroDaChamada, IReadOnlyList<PermissaoSelecao> permissoes,
        CancellationToken cancellationToken)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await ConferirFaseAsync(
            processoSeletivoId, faseId, permissoes, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<ChamadaConsultada>.ValidationFailure(lida.Errors);
        }

        FaseCronograma fase = lida.Value.Fase;
        Result<NumeroDaChamada> numero = ConferenciaDoPrazoDaManifestacao.ConferirConsulta(fase.OrganizadaEmChamadas, numeroDaChamada);
        return numero.IsFailure
            ? Result<ChamadaConsultada>.ValidationFailure(numero.Errors)
            : Result<ChamadaConsultada>.Success(new(numero.Value!, fase.Chave, fase.UnidadeResponsavel!.OrigemId));
    }

    internal async Task<Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)>> ConferirFaseAsync(
        Guid processoSeletivoId, Guid faseId, IReadOnlyList<PermissaoSelecao> permissoes, CancellationToken cancellationToken)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracoes
            .LerFaseAsync(processoSeletivoId, faseId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return lida;
        }

        FaseCronograma fase = lida.Value.Fase;
        return fase.UnidadeResponsavel is { } unidade
            ? await ConferirNaUnidadeAsync(processoSeletivoId, lida.Value, unidade.OrigemId, permissoes, cancellationToken).ConfigureAwait(false)
            : Result<(ConfiguracaoVigente, FaseCronograma)>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private async Task<Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)>> ConferirNaUnidadeAsync(
        Guid processoSeletivoId, (ConfiguracaoVigente Vigente, FaseCronograma Fase) lida, Guid unidadeId, IReadOnlyList<PermissaoSelecao> permissoes,
        CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirAlgumaAsync(verificador, permissoes,
            AcessoAoProcesso.ResourceDaFase(new UnidadeDaFase(lida.Fase.Id, unidadeId), processoSeletivoId), cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido
            ? Result<(ConfiguracaoVigente, FaseCronograma)>.Success(lida)
            : Result<(ConfiguracaoVigente, FaseCronograma)>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
    }
}
