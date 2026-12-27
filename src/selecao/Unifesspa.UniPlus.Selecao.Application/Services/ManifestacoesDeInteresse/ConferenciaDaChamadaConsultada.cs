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
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracoes
            .LerFaseAsync(processoSeletivoId, faseId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<ChamadaConsultada>.Failure(lida.Error!);
        }

        FaseCronograma fase = lida.Value.Fase;
        return fase.UnidadeResponsavel is { } unidade
            ? await ConferirNaUnidadeAsync(processoSeletivoId, fase, unidade.OrigemId, numeroDaChamada, permissoes, cancellationToken).ConfigureAwait(false)
            : Result<ChamadaConsultada>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private async Task<Result<ChamadaConsultada>> ConferirNaUnidadeAsync(
        Guid processoSeletivoId, FaseCronograma fase, Guid unidadeId, int numeroDaChamada, IReadOnlyList<PermissaoSelecao> permissoes,
        CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirAlgumaAsync(verificador, permissoes,
            AcessoAoProcesso.ResourceDaFase(new UnidadeDaFase(fase.Id, unidadeId), processoSeletivoId), cancellationToken).ConfigureAwait(false);
        if (acesso != ResultadoDoAcesso.Permitido)
        {
            return Result<ChamadaConsultada>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
        }

        Result<NumeroDaChamada> numero = ConferenciaDoPrazoDaManifestacao.ConferirConsulta(fase.OrganizadaEmChamadas, numeroDaChamada);
        return numero.IsFailure
            ? Result<ChamadaConsultada>.ValidationFailure(numero.Errors)
            : Result<ChamadaConsultada>.Success(new(numero.Value!, fase.Chave, unidadeId));
    }
}
