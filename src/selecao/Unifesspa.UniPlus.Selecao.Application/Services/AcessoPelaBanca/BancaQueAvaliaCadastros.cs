namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca em que cada cadastro fica com uma pessoa avaliadora, que decide sobre ele: a de etapa que avalia o mérito por ato individual. A
/// banca que decide por votação do colegiado e a que julga recurso, confere e pede reenvio ou importa dados não entram.
/// </summary>
internal static class BancaQueAvaliaCadastros
{
    /// <summary>A banca na configuração, ou nula quando não é de etapa ou não avalia cadastros.</summary>
    internal static BancaDaEtapa? Buscar(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).FirstOrDefault(banca => banca.Id == bancaId &&
            banca.Tipo.Papel == PapelDaBanca.AvaliaOMerito && banca.RegraDeDeliberacao?.Modo == ModoDeDeliberacao.AtoIndividual);
    }
}
