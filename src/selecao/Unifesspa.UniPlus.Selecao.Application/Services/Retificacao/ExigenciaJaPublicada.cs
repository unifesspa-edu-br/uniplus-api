namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A exigência e a última versão em que constou.</summary>
public sealed record ExigenciaJaPublicada(Guid ExigenciaId, VersaoConfiguracao UltimaVersao);
