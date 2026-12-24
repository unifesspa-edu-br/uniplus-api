namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A banca que marca sessões é a de etapa que recebe as pessoas convocadas, por ato individual ou por votação: a que avalia o mérito e a que
/// confere e pede reenvio. Se ela pode agendar em uma chamada depende da forma que declara na versão que a chamada segue.
/// </summary>
internal static class BancaComSessoes
{
    /// <summary>A banca na configuração, ou nula quando não é de etapa ou não recebe convocados.</summary>
    internal static BancaDaEtapa? NaConfiguracao(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return QueRecebemConvocados(configuracao).FirstOrDefault(banca => banca.Id == bancaId);
    }

    /// <summary>A etapa do edital que tem a banca na configuração, ou nula quando nenhuma a tem.</summary>
    internal static EtapaProcesso? EtapaDaBanca(ConfiguracaoPublicada configuracao, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Bancas.Any(banca => banca.Id == bancaId));
    }

    /// <summary>A forma da sessão que a banca declara na configuração, ou nula quando não declara nenhuma.</summary>
    internal static FormaDaSessao? FormaDeclarada(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        NaConfiguracao(configuracao, bancaId)?.Sessao is { } sessao ? CatalogoDe<FormaDaSessao>.Obter(sessao.Forma) : null;

    /// <summary>As bancas de etapa da configuração que recebem as pessoas convocadas.</summary>
    internal static IEnumerable<BancaDaEtapa> QueRecebemConvocados(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas).Where(static banca => banca.Tipo.RecebeConvocados);
    }
}
