namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que o dado precisa ser para ter regras padrão: do administrador e derivado por regra, com as regras
/// conferidas contra o catálogo (<see cref="ValidadorRegrasPadrao"/>).
/// </summary>
internal static class ConferenciaDasRegrasPadraoDoDado
{
    internal static Result Conferir(DadoCandidato dado, IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo)
    {
        DomainError? recusa = RecusaDoEstadoDoDado(dado);
        return recusa is null
            ? ValidadorRegrasPadrao.Validar(dado, regras, catalogo)
            : Result.ValidationFailure([.. ValidadorRegrasPadrao.ConferirCitacoesDoPedido(dado.Codigo, regras, catalogo),
                new FieldError(null, recusa)]);
    }
    private static DomainError? RecusaDoEstadoDoDado(DadoCandidato dado)
    {
        if (dado.SemeadoPeloSistema) return RedefinicaoDoDadoDeSistema.RecusaDaDefinicao;
        return dado.DerivadoPorRegra ? null : new DomainError(
            DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra,
            "Só o dado derivado por regra tem regras padrão.");
    }
}
