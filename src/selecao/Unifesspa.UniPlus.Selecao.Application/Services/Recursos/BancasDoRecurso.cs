namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que podem julgar o recurso contra o resultado de uma chamada, com a versão da configuração em que a pessoa foi
/// convocada, que é a que as declara.
/// </summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração da convocação.</param>
/// <param name="QueAtendem">As bancas que julgam a decisão e atendem a modalidade em que a pessoa foi convocada.</param>
/// <param name="Declaradas">As bancas avaliadoras da análise e as declaradas para julgar o recurso.</param>
/// <param name="PrimeiraBancaDaAnalise">A primeira banca da análise contestada, quando identificada.</param>
public sealed record BancasDoRecurso(Guid VersaoConfiguracaoId, IReadOnlyList<BancaDeclarada> QueAtendem, IReadOnlySet<Guid> Declaradas, Guid? PrimeiraBancaDaAnalise)
{
    /// <summary>A configuração da versão da convocação.</summary>
    public required ConfiguracaoPublicada Configuracao { get; init; }

    /// <summary>A modalidade em que a pessoa foi convocada.</summary>
    public GrupoDeVagasDeOrigemView? GrupoDeVagasDaConvocacao { get; init; }

    /// <summary>Se todas são dedicadas a julgar recurso em 1ª instância.</summary>
    internal bool Dedicadas => QueAtendem.Count > 0 && QueAtendem.All(static banca => banca.Tipo.JulgaAPrimeiraInstancia);

    /// <summary>Quem julga, como as avaliadoras declaram; as da mesma análise declaram o mesmo. Nula com bancas dedicadas ou sem declaração.</summary>
    internal BancaQueJulgaORecurso? Declaracao => !Dedicadas && QueAtendem is [var primeira, ..] ? primeira.BancaQueJulgaORecurso : null;
}
