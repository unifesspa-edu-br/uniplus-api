namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê a unidade que cuida das bancas na <b>versão publicada vigente</b> do processo: as ações de compor a banca seguem a unidade
/// que a etapa declara e, sem ela, a da fase. A publicação segue a unidade da fase, por
/// <see cref="IUnidadeDaFaseNaVersaoVigente"/>. Devolve <see langword="null"/> quando a fase ou a etapa não se resolve no processo,
/// ou quando nenhuma unidade cuida das bancas.
/// </summary>
public interface IUnidadeDasBancasNaVersaoVigente
{
    /// <summary>A unidade que cuida das bancas da própria fase, que é a da fase.</summary>
    Task<UnidadeDaFase?> DaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken = default);

    /// <summary>A fase que contém a etapa, com a unidade que a etapa declara ou, sem ela, a da fase.</summary>
    Task<UnidadeDaFase?> DaEtapaAsync(Guid processoId, Guid etapaId, CancellationToken cancellationToken = default);
}
