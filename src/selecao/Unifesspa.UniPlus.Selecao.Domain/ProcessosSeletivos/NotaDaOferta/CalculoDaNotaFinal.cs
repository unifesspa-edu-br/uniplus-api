namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Calcula a nota final: aplica o acréscimo do Fator de Atenuação das Desigualdades de Acesso e corta o resultado uma só vez, na
/// precisão do edital.
/// </summary>
public static class CalculoDaNotaFinal
{
    private static readonly FrozenDictionary<(string Codigo, string Versao), Func<MediaPonderada, ConfiguracaoDoFada, MediaPonderada>> Funcoes =
        new Dictionary<(string, string), Func<MediaPonderada, ConfiguracaoDoFada, MediaPonderada>>
        {
            { (RegraDoFada.Multiplicativo.Codigo(), VersoesDasRegrasDoCatalogo.Primeira), Multiplicar },
        }.ToFrozenDictionary();

    /// <summary>Se há cálculo para a regra do acréscimo naquela versão.</summary>
    public static bool Possui(string codigo, string versao) => Funcoes.ContainsKey((codigo, versao));

    /// <summary>
    /// Se há cálculo para o acréscimo como o processo o declarou. O teto declarado não tem cálculo: nenhuma regra diz como aplicá-lo.
    /// </summary>
    public static bool PossuiPara(ConfiguracaoDoFada fada)
    {
        ArgumentNullException.ThrowIfNull(fada);
        return fada.Teto is null && Possui(fada.Regra.Codigo, fada.Regra.Versao);
    }

    /// <param name="acrescimo">
    /// O acréscimo de quem tem direito a ele; nulo quando o processo não o aplica ou quando a pessoa não tem direito.
    /// </param>
    /// <exception cref="InvalidOperationException">Não há cálculo para o acréscimo declarado.</exception>
    public static NotaFinalDaOferta Calcular(MediaPonderada media, PrecisaoDaNotaDoEdital precisao, ConfiguracaoDoFada? acrescimo)
    {
        ArgumentNullException.ThrowIfNull(media);
        ArgumentNullException.ThrowIfNull(precisao);
        decimal semAcrescimo = precisao.Cortar(media);
        return acrescimo is null
            ? new(semAcrescimo, semAcrescimo, AcrescimoAplicado: false)
            : new(precisao.Cortar(ComAcrescimo(media, acrescimo)), semAcrescimo, AcrescimoAplicado: true);
    }

    private static MediaPonderada ComAcrescimo(MediaPonderada media, ConfiguracaoDoFada acrescimo) =>
        PossuiPara(acrescimo)
            ? Funcoes[(acrescimo.Regra.Codigo, acrescimo.Regra.Versao)](media, acrescimo)
            : throw new InvalidOperationException(
                $"Não há cálculo para o acréscimo declarado: regra {acrescimo.Regra.Codigo}, versão {acrescimo.Regra.Versao}, {(acrescimo.Teto is null ? "sem" : "com")} teto.");

    // O fator multiplica a soma, e não a média já dividida: assim a conta tem uma divisão só, a do corte.
    private static MediaPonderada Multiplicar(MediaPonderada media, ConfiguracaoDoFada acrescimo) =>
        new(media.SomaPonderada * acrescimo.Fator, media.SomaDosPesos);
}
