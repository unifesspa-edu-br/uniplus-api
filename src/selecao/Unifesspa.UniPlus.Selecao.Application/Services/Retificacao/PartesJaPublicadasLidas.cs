namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Últimas versões em que as partes constaram.</summary>
public sealed record PartesJaPublicadasLidas(IReadOnlyDictionary<string, ExigenciaJaPublicada> Exigencias, IReadOnlyDictionary<string, VersaoConfiguracao> UltimaVersaoDosFormularios);
