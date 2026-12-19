namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ResumoDaEdicaoDoEnem(
    string EdicaoCodigo, int TotalDeInscricoes, ResumoDoUltimoEnvio? UltimoEnvio,
    int PartesRecebidas, int TotalDeOcorrencias, int ConflitosPendentes);

public sealed record ResumoDoUltimoEnvio(Guid Id, DateTimeOffset GeradoEm, int TotalDeCpfs, int TotalDePartes);
