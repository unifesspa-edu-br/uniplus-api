namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um arquivo do documento do resultado, ainda por gerar.</summary>
/// <param name="Parte">A posição do arquivo entre os do mesmo anexo e formato, a partir de 1.</param>
/// <param name="Total">Em quantos arquivos o anexo sai no formato.</param>
/// <param name="Inscricoes">As inscrições que aparecem no arquivo, sem repetir; vazia quando nenhuma aparece.</param>
internal abstract record ArquivoAConverter(
    AnexoDoResultado Anexo, int Parte, int Total, string NomeDoArquivo, IReadOnlyList<Guid> Inscricoes)
{
    public abstract FormatoDeDocumento Formato { get; }
}

/// <summary>Um arquivo que vira PDF.</summary>
/// <param name="MontarTabelas">
/// Escreve as tabelas a cada chamada, para que as de todos os arquivos não fiquem na memória ao mesmo tempo.
/// </param>
internal sealed record ArquivoPdfAConverter(
    AnexoDoResultado Anexo, int Parte, int Total, string NomeDoArquivo, IReadOnlyList<Guid> Inscricoes, Func<DocumentoComTabelas> MontarTabelas)
    : ArquivoAConverter(Anexo, Parte, Total, NomeDoArquivo, Inscricoes)
{
    public override FormatoDeDocumento Formato => FormatoDeDocumento.Pdf;
}

/// <summary>A planilha de um anexo, que o traz inteiro num arquivo só.</summary>
/// <param name="Planilha">As linhas dela só são escritas quando o arquivo é gerado.</param>
internal sealed record ArquivoDePlanilhaAConverter(
    AnexoDoResultado Anexo, string NomeDoArquivo, IReadOnlyList<Guid> Inscricoes, PlanilhaDoResultado Planilha)
    : ArquivoAConverter(Anexo, Parte: 1, Total: 1, NomeDoArquivo, Inscricoes)
{
    public override FormatoDeDocumento Formato => FormatoDeDocumento.Ods;
}
