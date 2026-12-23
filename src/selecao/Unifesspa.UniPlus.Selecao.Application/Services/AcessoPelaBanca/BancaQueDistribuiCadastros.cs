namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca em que uma pessoa pode assumir um cadastro: a de etapa que atua por ato individual e avalia o mérito, ou que confere e pede
/// reenvio antes da análise. Vale só para assumir: atribuir cadastros e emitir parecer seguem <see cref="BancaQueAvaliaCadastros"/>.
/// </summary>
internal static class BancaQueDistribuiCadastros
{
    /// <summary>A banca na configuração, ou nula quando não é de etapa ou ninguém assume cadastros nela.</summary>
    internal static BancaDaEtapa? Buscar(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).FirstOrDefault(banca => banca.Id == bancaId &&
            banca.Tipo.Papel is PapelDaBanca.AvaliaOMerito or PapelDaBanca.ConfereEPedeReenvio &&
            banca.RegraDeDeliberacao?.Modo == ModoDeDeliberacao.AtoIndividual);
    }
}
