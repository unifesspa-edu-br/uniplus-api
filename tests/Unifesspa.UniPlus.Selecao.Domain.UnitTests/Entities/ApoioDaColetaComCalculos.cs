namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ApoioDaColetaComCalculos
{
    internal static ConfiguracaoDerivacaoDado Derivacao(string codigo, params string[] citados) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [RegraDerivacaoConfigurada.Criar(0, null,
            [.. citados.Select(citado => CondicaoRegraDerivacao.Criar(0, citado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!]).Value!;

    internal static ColetaDeclarada ComCalculos(ConfiguracaoDeclarada original, params ConfiguracaoDerivacaoDado[] calculos) =>
        new(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, calculos, original.Coleta.ReferenciaTemporalDados);
}
