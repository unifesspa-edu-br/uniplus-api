namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que o dado precisa ser para ter regras padrão: do administrador e derivado por regra, com as regras
/// conferidas contra o catálogo (<see cref="ValidadorRegrasPadrao"/>).
/// </summary>
internal static class ConferenciaDasRegrasPadraoDoDado
{
    internal static Result Conferir(DadoCandidato dado, IReadOnlyList<RegraDerivacao> regras, CatalogoDeDados catalogo)
    {
        if (dado.SemeadoPeloSistema)
        {
            return Result.Failure(RedefinicaoDoDadoDeSistema.RecusaDaDefinicao);
        }

        return dado.DerivadoPorRegra
            ? ValidadorRegrasPadrao.Validar(dado, regras, catalogo)
            : Result.Failure(new DomainError(
                DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra,
                "Só o dado derivado por regra tem regras padrão."));
    }
}
