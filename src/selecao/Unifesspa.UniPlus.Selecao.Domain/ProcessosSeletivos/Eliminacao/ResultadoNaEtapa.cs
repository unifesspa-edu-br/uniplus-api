namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

/// <summary>
/// A nota já está cortada na precisão do edital.
/// </summary>
public sealed record ResultadoNaEtapa(Guid EtapaId, decimal? NotaNaPrecisaoDoEdital, bool Faltou);
