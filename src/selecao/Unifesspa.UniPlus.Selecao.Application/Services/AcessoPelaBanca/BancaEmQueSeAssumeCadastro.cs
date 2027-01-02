namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca em que cada cadastro fica com uma pessoa, que o lê e o assume: a de etapa que atua por ato individual e avalia o mérito, ou que
/// confere e pede reenvio antes da análise. A atribuição usa essas bancas; o parecer segue <see cref="BancaQueAnalisaCadastros.QueDistribui"/>.
/// </summary>
internal static class BancaEmQueSeAssumeCadastro
{
    /// <summary>As bancas da configuração que têm cadastros.</summary>
    internal static IEnumerable<BancaDaEtapa> Das(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).Where(static banca =>
            banca.Tipo.Papel is PapelDaBanca.AvaliaOMerito or PapelDaBanca.ConfereEPedeReenvio &&
            banca.RegraDeDeliberacao?.Modo == ModoDeDeliberacao.AtoIndividual);
    }

    /// <summary>A banca na configuração, ou nula quando não é de etapa ou não tem cadastros.</summary>
    internal static BancaDaEtapa? Buscar(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        Das(configuracao).FirstOrDefault(banca => banca.Id == bancaId);
}
