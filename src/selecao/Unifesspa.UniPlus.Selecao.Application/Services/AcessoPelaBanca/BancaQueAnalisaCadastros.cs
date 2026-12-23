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
    internal static BancaDaEtapa? QueAnalisa(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        QueAnalisam(configuracao).FirstOrDefault(banca => banca.Id == bancaId);

    /// <summary>Se quem compõe a banca decide em conjunto, por votação, e por isso lê todos os cadastros sem assumir nenhum.</summary>
    internal static bool DecidePorVotacao(BancaDaEtapa banca) => banca.RegraDeDeliberacao?.Modo == ModoDeDeliberacao.ColegiadaComVotacao;

    /// <summary>A banca na configuração, ou nula quando ela não distribui cadastros.</summary>
    internal static BancaDaEtapa? QueDistribui(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        QueDistribuem(configuracao).FirstOrDefault(banca => banca.Id == bancaId);

    /// <summary>As bancas da configuração que distribuem cadastros.</summary>
    internal static IEnumerable<BancaDaEtapa> QueDistribuem(ConfiguracaoPublicada configuracao) =>
        QueAnalisam(configuracao).Where(static banca => banca.RegraDeDeliberacao!.Modo == ModoDeDeliberacao.AtoIndividual);

    /// <summary>As bancas da configuração que fazem a avaliação biopsicossocial, por ato individual ou por votação.</summary>
    internal static IEnumerable<BancaDaEtapa> QueFazemAvaliacaoBiopsicossocial(ConfiguracaoPublicada configuracao) =>
        QueAnalisam(configuracao).Where(static banca => banca.Tipo.Codigo == TipoDeBanca.AvaliacaoBiopsicossocial);

    /// <summary>A banca na configuração, ou nula quando ela não lê cadastros.</summary>
    internal static BancaDaEtapa? QueLe(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        QueLeem(configuracao).FirstOrDefault(banca => banca.Id == bancaId);

    /// <summary>As bancas da configuração que leem cadastros: as que os analisam e a de pré-análise, que os confere e pede reenvio.</summary>
    internal static IEnumerable<BancaDaEtapa> QueLeem(ConfiguracaoPublicada configuracao) =>
        QueAnalisam(configuracao).Union(BancaEmQueSeAssumeCadastro.Das(configuracao));

    /// <summary>As bancas da configuração que analisam cadastros, por ato individual ou por votação.</summary>
    internal static IEnumerable<BancaDaEtapa> QueAnalisam(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).Where(static banca =>
            banca.Tipo.Papel == PapelDaBanca.AvaliaOMerito && banca.RegraDeDeliberacao is not null);
    }
}
