namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;

using System.IO.Compression;
using System.Text;
using System.Xml;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Monta o arquivo ODS: um pacote compactado com o tipo de mídia, o índice das partes e as partes em XML.</summary>
internal sealed class GeradorDePlanilhaOds : IGeradorDePlanilha
{
    // Fixa, para o mesmo conteúdo dar o mesmo arquivo, com o mesmo SHA-256.
    private static readonly DateTimeOffset DataDasEntradas = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly XmlWriterSettings OpcoesDoXml = new() { Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false) };

    public byte[] Gerar(PlanilhaDoResultado planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);

        using MemoryStream arquivo = new();
        using (ZipArchive pacote = new(arquivo, ZipArchiveMode.Create, leaveOpen: true))
        {
            EscreverPacote(pacote, planilha);
        }

        return arquivo.ToArray();
    }

    private static void EscreverPacote(ZipArchive pacote, PlanilhaDoResultado planilha)
    {
        EscreverTipoDeMidia(pacote);
        EscreverXml(pacote, "META-INF/manifest.xml", PartesFixasDaPlanilhaOds.Manifesto);
        EscreverXml(pacote, "content.xml", xml => ConteudoDaPlanilhaOds.Escrever(xml, planilha));
        EscreverXml(pacote, "styles.xml", PartesFixasDaPlanilhaOds.Estilos);
        EscreverXml(pacote, "meta.xml", xml => PartesFixasDaPlanilhaOds.Metadados(xml, planilha.Titulo));
    }

    // O formato é reconhecido pelos bytes iniciais do arquivo: esta entrada vem primeiro e sem compressão.
    private static void EscreverTipoDeMidia(ZipArchive pacote)
    {
        using Stream destino = Entrada(pacote, "mimetype", CompressionLevel.NoCompression).Open();
        destino.Write(Encoding.ASCII.GetBytes(TiposDeMidiaDeArquivo.Ods));
    }

    private static void EscreverXml(ZipArchive pacote, string nome, Action<XmlWriter> escrever)
    {
        using Stream destino = Entrada(pacote, nome, CompressionLevel.Optimal).Open();
        using XmlWriter xml = XmlWriter.Create(destino, OpcoesDoXml);
        escrever(xml);
    }

    private static ZipArchiveEntry Entrada(ZipArchive pacote, string nome, CompressionLevel compressao)
    {
        ZipArchiveEntry entrada = pacote.CreateEntry(nome, compressao);
        entrada.LastWriteTime = DataDasEntradas;
        return entrada;
    }
}
