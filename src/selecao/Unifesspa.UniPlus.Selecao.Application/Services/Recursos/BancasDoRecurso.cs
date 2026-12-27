namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// As bancas que podem julgar o recurso contra o resultado de uma chamada, com a versão da configuração em que a pessoa foi
/// convocada, que é a que as declara.
/// </summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração da convocação.</param>
/// <param name="QueAtendem">As bancas que julgam a decisão e atendem a modalidade em que a pessoa foi convocada.</param>
/// <param name="Declaradas">As bancas avaliadoras da análise e as declaradas para julgar o recurso.</param>
/// <param name="PrimeiraBancaDaAnalise">A primeira banca da análise contestada, quando identificada.</param>
public sealed record BancasDoRecurso(Guid VersaoConfiguracaoId, IReadOnlyList<BancaDeclarada> QueAtendem, IReadOnlySet<Guid> Declaradas, Guid? PrimeiraBancaDaAnalise);
