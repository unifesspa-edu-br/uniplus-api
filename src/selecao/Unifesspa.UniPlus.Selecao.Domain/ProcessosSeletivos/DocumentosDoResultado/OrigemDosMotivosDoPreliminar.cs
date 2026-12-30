namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>A versão e os pareceres do preliminar usados no documento.</summary>
public sealed record OrigemDosMotivosDoPreliminar(Guid VersaoConfiguracaoId, IReadOnlyCollection<Guid> Pareceres);
