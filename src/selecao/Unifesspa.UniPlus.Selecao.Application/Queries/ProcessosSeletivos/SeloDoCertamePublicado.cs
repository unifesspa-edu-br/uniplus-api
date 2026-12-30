namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using DTOs;

/// <summary>
/// O selo da representação do certame publicado: identifica o conteúdo servido para a
/// revalidação condicional.
/// </summary>
/// <remarks>
/// A versão da projeção e o hash da configuração cobrem o documento divulgado; a situação e os
/// editais cobrem o que a leitura acrescenta. A situação muda com o relógio sem mudar o documento, e
/// sem ela no selo uma revalidação responderia 304 com a situação de quando o cliente leu pela última
/// vez. Os editais mudam quando a cópia ao acervo registra o endereço de um ato — nem o hash nem a versão da projeção
/// se movem —, e sem um resumo deles uma revalidação serviria a lista antiga, sem o endereço. O resumo cobre também os
/// documentos de cada edital, os anexos entre eles. O resumo dos papéis muda quando um
/// ato ganha papel de resultado preliminar ou definitivo.
/// </remarks>
public static class SeloDoCertamePublicado
{
    /// <summary>O selo, já entre aspas, da representação de <paramref name="certame"/>.</summary>
    public static string De(CertamePublicadoDto certame)
    {
        ArgumentNullException.ThrowIfNull(certame);

        return $"\"{certame.VersaoProjecao}:{certame.HashConfiguracao}:{certame.Situacao?.Codigo}:{ResumoDosEditais(certame)}:{ResumoDosPapeis(certame)}\"";
    }

    private static string ResumoDosPapeis(CertamePublicadoDto certame)
    {
        string conteudo = JsonSerializer.Serialize(certame.PapeisPorAto);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(conteudo)), 0, 4).ToLowerInvariant();
    }

    /// <summary>
    /// Resumo curto e estável da lista de editais, na ordem servida: qualquer ato ou endereço a mais,
    /// a menos ou diferente muda o resultado.
    /// </summary>
    private static string ResumoDosEditais(CertamePublicadoDto certame)
    {
        string pares = string.Join(
            ';',
            (certame.EditaisPublicados ?? []).Select(static e => string.Create(
                CultureInfo.InvariantCulture,
                $"{e.AtoId:N}={e.UrlDownload?.OriginalString}[{string.Join(',', e.Documentos.Select(static d => $"{d.Papel}:{d.Nome}:{d.TamanhoBytes}:{d.HashSha256}:{d.UrlDownload.OriginalString}"))}]:{JsonSerializer.Serialize(e.CorrigidaPor)}:{JsonSerializer.Serialize(e.SubstituidaPor)}")));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pares)), 0, 4).ToLowerInvariant();
    }
}
