namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca que analisa cadastros é a de etapa que avalia o mérito, por ato individual ou por votação do colegiado. A que julga recurso,
/// confere documento ou importa dados não analisa. Só a de ato individual distribui os cadastros entre as pessoas avaliadoras.
/// </summary>
internal static class BancaQueAnalisaCadastros
{
    /// <summary>A banca na configuração, ou nula quando não é de etapa ou não analisa cadastros.</summary>
    internal static BancaDaEtapa? QueAnalisa(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).FirstOrDefault(banca => banca.Id == bancaId &&
            banca.Tipo.Papel == PapelDaBanca.AvaliaOMerito && banca.RegraDeDeliberacao is not null);
    }

    /// <summary>A banca na configuração, ou nula quando ela não distribui cadastros.</summary>
    internal static BancaDaEtapa? QueDistribui(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        QueAnalisa(configuracao, bancaId) is { RegraDeDeliberacao.Modo: ModoDeDeliberacao.AtoIndividual } banca ? banca : null;
}
