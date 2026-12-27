namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

/// <summary>Pede a geração, em segundo plano, dos arquivos de um documento do resultado já registrado.</summary>
public sealed record GerarDocumentoDoResultado(Guid DocumentoId);
