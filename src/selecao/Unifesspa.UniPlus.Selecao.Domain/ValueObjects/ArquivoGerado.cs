namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um arquivo já gravado no armazenamento, à espera de entrar no documento do resultado.</summary>
/// <param name="Anexo">O anexo do resultado a que o arquivo pertence.</param>
/// <param name="Parte">A posição do arquivo no anexo, a partir de 1.</param>
/// <param name="Total">Em quantos arquivos o anexo saiu.</param>
/// <param name="Documento">O registro do arquivo no armazenamento.</param>
/// <param name="Inscricoes">As inscrições que aparecem no arquivo; vazia quando nenhuma aparece.</param>
public sealed record ArquivoGerado(AnexoDoResultado Anexo, int Parte, int Total, DocumentoAPublicar Documento, IReadOnlyList<Guid> Inscricoes);
