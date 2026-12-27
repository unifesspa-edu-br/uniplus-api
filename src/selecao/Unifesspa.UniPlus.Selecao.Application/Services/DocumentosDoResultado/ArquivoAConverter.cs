namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um arquivo do documento do resultado, pronto para virar PDF.</summary>
/// <param name="Parte">A posição do arquivo no anexo, a partir de 1.</param>
/// <param name="Total">Em quantos arquivos o anexo sai.</param>
/// <param name="Inscricoes">As inscrições que aparecem no arquivo, sem repetir; vazia quando nenhuma aparece.</param>
/// <param name="MontarTabelas">
/// Escreve as tabelas a cada chamada, para que as de todos os arquivos não fiquem na memória ao mesmo tempo.
/// </param>
internal sealed record ArquivoAConverter(
    AnexoDoResultado Anexo, int Parte, int Total, string NomeDoArquivo, IReadOnlyList<Guid> Inscricoes, Func<DocumentoComTabelas> MontarTabelas);
