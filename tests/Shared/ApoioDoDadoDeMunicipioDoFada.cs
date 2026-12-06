namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class ApoioDoDadoDeMunicipioDoFada
{
    internal static DadoColetado Dado(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComRotulo("Município").DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.MunicipiosDoFada).Construir();
}
