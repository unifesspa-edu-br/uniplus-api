namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using UglyToad.PdfPig.Core;

using Unifesspa.UniPlus.Verificador.Pdf;

using static Unifesspa.UniPlus.Verificador.Pdf.LeitorDeValoresDoPdf;

/// <summary>
/// Uma assinatura acrescentada ao PDF: o campo, o bloco assinado e o carimbo, que é um desenho com uma só imagem. Só a forma
/// medida em arquivos do assinador do gov.br é aceita. Não diz se a assinatura é válida nem se o carimbo cobre texto.
/// </summary>
/// <param name="NomeDoCampo">O nome do campo, que não se repete no documento.</param>
/// <param name="Bloco">O conteúdo assinado, com a posição dele no arquivo.</param>
/// <param name="Trecho">O que a assinatura declara cobrir.</param>
/// <param name="Pagina">A posição da página do carimbo no documento, a partir de 1.</param>
/// <param name="Retangulo">A área do carimbo na página.</param>
public sealed record AssinaturaNoPdf(
    ValorDoPdf.Texto NomeDoCampo, ValorDoPdf.Texto Bloco, TrechoAssinado Trecho, int Pagina, PdfRectangle Retangulo)
{
    private static readonly ValorDoPdf.Dicionario Vazio = ValorDoPdf.Dicionario.De("<<>>"u8);
    private static readonly ValorDoPdf.Dicionario Campo = ValorDoPdf.Dicionario.De("<</FT/Sig/Type/Annot/Subtype/Widget/F 132>>"u8);
    private static readonly ValorDoPdf.Dicionario Assinatura = ValorDoPdf.Dicionario.De("<</Type/Sig/Filter/Adobe.PPKLite>>"u8);
    private static readonly ValorDoPdf.Dicionario Desenho = ValorDoPdf.Dicionario.De("<</Type/XObject/Subtype/Form/FormType 1>>"u8);
    private static readonly ValorDoPdf.Dicionario Imagem = ValorDoPdf.Dicionario.De(
        "<</Type/XObject/Subtype/Image/Filter/FlateDecode/ColorSpace/DeviceRGB/BitsPerComponent 8>>"u8);

    // A primeira assinatura pode declarar que o documento só admite novas assinaturas.
    private static readonly ValorDoPdf.Dicionario Restricao = ValorDoPdf.Dicionario.De(
        "<</Reference[<</Type/SigRef/TransformMethod/DocMDP/TransformParams<</Type/TransformParams/P 2/V/1.2>>>>]>>"u8);

    /// <param name="campo">O campo, já com os valores dos objetos novos no lugar das referências.</param>
    /// <param name="paginas">O número do objeto de cada página do documento.</param>
    /// <param name="anteriores">As assinaturas que o documento já tinha.</param>
    /// <exception cref="FormatException">Quando falta ou sobra uma chave, ou um valor não é o previsto.</exception>
    internal static AssinaturaNoPdf De(
        ValorDoPdf.Dicionario campo, IReadOnlyList<int> paginas, IReadOnlyCollection<AssinaturaNoPdf> anteriores)
    {
        ExigirChaves(campo, Campo, "T", "V", "P", "Rect", "AP");
        ValorDoPdf.Texto nome = campo.Obrigatorio<ValorDoPdf.Texto>("T");
        Exigir(!nome.Bytes.IsEmpty && anteriores.All(anterior => anterior.NomeDoCampo != nome));
        int pagina = paginas.ToList().FindIndex(numero => campo["P"] == new ValorDoPdf.Referencia(numero, 0));
        Exigir(pagina >= 0);
        ConferirCarimbo(campo.Obrigatorio<ValorDoPdf.Dicionario>("AP"));
        ValorDoPdf.Dicionario assinatura = campo.Obrigatorio<ValorDoPdf.Dicionario>("V");
        ConferirAssinatura(assinatura, podeRestringir: anteriores.Count == 0);

        return new AssinaturaNoPdf(
            nome, assinatura.Obrigatorio<ValorDoPdf.Texto>("Contents"), TrechoAssinado.De(assinatura), pagina + 1, LerRetangulo(campo, "Rect"));
    }

    private static void ConferirAssinatura(ValorDoPdf.Dicionario assinatura, bool podeRestringir)
    {
        const string Reference = "Reference";
        Exigir(!assinatura.Valores.ContainsKey(Reference) || (podeRestringir && assinatura.TemOsValoresDe(Restricao)));
        ExigirChaves(assinatura.Sem(Reference), Assinatura, "SubFilter", "M", "Contents", "ByteRange");
        Exigir(assinatura.Obrigatorio<ValorDoPdf.Nome>("SubFilter").Valor is "adbe.pkcs7.detached" or "ETSI.CAdES.detached");
        assinatura.Obrigatorio<ValorDoPdf.Texto>("M");
        Exigir(assinatura.Obrigatorio<ValorDoPdf.Texto>("Contents").PosicaoEmHexadecimal is not null);
    }

    private static void ConferirCarimbo(ValorDoPdf.Dicionario aparencias)
    {
        ExigirChaves(aparencias, Vazio, "N");
        ValorDoPdf.Dicionario desenho = aparencias.Obrigatorio<ValorDoPdf.StreamDoPdf>("N").Dados;
        ExigirChaves(desenho, Desenho, "Length", "BBox", "Resources");
        LerRetangulo(desenho, "BBox");
        ValorDoPdf.Dicionario recursos = desenho.Obrigatorio<ValorDoPdf.Dicionario>("Resources");
        ExigirChaves(recursos, Vazio, "XObject");
        ValorDoPdf[] imagens = [.. recursos.Obrigatorio<ValorDoPdf.Dicionario>("XObject").Valores.Values];
        Exigir(imagens is [ValorDoPdf.StreamDoPdf]);
        ConferirImagem(((ValorDoPdf.StreamDoPdf)imagens[0]).Dados);
    }

    private static void ConferirImagem(ValorDoPdf.Dicionario imagem)
    {
        string[] parametros = ["BitsPerComponent", "Predictor", "Columns", "Colors"];
        ExigirChaves(imagem, Imagem, "Length", "Width", "Height", "DecodeParms");
        Exigir(imagem.InteiroObrigatorio("Width") > 0 && imagem.InteiroObrigatorio("Height") > 0);
        ValorDoPdf.Dicionario descompactacao = imagem.Obrigatorio<ValorDoPdf.Dicionario>("DecodeParms");
        ExigirChaves(descompactacao, Vazio, parametros);
        Array.ForEach(parametros, parametro => descompactacao.InteiroObrigatorio(parametro));
    }

    /// <summary>Exige os valores fixos e nenhuma chave além deles e das outras, que são exigidas quando cada uma é lida.</summary>
    private static void ExigirChaves(ValorDoPdf.Dicionario dados, ValorDoPdf.Dicionario fixos, params string[] outras)
    {
        Exigir(dados.TemOsValoresDe(fixos));
        Exigir(dados.Valores.Keys.All(chave => fixos.Valores.ContainsKey(chave) || outras.Contains(chave)));
    }

    /// <summary>
    /// Largura e altura são positivas nos números escritos e também nos entregues: a conversão pode igualar números diferentes
    /// e separar números iguais.
    /// </summary>
    private static PdfRectangle LerRetangulo(ValorDoPdf.Dicionario dados, string chave)
    {
        decimal[] escritos = [.. dados.Obrigatorio<ValorDoPdf.Lista>(chave).Itens.Cast<ValorDoPdf.Numero>().Select(static lado => lado.Valor)];
        double[] lados = [.. escritos.Select(static lado => (double)lado)];
        Exigir(escritos.Length == 4 && escritos[2] > escritos[0] && escritos[3] > escritos[1]);
        Exigir(lados[2] > lados[0] && lados[3] > lados[1]);

        return new PdfRectangle(lados[0], lados[1], lados[2], lados[3]);
    }
}
