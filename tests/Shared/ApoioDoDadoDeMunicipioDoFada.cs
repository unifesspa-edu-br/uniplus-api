namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class ApoioDoDadoDeMunicipioDoFada
{
    internal static readonly (string CodigoIbge, string Nome, string Uf) Parauapebas = ("1505536", "Parauapebas", "PA");

    internal static CondicaoGatilho CondicaoDeParauapebas(string dado) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(Parauapebas.CodigoIbge)).Value!;

    internal static DadoColetado Dado(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComRotulo("Município").DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComOrigem(OrigemValoresColeta.MunicipiosDoFada).Construir();
}
