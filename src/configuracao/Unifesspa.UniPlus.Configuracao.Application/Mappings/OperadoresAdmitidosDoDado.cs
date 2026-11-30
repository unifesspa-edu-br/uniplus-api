namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Os operadores que uma condição de regra pode usar sobre um dado do catálogo, com o rótulo no sentido da
/// quantidade de valores do dado. É o ponto único dessa lista: a consulta pública e a manutenção a devolvem por aqui.
/// </summary>
public static class OperadoresAdmitidosDoDado
{
    /// <summary>
    /// Os operadores do dado, na ordem em que a tela os oferece; o primeiro é o padrão da condição nova. Vazia
    /// quando o dado não é citável em regra (texto, data, endereço).
    /// </summary>
    public static IReadOnlyList<CodigoComRotulo<Operador>> De(DadoCandidato dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        if (VocabularioDoCatalogo.TipoNoVocabulario(dado) is not { } dominio)
        {
            return [];
        }

        return [.. OperadoresDoDado.Admitidos(dominio)
            .Select(operador => OperadoresDoDado.ComRotulo(operador, dado.Cardinalidade))];
    }
}
