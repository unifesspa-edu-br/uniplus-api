namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

internal static class MarcasDaConferencia
{
    internal static IEnumerable<FieldError> Recusas(PapelDaBanca? papel, DeclaracaoDoTipoDeBanca declaracao)
    {
        if (papel != PapelDaBanca.ConfereEPedeReenvio)
        {
            yield break;
        }

        if (declaracao.ExigeDuasOuMaisBancas == true)
        {
            yield return Recusa("exigeDuasOuMaisBancas", "Exige duas ou mais bancas");
        }

        if (declaracao.EncerraRecursoNaPrimeiraInstancia == true)
        {
            yield return Recusa("encerraRecursoNaPrimeiraInstancia", "Encerra o recurso na 1ª instância");
        }
    }

    private static FieldError Recusa(string campo, string opcao) => new(campo, new DomainError(
        TipoBancaErrorCodes.MarcaIncompativelComConferencia,
        $"O tipo de banca que confere e pede reenvio não pode ter a opção \"{opcao}\" ligada. Desligue essa opção."));
}
